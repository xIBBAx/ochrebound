using System;
using NUnit.Framework;
using Ochrebound.Core.Ui;

namespace Ochrebound.Tests
{
    public sealed class TitleExposureTests
    {
        TitleExposure lens;
        void Frame(TitleIntent intent = TitleIntent.Rest, float idle = 0, float entry = 0, float x = 0.5f, int tier = 3, bool calm = false)
            => lens.Sample(intent, 1f / 60f, idle, entry, x, 0.5f, tier, calm);

        [SetUp] public void Reset() => lens = default;

        [Test] public void BootToStreetIsOneWayUntilReopened()
        {
            Assert.AreEqual(TitleState.Boot, lens.State);
            Frame(); Assert.AreEqual(TitleState.Idle, lens.State);
            Frame(TitleIntent.Hover); Assert.AreEqual(TitleState.Hover, lens.State);
            Frame(idle: 21.99f); Assert.AreEqual(TitleState.Idle, lens.State);
            Frame(idle: 22f); Assert.AreEqual(TitleState.Attract, lens.State);
            Frame(TitleIntent.Wander); Assert.AreEqual(TitleState.TransitionOut, lens.State);
            Frame(TitleIntent.Options, entry: 1.49f);
            Assert.AreEqual(TitleState.TransitionOut, lens.State);
            Assert.AreEqual(0f, lens.Offset, 0.000001f);
            Frame(entry: 1.5f); Assert.AreEqual(TitleState.Wander, lens.State);
            Frame(TitleIntent.Hover); Assert.AreEqual(TitleState.Wander, lens.State);
        }

        [TestCase(TitleIntent.Options, TitleState.Options)]
        [TestCase(TitleIntent.Folio, TitleState.Folio)]
        public void ModalOwnsFocusUntilReturn(TitleIntent modal, TitleState state)
        {
            Frame(idle: 25f);
            Frame(modal, idle: 35f); Assert.AreEqual(state, lens.State);
            Frame(); Assert.AreEqual(TitleState.Idle, lens.State);
        }

        [TestCase(0, false)]
        [TestCase(3, true)]
        public void CalmCannotDrift(int tier, bool calm)
        {
            Frame(idle: 32, x: 1f, tier: tier, calm: calm);
            Assert.AreEqual(TitleState.Idle, lens.State);
            Assert.AreEqual(-0.158f, lens.Offset);
            Assert.AreEqual(0, lens.Mist);
        }

        [Test] public void InputInterruptsAttractWithoutSnapping()
        {
            for (int i = 0; i < 600; ++i) Frame(idle: 22f + i / 60f);
            float x = lens.Offset;
            Assert.Greater(lens.Mist, 0f);
            Frame(TitleIntent.Hover, x: 0f);
            Assert.AreEqual(TitleState.Hover, lens.State);
            Assert.Less(Math.Abs(x - lens.Offset), 0.005f);
            for (int i = 0; i < 120; ++i) Frame(x: 2f);
            Assert.AreEqual(-0.145f, lens.Offset, 0.00001f);
        }

        [Test] public void OffsetStaysUnderInkAndReleasesMonotonically()
        {
            for (int i = 0; i < 20000; ++i)
            {
                Frame(idle: i / 60f, x: i % 2 == 0 ? -99f : 99f);
                Assert.That(lens.Offset, Is.InRange(-0.2021f, -0.1139f));
            }
            for (int i = 0; i <= 90; ++i)
            {
                float last = lens.Offset;
                Frame(TitleIntent.Wander, entry: i / 60f);
                Assert.GreaterOrEqual(lens.Offset, last - 0.000001f);
            }
            Assert.AreEqual(0f, lens.Offset, 0.000001f);
        }

        [Test] public void ReturnFromSleepTakesOneBoundedStep()
        {
            Frame();
            var next = lens;
            lens.Sample(TitleIntent.Rest, 120f, 0, 0, 1, 0, 3, false);
            next.Sample(TitleIntent.Rest, 0.05f, 0, 0, 1, 0, 3, false);
            Assert.AreEqual(next.Offset, lens.Offset);
            Assert.AreEqual(next.Rise, lens.Rise);
            Assert.Less(Math.Abs(lens.Offset + 0.158f), 0.002f);
        }

        [Test] public void ProjectionIsFixedBeforeTheFirstDraw()
        {
            var go = new UnityEngine.GameObject("Test plane");
            try
            {
                var plane = go.AddComponent<Ochrebound.Game.World.ParallaxLayer>();
                plane.InitializeDepth(0.82f);
                Assert.Throws<InvalidOperationException>(() => plane.InitializeDepth(0.9f));
                Assert.AreEqual(0.82f, plane.Factor);
                Assert.AreEqual(plane.Factor, plane.VerticalFactor);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test] public void NoManagedBytesInIdleOrAttract()
        {
            for (int i = 0; i < 4000; ++i) Frame(idle: i / 60f);
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 60000; ++i) Frame(idle: (i % 3600) / 60f);
            long delta = GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.AreEqual(0L, delta);
        }
    }
}
