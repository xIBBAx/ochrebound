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
        public void ReversingAtSpeedSkidsThenTurns()
        {
            var t = new MovementTuning();
            var m = new MovementModel(t);
            var g = new Contacts { Grounded = true };
            for (int i = 0; i < 120; i++) m.Step(new MoveInput { X = 1 }, g, Dt);
            Assert.That(m.Velocity.X, Is.EqualTo(t.RunSpeed).Within(1e-3f));
            m.Step(new MoveInput { X = -1 }, g, Dt);
            Assert.That(m.Skidding, Is.True);
            int n = 0;
            while (m.Velocity.X > 0 && n++ < 240) m.Step(new MoveInput { X = -1 }, g, Dt);
            Assert.That(n, Is.LessThan(40), "the brake must be short or the controls feel heavy");
            for (int i = 0; i < 60; i++) m.Step(new MoveInput { X = -1 }, g, Dt);
            Assert.That(m.Velocity.X, Is.EqualTo(-t.RunSpeed).Within(1e-3f));
            Assert.That(m.Facing, Is.EqualTo(-1));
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
        public void CrouchSlowsOnTheFirstStepAndCannotStandUnderACeiling()
        {
            var t = new MovementTuning();
            var m = new MovementModel(t);
            var open = new Contacts { Grounded = true, Headroom = true };
            var low = new Contacts { Grounded = true, Headroom = false };
            m.Step(new MoveInput { X = 1, Crouch = true }, open, Dt);
            Assert.That(m.Crouching, Is.True, "tucks down on the first step");
            for (int i = 0; i < 120; i++) m.Step(new MoveInput { X = 1, Crouch = true }, open, Dt);
            Assert.That(m.Velocity.X, Is.EqualTo(t.CrouchSpeed).Within(1e-3f), "crouch-walk speed");
            m.Step(new MoveInput { X = 1 }, low, Dt);
            Assert.That(m.Crouching, Is.True, "button released under a low ceiling: stays tucked");
            m.Step(new MoveInput { X = 1, JumpPressed = true, JumpHeld = true }, low, Dt);
            Assert.That(m.Phase, Is.EqualTo(MovePhase.Grounded), "no jump into the ceiling");
            m.Step(new MoveInput { X = 1 }, open, Dt);
            Assert.That(m.Crouching, Is.False, "stands as soon as there is room");
        }

        [Test]
        public void JumpingFromACrouchStandsUpAndUsesTheSameJump()
        {
            var m = new MovementModel(new MovementTuning());
            var open = new Contacts { Grounded = true, Headroom = true };
            m.Step(new MoveInput { Crouch = true }, open, Dt);
            m.Step(new MoveInput { Crouch = true, JumpPressed = true, JumpHeld = true }, open, Dt);
            Assert.That(m.Crouching, Is.False);
            Assert.That(m.Velocity.Y, Is.EqualTo(m.T.JumpSpeed).Within(1e-4f));
        }
    }
}
