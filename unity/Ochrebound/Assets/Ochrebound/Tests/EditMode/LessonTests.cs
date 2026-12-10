using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Ochrebound.Core.Progress;
using Ochrebound.Core.Story;

namespace Ochrebound.Tests
{
    /// <summary>Chapters 2 to 5 (10 Dec 2026), engine-free: the lessons as data, the story as one line through five
    /// chapters, the arithmetic on each page being the page's own, the smooth page fair to trace (every line has exactly
    /// one source a careful reader can find), a visit to the Desk taking up whichever chapter the story stands at, and the
    /// whole First Pillar path (five seals) tuning the second.</summary>
    public class LessonTests
    {
        static StoryLedger Through(IEnumerable<string> beats)
        {
            var s = new StoryLedger();
            foreach (var b in beats) Assert.IsTrue(s.TryRecord(b, out string why), $"{b}: {why}");
            return s;
        }

        static IEnumerable<string> UpTo(string beat)
        {
            foreach (var b in StoryBeats.Line) { yield return b; if (b == beat) yield break; }
        }

        static void Run(DeskSession d) { for (int guard = 0; guard < 200 && d.Next(); guard++) { } }

        static Review ReadTrue(DeskLesson l)
        {
            var r = new Review(l.Proposal);
            for (int i = 0; i < r.Count; i++) if (l.Proposal.Changes[i].Kind == Proposal.Kind.Smooth) r.Strike(i); else r.Press(i);
            return r;
        }

        static int Kg(string line) => int.Parse(Regex.Match(line, @"(\d+) kg\.?(?!.*\d+ kg)").Groups[1].Value);
        /// <summary>The last whole number on a line before a unit ("12 mm", "120 litres", "12 trips").</summary>
        static int Last(string line, string unit) => int.Parse(Regex.Matches(line, @"(\d+) " + unit).Cast<Match>().Last().Groups[1].Value);

        // ---- the lessons as data ----

        [Test]
        public void EveryLessonIsWellMadeAndTheReadingNeverGetsEasier()
        {
            var seals = new HashSet<string>();
            var progress = Catalog.Milestone1();
            foreach (var l in DeskLessons.All)
            {
                Assert.IsTrue((l.Proposal == null) != (l.Provenance == null), $"Chapter {l.Number}: a page is read one way, pressed or traced");
                if (l.Proposal != null)
                {
                    Assert.IsNull(l.Proposal.Validate(), $"Chapter {l.Number}");
                    Assert.That(l.Proposal.Changes.Length, Is.InRange(3, 4), $"Chapter {l.Number}: the Desk's reading is laid out for three or four changes");
                    Assert.That(l.Proposal.Page.Length, Is.LessThanOrEqualTo(5), $"Chapter {l.Number}: a page the vellum holds with its changes");
                    Assert.IsNotEmpty(l.PageKeptMistake);
                }
                else
                {
                    Assert.IsNull(l.Provenance.Validate(), $"Chapter {l.Number}");
                    Assert.That(l.Provenance.Lines.Length, Is.InRange(4, 5), $"Chapter {l.Number}: as many lines as the vellum lays out as rows");
                    Assert.IsEmpty(l.PageKeptMistake, "a traced page can be traced wrong, never kept wrong");
                }
                Assert.IsTrue(seals.Add(l.Seal), "each chapter presses its own seal");
                CollectionAssert.Contains(progress.Seals.ToList(), l.Seal, "a seal the progress catalog has always held");
                foreach (var b in new[] { l.Begun, l.Done, l.Closed }) CollectionAssert.Contains(StoryBeats.Line.ToList(), b);
                Assert.Less(StoryBeats.Line.ToList().IndexOf(l.Begun), StoryBeats.Line.ToList().IndexOf(l.Done));
                Assert.Less(StoryBeats.Line.ToList().IndexOf(l.Done), StoryBeats.Line.ToList().IndexOf(l.Closed));
                Assert.That(l.Arrival.Length + l.Handover.Length, Is.GreaterThan(0));
                Assert.IsNotEmpty(l.PageTrue); Assert.IsNotEmpty(l.PageFalse);
                Assert.IsNotEmpty(l.Sealed); Assert.IsNotEmpty(l.Coda);
                StringAssert.StartsWith("Proof-Seal · The First Pillar, ", l.SealTitle);
            }
            CollectionAssert.AreEqual(new[] { StoryBeats.FirstSeal, StoryBeats.SecondSeal, StoryBeats.ThirdSeal, StoryBeats.FourthSeal, StoryBeats.FifthSeal },
                DeskLessons.All.Select(l => l.Seal));
            var pressed = DeskLessons.All.Where(l => l.Proposal != null).ToList();
            for (int i = 1; i < pressed.Count; i++)
                Assert.GreaterOrEqual(pressed[i].Proposal.Changes.Length, pressed[i - 1].Proposal.Changes.Length, "the reading never gets easier");
            Assert.AreEqual(4, DeskLessons.Four.Proposal.Changes.Length, "Saba's page is the first with four changes");
            Assert.AreSame(DeskLessons.Five, DeskLessons.All.Last(), "the smooth page ends the First Pillar's path");
            Assert.GreaterOrEqual(DeskLessons.Five.Provenance.Lines.Length, pressed.Max(l => l.Proposal.Changes.Length),
                "and has as many lines to decide as any page pressed before it has changes");
            CollectionAssert.AreEqual(new[] { DeskLessons.Five }, DeskLessons.All.Where(l => l.Tunes != null), "only the path's last seal tunes a Pillar");
            CollectionAssert.Contains(progress.WorldEvents.ToList(), StoryBeats.BridgeBraced, "the braced bridge is a world event the save has always known");
        }

        [Test]
        public void EveryLessonLineIsShortAndOnlyTheSiblingsType()
        {
            foreach (var l in DeskLessons.All)
                foreach (var line in l.AllLines.SelectMany(x => x))
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.Text));
                    Assert.LessOrEqual(line.Text.Length, 150, $"no speeches: \"{line.Text}\"");
                    if (line.Typed) Assert.That(line.Who, Is.EqualTo(Who.Ishia).Or.EqualTo(Who.Kai));
                    if (l.Number > 1) Assert.AreNotEqual(Who.Frame, line.Who, "Idris's line is cut into the frame once");
                }
        }

        // ---- the story is one line ----

        [Test]
        public void TheStoryIsOneLineThroughFiveChapters()
        {
            var s = Through(UpTo(StoryBeats.LessonDone));
            Assert.IsFalse(s.TryRecord(StoryBeats.Ch2Asked, out string why), "Hesper asks only once Chapter 1 is done");
            StringAssert.Contains(StoryBeats.ChapterDone, why);
            Assert.IsTrue(s.TryRecord(StoryBeats.ChapterDone, out why), why);
            Assert.IsTrue(s.TryRecord(StoryBeats.FolioPrefix + "well", out why), "the folios need Chapter 1 only: " + why);
            foreach (var b in new[] { StoryBeats.Ch2Asked, StoryBeats.Ch2Desk, StoryBeats.Ch2Lesson, StoryBeats.Ch2Done })
                Assert.IsTrue(s.TryRecord(b, out why), $"{b}: {why}");
            Assert.IsFalse(s.TryRecord(StoryBeats.Ch3Asked, out why), "Orrin asks once Hesper's braces are up, never before");
            StringAssert.Contains(StoryBeats.Ch2Built, why);
            foreach (var b in UpTo(StoryBeats.Ch3Built)) if (!s.Has(b)) Assert.IsTrue(s.TryRecord(b, out why), $"{b}: {why}");
            Assert.IsTrue(s.Has(StoryBeats.Ch3Built));
            Assert.AreEqual(3, DeskLessons.SealsPressed(s));
            Assert.AreSame(DeskLessons.Three, DeskLessons.LastClosed(s));
            Assert.IsFalse(new StoryLedger(s.Ledger.Take(s.Ledger.Count - 1)).TryRecord(StoryBeats.Ch4Asked, out why), "Saba asks once Orrin's index is pegged, never before");
            foreach (var b in UpTo(StoryBeats.Ch4Built)) if (!s.Has(b)) Assert.IsTrue(s.TryRecord(b, out why), $"{b}: {why}");
            Assert.AreEqual(4, DeskLessons.SealsPressed(s));
            Assert.AreSame(DeskLessons.Four, DeskLessons.LastClosed(s));
            Assert.IsNull(DeskLessons.Current(s), "nothing waiting at the Desk after the fourth chapter is built");
            Assert.IsFalse(new StoryLedger(s.Ledger.Take(s.Ledger.Count - 1)).TryRecord(StoryBeats.Ch5Asked, out why), "the smooth page comes once the vats are fed, never before");
            foreach (var b in UpTo(StoryBeats.Ch5Done)) if (!s.Has(b)) Assert.IsTrue(s.TryRecord(b, out why), $"{b}: {why}");
            Assert.AreEqual(5, DeskLessons.SealsPressed(s));
            Assert.AreSame(DeskLessons.Five, DeskLessons.LastClosed(s));
            Assert.IsNull(DeskLessons.Current(s), "the First Pillar's path is whole");
            var quiet = new DeskSession(s);
            Assert.AreEqual(DeskSession.Phase.Revisit, quiet.Now);
            Assert.IsNotNull(quiet.Trace, "a quiet visit after the smooth page sits with the traced page");
            Assert.IsNull(quiet.Review);
        }

        // ---- the pages' arithmetic is the page's own ----

        [Test]
        public void HespersSumSlippedOnceAndTheTrueOneDoesNotGo()
        {
            var p = DeskLessons.Two.Proposal;
            int cart = Kg(p.Page[0]), vats = Kg(p.Page[1]), porters = Kg(p.Page[2]), sacks = Kg(p.Page[3]), total = Kg(p.Page[4]);
            Assert.AreEqual(cart + vats + porters, total, "her addition was right");
            Assert.AreNotEqual(4 * 65, vats, "her multiplication was not");
            Assert.AreEqual(total, sacks, "so her total came out at exactly what the sacks proved: it goes");

            var page = ReadTrue(DeskLessons.Two).Result();
            int tVats = Kg(page[1]), tTotal = Kg(page[4]);
            Assert.AreEqual(4 * 65, tVats);
            Assert.AreEqual(cart + tVats + porters, tTotal, "the Desk's total is her own lines added");
            Assert.Greater(tTotal, Kg(page[3]), "more than anyone has tested");
            StringAssert.Contains("two loads", page[4]);
            CollectionAssert.Contains(page, p.Page[3], "the sand-sack test stays: it is the only rating anyone checked");

            var all = new Review(p); for (int i = 0; i < all.Count; i++) all.Press(i);
            Assert.AreEqual(Review.Outcome.WroteSomethingFalse, all.Verdict());
            Assert.IsTrue(all.Result().Any(l => l.Contains("900")), "pressed, the guess writes a stronger bridge than the one in the street");
            Assert.IsFalse(all.Result().Contains(p.Page[3]), "and the only checked number is gone");
        }

        [Test]
        public void OrrinsIndexCountsOneToFourAndNobodysNameChanges()
        {
            var p = DeskLessons.Three.Proposal;
            int claimed = int.Parse(Regex.Match(p.Page.Last(), @"(\d+)").Value);
            var page = ReadTrue(DeskLessons.Three).Result();
            var numbers = page.Where(l => Regex.IsMatch(l, @"^\d+\. ")).Select(l => int.Parse(l.Substring(0, l.IndexOf('.')))).ToList();
            CollectionAssert.AreEqual(Enumerable.Range(1, claimed), numbers, "one to four, once each, as the last line says");
            Assert.IsTrue(page.Any(l => l.Contains("Hesper Quill")), "her name as she writes it");
            Assert.IsFalse(page.Any(l => l.Contains("Hester")));

            var written = p.Page.Where(l => Regex.IsMatch(l, @"^\d+\. ")).Select(l => l.Substring(0, l.IndexOf('.'))).ToList();
            Assert.AreNotEqual(written.Count, written.Distinct().Count(), "as written, two notices share a number");

            // the harmless change can go either way
            var r = ReadTrue(DeskLessons.Three);
            int wells = System.Array.FindIndex(p.Changes, c => c.Kind == Proposal.Kind.Harmless);
            r.Strike(wells);
            Assert.AreEqual(Review.Outcome.True, r.Verdict());
        }

        [Test]
        public void SabasWeekKeepsThursdayBlankAndTheSumsFollowHerOwnLines()
        {
            var p = DeskLessons.Four.Proposal;
            var gauge = Regex.Matches(p.Page[0], @"(Mon|Tue|Wed|Thu|Fri) (\d+)").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value));
            Assert.IsFalse(gauge.ContainsKey("Thu"), "nobody read the gauge on Thursday");
            StringAssert.Contains("Thu not read", p.Page[0]);
            StringAssert.Contains("two days", p.Page[0], "Friday's reading says it holds Thursday's rain too");
            int week = Last(p.Page[1], "mm"), want = Last(p.Page[1].Replace("want 20", "want 20 mm"), "mm");
            Assert.AreEqual(gauge.Values.Sum(), week, "her week is her readings added, Friday's two days once");
            int shortBy = Last(p.Page[2], "mm"), area = Last(p.Page[2], "square");
            Assert.AreEqual(want - week, shortBy, "her shortfall is right");
            Assert.AreNotEqual(shortBy * area, Last(p.Page[3], "litres"), "her litres are not: they used another number");
            Assert.AreEqual(Last(p.Page[3], "litres") / 10, Last(p.Page[4], "trips"), "her trips follow her litres");

            var page = ReadTrue(DeskLessons.Four).Result();
            Assert.AreEqual(page[0], p.Page[0], "the true page keeps Thursday blank");
            Assert.AreEqual(shortBy * area, Last(page[3], "litres"), "a millimetre on a square metre is a litre");
            Assert.AreEqual(Last(page[3], "litres") / 10, Last(page[4], "trips"));
            Assert.AreEqual(12, Last(page[4], "trips"));

            // the guess: a reading nobody took, and Thursday's rain counted again on top of the Friday that already holds it
            int smooth = System.Array.FindIndex(p.Changes, c => c.Kind == Proposal.Kind.Smooth);
            Assert.AreEqual(p.Page[0], p.Changes[smooth].Before);
            var guessed = Regex.Matches(p.Changes[smooth].After, @"(Mon|Tue|Wed|Thu|Fri) (\d+)").Cast<Match>().Select(m => int.Parse(m.Groups[2].Value)).ToList();
            Assert.AreEqual(5, guessed.Count, "the guess gives Thursday a number");
            Assert.AreEqual(gauge.Values.Sum() / gauge.Count, guessed[3], "the number is the other days' average");
            Assert.Greater(guessed.Sum(), week, "and the week it writes no longer agrees with the rain her gauge kept");
            StringAssert.Contains("Nothing anyone read", p.Changes[smooth].From);

            // the two needed changes depend on each other: the litres pressed and the trips struck keeps a mistake
            var half = new Review(p);
            for (int i = 0; i < half.Count; i++)
                if (p.Changes[i].Id == "trips" || p.Changes[i].Kind == Proposal.Kind.Smooth) half.Strike(i); else half.Press(i);
            Assert.AreEqual(Review.Outcome.KeptTheMistake, half.Verdict());
            Assert.AreEqual("trips", p.Changes[half.Culprit()].Id);
            // and the harmless one can go either way
            var r = ReadTrue(DeskLessons.Four);
            r.Strike(System.Array.FindIndex(p.Changes, c => c.Kind == Proposal.Kind.Harmless));
            Assert.AreEqual(Review.Outcome.True, r.Verdict());
        }

        // ---- the smooth page is fair to trace ----

        /// <summary>The pages a careful reader compares a line with, checked here independently of
        /// Provenance.Validate: for every line, the sources that hold all of its keys are exactly its own (none at all for
        /// the line from nowhere), so the answer can always be found by reading, never guessed.</summary>
        [Test]
        public void EveryLineOfTheSmoothPageHasExactlyOneSourceACarefulReaderCanFind()
        {
            var p = DeskLessons.Five.Provenance;
            Assert.AreEqual(Provenance.Nowhere, p.Sources.Last().Id);
            foreach (var line in p.Lines)
            {
                var holding = p.Sources.Where(src => line.Keys.All(k => src.Lines.Any(x => x.Contains(k)))).Select(src => src.Id).ToList();
                if (line.From == Provenance.Nowhere) CollectionAssert.IsEmpty(holding, $"\"{line.Words}\" is in no page they have read");
                else CollectionAssert.AreEqual(new[] { line.From }, holding, $"\"{line.Words}\" has one source");
                foreach (var k in line.Keys) StringAssert.Contains(k, line.Words);
            }
            // the sources are the very pages the children read, as they came to the Desk
            CollectionAssert.AreEqual(DeskLessons.Two.Proposal.Page, p.SourceById("hesper").Lines);
            CollectionAssert.AreEqual(DeskLessons.Three.Proposal.Page, p.SourceById("orrin").Lines);
            CollectionAssert.AreEqual(DeskLessons.Four.Proposal.Page, p.SourceById("saba").Lines);
            CollectionAssert.AreEqual(DeskChapter.OrphanPage, p.SourceById("arch").Lines);
            // "only the Desk's guesses" are the guesses a true reading struck, each lesson's one smooth change
            var guesses = DeskLessons.All.Where(l => l.Proposal != null)
                .SelectMany(l => l.Proposal.Changes.Where(c => c.Kind == Proposal.Kind.Smooth).Select(c => c.After)).ToList();
            CollectionAssert.AreEqual(guesses, p.SourceById("desk").Lines);
            foreach (var l in DeskLessons.All.Where(x => x.Proposal != null))
                foreach (var g in guesses) CollectionAssert.DoesNotContain(ReadTrue(l).Result(), g, "no true page in the quarter keeps a guess");
            // the story's claims: two lines came from what the Desk proposed and the town never kept; one is crossed out from nowhere
            Assert.AreEqual(2, p.Lines.Count(l => l.From == "desk"));
            Assert.AreEqual(1, p.Lines.Count(l => l.Crossed));
            Assert.IsTrue(p.Lines.Single(l => l.Crossed).From == Provenance.Nowhere);
            StringAssert.Contains("Gloss", p.Lines.Single(l => l.Crossed).Words);
            Assert.IsFalse(ReadTrue(DeskLessons.Three).Result().Any(x => x.Contains("Hester")), "Orrin's true index spells her Hesper");
        }

        [Test]
        public void ATraceIsTrueOnlyWithEverySourceRightAndNamesTheFirstWrongOne()
        {
            var p = DeskLessons.Five.Provenance;
            var t = new Trace(p);
            Assert.AreEqual(Review.Outcome.Open, t.Verdict());
            Assert.IsFalse(t.Set(0, "a page nobody has"), "the margin offers only the pages laid out");
            Assert.IsFalse(t.Set(p.Lines.Length, "arch"));
            for (int i = 0; i < t.Count; i++) Assert.IsTrue(t.Set(i, p.Lines[i].From));
            Assert.AreEqual(Review.Outcome.True, t.Verdict());
            Assert.AreEqual(-1, t.Culprit());
            Assert.AreEqual(3, t.NotFromTheQuarter("desk"), "two lines only the Desk said, and one from nowhere");
            // the crossed-out line put down to the Desk is a false note, however close it sounds
            int crossed = System.Array.FindIndex(p.Lines, l => l.Crossed);
            t.Set(crossed, "desk");
            Assert.AreEqual(Review.Outcome.WroteSomethingFalse, t.Verdict());
            Assert.AreEqual(crossed, t.Culprit());
            // two wrong notes: the first in page order is the one the page names
            t.Set(1, "hesper");
            Assert.AreEqual(1, t.Culprit());
        }

        [Test]
        public void ChapterFiveTracesTheSmoothPageToTheFifthSeal()
        {
            var s = Through(UpTo(StoryBeats.Ch4Built));
            Assert.IsNull(DeskLessons.Current(s), "the Desk is quiet until the smooth page is brought");
            Assert.IsTrue(s.TryRecord(StoryBeats.Ch5Asked, out string why), why);
            var d = new DeskSession(s);
            Assert.AreSame(DeskLessons.Five, d.Lesson);
            Assert.IsNull(d.Review, "nothing to press or strike");
            Assert.IsNotNull(d.Trace);
            Run(d);
            Assert.AreEqual(DeskSession.Phase.Review, d.Now);
            Assert.IsFalse(d.Submit(), "not laid out with a line left bare");
            var p = DeskLessons.Five.Provenance;
            // everything right but the board's line, put down to Hesper's page
            int board = System.Array.FindIndex(p.Lines, l => l.From == "orrin");
            for (int i = 0; i < d.Trace.Count; i++) d.Trace.Set(i, i == board ? "hesper" : p.Lines[i].From);
            Assert.IsTrue(d.Submit());
            Assert.AreEqual(Review.Outcome.WroteSomethingFalse, d.LastVerdict);
            Assert.AreSame(DeskLessons.Five.PageFalse[0], d.Current);
            Assert.IsTrue(d.Next());
            Assert.AreSame(p.Lines[board].Miss, d.Current, "one of them says what is wrong with that note, and only that one");
            Run(d);
            Assert.AreEqual(DeskSession.Phase.Review, d.Now);
            Assert.AreEqual(2, d.Trace.Readings);
            Assert.AreEqual(p.Lines[0].From, d.Trace.TracedTo(0), "the notes that held stay where they were written");
            Assert.AreEqual("hesper", d.Trace.TracedTo(board));
            d.Trace.Set(board, "orrin");
            Assert.IsTrue(d.Submit());
            Assert.AreEqual(Review.Outcome.True, d.LastVerdict);
            Assert.AreSame(DeskLessons.Five.PageTrue[0], d.Current);
            Run(d);
            Assert.AreEqual(DeskSession.Phase.Seal, d.Now);
            Assert.IsTrue(d.PressSeal());
            Run(d);
            Assert.AreEqual(DeskSession.Phase.End, d.Now);
            CollectionAssert.AreEqual(new[] { StoryBeats.Ch5Desk, StoryBeats.Ch5Lesson, StoryBeats.Ch5Done }, d.Reached);
            foreach (var b in d.Reached) Assert.IsTrue(s.TryRecord(b, out why), $"{b}: {why}");
            Assert.AreSame(DeskLessons.Five, DeskLessons.BySealBeat(StoryBeats.Ch5Lesson));
            Assert.AreEqual(5, DeskLessons.SealsPressed(s));
        }

        [Test]
        public void TheSmoothPagesMissLinesEachPointAtTheirOwnLine()
        {
            var p = DeskLessons.Five.Provenance;
            Assert.AreEqual(p.Lines.Length, p.Lines.Select(l => l.Miss.Text).Distinct().Count(), "a different word for each wrong note");
            foreach (var l in p.Lines) Assert.That(l.Miss.Who, Is.EqualTo(Who.Ishia).Or.EqualTo(Who.Kai), "the siblings say it, never the Desk");
            // every line's answer can be read without the Miss: it only says again what the pages already show
            var s = Through(UpTo(StoryBeats.Ch5Asked));
            for (int wrong = 0; wrong < p.Lines.Length; wrong++)
            {
                var d = new DeskSession(new StoryLedger(s.Ledger));
                Run(d);
                for (int i = 0; i < d.Trace.Count; i++) d.Trace.Set(i, p.Lines[i].From);
                d.Trace.Set(wrong, p.Sources.First(x => x.Id != p.Lines[wrong].From).Id);
                Assert.IsTrue(d.Submit());
                d.Next();
                Assert.AreSame(p.Lines[wrong].Miss, d.Current);
            }
        }

        // ---- a visit takes up the chapter the story stands at ----

        [Test]
        public void AfterChapterOneTheDeskIsQuietUntilHesperAsks()
        {
            var s = Through(UpTo(StoryBeats.ChapterDone));
            var quiet = new DeskSession(s);
            Assert.AreEqual(DeskSession.Phase.Revisit, quiet.Now);
            Assert.AreSame(DeskLessons.One, quiet.Lesson);
            Run(quiet);
            Assert.IsEmpty(quiet.Reached);

            Assert.IsTrue(s.TryRecord(StoryBeats.Ch2Asked, out string why), why);
            var d = new DeskSession(s);
            Assert.AreSame(DeskLessons.Two, d.Lesson);
            Assert.AreEqual(DeskSession.Phase.Arrival, d.Now);
            Assert.AreSame(DeskLessons.Two.Arrival[0], d.Current);
            CollectionAssert.AreEqual(new[] { StoryBeats.Ch2Desk }, d.Reached);
            for (int i = 0; i < DeskLessons.Two.Arrival.Length; i++) d.Next();
            Assert.AreEqual(DeskSession.Phase.Handover, d.Now, "no greeting the second time: they know each other");
        }

        [Test]
        public void ChapterTwoWalksFromHespersPageToTheSecondSeal()
        {
            var s = Through(UpTo(StoryBeats.Ch2Asked));
            var d = new DeskSession(s);
            Run(d);
            Assert.AreEqual(DeskSession.Phase.Review, d.Now);
            for (int i = 0; i < d.Review.Count; i++) d.Review.Press(i);
            Assert.IsTrue(d.Submit());
            Assert.AreEqual(Review.Outcome.WroteSomethingFalse, d.LastVerdict);
            Assert.AreSame(DeskLessons.Two.PageFalse[0], d.Current);
            Run(d);
            Assert.AreEqual(2, d.Review.Readings);
            for (int i = 0; i < d.Review.Count; i++)
                if (DeskLessons.Two.Proposal.Changes[i].Kind == Proposal.Kind.Smooth) d.Review.Strike(i); else d.Review.Press(i);
            Assert.IsTrue(d.Submit());
            Assert.AreEqual(Review.Outcome.True, d.LastVerdict);
            Run(d);
            Assert.IsTrue(d.PressSeal());
            Run(d);
            Assert.AreEqual(DeskSession.Phase.End, d.Now);
            CollectionAssert.AreEqual(new[] { StoryBeats.Ch2Desk, StoryBeats.Ch2Lesson, StoryBeats.Ch2Done }, d.Reached);
            foreach (var b in d.Reached) Assert.IsTrue(s.TryRecord(b, out string why), $"{b}: {why}");
            Assert.AreSame(DeskLessons.Two, DeskLessons.BySealBeat(StoryBeats.Ch2Lesson));
            Assert.AreEqual(2, DeskLessons.SealsPressed(s));
            Assert.IsNull(DeskLessons.Current(s), "nothing to read until Orrin asks");
        }

        [Test]
        public void ChapterThreePicksUpAfterTheSeal()
        {
            var s = Through(UpTo(StoryBeats.Ch3Lesson));
            var d = new DeskSession(s);
            Assert.AreSame(DeskLessons.Three, d.Lesson);
            Assert.AreEqual(DeskSession.Phase.Orphan, d.Now, "left after the seal: the coda, never the seal again");
            Assert.AreSame(DeskLessons.Three.Coda[0], d.Current);
            Run(d);
            CollectionAssert.AreEqual(new[] { StoryBeats.Ch3Done }, d.Reached);
        }

        [Test]
        public void ChapterFourWalksFromSabasPageToTheFourthSeal()
        {
            var s = Through(UpTo(StoryBeats.Ch3Built));
            Assert.IsNull(DeskLessons.Current(s), "the Desk is quiet until Saba asks");
            Assert.IsTrue(s.TryRecord(StoryBeats.Ch4Asked, out string why), why);
            var d = new DeskSession(s);
            Assert.AreSame(DeskLessons.Four, d.Lesson);
            Run(d);
            Assert.AreEqual(DeskSession.Phase.Review, d.Now);
            Assert.AreEqual(4, d.Review.Count);
            // pressing the careful-sounding guess writes a reading nobody took
            for (int i = 0; i < d.Review.Count; i++) d.Review.Press(i);
            Assert.IsTrue(d.Submit());
            Assert.AreEqual(Review.Outcome.WroteSomethingFalse, d.LastVerdict);
            Assert.AreSame(DeskLessons.Four.PageFalse[0], d.Current);
            Run(d);
            for (int i = 0; i < d.Review.Count; i++)
                if (DeskLessons.Four.Proposal.Changes[i].Kind == Proposal.Kind.Smooth) d.Review.Strike(i); else d.Review.Press(i);
            Assert.IsTrue(d.Submit());
            Assert.AreEqual(Review.Outcome.True, d.LastVerdict);
            Run(d);
            Assert.IsTrue(d.PressSeal());
            Run(d);
            Assert.AreEqual(DeskSession.Phase.End, d.Now);
            CollectionAssert.AreEqual(new[] { StoryBeats.Ch4Desk, StoryBeats.Ch4Lesson, StoryBeats.Ch4Done }, d.Reached);
            foreach (var b in d.Reached) Assert.IsTrue(s.TryRecord(b, out why), $"{b}: {why}");
            Assert.AreSame(DeskLessons.Four, DeskLessons.BySealBeat(StoryBeats.Ch4Lesson));
            Assert.AreEqual(4, DeskLessons.SealsPressed(s));
        }

        [Test]
        public void TheWholeFirstPillarPathTunesTheSecondPillar()
        {
            var c = Catalog.Milestone1();
            var path = Enumerable.Range(1, Catalog.FirstPillarSeals).Select(i => $"seal_claude_{i}").ToList();
            CollectionAssert.AreEquivalent(path, c.Pillars[StoryBeats.SecondPillar].RequiresSeals, "the second channel asks for the whole First Pillar path");
            CollectionAssert.AreEqual(path, DeskLessons.All.Select(l => l.Seal).ToList(), "the five chapters press the path, in order");

            // as the story keeps it: each seal as its chapter presses it, the Pillar on the last one (StoryService.Record)
            var progress = new Progression(c);
            foreach (var l in DeskLessons.All)
            {
                Assert.IsFalse(progress.TryRecord(new LedgerEvent(EventKind.PillarUnlocked, StoryBeats.SecondPillar), out string early), $"not before Chapter {l.Number}'s seal");
                StringAssert.Contains("Proof-Seals", early);
                Assert.IsTrue(progress.TryRecord(new LedgerEvent(EventKind.ProofSealEarned, l.Seal), out string why), why);
                if (l.Tunes != null) Assert.IsTrue(progress.TryRecord(new LedgerEvent(EventKind.PillarUnlocked, l.Tunes), out why), "the path's last seal tunes it: " + why);
            }
            Assert.IsTrue(progress.State.Pillars.Contains(StoryBeats.SecondPillar));
            Assert.IsFalse(progress.TryRecord(new LedgerEvent(EventKind.PillarUnlocked, StoryBeats.SecondPillar), out string twice), "once");
            StringAssert.Contains("already", twice);
            Assert.IsFalse(progress.TryRecord(new LedgerEvent(EventKind.PillarUnlocked, "opencode"), out _), "the third waits for the second's path");
            CollectionAssert.DoesNotContain(progress.UnlockablePillars().ToList(), StoryBeats.SecondPillar);
        }
    }
}
