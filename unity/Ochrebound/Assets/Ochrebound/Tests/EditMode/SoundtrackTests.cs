using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ochrebound.Core.Soundtrack;

namespace Ochrebound.Tests
{
    /// <summary>The score and the Sound Folio, engine-free: the cross-fade's arithmetic, the hour's hysteresis, the night's
    /// breathing, who has the floor, the catalogue, the transport, the machines' physics and the baked envelopes.</summary>
    public class SoundtrackTests
    {
        const float Dt = 1f / 60f;

        // ---------------------------------------------------------------- the cross-fade

        [Test]
        public void TheCrossFadeHoldsItsPowerAllTheWayAcrossAndNeverClips()
        {
            for (int i = 0; i <= 1000; i++)
            {
                EqualPower.Gains(i / 1000f, out float a, out float b);
                Assert.That(a * a + b * b, Is.EqualTo(1f).Within(1e-5f), $"constant power at {i / 1000f}");
                Assert.That(a, Is.InRange(0f, 1f)); Assert.That(b, Is.InRange(0f, 1f));
            }
            EqualPower.Gains(0f, out float a0, out float b0); Assert.That((a0, b0), Is.EqualTo((1f, 0f)));
            EqualPower.Gains(1f, out float a1, out float b1); Assert.That(a1, Is.EqualTo(0f)); Assert.That(b1, Is.EqualTo(1f).Within(1e-6f));
            EqualPower.Gains(0.5f, out float am, out float bm); Assert.That(am, Is.EqualTo(bm).Within(1e-6f), "half-way, the two are level");
            EqualPower.Gains(float.NaN, out float an, out _); Assert.That(an, Is.EqualTo(1f), "a bad time is the start");
            EqualPower.Gains(7f, out float ax, out _); Assert.That(ax, Is.EqualTo(0f), "past the end is the end");
        }

        // ---------------------------------------------------------------- the hour

        static ScoreClimate Day() { var c = new ScoreClimate(); c.Snap(0f); return c; }
        static void Run(ScoreClimate c, float dark, float seconds, float toBar = 0f) { for (float t = 0f; t < seconds; t += Dt) c.Tick(dark, Dt, toBar); }

        [Test]
        public void NightfallCrossesToTheNightThemeAndMorningComesBack()
        {
            var c = Day();
            Run(c, 1f, 12f);
            Assert.That(c.Night, Is.True); Assert.That(c.Mix, Is.EqualTo(1f), "fully the night's"); Assert.That(c.Crossing, Is.False);
            Run(c, 0f, 12f);
            Assert.That(c.Night, Is.False); Assert.That(c.Mix, Is.EqualTo(0f), "fully the day's");
        }

        [Test]
        public void HoveringOnTheDuskThresholdNeverFlickers()
        {
            // a slider dithering right on either threshold, for a minute
            foreach (float at in new[] { ScoreClimate.NightAbove, ScoreClimate.DayBelow, 0.5f, ScoreClimate.Dusk })
                foreach (float start in new[] { 0f, 1f })
                {
                    var c = new ScoreClimate(); c.Snap(start);
                    int flips = 0; bool was = c.Night;
                    for (int i = 0; i < 3600; i++)
                    {
                        c.Tick(at + ((i / 7) % 2 == 0 ? 0.03f : -0.03f), Dt);
                        if (c.Night != was) { flips++; was = c.Night; }
                    }
                    Assert.That(flips, Is.LessThanOrEqualTo(1), $"around {at} from {start}");
                }
        }

        [Test]
        public void HPressedThroughTheHoursChangesNothingUntilItStops()
        {
            var c = Day();
            // dusk, overcast, night, afternoon, morning: a third of a second on each, round and round
            var hours = new[] { ScoreClimate.Dusk, 0f, 1f, 0f, 0f };
            for (int i = 0; i < 40; i++) Run(c, hours[i % hours.Length], 0.33f);
            Assert.That(c.Night, Is.False); Assert.That(c.Mix, Is.EqualTo(0f), "the day's theme never broke off");
        }

        [Test]
        public void DuskAloneNeverCallsTheNightThemeButDrawsItsVeil()
        {
            var c = Day();
            Run(c, ScoreClimate.Dusk, 30f);
            Assert.That(c.Night, Is.False); Assert.That(c.Mix, Is.EqualTo(0f));
            Assert.That(c.VeilHz, Is.EqualTo(ScoreClimate.DuskHz).Within(60f), "dusk is warm");
            Run(c, 1f, 12f); Assert.That(c.VeilHz, Is.EqualTo(ScoreClimate.OpenHz).Within(200f), "full night is clear");
            Run(c, ScoreClimate.Dusk, 12f); Assert.That(c.Night, Is.False, "dawn's half light lets the night theme go");
            Run(c, 0f, 12f); Assert.That(c.VeilHz, Is.EqualTo(ScoreClimate.OpenHz).Within(200f));
        }

        [Test]
        public void TheVeilSweepsDownAndUpAcrossTheChangeWithoutAJump()
        {
            var c = Day(); float low = c.VeilHz, last = c.VeilHz;
            for (int i = 0; i < 60 * 14; i++)
            {
                c.Tick(1f, Dt);
                Assert.That(c.VeilHz, Is.InRange(ScoreClimate.CrossHz - 1f, ScoreClimate.OpenHz + 1f));
                Assert.That(Math.Abs(Math.Log(c.VeilHz / last, 2)), Is.LessThan(0.1), "never a tenth of an octave in one frame");
                last = c.VeilHz; low = Math.Min(low, c.VeilHz);
            }
            Assert.That(low, Is.EqualTo(ScoreClimate.CrossHz).Within(40f), "the daylight drains half-way across");
        }

        [Test]
        public void AChangeWaitsForTheBarButNotForEver()
        {
            var c = Day(); float t = 0f; const float bar = 2.7273f;
            float Bar() => bar - t % bar;
            float decided = -1f;
            for (; t < 10f && decided < 0f; t += Dt) { c.Tick(1f, Dt, Bar()); if (c.Night) decided = t; }
            Assert.That(decided, Is.GreaterThan(ScoreClimate.Settle));
            float off = decided % bar; Assert.That(Math.Min(off, bar - off), Is.LessThan(0.06f), "the cross begins on a bar line");
            c = Day(); t = 0f;
            for (; t < 10f && !c.Night; t += Dt) c.Tick(1f, Dt, 99f);                  // a theme that never reports a bar
            Assert.That(t, Is.LessThan(ScoreClimate.Settle + ScoreClimate.MaxBarWait + 1.5f));
        }

        [Test]
        public void ALightThatChangesItsMindBeforeTheBarIsForgotten()
        {
            var c = Day();
            Run(c, 1f, 2.2f, 5f); Assert.That(c.Waiting, Is.True, "decided, waiting for the bar");
            Run(c, 0f, 2f, 5f); Assert.That(c.Waiting, Is.False); Assert.That(c.Night, Is.False); Assert.That(c.Mix, Is.EqualTo(0f));
        }

        // ---------------------------------------------------------------- the night's breathing

        [Test]
        public void TheNightThemeBreathesBetweenCyclesAndNeverComesInTheSameWayTwice()
        {
            var t = SoundtrackCatalog.ById("night"); var n = new NightCycle(t.BarSeconds, t.Length); n.Begin();
            float pos = n.EntryAt, rest = 0f, lastEntry = -1f; int rounds = 0;
            for (int i = 0; i < 60 * 60 * 25 && rounds < 8; i++)
            {
                var step = n.Tick(pos, Dt);
                Assert.That(n.Gain, Is.InRange(0f, 1f));
                if (step == NightCycle.Step.Rest) { rest = 0f; rounds++; Assert.That(n.Gain, Is.EqualTo(0f), "it fades out before it stops"); }
                else if (step == NightCycle.Step.Enter)
                {
                    Assert.That(rest, Is.InRange(NightCycle.RestLeast - 0.1f, NightCycle.RestMost + 0.1f), "the crickets have their turn");
                    Assert.That(n.EntryAt, Is.Not.EqualTo(lastEntry)); lastEntry = n.EntryAt; pos = n.EntryAt;
                    float bars = n.EntryAt / t.BarSeconds; Assert.That(bars, Is.EqualTo((float)Math.Round(bars)).Within(1e-3f), "on a bar line");
                    Assert.That((int)Math.Round(bars) % 4, Is.EqualTo(0), "at the start of a phrase");
                    Assert.That(n.EntryAt, Is.LessThan(t.Length * 0.75f), "with most of the piece still to play");
                }
                if (n.Resting) rest += Dt; else pos += Dt;
            }
            Assert.That(rounds, Is.EqualTo(8));
            n.Begin(); Assert.That(n.EntryAt, Is.EqualTo(0f), "a new night begins at the beginning");
        }

        // ---------------------------------------------------------------- who has the floor

        [Test]
        public void TheStreetGivesWayAndComesBackWhateverOrderThingsClose()
        {
            var f = new ScoreFloor();
            void Settle() { for (int i = 0; i < 90; i++) f.Tick(Dt); }
            Assert.That(f.Duck, Is.EqualTo(1f)); Assert.That(f.Paused, Is.False);
            f.Set(ScoreFloor.Ask.Reading, true); Settle();
            Assert.That(f.Duck, Is.EqualTo(0.631f).Within(0.002f), "4 dB under a page"); Assert.That(f.Paused, Is.False);
            f.Set(ScoreFloor.Ask.Title, true); f.Set(ScoreFloor.Ask.Folio, true); Settle();
            Assert.That(f.Duck, Is.EqualTo(0f)); Assert.That(f.Paused, Is.True); Assert.That(f.TitleMaySound, Is.False, "the folio has the floor");
            f.Set(ScoreFloor.Ask.Folio, false); Settle();
            Assert.That(f.Paused, Is.True, "the title still holds it"); Assert.That(f.TitleMaySound, Is.True);
            f.Set(ScoreFloor.Ask.Reading, false); f.Set(ScoreFloor.Ask.Title, false);
            f.Tick(Dt); Assert.That(f.Duck, Is.InRange(0.001f, 0.1f), "it rises, it does not jump");
            Settle(); Assert.That(f.Duck, Is.EqualTo(1f)); Assert.That(f.Asks, Is.EqualTo(ScoreFloor.Ask.None));
            f.Set(ScoreFloor.Ask.Folio, false); Assert.That(f.Asks, Is.EqualTo(ScoreFloor.Ask.None), "letting go twice is harmless");
        }

        // ---------------------------------------------------------------- the catalogue

        [Test]
        public void TheCatalogueIsWhole()
        {
            var shelf = SoundtrackCatalog.Shelf;
            Assert.That(shelf[0].IsMaster, Is.True); Assert.That(shelf[0].Catalog, Is.EqualTo("OCHRE-00"));
            Assert.That(shelf.Count, Is.EqualTo(8), "seven pieces under one jacket");
            for (int i = 0; i < shelf.Count; i++)
            {
                var t = shelf[i];
                Assert.That(t.Catalog, Is.EqualTo($"OCHRE-{i:00}"), "in order, none missing"); Assert.That(t.Number, Is.EqualTo($"{i:00}"));
                foreach (var (what, text) in new[] { ("id", t.Id), ("title", t.Title), ("role", t.Role), ("place", t.Place), ("hour", t.Hour), ("epigraph", t.Epigraph) })
                {
                    Assert.That(text, Is.Not.Null.And.Not.Empty, $"{t.Catalog} {what}");
                    Assert.That(text.IndexOfAny(new[] { '—', '–' }), Is.EqualTo(-1), $"{t.Catalog} {what}: no dashes in the liner notes");
                }
                Assert.That(t.Epigraph.Length, Is.LessThanOrEqualTo(120), $"{t.Catalog}: an epigraph, not a paragraph");
                Assert.That(t.CoverPath, Is.EqualTo($"Soundtrack/Covers/ochre_{i:00}"));
                Assert.That(t.Mechanism, Is.Not.Null); Assert.That(t.Mechanism.Name, Is.Not.Empty);
                Assert.That(t.Mechanism.SpinUp, Is.InRange(0.3f, 4f)); Assert.That(t.Mechanism.CoastDown, Is.GreaterThan(t.Mechanism.SpinUp), $"{t.Catalog}: a heavy wheel runs down slower than it starts");
                if (t.IsMaster) continue;
                Assert.That(t.Bpm, Is.InRange(50f, 140f)); Assert.That(t.Length, Is.InRange(30f, 400f)); Assert.That(t.Key, Is.Not.Empty);
                Assert.That(t.Lufs, Is.InRange(-24f, -10f));
                Assert.That(0.7f * SoundtrackCatalog.PlayGain(t), Is.LessThanOrEqualTo(1f), $"{t.Catalog} can be brought to the shared level without clipping the source");
                Assert.That(SoundtrackCatalog.ById(t.Id), Is.SameAs(t));
            }
            Assert.That(shelf.Select(t => t.Id).Distinct().Count(), Is.EqualTo(shelf.Count)); Assert.That(shelf.Select(t => t.Title).Distinct().Count(), Is.EqualTo(shelf.Count));
            Assert.That(shelf.Select(t => t.Mechanism.Kind).Distinct().Count(), Is.EqualTo(Enum.GetValues(typeof(FolioMechanism)).Length), "a machine of its own for every jacket, and no machine without one");
            Assert.That(SoundtrackCatalog.ById("nothing"), Is.Null);
        }

        [Test]
        public void TheNightThemeSharesTheDaysTonicAndItsLoopIsWholeBars()
        {
            var d = SoundtrackCatalog.ById("street"); var n = SoundtrackCatalog.ById("night");
            Assert.That(n.Key, Is.EqualTo(d.Key), "the cross-fade stays in one key");
            float bars = n.Length / n.BarSeconds; Assert.That(bars, Is.EqualTo(56f).Within(1e-3f), "fourteen four-bar phrases");
            Assert.That(n.Lufs + 20f * (float)Math.Log10(SoundtrackCatalog.PlayGain(n)), Is.EqualTo(SoundtrackCatalog.PlaybackLufs).Within(0.01f));
            Assert.That(d.Lufs + 20f * (float)Math.Log10(SoundtrackCatalog.PlayGain(d)), Is.EqualTo(SoundtrackCatalog.PlaybackLufs).Within(0.01f), "no jump in level at nightfall");
        }

        // ---------------------------------------------------------------- the transport

        static FolioTransport Transport() => new FolioTransport(SoundtrackCatalog.Shelf.Count, i => SoundtrackCatalog.Shelf[i].Length);

        [Test]
        public void TheTransportPlaysPausesAndStops()
        {
            var t = Transport();
            Assert.That(t.Now, Is.EqualTo(FolioTransport.State.Stopped)); t.Pause(); Assert.That(t.Now, Is.EqualTo(FolioTransport.State.Stopped), "nothing to pause");
            t.Toggle(); Assert.That(t.Playing, Is.True); t.Follow(12.5f); Assert.That(t.Position, Is.EqualTo(12.5f));
            t.Toggle(); Assert.That(t.Now, Is.EqualTo(FolioTransport.State.Paused)); t.Follow(40f); Assert.That(t.Position, Is.EqualTo(12.5f), "a paused piece stays where it is");
            t.Toggle(); Assert.That(t.Position, Is.EqualTo(12.5f), "and goes on from there");
            t.Stop(); Assert.That(t.Position, Is.EqualTo(0f)); Assert.That(t.Now, Is.EqualTo(FolioTransport.State.Stopped));
        }

        [Test]
        public void ScrubbingStaysInsideThePiece()
        {
            var t = Transport(); t.Play();
            Assert.That(t.Seek(30f), Is.EqualTo(30f)); Assert.That(t.Seek(10f), Is.EqualTo(-20f), "the machine is told which way it was pushed");
            t.Seek(-5f); Assert.That(t.Position, Is.EqualTo(0f));
            t.Seek(1e9f); Assert.That(t.Position, Is.EqualTo(t.Length - FolioTransport.EndGuard).Within(1e-3f)); Assert.That(t.Fraction, Is.LessThan(1f));
            float was = t.Position; t.Seek(float.NaN); Assert.That(t.Position, Is.EqualTo(was));
            t.Follow(-3f); Assert.That(t.Position, Is.EqualTo(0f)); t.Follow(1e9f); Assert.That(t.Position, Is.EqualTo(t.Length));
        }

        [Test]
        public void NextAndPreviousGoRoundThePiecesAndPastTheBoundFolio()
        {
            var t = Transport(); t.Choose(1); var seen = new List<int>();
            for (int i = 0; i < 7; i++) { seen.Add(t.Chosen); t.Step(1); }
            Assert.That(seen, Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6, 7 })); Assert.That(t.Chosen, Is.EqualTo(1), "round again");
            t.Step(-1); Assert.That(t.Chosen, Is.EqualTo(7)); Assert.That(t.Sounding, Is.EqualTo(7));
            t.Play(); t.Follow(50f); int cue = t.Cue; t.Step(1); Assert.That(t.Playing, Is.True, "it plays on"); Assert.That(t.Position, Is.EqualTo(0f)); Assert.That(t.Cue, Is.GreaterThan(cue));
            cue = t.Cue; t.Follow(5f); t.Choose(t.Chosen); Assert.That(t.Cue, Is.EqualTo(cue), "choosing the jacket in hand restarts nothing"); Assert.That(t.Position, Is.EqualTo(5f));
            t.Choose(-1); Assert.That(t.Chosen, Is.EqualTo(7)); t.Choose(8); Assert.That(t.Chosen, Is.EqualTo(0));
        }

        [Test]
        public void TheBoundFolioPlaysEveryPieceInOrderUnderItsOwnJacket()
        {
            var t = Transport(); t.Choose(3); t.Play(); t.Follow(20f);
            t.Choose(0); Assert.That(t.Sounding, Is.EqualTo(3)); Assert.That(t.Position, Is.EqualTo(20f), "opening the folio interrupts nothing");
            for (int i = 4; i <= 7; i++) { t.ReachEnd(); Assert.That(t.Sounding, Is.EqualTo(i)); Assert.That(t.Chosen, Is.EqualTo(0)); }
            t.ReachEnd(); Assert.That(t.Sounding, Is.EqualTo(1), "the archive comes round");
            t.Step(-1); Assert.That(t.Sounding, Is.EqualTo(7)); Assert.That(t.Chosen, Is.EqualTo(0));
            t.Repeat = FolioTransport.Mode.PlayOnce; t.ReachEnd(); Assert.That(t.Now, Is.EqualTo(FolioTransport.State.Stopped), "once through, and it is over");
            t.Choose(1); t.Play(); t.Choose(0); t.ReachEnd(); Assert.That(t.Sounding, Is.EqualTo(2), "once through the folio is all seven");
        }

        [Test]
        public void TheThreeModesEndTheThreeWays()
        {
            var t = Transport(); t.Choose(2); t.Play();
            t.Repeat = FolioTransport.Mode.LoopTrack; t.Follow(100f); int cue = t.Cue; t.ReachEnd();
            Assert.That(t.Sounding, Is.EqualTo(2)); Assert.That(t.Playing, Is.True); Assert.That(t.Position, Is.EqualTo(0f)); Assert.That(t.Rounds, Is.EqualTo(1)); Assert.That(t.Cue, Is.GreaterThan(cue));
            t.Repeat = FolioTransport.Mode.LoopArchive; t.ReachEnd(); Assert.That(t.Sounding, Is.EqualTo(3)); Assert.That(t.Chosen, Is.EqualTo(3)); Assert.That(t.Playing, Is.True);
            t.Repeat = FolioTransport.Mode.PlayOnce; t.ReachEnd(); Assert.That(t.Now, Is.EqualTo(FolioTransport.State.Stopped)); Assert.That(t.Chosen, Is.EqualTo(3));
            cue = t.Cue; t.ReachEnd(); Assert.That(t.Cue, Is.EqualTo(cue), "a stopped piece has no end to reach");
            t.Repeat = FolioTransport.Mode.LoopTrack; t.CycleMode(); Assert.That(t.Repeat, Is.EqualTo(FolioTransport.Mode.LoopArchive)); t.CycleMode(); t.CycleMode(); Assert.That(t.Repeat, Is.EqualTo(FolioTransport.Mode.LoopTrack));
            Assert.That(FolioTransport.Clock(0f), Is.EqualTo("0:00")); Assert.That(FolioTransport.Clock(125.9f), Is.EqualTo("2:05")); Assert.That(FolioTransport.Clock(-4f), Is.EqualTo("0:00"));
            Assert.That(() => new FolioTransport(1, _ => 1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        // ---------------------------------------------------------------- the machines

        [Test]
        public void AHeavyWheelGathersSpeedAndRunsDownSmoothly()
        {
            foreach (var track in SoundtrackCatalog.Tracks)
            {
                var m = track.Mechanism; float drive = FolioMotion.Drive(track); var w = new Flywheel(); float last = 0f;
                for (float t = 0f; t < m.SpinUp * 6f; t += Dt) { w.Tick(drive, Dt, m.SpinUp, m.CoastDown); Assert.That(w.Speed, Is.GreaterThanOrEqualTo(last - 1e-6f)); Assert.That(w.Speed, Is.LessThanOrEqualTo(drive + 1e-5f), "it never overshoots"); last = w.Speed; }
                Assert.That(w.Speed, Is.EqualTo(drive).Within(drive * 0.01f), $"{m.Name} is up to speed");
                float turns = w.Turns;
                for (float t = 0f; t < m.CoastDown; t += Dt) { w.Tick(0f, Dt, m.SpinUp, m.CoastDown); Assert.That(w.Speed, Is.LessThanOrEqualTo(last + 1e-6f)); last = w.Speed; }
                Assert.That(w.Speed, Is.EqualTo(drive * 0.368f).Within(drive * 0.02f), "it coasts: a third of its speed left after one time constant");
                Assert.That(w.Turns, Is.GreaterThan(turns), "and is still turning");
            }
        }

        [Test]
        public void TheWheelTurnsAlikeAtAnyFrameRate()
        {
            float At(float dt) { var w = new Flywheel(); for (float t = 0f; t < 6f - dt * 0.5f; t += dt) w.Tick(0.2f, dt, 1.2f, 2f); return w.Turns; }
            float at144 = At(1f / 144f); Assert.That(At(1f / 60f), Is.EqualTo(at144).Within(0.003f)); Assert.That(At(1f / 30f), Is.EqualTo(at144).Within(0.006f));
            var p = new Flywheel(); for (int i = 0; i < 50; i++) p.Push(1f); Assert.That(p.Speed, Is.EqualTo(Flywheel.MaxSpeed), "a hard scrub cannot fling it");
            for (int i = 0; i < 50; i++) p.Push(-1f); Assert.That(p.Speed, Is.EqualTo(-Flywheel.MaxSpeed));
            p.Tick(0.1f, 0f, 1f, 1f); Assert.That(p.Speed, Is.EqualTo(-Flywheel.MaxSpeed), "no time, no motion"); Assert.That(p.Degrees, Is.InRange(0f, 360f));
        }

        [Test]
        public void TheReadingArmSettlesAndAStallNeverThrowsIt()
        {
            var h = new Hinge { At = 24f }; float over = 0f;
            for (int i = 0; i < 180; i++) { h.Tick(0f, Dt, 90f, 13f); over = Math.Min(over, h.At); }
            Assert.That(h.At, Is.EqualTo(0f).Within(0.02f), "it comes to rest on its wheel"); Assert.That(over, Is.InRange(-4f, 0f), "with a touch of bounce at most");
            for (int i = 0; i < 20; i++) { h.Tick(24f, 5f, 90f, 13f); Assert.That(Math.Abs(h.At), Is.LessThan(40f), "a five-second stall is a quarter of one"); }
        }

        [Test]
        public void LevelsBecomeDeflectionsWithinTheirStops()
        {
            Assert.That(FolioMotion.Deflect(0f, 2f, 10f), Is.EqualTo(2f)); Assert.That(FolioMotion.Deflect(0.05f, 2f, 10f), Is.EqualTo(2f), "the noise floor moves nothing");
            Assert.That(FolioMotion.Deflect(1f, 2f, 10f), Is.EqualTo(10f).Within(1e-4f)); Assert.That(FolioMotion.Deflect(9f, 2f, 10f), Is.EqualTo(10f).Within(1e-4f)); Assert.That(FolioMotion.Deflect(float.NaN, 2f, 10f), Is.EqualTo(2f));
            float last = 2f; for (int i = 0; i <= 100; i++) { float d = FolioMotion.Deflect(i / 100f, 2f, 10f); Assert.That(d, Is.GreaterThanOrEqualTo(last - 1e-5f)); last = d; }
            Assert.That(FolioMotion.Deflect(1f, 10f, -5f), Is.EqualTo(-5f).Within(1e-4f), "either way round");
        }

        [Test]
        public void TheEscapementTicksOnceABeatAndNeverSlipsBack()
        {
            var t = SoundtrackCatalog.ById("night"); float beat = 60f / t.Bpm;
            for (int b = 0; b < 200; b++)
            {
                Assert.That(FolioMotion.Escape(t, (b + 0.5f) * beat), Is.EqualTo(b + 1f).Within(1e-3f), "between ticks it is still");
                Assert.That(FolioMotion.BeatPhase(t, (b + 0.5f) * beat), Is.EqualTo(0.5f).Within(1e-2f));
            }
            float last = 0f; for (float s = 0f; s < 20f; s += 1f / 240f) { float e = FolioMotion.Escape(t, s); Assert.That(e, Is.GreaterThanOrEqualTo(last - 0.12f)); last = e; }
        }

        // ---------------------------------------------------------------- the baked envelopes

        static byte[] Table(int rows, int columns = SoundtrackEnvelope.FirstTine + SoundtrackEnvelope.Tines, int version = 1, int rate = 30)
        {
            var b = new byte[20 + rows * columns]; "OCHE".Select(c => (byte)c).ToArray().CopyTo(b, 0);
            foreach (var (v, at) in new[] { (version, 4), (rate, 8), (columns, 12), (rows, 16) }) BitConverter.GetBytes(v).CopyTo(b, at);
            for (int r = 0; r < rows; r++) for (int c = 0; c < columns; c++) b[20 + r * columns + c] = (byte)(c == 0 ? r * 255 / Math.Max(1, rows - 1) : c);
            return b;
        }

        [Test]
        public void TheEnvelopeReadsBetweenItsRows()
        {
            var e = SoundtrackEnvelope.Parse(Table(31));
            Assert.That(e, Is.Not.Null); Assert.That(e.Seconds, Is.EqualTo(31f / 30f).Within(1e-5f));
            Assert.That(e.At(0f, 0), Is.EqualTo(0f)); Assert.That(e.At(0.5f, 0), Is.EqualTo(0.5f).Within(0.01f)); Assert.That(e.At(1f, 0), Is.EqualTo(1f).Within(0.01f));
            Assert.That(e.At(-1f, 0), Is.EqualTo(0f)); Assert.That(e.At(99f, 0), Is.EqualTo(0f)); Assert.That(e.At(float.NaN, 0), Is.EqualTo(0f)); Assert.That(e.At(0.2f, 99), Is.EqualTo(0f));
            Assert.That(e.Tine(0.2f, 3), Is.EqualTo((SoundtrackEnvelope.FirstTine + 3) / 255f).Within(1e-4f)); Assert.That(e.Tine(0.2f, 400), Is.EqualTo((SoundtrackEnvelope.FirstTine + 15) / 255f).Within(1e-4f));
        }

        [Test]
        public void ADamagedEnvelopeIsRefusedNotTrusted()
        {
            Assert.That(SoundtrackEnvelope.Parse(null), Is.Null); Assert.That(SoundtrackEnvelope.Parse(new byte[3]), Is.Null);
            Assert.That(SoundtrackEnvelope.Parse(Table(10, version: 2)), Is.Null); Assert.That(SoundtrackEnvelope.Parse(Table(10, rate: 0)), Is.Null); Assert.That(SoundtrackEnvelope.Parse(Table(10, columns: 4)), Is.Null);
            Assert.That(SoundtrackEnvelope.Parse(Table(10).Take(60).ToArray()), Is.Null, "cut short");
            var wrong = Table(10); wrong[0] = (byte)'X'; Assert.That(SoundtrackEnvelope.Parse(wrong), Is.Null);
            var huge = Table(1); BitConverter.GetBytes(int.MaxValue).CopyTo(huge, 16); Assert.That(SoundtrackEnvelope.Parse(huge), Is.Null);
        }
    }
}
