using System;
using NUnit.Framework;
using Ochrebound.Core.Camera;

namespace Ochrebound.Tests
{
    /// <summary>The giant at the street's end: he breathes, blinks, and looks down at whoever has looked up long enough.</summary>
    public sealed class GiantGazeTests
    {
        const float Dt = 1f / 144f;

        [Test]
        public void HisEyesOnlyEverMoveBehindShutLids()
        {
            var g = new GiantGaze(); bool down = g.Down; int turns = 0;
            for (int i = 0; i < 144 * 180; i++)
            {
                g.Step(Dt, i % (144 * 40) < 144 * 31);
                if (g.Down != down) { Assert.AreEqual(1f, g.Lid, 1e-6f, "at " + i * Dt); turns++; down = g.Down; }
            }
            Assert.Greater(turns, 8);
        }

        [Test]
        public void NothingAboutHimJumps([Values(30f, 60f, 144f)] float rate)
        {
            var g = new GiantGaze(); float lid = 0f, breath = float.NaN, dt = 1f / rate, most = 1.6f * dt / GiantGaze.Closing;
            for (int i = 0; i < rate * 120; i++)
            {
                g.Step(dt, true);
                Assert.LessOrEqual(Math.Abs(g.Lid - lid), most, "lid at " + i * dt); lid = g.Lid;
                if (!float.IsNaN(breath)) Assert.LessOrEqual(Math.Abs(g.Breath - breath), 1.2f * dt); breath = g.Breath;
                Assert.IsTrue(g.Lid >= 0f && g.Lid <= 1f && g.Breath >= -1f && g.Breath <= 1f);
            }
        }

        [Test]
        public void HeLooksAtYouOnceYouHaveLookedAtHimAndLetsYouGo()
        {
            var g = new GiantGaze(); float t = 0f;
            while (t < GiantGaze.Notices) { g.Step(Dt, true); t += Dt; Assert.IsFalse(g.Down, "too soon, at " + t); }
            while (t < GiantGaze.Notices + 1.2f) { g.Step(Dt, true); t += Dt; }
            Assert.IsTrue(g.Down);
            for (int i = 0; i < 144 * 2; i++) g.Step(Dt, false);
            Assert.IsFalse(g.Down);
        }

        [Test]
        public void StillnessIsThePaintingItself()
        {
            var g = new GiantGaze(); for (int i = 0; i < 700; i++) g.Step(Dt, true);
            g.Still(); Assert.AreEqual(0f, g.Lid); Assert.IsFalse(g.Down); Assert.AreEqual(0f, g.Breath);
        }
    }
}
