using System;
using System.IO;
using Ochrebound.Core.Progress;
using Ochrebound.Core.Story;
using UnityEngine;

namespace Ochrebound.Game.Story
{
    /// <summary>
    /// The story's one door (10 Dec 2026; docs/STORY.md Chapter 1, "The Desk wakes"): the chapter's beats over a
    /// <see cref="StoryLedger"/>, kept in its own small save beside the progress save (story.ochre, the same hardened
    /// SaveStore: atomic write, backup, quarantine), so the story can never corrupt the Atelier's ledger or the other way
    /// round. Every beat goes through <see cref="Record"/>, which refuses one out of order.
    ///
    /// Where it is kept:
    ///   the player (desktop and web)  story.ochre under persistentDataPath (the web flushes it to IndexedDB);
    ///   the editor                    memory only, fresh on every Play (the owner's editor save is never touched by a test);
    ///   -ochre-story BEAT             memory only, the chapter already walked up to BEAT ("fresh" for none): an editor QA jump;
    ///   Sandboxed()                   memory only, and no Proof-Seal is written to the progress save (PlayMode tests).
    /// Each lesson's Proof-Seal (the first is the one the Atelier has always asked for) is recorded in the progress save
    /// the moment its page comes back true, and the braced bridge of Chapter 2 as the progress catalog's own world event;
    /// never from a sandbox.
    /// </summary>
    public static class StoryService
    {
        static StoryLedger story;
        static SaveStore store;

        /// <summary>Memory only, and the progress save is never written (tests, and the -ochre-story jump).</summary>
        public static bool Sandbox { get; private set; }
        /// <summary>A beat was recorded (its id). The street, the ledger and the Desk listen.</summary>
        public static event Action<string> Recorded;
        /// <summary>The title's STORY asked for Chapter 1: the street opens the Desk as soon as the children are in it.</summary>
        public static bool OpenDeskOnArrival { get; private set; }

        // Only an editor rehearsal can enter the chapter while it is in production.
        // In particular a URL, a stale page and a pre-release save cannot opt a player in.
        public static bool ChapterAvailable => Application.isEditor && Sandbox;

        public static void ClearArrival() => OpenDeskOnArrival = false;
        /// <summary>Why the story save could not be written last time, or null.</summary>
        public static string SaveProblem { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            story = null; store = null; Sandbox = false; Recorded = null; OpenDeskOnArrival = false; SaveProblem = null; Generation = 0;
        }

        public static StoryLedger Story { get { Ensure(); return story; } }
        /// <summary>Which story the ledger is (11 Dec 2026): it changes whenever the ledger itself is replaced (a sandbox, a QA
        /// jump), so a street still standing from before never writes its own old progress into a new story.</summary>
        public static int Generation { get; private set; }
        public static bool Has(string beat) => Story.Has(beat);
        /// <summary>True once the story is kept on disk (a player that is not sandboxed).</summary>
        public static bool Persistent => store != null && !Sandbox;

        static void Ensure()
        {
            if (story != null) return;
            string jump = Application.isEditor ? LaunchArgs.Value("ochre-story") : null;
            if (!string.IsNullOrEmpty(jump))
            {
                Sandboxed(jump == "fresh" || jump == "1" ? null : jump);
                Debug.Log($"[Ochrebound] story: jumped to {(jump == "fresh" || jump == "1" ? "a fresh story" : jump)} (memory only)");
                return;
            }
            if (Application.isEditor || LaunchArgs.Automated) { story = new StoryLedger(); return; }
            try
            {
                string dir = Application.persistentDataPath;
                if (LaunchArgs.Has("ochre-fresh-save")) dir = Path.Combine(Application.temporaryCachePath, "capture_save");
                Directory.CreateDirectory(dir);
                store = new SaveStore(Path.Combine(dir, "story.ochre"));
                var ledger = store.Load(StoryBeats.Catalog(), out var st, out string why);
                if (st == LoadStatus.CorruptStartedFresh || st == LoadStatus.RecoveredFromBackup || st == LoadStatus.RecoveredInterruptedSave)
                    Debug.LogWarning($"Ochrebound story save: {st} ({why})");
                story = new StoryLedger(ledger);
                if (story.Ledger.Count < ledger.Count)
                    Debug.LogWarning($"Ochrebound story save: kept {story.Ledger.Count} of {ledger.Count} beats (the rest were out of order)");
                if (!ChapterAvailable && story.Has(StoryBeats.HatchOpen))
                {
                    // A returning player may already be below the press. Never save a
                    // shortened street view over their chapter or its backup.
                    story = story.ForWander();
                    store = null;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                store = null;
                story = new StoryLedger();
                SaveProblem = "the story could not be read";
                Debug.LogError("Ochrebound story save could not be opened: " + ex.Message);
            }
        }

        /// <summary>A story in memory only, walked up to <paramref name="upTo"/> (null: from the start), with no Proof-Seal
        /// written anywhere. For tests and QA jumps; it lasts until the next Play (or the next call).</summary>
        public static void Sandboxed(string upTo = null)
        {
            Sandbox = true; store = null; story = new StoryLedger(); OpenDeskOnArrival = false; Generation++;
            if (!string.IsNullOrEmpty(upTo)) JumpTo(upTo);
        }

        /// <summary>Record every beat up to and including <paramref name="beat"/> that is not yet recorded, in the chapter's
        /// order (a folio: the whole chapter, then that folio). Returns false if the beat is unknown.</summary>
        public static bool JumpTo(string beat)
        {
            if (!ChapterAvailable || string.IsNullOrEmpty(beat)) return false;
            var line = StoryBeats.Line;
            int upTo = -1;
            for (int i = 0; i < line.Count; i++) if (line[i] == beat) upTo = i;
            bool folio = beat.StartsWith(StoryBeats.FolioPrefix, StringComparison.Ordinal)
                         && LastHour.PlaceById(beat.Substring(StoryBeats.FolioPrefix.Length)) != null;
            if (upTo < 0 && !folio) { Debug.LogWarning($"[Ochrebound] story: no beat called {beat}"); return false; }
            if (folio) { upTo = 0; for (int i = 0; i < line.Count; i++) if (line[i] == StoryBeats.ChapterDone) upTo = i; }
            for (int i = 0; i <= upTo; i++) Record(line[i]);
            if (folio) Record(beat);
            return true;
        }

        /// <summary>Record a beat once, in order (logged and refused otherwise); saved at once outside a sandbox.</summary>
        public static bool Record(string beat)
        {
            var s = Story;
            if (!ChapterAvailable && beat != StoryBeats.SmoothAll && beat != StoryBeats.OrphanRead) return false;
            if (string.IsNullOrEmpty(beat) || s.Has(beat)) return false;
            if (!s.TryRecord(beat, out string why))
            {
                Debug.LogWarning($"[Ochrebound] story: {beat} refused ({why})");
                return false;
            }
            Save();
            Debug.Log($"[Ochrebound] story: {beat}{(Sandbox ? " (memory only)" : "")}");
            var sealed_ = DeskLessons.BySealBeat(beat);
            if (sealed_ != null) Keep(new LedgerEvent(EventKind.ProofSealEarned, sealed_.Seal), $"Proof-Seal {sealed_.Number}");
            // the last seal of the First Pillar's path tunes the Second Pillar (the ledger refuses it if any seal is missing)
            if (sealed_?.Tunes != null) Keep(new LedgerEvent(EventKind.PillarUnlocked, sealed_.Tunes), "the Second Pillar, tuned");
            if (beat == StoryBeats.Ch2Built) Keep(new LedgerEvent(EventKind.WorldEvent, StoryBeats.BridgeBraced), "the braced bridge");
            Recorded?.Invoke(beat);
            return true;
        }

        /// <summary>What the story hands the progress save: a lesson's Proof-Seal, the town's braced bridge, the Second
        /// Pillar once the First Pillar's path is whole (never from a sandbox; a line already kept is simply kept).</summary>
        static void Keep(LedgerEvent e, string what)
        {
            if (Sandbox) return;
            if (ProgressService.Instance.Record(e, out string why)) Debug.Log($"[Ochrebound] story: {what} is in the ledger");
            else Debug.Log($"[Ochrebound] story: {what} was already kept ({why})");
        }

        static void Save()
        {
            if (store == null || Sandbox) return;
            try { store.Write(story.Ledger, StoryBeats.Catalog()); SaveProblem = null; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                SaveProblem = "the story could not be written";
                Debug.LogError("Ochrebound story save failed: " + ex.Message);
            }
            WebSync.Sync();
        }

        /// <summary>The title's STORY: Chapter 1 from where the story stands. A story that has not reached the hatch is
        /// walked to it (the three smooth pages checked, the page in Noor's hand read, Comma gone down under the press),
        /// and the Desk opens once the children stand in the street.</summary>
        public static void BeginChapterOne()
        {
            if (!ChapterAvailable) return;
            OpenDeskOnArrival = true;
            JumpTo(StoryBeats.HatchOpen);
            Debug.Log("[Ochrebound] story: Chapter 1 chosen from the title");
        }

        /// <summary>Where the story stands, for the title's words: Begin, Continue (a chapter part read or a page waiting
        /// to be taken down), or Return to the Desk.</summary>
        public static string ChapterWord
        {
            get
            {
                if (!ChapterAvailable) return "Locked";
                var l = DeskLessons.Current(Story);
                if (l == DeskLessons.One && !Has(StoryBeats.DeskFound)) return "Begin";
                return l != null ? "Continue" : "Return to the Desk";
            }
        }

        /// <summary>The lesson waiting at the Desk (null when nothing has been brought down to read).</summary>
        public static DeskLesson WaitingLesson => DeskLessons.Current(Story);

        /// <summary>Proof-Seals pressed so far in the story (0 to one per lesson).</summary>
        public static int Seals => DeskLessons.SealsPressed(Story);

        /// <summary>How many of the Last Hour's folios have been found.</summary>
        public static int FoliosFound => Story.FoliosFound().Count;
    }

    /// <summary>The story's full-screen pages (the Listening Desk, a folio being read): while one is up, the title and the
    /// pause leave the keys alone and the street holds still (MenuRoot.Blocking).</summary>
    public static class StoryOverlay
    {
        static int closedFrame = -1;
        public static bool Open => ListeningDesk.IsOpen || FolioReader.IsOpen;
        /// <summary>Open now, or closed during this very frame (the key that closed it is not also a pause).</summary>
        public static bool Holding => Open || closedFrame == Time.frameCount;
        internal static void MarkClosed() => closedFrame = Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { closedFrame = -1; }
    }
}
