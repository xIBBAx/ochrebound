using System;
using NUnit.Framework;
using Ochrebound.Core.Cinema;

namespace Ochrebound.Tests
{
    public class CinemaTests
    {
        const double Dt = 1.0 / 60.0;

        [Test]
        public void SkipNeedsAHeldSecondOrTwoPresses()
        {
            var g = new SkipGesture();
            for (int i = 0; i < 54; i++) g.Step(Dt, true, i == 0);   // 0.9 s held: not yet
            Assert.That(g.Triggered, Is.False);
            g.Step(Dt, false, false);                                 // let go: the hold resets
            for (int i = 0; i < 30; i++) g.Step(Dt, true, false);
            Assert.That(g.Triggered, Is.False);

            var h = new SkipGesture();
            for (int i = 0; i < 61; i++) h.Step(Dt, true, i == 0);
            Assert.That(h.Triggered, Is.True, "held for a full second");

            var p = new SkipGesture();
            p.Step(Dt, true, true); p.Step(Dt, false, false);
            for (int i = 0; i < 120; i++) p.Step(Dt, false, false);   // 2 s later
            p.Step(Dt, true, true);
            Assert.That(p.Triggered, Is.True, "pressed twice within 3 s");

            var q = new SkipGesture();
            q.Step(Dt, true, true);
            for (int i = 0; i < 200; i++) q.Step(Dt, false, false);   // 3.3 s later: a fresh first press
            q.Step(Dt, true, true);
            Assert.That(q.Triggered, Is.False);
        }

        [Test]
        public void SessionPausesSkipsToTheEndStateAndHandsBackOnce()
        {
            var s = new CinematicSession(UncheckedPage.Length);
            s.Play();
            for (int i = 0; i < 60; i++) s.Tick(Dt, false, false);
            s.SetPaused(true);
            double t = s.Time;
            for (int i = 0; i < 120; i++) s.Tick(Dt, true, false);
            Assert.That(s.Time, Is.EqualTo(t), "paused: the clock and the skip both wait");
            s.SetPaused(false);
            int handbacks = 0; var last = s.Phase;
            for (int i = 0; i < 61 + 60; i++)
            {
                s.Tick(Dt, true, false);
                if (s.Phase == SessionPhase.HandingBack && last != SessionPhase.HandingBack) handbacks++;
                last = s.Phase;
            }
            Assert.That(s.WasSkipped, Is.True);
            Assert.That(s.Phase, Is.EqualTo(SessionPhase.Done));
            Assert.That(s.Time, Is.EqualTo(UncheckedPage.Length), "a skip lands on the played-through end time");
            Assert.That(handbacks, Is.EqualTo(1));
            Assert.That(s.InputLocked, Is.False);
        }

        [Test]
        public void TheOpeningArrivesStillOnTheGameplayPose()
        {
            const double x0 = 3.2, y0 = 1.7, ortho = 2.8;
            Assert.That(UncheckedPage.Length, Is.InRange(10.0, 12.0));
            var a = UncheckedPage.Camera(0, MotionProfile.Full, x0, y0, ortho);
            Assert.That(a.X, Is.EqualTo(x0 - UncheckedPage.Drift).Within(1e-9));
            Assert.That(a.Y, Is.EqualTo(y0 + UncheckedPage.Rise).Within(1e-9));
            Assert.That(a.Ortho, Is.EqualTo(ortho / UncheckedPage.StartZoom).Within(1e-9));
            var b = UncheckedPage.Camera(UncheckedPage.Arrive, MotionProfile.Full, x0, y0, ortho);
            Assert.That(b.X, Is.EqualTo(x0).Within(1e-9)); Assert.That(b.Y, Is.EqualTo(y0).Within(1e-9)); Assert.That(b.Ortho, Is.EqualTo(ortho).Within(1e-9));
            // still before the move, zero velocity at both ends, speed within the planned peak
            double peak = 0, dist = Math.Sqrt(UncheckedPage.Rise * UncheckedPage.Rise + UncheckedPage.Drift * UncheckedPage.Drift);
            for (double t = 0; t < UncheckedPage.Length; t += Dt)
            {
                var p0 = UncheckedPage.Camera(t, MotionProfile.Full, x0, y0, ortho); var p1 = UncheckedPage.Camera(t + Dt, MotionProfile.Full, x0, y0, ortho);
                double v = Math.Sqrt((p1.X - p0.X) * (p1.X - p0.X) + (p1.Y - p0.Y) * (p1.Y - p0.Y)) / Dt;
                peak = Math.Max(peak, v);
                if (t < UncheckedPage.TravelStart - Dt || t > UncheckedPage.Arrive) Assert.That(v, Is.LessThan(1e-9), $"still at {t:0.00}");
            }
            Assert.That(peak, Is.EqualTo(UncheckedPage.PeakSpeed(dist)).Within(0.02));
            Assert.That(peak, Is.LessThan(2.4), "comfortable travel (the plan: 2.25 m/s)");
            double vEnd = (UncheckedPage.Camera(UncheckedPage.Arrive, MotionProfile.Full, x0, y0, ortho).Y - UncheckedPage.Camera(UncheckedPage.Arrive - Dt, MotionProfile.Full, x0, y0, ortho).Y) / Dt;
            Assert.That(Math.Abs(vEnd), Is.LessThan(0.01), "arrives with (near) zero velocity");
        }

        [Test]
        public void ReducedMotionNeverTravelsAndHidesItsCutUnderPaper()
        {
            const double x0 = 3, y0 = 1.7, ortho = 2.8;
            var start = UncheckedPage.Camera(0, MotionProfile.Reduced, x0, y0, ortho);
            for (double t = 0; t < UncheckedPage.ReducedCut - 1e-6; t += Dt)
                Assert.That(UncheckedPage.Camera(t, MotionProfile.Reduced, x0, y0, ortho).Y, Is.EqualTo(start.Y));
            Assert.That(UncheckedPage.Wash(UncheckedPage.ReducedCut, MotionProfile.Reduced), Is.EqualTo(1.0).Within(1e-9), "the frame is all paper when it changes");
            var end = UncheckedPage.Camera(UncheckedPage.ReducedCut, MotionProfile.Reduced, x0, y0, ortho);
            Assert.That(end.Y, Is.EqualTo(y0)); Assert.That(end.Ortho, Is.EqualTo(ortho));
            Assert.That(UncheckedPage.Wash(UncheckedPage.ReducedWashOut, MotionProfile.Reduced), Is.EqualTo(0.0).Within(1e-9));
        }

        [Test]
        public void ThePageTitleLightAndSoundFollowTheScript()
        {
            Assert.That(UncheckedPage.Page(UncheckedPage.PageRelease - 0.01).visible, Is.False);
            Assert.That(UncheckedPage.Page(UncheckedPage.PageRelease + 0.01).visible, Is.True);
            Assert.That(UncheckedPage.Page(4.4).dx, Is.GreaterThan(UncheckedPage.Page(3.0).dx), "carried downwind");
            Assert.That(UncheckedPage.Page(UncheckedPage.Arrive).visible, Is.False, "gone before the handback");
            Assert.That(UncheckedPage.Title(0.2), Is.EqualTo(0.0)); Assert.That(UncheckedPage.Title(1.6), Is.EqualTo(1.0)); Assert.That(UncheckedPage.Title(3.0), Is.EqualTo(0.0));
            Assert.That(UncheckedPage.Ambience(0.2), Is.EqualTo(0.0)); Assert.That(UncheckedPage.Ambience(UncheckedPage.Arrive), Is.EqualTo(1.0));
            Assert.That(UncheckedPage.Light(UncheckedPage.Arrive), Is.EqualTo(1.0).Within(1e-9), "ends on the gameplay light");
            Assert.That(UncheckedPage.Wash(0, MotionProfile.Full), Is.EqualTo(1.0)); Assert.That(UncheckedPage.Wash(1.0, MotionProfile.Full), Is.EqualTo(0.0));
        }

        [Test]
        public void CaptionsKeepTheirLimitsAndContrast()
        {
            Assert.That(CaptionLayout.Break("[wind rises]"), Has.Count.EqualTo(1));
            var two = CaptionLayout.Break("The smooth page has no thumbprint anywhere on it at all.");
            Assert.That(two, Has.Count.EqualTo(2)); foreach (var l in two) Assert.That(l.Length, Is.LessThanOrEqualTo(CaptionLayout.MaxChars));
            Assert.Throws<ArgumentException>(() => CaptionLayout.Break(new string('a', 30) + " " + new string('b', 30) + " " + new string('c', 30)));
            foreach (var c in UncheckedPage.SoundCaptions)
                Assert.That(CaptionLayout.CharsPerSecond(c.Text, c.End - c.Start), Is.LessThanOrEqualTo(CaptionLayout.MaxCharsPerSecond));
            Assert.That(Contrast.Ratio(0, 0, 0, 1, 1, 1), Is.EqualTo(21.0).Within(1e-9));
            Assert.That(Contrast.Ratio(0xF4 / 255.0, 0xEC / 255.0, 0xDD / 255.0, 0x1E / 255.0, 0x14 / 255.0, 0x10 / 255.0), Is.GreaterThan(15.0), "caption on its plate");
        }

        [Test]
        public void TheWayInIsTitleSelectOpeningPlay()
        {
            var f = new GameFlow();
            Assert.That(f.Choose(), Is.False, "nothing is chosen on the title");
            Assert.That(f.Begin(), Is.True);
            Assert.That(f.OpenAtelier(), Is.True); Assert.That(f.Choose(), Is.False, "close the Atelier first");
            Assert.That(f.CloseAtelier(), Is.True);
            Assert.That(f.Choose(), Is.True); Assert.That(f.Stage, Is.EqualTo(FlowStage.Opening));
            Assert.That(f.OpeningDone(), Is.True); Assert.That(f.Stage, Is.EqualTo(FlowStage.Play));
        }
    }
}
