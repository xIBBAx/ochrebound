using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Ochrebound.Core.Progress;
using Ochrebound.Core.Story;

namespace Ochrebound.Tests
{
    /// <summary>Chapters 2 to 4, "Things that hold weight" (10 Dec 2026), engine-free: the lessons as data, the story as
    /// one line through four chapters, the arithmetic on each page being the page's own, a visit to the Desk taking up
    /// whichever chapter the story stands at, and the whole First Pillar path (five seals) tuning the second.</summary>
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
        public void EveryLessonIsWellMadeWithOneGuessAndMoreToReadAsTheyGo()
        {
            var seals = new HashSet<string>();
            var progress = Catalog.Milestone1();
            foreach (var l in DeskLessons.All)
            {
                Assert.IsNull(l.Proposal.Validate(), $"Chapter {l.Number}");
                Assert.That(l.Proposal.Changes.Length, Is.InRange(3, 4), $"Chapter {l.Number}: the Desk's reading is laid out for three or four changes");
                Assert.That(l.Proposal.Page.Length, Is.LessThanOrEqualTo(5), $"Chapter {l.Number}: a page the vellum holds with its changes");
                Assert.IsTrue(seals.Add(l.Seal), "each chapter presses its own seal");
                CollectionAssert.Contains(progress.Seals.ToList(), l.Seal, "a seal the progress catalog has always held");
                foreach (var b in new[] { l.Begun, l.Done, l.Closed }) CollectionAssert.Contains(StoryBeats.Line.ToList(), b);
                Assert.Less(StoryBeats.Line.ToList().IndexOf(l.Begun), StoryBeats.Line.ToList().IndexOf(l.Done));
                Assert.Less(StoryBeats.Line.ToList().IndexOf(l.Done), StoryBeats.Line.ToList().IndexOf(l.Closed));
                Assert.That(l.Arrival.Length + l.Handover.Length, Is.GreaterThan(0));
                Assert.IsNotEmpty(l.PageTrue); Assert.IsNotEmpty(l.PageFalse); Assert.IsNotEmpty(l.PageKeptMistake);
                Assert.IsNotEmpty(l.Sealed); Assert.IsNotEmpty(l.Coda);
                StringAssert.StartsWith("Proof-Seal · The First Pillar, ", l.SealTitle);
            }
            CollectionAssert.AreEqual(new[] { StoryBeats.FirstSeal, StoryBeats.SecondSeal, StoryBeats.ThirdSeal, StoryBeats.FourthSeal }, DeskLessons.All.Select(l => l.Seal));
            for (int i = 1; i < DeskLessons.All.Length; i++)
                Assert.GreaterOrEqual(DeskLessons.All[i].Proposal.Changes.Length, DeskLessons.All[i - 1].Proposal.Changes.Length, "the reading never gets easier");
            Assert.AreEqual(4, DeskLessons.Four.Proposal.Changes.Length, "Saba's page is the first with four changes");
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
        public void TheStoryIsOneLineThroughFourChapters()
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
            CollectionAssert.AreEquivalent(path, c.Pillars["codex"].RequiresSeals, "the second channel asks for the whole First Pillar path");
            CollectionAssert.IsSubsetOf(DeskLessons.All.Select(l => l.Seal).ToList(), path, "every lesson presses a First Pillar seal");

            var progress = new Progression(c);
            Assert.IsFalse(progress.TryRecord(new LedgerEvent(EventKind.PillarUnlocked, "codex"), out _));
            foreach (var l in DeskLessons.All)
                Assert.IsTrue(progress.TryRecord(new LedgerEvent(EventKind.ProofSealEarned, l.Seal), out string why), why);
            foreach (var seal in path.Where(x => !progress.State.Seals.Contains(x)).ToList())
            {
                Assert.IsFalse(progress.TryRecord(new LedgerEvent(EventKind.PillarUnlocked, "codex"), out string early), "not before the path's last chapter");
                StringAssert.Contains("Proof-Seals", early);
                Assert.IsTrue(progress.TryRecord(new LedgerEvent(EventKind.ProofSealEarned, seal), out string why), why);
            }
            Assert.IsTrue(progress.TryRecord(new LedgerEvent(EventKind.PillarUnlocked, "codex"), out string w2), "the First Pillar's path is what the second asks for: " + w2);
            Assert.IsFalse(progress.TryRecord(new LedgerEvent(EventKind.PillarUnlocked, "opencode"), out _), "the third waits for the second's path");
        }
    }
}
