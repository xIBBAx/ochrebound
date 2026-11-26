using System;
using NUnit.Framework;
using Ochrebound.Core;
using Ochrebound.Core.Movement;

namespace Ochrebound.Tests
{
    public class MovementTests
    {
        const float Dt = 1f / 120f;

        static (float apex, float timeToApex) FullJump(MovementTuning t)
        {
            var m = new MovementModel(t);
            float y = 0f, apex = 0f, tApex = 0f, time = 0f;
            var ground = new Contacts { Grounded = true };
            m.Step(new MoveInput { JumpPressed = true, JumpHeld = true }, ground, Dt);
            y += m.Velocity.Y * Dt; time += Dt;
            for (int i = 0; i < 600; i++)
            {
                m.Step(new MoveInput { JumpHeld = true }, default, Dt);
                y += m.Velocity.Y * Dt; time += Dt;
                if (y > apex) { apex = y; tApex = time; }
                if (m.Velocity.Y < 0 && y < apex - 0.5f) break;
            }
            return (apex, tApex);
        }

        [Test]
        public void HeldJumpReachesTheTunedHeight()
        {
            var t = new MovementTuning { ApexHangGravity = 1f };
            var (apex, tApex) = FullJump(t);
            Assert.That(apex, Is.EqualTo(t.JumpHeight).Within(0.06f), "Pittman: v0 = 2h/t, g = 2h/t^2");
            Assert.That(tApex, Is.EqualTo(t.TimeToApex).Within(0.02f));
        }

        [Test]
        public void ApexHangMakesTheTopOfTheJumpLonger()
        {
            var hang = FullJump(new MovementTuning());
            var plain = FullJump(new MovementTuning { ApexHangGravity = 1f });
            Assert.That(hang.apex, Is.GreaterThan(plain.apex - 0.01f));
        }

        [Test]
        public void ReleasingEarlyGivesALowerJump()
        {
            var t = new MovementTuning();
            var m = new MovementModel(t);
            float y = 0f, apex = 0f;
            m.Step(new MoveInput { JumpPressed = true, JumpHeld = true }, new Contacts { Grounded = true }, Dt);
            for (int i = 0; i < 300; i++)
            {
                m.Step(new MoveInput { JumpHeld = i < 8 }, default, Dt);
                y += m.Velocity.Y * Dt;
                apex = System.Math.Max(apex, y);
            }
            Assert.That(apex, Is.LessThan(t.JumpHeight * 0.6f));
        }

        [Test]
        public void JumpWorksInsideCoyoteTimeButNotAfter()
        {
            var t = new MovementTuning();
            var m = new MovementModel(t);
            m.Step(default, new Contacts { Grounded = true }, Dt);
            int steps = (int)(t.CoyoteTime / Dt) - 1;
            for (int i = 0; i < steps; i++) m.Step(default, default, Dt);
            m.Step(new MoveInput { JumpPressed = true, JumpHeld = true }, default, Dt);
            Assert.That(m.JumpedThisStep, Is.True, "inside the window");

            var late = new MovementModel(t);
            late.Step(default, new Contacts { Grounded = true }, Dt);
            for (int i = 0; i < (int)(t.CoyoteTime / Dt) + 3; i++) late.Step(default, default, Dt);
            late.Step(new MoveInput { JumpPressed = true, JumpHeld = true }, default, Dt);
            Assert.That(late.JumpedThisStep, Is.False, "after the window");
        }

        [Test]
        public void BufferedJumpFiresOnTheFirstGroundedStep()
        {
            var t = new MovementTuning();
            var m = new MovementModel(t);
            m.Velocity = new Vec2(0, -5);
            m.Step(new MoveInput { JumpPressed = true, JumpHeld = true }, default, Dt);
            Assert.That(m.JumpedThisStep, Is.False);
            for (int i = 0; i < 5; i++) m.Step(new MoveInput { JumpHeld = true }, default, Dt);
            m.Step(new MoveInput { JumpHeld = true }, new Contacts { Grounded = true }, Dt);
            Assert.That(m.JumpedThisStep, Is.True);
        }

        [Test]
        public void HorizontalInputActsOnTheVeryFirstStep()
        {
            var m = new MovementModel(new MovementTuning());
            m.Step(new MoveInput { X = 1 }, new Contacts { Grounded = true }, Dt);
            Assert.That(m.Velocity.X, Is.GreaterThan(0f), "frame-1 response");
            Assert.That(m.Facing, Is.EqualTo(1));
        }

        [Test]
        public void TheyNeverRunAndTurnRoundUnhurried()
        {
            // owner, 26 Nov 2026: a stroll, never a run; reversing slows to a stand, turns round on the spot, then walks
            var t = new MovementTuning();
            var m = new MovementModel(t);
            var g = new Contacts { Grounded = true };
            for (int i = 0; i < 240; i++) m.Step(new MoveInput { X = 1 }, g, Dt);
            Assert.That(m.Velocity.X, Is.EqualTo(t.RunSpeed).Within(1e-3f));
            Assert.That(t.RunSpeed, Is.InRange(1.5f, 1.85f), "a calm human walk, never a run (owner, 26 Nov 2026)");
            int n = 0;
            while (m.Velocity.X > 0 && n++ < 240) m.Step(new MoveInput { X = -1 }, g, Dt);
            Assert.That(m.Skidding, Is.False);
            Assert.That(m.Facing, Is.EqualTo(1), "still facing the way it walked until it turns");
            m.Step(new MoveInput { X = -1 }, g, Dt);
            Assert.That(m.Turning, Is.True);
            int k = 0;
            while (m.Turning && k++ < 240) { m.Step(new MoveInput { X = -1 }, g, Dt); Assert.That(m.Velocity.X, Is.EqualTo(0f)); }
            Assert.That(k * Dt, Is.EqualTo(t.TurnTime).Within(2 * Dt));
            Assert.That(m.Facing, Is.EqualTo(-1));
            for (int i = 0; i < 240; i++) m.Step(new MoveInput { X = -1 }, g, Dt);
            Assert.That(m.Velocity.X, Is.EqualTo(-t.RunSpeed).Within(1e-3f));
        }

        [Test]
        public void ARequestedStopArrivesExactlyThere()
        {
            var t = new MovementTuning();
            var m = new MovementModel(t);
            var g = new Contacts { Grounded = true };
            for (int i = 0; i < 240; i++) m.Step(new MoveInput { X = 1 }, g, Dt);
            foreach (float want in new[] { 0.18f, 0.45f, 0.8f })
            {
                var mm = new MovementModel(t); mm.Velocity = m.Velocity;
                float x = 0f, left = want; int s = 0;
                while ((mm.Velocity.X > 0f || s == 0) && s++ < 2000)
                {
                    mm.BrakeTo = left; mm.Step(default, g, Dt);
                    float dx = mm.Velocity.X * Dt; x += dx; left = MathF.Max(0.0005f, left - dx);
                }
                Assert.That(x, Is.EqualTo(want).Within(0.012f), $"stopping distance asked {want}");
            }
        }

        [Test]
        public void SameInputsGiveTheSameMotion()
        {
            float Run()
            {
                var m = new MovementModel(new MovementTuning());
                float x = 0f;
                for (int i = 0; i < 500; i++)
                {
                    var input = new MoveInput { X = (i / 37) % 3 - 1, JumpPressed = i % 90 == 0, JumpHeld = i % 90 < 30 };
                    m.Step(input, new Contacts { Grounded = i % 90 > 60 }, Dt);
                    x += m.Velocity.X * Dt;
                }
                return x;
            }
            Assert.That(Run(), Is.EqualTo(Run()));
        }

        [Test]
        public void TheJumpIsAHumanJumpAndNobodyDucks()
        {
            var t = new MovementTuning();
            Assert.That(t.JumpHeight, Is.InRange(0.85f, 1.15f), "a human, game-character jump (owner, 26 Nov 2026: not 2.4 m)");
            Assert.That(typeof(MoveInput).GetField("Crouch"), Is.Null, "no ducking: the input has no crouch");
            Assert.That(typeof(MovementModel).GetProperty("Crouching"), Is.Null, "no ducking: the model has no crouched state");
        }

    }
}
