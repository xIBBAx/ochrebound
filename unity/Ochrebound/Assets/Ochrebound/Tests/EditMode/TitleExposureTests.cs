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

        [TestCase(30)] [TestCase(60)] [TestCase(72)] [TestCase(120)] [TestCase(144)] [TestCase(240)]
        public void ALeftFlickNeverPullsTheStreetBackOnEntry(int fps)
        {
            for (int start = 1; start <= 12; start++)
            {
                lens = default;
                Frame(x: 1f);
                for (int i = 0; i < start; i++) Frame(x: 0f);
                float last = lens.Offset;
                for (int tick = 0; tick <= 2 * fps; tick++)
                {
                    Frame(TitleIntent.Wander, entry: (float)tick / fps);
                    Assert.GreaterOrEqual(lens.Offset, last);
                    Assert.LessOrEqual(lens.Offset, 0f);
                    last = lens.Offset;
                }
                Assert.AreEqual(0f, last);
            }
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

        [TestCase(0f)]
        [TestCase(1f)]
        public void AClickInMotionKeepsTheIncomingTangent(float target)
        {
            Frame();
            for (int i = 0; i < 4; ++i) Frame(x: target);
            const float epsilon = 0.00025f;
            float before = lens.Offset;
            lens.Sample(TitleIntent.Hover, epsilon, 0, 0, target, 0.5f, 3, false);
            float at = lens.Offset;
            Frame(TitleIntent.Wander, entry: 0f, x: 1f - target);
            Assert.AreEqual(at, lens.Offset);
            Frame(TitleIntent.Wander, entry: epsilon, x: 1f - target);
            Assert.AreEqual((at - before) / epsilon, (lens.Offset - at) / epsilon, 0.001f);
            var copy = lens;
            for (int i = 1; i <= 180; ++i)
            {
                Frame(entry: i / 120f, x: target);
                copy.Sample(TitleIntent.Options, 0f, 0f, i / 120f, 1f - target, 1f, 0, true);
                Assert.AreEqual(copy.Offset, lens.Offset);
                Assert.AreEqual(copy.Rise, lens.Rise);
            }
            Assert.AreEqual(0f, lens.Offset);
            Assert.AreEqual(0f, lens.Rise);
        }

        [TestCase(30)] [TestCase(60)] [TestCase(72)] [TestCase(144)]
        public void ClockDoesNotReplayMissedFrames(int fps)
        {
            var clock = new TitleClock();
            Assert.AreEqual(0f, clock.Advance(1f / fps, 0f));
            for (int i = 0; i < fps; ++i) clock.Advance(1f / fps, 100f);
            Assert.AreEqual(1f, clock.Seconds, 0.00001f);
            float last = clock.Seconds;
            for (int i = 0; i < fps; ++i)
            {
                float current = clock.Advance(i == 0 ? 90f : 1f / fps, 90f);
                Assert.That(current - last, Is.InRange(0f, TitleClock.MaxStep + 0.000001f));
                last = current;
            }
            Assert.AreEqual(TitleExposure.EntryTime, last);
        }

        [Test] public void NoManagedBytesInEntry()
        {
            Frame();
            var saved = lens;
            var clock = new TitleClock();
            Frame(TitleIntent.Wander, entry: clock.Advance(0.016f, 0f));
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int run = 0; run < 100; ++run)
            {
                lens = saved;
                clock = default;
                for (int i = 0; i <= 216; ++i)
                    Frame(TitleIntent.Wander, entry: clock.Advance(1f / 144f, 0f));
            }
            long delta = GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.AreEqual(0L, delta);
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

        [Test] public void ThreeSeparateVisitsUseTheIdleClockAndCancelOnInput()
        {
            Frame(idle: 24f);
            Assert.AreEqual(1f, lens.Breeze);
            Frame(idle: 37f);
            Assert.AreEqual(1f, lens.Leaf);
            Frame(idle: 50f);
            Assert.AreEqual(1f, lens.Window);
            Frame(idle: 63f);
            Assert.AreEqual(1f, lens.Breeze);
            for (int i = 0; i < 3900; ++i)
            {
                Frame(idle: 22f + i * 0.01f);
                int beats = (lens.Breeze >= 0f ? 1 : 0) + (lens.Leaf >= 0f ? 1 : 0) + (lens.Window >= 0f ? 1 : 0);
                Assert.LessOrEqual(beats, 1);
            }
            Frame();
            Assert.Less(lens.AttractTime, 0f);
        }

        [Test] public void ModalsQuietAndEcoCannotSpendAnAttractBeat()
        {
            Frame(TitleIntent.Options, idle: 37f);
            Assert.Less(lens.Leaf, 0f);
            Frame(TitleIntent.Folio, idle: 50f);
            Assert.Less(lens.Window, 0f);
            Frame(idle: 24f, tier: 0);
            Assert.Less(lens.Breeze, 0f);
            Frame(idle: 37f, calm: true);
            Assert.Less(lens.Leaf, 0f);
        }

        [Test] public void TheLintelArrivesOnlyOnceThePageHasLifted()
        {
            Frame(idle: 40f);
            Assert.Zero(lens.Paper);
            Frame(TitleIntent.Wander, entry: 1.15f);
            Assert.AreEqual(0f, lens.Paper, 0.0001f);
            Assert.Less(lens.Leaf, 0f);
            Frame(TitleIntent.Wander, entry: 1.325f);
            Assert.AreEqual(0.5f, lens.Paper, 0.0001f);
            Frame(TitleIntent.Wander, entry: 1.5f);
            Assert.AreEqual(1f, lens.Paper);
        }

        [Test] public void APrinterEntersFromBeyondTheWindowAndLeavesIt()
        {
            Assert.IsFalse(Core.World.TownNight.PressPass(-1f, 0.3f, 0.8f).On);
            var before = Core.World.TownNight.PressPass(0f, 0.3f, 0.8f);
            Assert.IsTrue(before.On);
            Assert.Less(before.X, -0.3f);
            Assert.Greater(Core.World.TownNight.PressPass(1.5f, 0.3f, 0.8f).X, before.X);
            Assert.IsFalse(Core.World.TownNight.PressPass(5f, 0.3f, 0.8f).On);
        }

        // The camera may leave the title for another view and be called back at any moment. The street under the page may
        // slide, but it never steps: the most it moves in one 60 Hz frame is a hundredth of the picture.
        [Test] public void TheMarginLetsGoAndComesBackWithoutAStep()
        {
            lens.Sample(TitleIntent.Rest, 1f / 60f, 0f, 0f, 0.5f, 0.5f, 2, false);
            Assert.AreEqual(-0.158f, lens.Offset, 0.0001f);
            float last = lens.Offset, most = 0f;
            for (int i = 0; i < 300; i++)
            {
                bool out_ = i < 20 || (i >= 34 && i < 150);                         // out, changed its mind half way, out again, home
                lens.Sample(out_ ? TitleIntent.Turn : TitleIntent.Rest, 1f / 60f, 0f, 0f, 0.5f, 0.5f, 2, false, out_ ? 0.5f : 1f);
                most = System.Math.Max(most, System.Math.Abs(lens.Offset - last)); last = lens.Offset;
                if (i == 149) { Assert.AreEqual(0f, lens.Offset, 0.0002f); Assert.AreEqual(TitleState.Turned, lens.State); }
            }
            Assert.Less(most, 0.0125f);
            Assert.AreEqual(-0.158f, lens.Offset, 0.0001f);
        }

        [Test] public void BehindTheMenusPaperTheStreetKeepsItsMarginAllTheWayRoundAndBack()
        {
            var lens = TitleExposure.Opened(1f); lens.Sample(TitleIntent.Hover, 1f / 60f, 0f, 0f, 0.9f, 0.5f, 2, false);
            for (int i = 0; i < 300; i++)
            {
                float home = i < 60 ? 1f - i / 60f : i < 180 ? 0f : System.Math.Min(1f, (i - 180) / 60f);      // out in a second, there for two, and home again
                lens.Sample(TitleIntent.Browse, 1f / 60f, 40f, 0f, 0.9f, 0.5f, 2, false, home);
                Assert.AreEqual(1f, lens.Veil, 0.0001f); Assert.AreEqual(TitleState.Turned, lens.State, "it never goes wandering by itself meanwhile"); Assert.AreEqual(-0.158f, lens.Offset, 0.0135f);
            }
            Assert.AreEqual(-0.158f, lens.Offset, 0.0001f, "the pointer moves the street only while the street is looked at");
            for (int i = 0; i < 120; i++) lens.Sample(TitleIntent.Turn, 1f / 60f, 0f, 0f, 0.5f, 0.5f, 2, false, 0f);
            Assert.AreEqual(0f, lens.Veil, 0.001f, "a page is open: the paper lifts off");
            for (int i = 0; i < 120; i++) lens.Sample(TitleIntent.Browse, 1f / 60f, 0f, 0f, 0.5f, 0.5f, 2, false, 0f);
            Assert.AreEqual(1f, lens.Veil, 0.001f, "and lies there again when it is closed");
        }

        [Test] public void OpenedOverATurnedCameraTheStreetStaysWhereItIs()
        {
            var open = TitleExposure.Opened(0f);
            open.Sample(TitleIntent.Turn, 1f / 60f, 0f, 0f, 0.5f, 0.5f, 2, false, 0f);
            Assert.AreEqual(0f, open.Offset, 0.0001f);
            Assert.AreEqual(TitleState.Turned, open.State);
            var level = TitleExposure.Opened(1f);
            level.Sample(TitleIntent.Rest, 1f / 60f, 0f, 0f, 0.5f, 0.5f, 2, false);
            Assert.AreEqual(-0.158f, level.Offset, 0.0001f);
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
