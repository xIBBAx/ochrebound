using NUnit.Framework;
using Ochrebound.Core.Camera;
using Ochrebound.Core.Movement;

namespace Ochrebound.Tests
{
    /// <summary>The gameplay camera's vertical anchor: a jump on flat ground must not move it at all.</summary>
    public class CameraFocusTests
    {
        const float Dt = 1f / 120f;

        [Test]
        public void FullJumpOnFlatGroundNeverMovesTheAnchor()
        {
            var t = new MovementTuning();
            var m = new MovementModel(t);
            var cam = new CameraFocusModel();
            cam.Reset(0f);
            float y = 0f;
            m.Step(new MoveInput { JumpPressed = true, JumpHeld = true }, new Contacts { Grounded = true, Headroom = true }, Dt);
            y += m.Velocity.Y * Dt;
            for (int i = 0; i < 400; i++)
            {
                bool grounded = y <= 0f && m.Velocity.Y <= 0f;
                if (grounded) y = 0f;
                m.Step(new MoveInput { JumpHeld = true }, new Contacts { Grounded = grounded, Headroom = true }, Dt);
                y += m.Velocity.Y * Dt;
                if (y < 0f) y = 0f;
                Assert.That(cam.Step(y, grounded), Is.EqualTo(0f), $"step {i}, feet at {y:0.000}");
            }
        }

        [Test]
        public void LandingHigherMovesItAndFallingDeepFollows()
        {
            var cam = new CameraFocusModel();
            cam.Reset(0f);
            Assert.That(cam.Step(1.9f, false), Is.EqualTo(0f), "in the air over a ledge: wait");
            Assert.That(cam.Step(1.9f, true), Is.EqualTo(1.9f), "landed higher: follow");
            Assert.That(cam.Step(1.0f, false), Is.EqualTo(1.9f), "a short drop: wait for the landing");
            float a = cam.Step(-2.0f, false);
            Assert.That(a, Is.EqualTo(-2.0f + cam.FallThreshold).Within(1e-5f), "a deep fall: show the ground below");
        }
    }
}
