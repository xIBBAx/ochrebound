using NUnit.Framework;
using Ochrebound.Core.Movement;

namespace Ochrebound.Tests
{
    public class WallContactTests
    {
        const float Dt = 1f / 60f;

        [Test]
        public void RunningIntoAWallBumpsThenPushesWhileHeld()
        {
            var w = new WallContactModel();
            w.Step(true, false, 1f, 6.8f, Dt);                       // running, no wall yet
            Assert.That(w.Step(true, true, 1f, 0f, Dt), Is.EqualTo(WallState.Bump), "hit at speed: bump, not idle");
            for (int i = 0; i < 30; i++) w.Step(true, true, 1f, 0f, Dt);
            Assert.That(w.State, Is.EqualTo(WallState.Push), "still pressing: sustained push");
        }

        [Test]
        public void LettingGoReleasesThenReturnsToNothing()
        {
            var w = new WallContactModel();
            w.Step(true, true, 1f, 0.5f, Dt);
            Assert.That(w.State, Is.EqualTo(WallState.Push), "slow arrival: straight to the push");
            Assert.That(w.Step(true, true, 0f, 0f, Dt), Is.EqualTo(WallState.Release));
            for (int i = 0; i < 20; i++) w.Step(true, true, 0f, 0f, Dt);
            Assert.That(w.State, Is.EqualTo(WallState.None));
        }

        [Test]
        public void TurningAwayMidReleaseLetsTheRunTakeOver()
        {
            var w = new WallContactModel();
            w.Step(true, true, 1f, 0f, Dt);
            w.Step(true, true, -1f, 0f, Dt);                         // reverses: release
            Assert.That(w.Step(true, true, -1f, 1.2f, Dt), Is.EqualTo(WallState.None), "moving away cancels the release");
        }

        [Test]
        public void NeverInTheAirOrAgainstALowStep()
        {
            var w = new WallContactModel();
            w.Step(true, false, 1f, 6.8f, Dt);
            Assert.That(w.Step(false, true, 1f, 0f, Dt), Is.EqualTo(WallState.None), "airborne");
            Assert.That(w.Step(true, false, 1f, 0f, Dt), Is.EqualTo(WallState.None), "low step: jump it, don't brace");
        }
    }
}
