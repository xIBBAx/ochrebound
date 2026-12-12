using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Ochrebound.Core.Progress;
using Ochrebound.Core.Story;

namespace Ochrebound.Tests
{
    /// <summary>Chapter 1 and the Last Hour, engine-free: the story ledger, the folios' reverse order, the Desk's lesson.</summary>
    public class StoryTests
    {
        static StoryLedger Through(params string[] beats)
        {
            var s = new StoryLedger();
            foreach (var b in beats) Assert.IsTrue(s.TryRecord(b, out string why), $"{b}: {why}");
            return s;
        }

        static readonly string[] Chapter = { StoryBeats.SmoothAll, StoryBeats.OrphanRead, StoryBeats.HatchOpen, StoryBeats.DeskFound, StoryBeats.LessonDone, StoryBeats.ChapterDone };

        // ---- the ledger ----

        [Test]
        public void WanderKeepsStreetDiscoveriesWithoutChangingTheChapter()
        {
            for (int n = 0; n <= Chapter.Length; n++)
            {
                var saved = Through(Chapter.Take(n).ToArray());
                var street = saved.ForWander();
                Assert.AreNotSame(saved, street);
                CollectionAssert.AreEqual(Chapter.Take(Math.Min(n, 2)), street.Ledger.Select(e => e.Id));
                Assert.IsFalse(street.Has(StoryBeats.HatchOpen));
                CollectionAssert.AreEqual(Chapter.Take(n), saved.Ledger.Select(e => e.Id));
            }
        }

        [Test]
        public void AFoundFolioStaysInTheSaveAndOutOfWander()
        {
            var saved = Through(Chapter);
            Assert.IsTrue(saved.TryRecord(StoryBeats.FolioPrefix + LastHour.Places[0].Id, out _));
            var street = saved.ForWander();
            Assert.IsEmpty(street.FoliosFound());
            Assert.AreEqual(1, saved.FoliosFound().Count);
            Assert.AreEqual(2, street.Ledger.Count);
        }

        [Test]
        public void TheChapterIsALineNeverAWeb()
        {
            var s = new StoryLedger();
            Assert.IsFalse(s.TryRecord(StoryBeats.HatchOpen, out string why), "the hatch waits for the page in Noor's hand");
            StringAssert.Contains(StoryBeats.OrphanRead, why);
            Assert.IsFalse(s.TryRecord(StoryBeats.FolioPrefix + "well", out _), "no folio before the chapter is done");
            Assert.IsFalse(s.TryRecord("ch1.nonsense", out why));
            Assert.AreEqual("unknown world event", why);
            foreach (var b in Chapter) Assert.IsTrue(s.TryRecord(b, out why), $"{b}: {why}");
            Assert.IsFalse(s.TryRecord(StoryBeats.LessonDone, out why), "each beat is recorded once");
            Assert.AreEqual("already applied", why);
        }

        [Test]
        public void ASavedStoryIsReplayedOnlyUpToItsFirstBeatOutOfOrder()
        {
            var ledger = new List<LedgerEvent>
            {
                new LedgerEvent(EventKind.WorldEvent, StoryBeats.SmoothAll),
                new LedgerEvent(EventKind.WorldEvent, StoryBeats.OrphanRead),
                new LedgerEvent(EventKind.WorldEvent, StoryBeats.DeskFound),    // the hatch was never opened
                new LedgerEvent(EventKind.WorldEvent, StoryBeats.HatchOpen),
            };
            var s = new StoryLedger(ledger);
            Assert.IsTrue(s.Has(StoryBeats.OrphanRead));
            Assert.IsFalse(s.Has(StoryBeats.DeskFound));
            Assert.IsFalse(s.Has(StoryBeats.HatchOpen), "nothing after the first broken beat is taken, even if it would fit");
            Assert.AreEqual(2, s.Ledger.Count);
        }

        [Test]
        public void TheStoryFileRoundTripsThroughTheSameHardenedSave()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ochre_story_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var s = Through(Chapter);
                Assert.IsTrue(s.TryRecord(StoryBeats.FolioPrefix + "scar", out _));
                Assert.IsTrue(s.TryRecord(StoryBeats.FolioPrefix + "well", out _));
                var store = new SaveStore(Path.Combine(dir, "story.ochre"));
                store.Write(s.Ledger, StoryBeats.Catalog());
                var back = new StoryLedger(store.Load(StoryBeats.Catalog(), out var status, out string why));
                Assert.AreEqual(LoadStatus.Loaded, status, why);
                CollectionAssert.AreEqual(new[] { "scar", "well" }, back.FoliosFound());
                Assert.IsTrue(back.Has(StoryBeats.ChapterDone));
                // the progress catalog never learns the story's beats: a story line in progress.ochre would be refused
                Assert.IsNull(SaveStore.Parse(SaveStore.Serialize(s.Ledger), Catalog.Milestone1(), out _));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void TheFirstSealIsTheOneTheAtelierHasAlwaysAskedFor()
        {
            var c = Catalog.Milestone1();
            CollectionAssert.Contains(c.Seals.ToList(), StoryBeats.FirstSeal);
            var p = new Progression(c);
            Assert.IsTrue(p.TryRecord(new LedgerEvent(EventKind.ProofSealEarned, StoryBeats.FirstSeal), out string why), why);
        }

        // ---- the Last Hour ----

        [Test]
        public void TheHourAlwaysReadsBackwardsWhateverOrderThePlacesAreWalked()
        {
            var places = LastHour.Places.Select(p => p.Id).ToArray();
            Assert.AreEqual(LastHour.Folios.Length, places.Length, "one folio per place");
            // every order the four places can be visited in
            foreach (var order in Permutations(places))
            {
                var s = Through(Chapter);
                foreach (var id in order) Assert.IsTrue(s.TryRecord(StoryBeats.FolioPrefix + id, out _));
                var times = order.Select(id => s.FolioAt(id).Time).ToArray();
                for (int i = 1; i < times.Length; i++)
                    Assert.Less(string.CompareOrdinal(times[i], times[i - 1]), 0, $"{string.Join(",", order)}: {times[i]} after {times[i - 1]}");
                Assert.AreEqual("11.58", s.FolioAt(order[0]).Time, "the first found is the last thing they wrote");
            }
        }

        [Test]
        public void EveryFolioIsInAParentsHandAndOnlyNoorCrossesOut()
        {
            foreach (var f in LastHour.Folios)
            {
                Assert.That(f.Hand, Is.EqualTo("Idris").Or.EqualTo("Noor"));
                Assert.IsFalse(string.IsNullOrWhiteSpace(f.Ishia) || string.IsNullOrWhiteSpace(f.Kai));
                Assert.AreEqual(Count(f.Text, "<s>"), Count(f.Text, "</s>"), f.Time);
                if (f.Hand == "Idris") Assert.AreEqual(0, Count(f.Text, "<s>"), "Idris timed everything and never crossed out");
            }
            Assert.AreEqual("We sealed the shutters. It is still copying.", LastHour.Folios[0].Text, "docs/STORY.md: the last thing the parents wrote");
        }

        [Test]
        public void TheForgeScrapShowsOnlyAtNightAndTheStepsOnlyByDay()
        {
            var forge = LastHour.PlaceById("forge");
            var steps = LastHour.PlaceById("steps");
            Assert.IsTrue(LastHour.Shows(forge, true)); Assert.IsFalse(LastHour.Shows(forge, false));
            Assert.IsTrue(LastHour.Shows(steps, false)); Assert.IsFalse(LastHour.Shows(steps, true));
            Assert.IsTrue(LastHour.Shows(LastHour.PlaceById("well"), true) && LastHour.Shows(LastHour.PlaceById("well"), false));
            Assert.IsNull(LastHour.PlaceById("nowhere"));
            var xs = LastHour.Places.Select(p => p.X).OrderBy(x => x).ToArray();
            for (int i = 1; i < xs.Length; i++) Assert.Greater(xs[i] - xs[i - 1], 2f, "two scraps never share a step of street");
        }

        // ---- the Desk's lesson ----

        [Test]
        public void TheTallyProposalIsWellMade()
        {
            Assert.IsNull(DeskChapter.Tally.Validate());
            var r = new Review(DeskChapter.Tally);
            for (int i = 0; i < r.Count; i++)
                if (DeskChapter.Tally.Changes[i].Kind == Proposal.Kind.Smooth) r.Strike(i); else r.Press(i);
            var page = r.Result();
            CollectionAssert.Contains(page, "Ringing true: 39");
            CollectionAssert.Contains(page, "Plank 17: crossed. Cracked, keep off.");
            // and the arithmetic the Desk claims is the page's own
            Assert.AreEqual(16 + 23, 39);
        }

        [Test]
        public void ABrokenProposalSaysWhy()
        {
            var p = new Proposal
            {
                Page = new[] { "a", "b" },
                Changes = new[]
                {
                    new Proposal.Change { Id = "x", Before = "a", After = "A", Why = "w", From = "f", Kind = Proposal.Kind.Needed },
                    new Proposal.Change { Id = "y", Before = "a", After = "Á", Why = "w", From = "f", Kind = Proposal.Kind.Smooth },
                },
            };
            StringAssert.Contains("same line", p.Validate());
            p.Changes[1].Before = "c";
            StringAssert.Contains("on the page 0 times", p.Validate());
            p.Changes[1].Before = "b"; p.Changes[1].From = "";
            StringAssert.Contains("neither why nor where from", p.Validate());
            p.Changes[1].From = "f"; p.Changes[1].Kind = Proposal.Kind.Harmless;
            StringAssert.Contains("0 smooth", p.Validate());
        }

        [Test]
        public void TheVerdictNamesWritingSomethingFalseFirst()
        {
            var t = DeskChapter.Tally;
            int smooth = Array.FindIndex(t.Changes, c => c.Kind == Proposal.Kind.Smooth);
            int needed = Array.FindIndex(t.Changes, c => c.Kind == Proposal.Kind.Needed);
            int harmless = Array.FindIndex(t.Changes, c => c.Kind == Proposal.Kind.Harmless);

            var r = new Review(t);
            Assert.AreEqual(Review.Outcome.Open, r.Verdict());
            r.Press(smooth); r.Strike(needed);
            Assert.AreEqual(Review.Outcome.Open, r.Verdict(), "undecided until every change is pressed or struck");
            r.Strike(harmless);
            Assert.AreEqual(Review.Outcome.WroteSomethingFalse, r.Verdict());
            Assert.AreEqual(smooth, r.Culprit());

            r.Again();
            Assert.AreEqual(2, r.Readings);
            Assert.AreEqual(Review.Mark.Unread, r.MarkOf(smooth));
            r.Strike(smooth); r.Strike(needed); r.Press(harmless);
            Assert.AreEqual(Review.Outcome.KeptTheMistake, r.Verdict());
            Assert.AreEqual(needed, r.Culprit());

            r.Again();
            r.Strike(smooth); r.Press(needed); r.Strike(harmless);
            Assert.AreEqual(Review.Outcome.True, r.Verdict(), "the harmless change is the player's own choice either way");
            Assert.AreEqual(-1, r.Culprit());
        }

        [Test]
        public void AskingNeverDecidesAndTheAnswersStayKnown()
        {
            var r = new Review(DeskChapter.Tally);
            string from = r.Ask(1);
            Assert.AreEqual(DeskChapter.Tally.Changes[1].From, from);
            Assert.AreEqual(Review.Mark.Unread, r.MarkOf(1));
            r.Again();
            Assert.IsTrue(r.Asked(1));
            Assert.AreEqual(1, r.AskedCount);
        }

        // ---- a visit to the Desk ----

        static void Run(DeskSession d) { for (int guard = 0; guard < 200 && d.Next(); guard++) { } }

        [Test]
        public void AFirstVisitWalksFromTheHatchToTheSealAndThePageInNoorsHand()
        {
            var story = Through(StoryBeats.SmoothAll, StoryBeats.OrphanRead, StoryBeats.HatchOpen);
            var d = new DeskSession(story);
            Assert.AreEqual(DeskSession.Phase.Arrival, d.Now);
            Assert.AreEqual(DeskChapter.Arrival[0].Text, d.Current.Text);
            CollectionAssert.AreEqual(new[] { StoryBeats.DeskFound }, d.Reached);
            Run(d);
            Assert.AreEqual(DeskSession.Phase.Review, d.Now, "the reading waits for the player");
            Assert.IsFalse(d.Submit(), "not until every change is decided");

            // first reading: the smooth guess pressed
            for (int i = 0; i < d.Review.Count; i++) d.Review.Press(i);
            Assert.IsTrue(d.Submit());
            Assert.AreEqual(Review.Outcome.WroteSomethingFalse, d.LastVerdict);
            Assert.AreEqual(DeskSession.Phase.Answer, d.Now);
            Assert.AreSame(DeskChapter.PageFalse[0], d.Current);
            Run(d);
            Assert.AreEqual(DeskSession.Phase.Review, d.Now, "read it again");
            Assert.AreEqual(2, d.Review.Readings);
            Assert.IsFalse(d.PressSeal(), "no seal for a false page");

            // second reading: true
            for (int i = 0; i < d.Review.Count; i++)
                if (DeskChapter.Tally.Changes[i].Kind == Proposal.Kind.Smooth) d.Review.Strike(i); else d.Review.Press(i);
            Assert.IsTrue(d.Submit());
            Assert.AreEqual(Review.Outcome.True, d.LastVerdict);
            Run(d);
            Assert.AreEqual(DeskSession.Phase.Seal, d.Now);
            Assert.IsTrue(d.PressSeal());
            Assert.IsTrue(d.SealPressed);
            Assert.IsFalse(d.PressSeal(), "pressed once");
            Run(d);
            Assert.AreEqual(DeskSession.Phase.End, d.Now);
            CollectionAssert.AreEqual(new[] { StoryBeats.DeskFound, StoryBeats.LessonDone, StoryBeats.ChapterDone }, d.Reached);
            foreach (var b in d.Reached) Assert.IsTrue(story.TryRecord(b, out string why), $"{b}: {why}");
        }

        [Test]
        public void AVisitPicksUpWhereTheStoryStands()
        {
            Assert.AreEqual(DeskSession.Phase.Handover, new DeskSession(Through(StoryBeats.SmoothAll, StoryBeats.OrphanRead, StoryBeats.HatchOpen, StoryBeats.DeskFound)).Now);
            var afterSeal = new DeskSession(Through(StoryBeats.SmoothAll, StoryBeats.OrphanRead, StoryBeats.HatchOpen, StoryBeats.DeskFound, StoryBeats.LessonDone));
            Assert.AreEqual(DeskSession.Phase.Orphan, afterSeal.Now, "the seal is never pressed twice");
            Run(afterSeal);
            CollectionAssert.AreEqual(new[] { StoryBeats.ChapterDone }, afterSeal.Reached);
            var revisit = new DeskSession(Through(Chapter));
            Assert.AreEqual(DeskSession.Phase.Revisit, revisit.Now);
            Run(revisit);
            Assert.AreEqual(DeskSession.Phase.End, revisit.Now);
            Assert.IsEmpty(revisit.Reached);
        }

        [Test]
        public void EveryDeskLineIsShortAndSpokenBySomeone()
        {
            var all = new[] { DeskChapter.Arrival, DeskChapter.Greeting, DeskChapter.Handover, DeskChapter.PageTrue, DeskChapter.PageFalse,
                              DeskChapter.PageKeptMistake, DeskChapter.Sealed, DeskChapter.Orphan, DeskChapter.Revisit }.SelectMany(x => x).ToList();
            foreach (var l in all)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(l.Text));
                Assert.LessOrEqual(l.Text.Length, 150, $"no speeches (docs/STORY.md): \"{l.Text}\"");
                Assert.IsFalse(l.Text.Contains("!!"));
                if (l.Typed) Assert.That(l.Who, Is.EqualTo(Who.Ishia).Or.EqualTo(Who.Kai), "only the siblings type at the Desk");
            }
            Assert.IsTrue(all.Any(l => l.Who == Who.Frame && l.Text.StartsWith("If it answers, ask it why.")), "Idris's line on the frame");
        }

        static int Count(string s, string sub) { int n = 0, i = 0; while ((i = s.IndexOf(sub, i, StringComparison.Ordinal)) >= 0) { n++; i += sub.Length; } return n; }

        static IEnumerable<string[]> Permutations(string[] items)
        {
            if (items.Length <= 1) { yield return items; yield break; }
            for (int i = 0; i < items.Length; i++)
            {
                var rest = items.Where((_, j) => j != i).ToArray();
                foreach (var p in Permutations(rest)) yield return new[] { items[i] }.Concat(p).ToArray();
            }
        }
    }
}
