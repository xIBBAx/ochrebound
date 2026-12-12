using System;
using System.Collections.Generic;
using Ochrebound.Core.Progress;

namespace Ochrebound.Core.Story
{
    /// <summary>
    /// The story's own ledger (10 Dec 2026; docs/STORY.md, Chapter 1 and "The Last Hour"): what the siblings have found
    /// and done beyond the walk itself, in the order they did it.
    ///
    /// It is kept in its own file, story.ochre, beside progress.ochre, and written by the very same <see cref="SaveStore"/>
    /// over its own small catalog of story beats, each one a WorldEvent line. That way it inherits every guarantee the save
    /// already has (validated atomic write, the good backup, quarantine of a damaged file, recovery of an interrupted
    /// write) without a line of new file code, and the main save keeps exactly the lines every earlier build can read. The
    /// one thing the story hands the main save is a Proof-Seal, an event the progress catalog has always had.
    ///
    /// The ledger only grows and is replayed in order, so "which folio was found first" is simply the order of the folio
    /// lines; nothing about the story is stored that the ledger cannot rebuild.
    /// </summary>
    public static class StoryBeats
    {
        /// <summary>All three smooth copies in the street checked against their true lines.</summary>
        public const string SmoothAll = "smooth.all";
        /// <summary>The page with no original (Noor's hand, the crossed-out line) read by the Walled-Up Arch.</summary>
        public const string OrphanRead = "orphan.read";
        /// <summary>Chapter 1 begins: Comma has gone from the press stack and the cellar hatch behind the press stands open.</summary>
        public const string HatchOpen = "ch1.hatch";
        /// <summary>Down the hatch: the Listening Desk, and Idris's line on its frame.</summary>
        public const string DeskFound = "ch1.desk";
        /// <summary>The first proposal read and pressed right: the first Proof-Seal is earned.</summary>
        public const string LessonDone = "ch1.lesson";
        /// <summary>The orphan's line typed to the other page, and its answer read: Chapter 1 is done.</summary>
        public const string ChapterDone = "ch1.done";
        /// <summary>A Last Hour folio found at a place: "folio." + the place's id.</summary>
        public const string FolioPrefix = "folio.";

        /// <summary>The Proof-Seal Chapter 1 presses (it already exists in Catalog.Milestone1, and the Ochre tunic and the
        /// Oxblood coat in the Atelier have always asked for it).</summary>
        public const string FirstSeal = "seal_claude_1";

        // ---- Chapters 2 and 3, "Things that hold weight" (docs/STORY.md): a problem a townsperson can check, brought to
        // the Desk, read, sealed, and then built by the town itself, never by the children alone ----

        /// <summary>Hesper's chalk on the bridge parapet read: she wants her sum for the dye cart checked.</summary>
        public const string Ch2Asked = "ch2.asked";
        /// <summary>Down the hatch with Hesper's page.</summary>
        public const string Ch2Desk = "ch2.desk";
        /// <summary>Hesper's page came back true: the second Proof-Seal.</summary>
        public const string Ch2Lesson = "ch2.lesson";
        /// <summary>What the Desk said about where its numbers come from, read: Chapter 2 is done.</summary>
        public const string Ch2Done = "ch2.done";
        /// <summary>Hesper's crew has braced the handrails, her own way, in her own time.</summary>
        public const string Ch2Built = "ch2.built";
        /// <summary>Orrin, at the press, asked (without looking up) whether that thing can file.</summary>
        public const string Ch3Asked = "ch3.asked";
        /// <summary>Down the hatch with Orrin's index, copied out in Ishia's hand.</summary>
        public const string Ch3Desk = "ch3.desk";
        /// <summary>Orrin's index came back true: the third Proof-Seal.</summary>
        public const string Ch3Lesson = "ch3.lesson";
        /// <summary>The coda read: Chapter 3 is done.</summary>
        public const string Ch3Done = "ch3.done";
        /// <summary>Orrin has set the new index in type and pegged it on the board, checked line by line himself.</summary>
        public const string Ch3Built = "ch3.built";

        // ---- Chapter 4, "What the gauge kept" (the last of "Things that hold weight"): Saba's watering for the dye beds ----

        /// <summary>Saba's page taken off the drying-frame post by the dye vats: she wants her watering checked.</summary>
        public const string Ch4Asked = "ch4.asked";
        /// <summary>Down the hatch with Saba's page.</summary>
        public const string Ch4Desk = "ch4.desk";
        /// <summary>Saba's page came back with only what was read: the fourth Proof-Seal.</summary>
        public const string Ch4Lesson = "ch4.lesson";
        /// <summary>The coda read (why the Desk wrote a number for a day nobody read): Chapter 4 is done.</summary>
        public const string Ch4Done = "ch4.done";
        /// <summary>The cans carried up to the dye beds, and Saba's slate chalked on the post with Thursday kept blank.</summary>
        public const string Ch4Built = "ch4.built";

        // ---- Chapter 5, "The smooth page" (the end of the First Pillar's path) ----

        /// <summary>Orrin called them to the press: Comma asleep on a smooth page in Noor's hand, dated after the fire.</summary>
        public const string Ch5Asked = "ch5.asked";
        /// <summary>Down the hatch with it, not speaking.</summary>
        public const string Ch5Desk = "ch5.desk";
        /// <summary>Every line traced to where it came from: the fifth Proof-Seal, and the Second Pillar tuned.</summary>
        public const string Ch5Lesson = "ch5.lesson";
        /// <summary>What a gloss is, read: Chapter 5 is done.</summary>
        public const string Ch5Done = "ch5.done";

        public const string SecondSeal = "seal_claude_2";
        public const string ThirdSeal = "seal_claude_3";
        public const string FourthSeal = "seal_claude_4";
        public const string FifthSeal = "seal_claude_5";
        /// <summary>The progress catalog's Second Pillar, tuned by the First Pillar's whole path.</summary>
        public const string SecondPillar = "codex";
        /// <summary>The progress catalog's world event the braced bridge applies (it has been in Catalog.Milestone1 since M1).</summary>
        public const string BridgeBraced = "bridge.handrails_braced";

        static readonly string[] Ordered =
        {
            SmoothAll, OrphanRead, HatchOpen, DeskFound, LessonDone, ChapterDone,
            Ch2Asked, Ch2Desk, Ch2Lesson, Ch2Done, Ch2Built,
            Ch3Asked, Ch3Desk, Ch3Lesson, Ch3Done, Ch3Built,
            Ch4Asked, Ch4Desk, Ch4Lesson, Ch4Done, Ch4Built,
            Ch5Asked, Ch5Desk, Ch5Lesson, Ch5Done,
        };
        /// <summary>The story's beats in the only order they can happen. Folios come any time after Chapter 1.</summary>
        public static System.Collections.Generic.IReadOnlyList<string> Line => Ordered;

        /// <summary>The story file's catalog: every beat, and one folio line per folio place.</summary>
        public static Catalog Catalog()
        {
            var c = new Catalog();
            foreach (var b in Ordered) c.WorldEvents.Add(b);
            foreach (var p in LastHour.Places) c.WorldEvents.Add(FolioPrefix + p.Id);
            return c;
        }

        /// <summary>The beat a beat needs first (the chapter is a line, never a web): null when it needs none.</summary>
        public static string Requires(string beat)
        {
            if (beat == null) return null;
            if (beat == SmoothAll || beat == OrphanRead) return null;   // the prologue's two are the street's own (as before)
            // each beat of the line needs the one before it (the line, not a web: no chapter is ever skipped or reordered)
            for (int i = 1; i < Ordered.Length; i++) if (Ordered[i] == beat) return Ordered[i - 1];
            if (beat != null && beat.StartsWith(FolioPrefix, StringComparison.Ordinal)) return ChapterDone;
            return null;
        }
    }

    /// <summary>
    /// The story's state over its ledger: what is done, which folios were found and in what order. Every change goes
    /// through <see cref="TryRecord"/>, which refuses a beat out of order, so no save can hold a chapter that skipped a step.
    /// </summary>
    public sealed class StoryLedger
    {
        public readonly Progression Progression;
        public StoryLedger(IEnumerable<LedgerEvent> ledger = null)
        {
            Progression = new Progression(StoryBeats.Catalog());
            if (ledger == null) return;
            // a ledger read from disk is taken up to its first beat out of order (never invented, never reordered)
            foreach (var e in ledger) if (!TryRecord(e.Id, out _)) break;
        }

        /// <summary>A separate street ledger. The original, including any chapter progress, stays intact.</summary>
        public StoryLedger ForWander()
        {
            var street = new StoryLedger();
            foreach (var e in Ledger)
            {
                if (e.Id != StoryBeats.SmoothAll && e.Id != StoryBeats.OrphanRead) break;
                street.TryRecord(e.Id, out _);
            }
            return street;
        }

        public IReadOnlyList<LedgerEvent> Ledger => Progression.Ledger;

        public bool Has(string beat) => Progression.State.WorldEvents.Contains(beat);

        /// <summary>Record a beat once, in order. False (with the reason) if it is unknown, already done, or early.</summary>
        public bool TryRecord(string beat, out string why)
        {
            string need = StoryBeats.Requires(beat);
            if (need != null && !Has(need)) { why = $"needs {need} first"; return false; }
            return Progression.TryRecord(new LedgerEvent(EventKind.WorldEvent, beat), out why);
        }

        /// <summary>The folio places in the order their folios were found.</summary>
        public List<string> FoliosFound()
        {
            var found = new List<string>();
            foreach (var e in Progression.Ledger)
                if (e.Id.StartsWith(StoryBeats.FolioPrefix, StringComparison.Ordinal)) found.Add(e.Id.Substring(StoryBeats.FolioPrefix.Length));
            return found;
        }

        /// <summary>The folio found at a place (the newest the parents wrote, if it was the first found), or null.</summary>
        public LastHour.Folio FolioAt(string placeId)
        {
            int i = FoliosFound().IndexOf(placeId);
            return i >= 0 ? LastHour.ByFindOrder(i) : null;
        }
    }

    /// <summary>
    /// The Last Hour (docs/STORY.md, "Three threads, three clocks"): the parents' last hour before the fire, found as torn
    /// folios of the Unfinished Atlas in reverse order. Whatever order the places are visited in, the first folio found is
    /// always the last thing they wrote and each one after is earlier, because a folio's words are given by when it is
    /// found, not by where: the walk can never read the hour forwards. Only the folios this chapter may tell are here; the
    /// rest of the hour (and the reveal) is beyond the quarter.
    /// </summary>
    public static class LastHour
    {
        public enum Hour { Any, Day, Night }

        public sealed class Place
        {
            public string Id;
            /// <summary>Where on the street (world x, metres) the scrap lies.</summary>
            public float X;
            /// <summary>When the scrap can be seen: the forge's is a pale corner only the lantern light picks out.</summary>
            public Hour When;
            /// <summary>How the scrap looks where it lies, before it is read.</summary>
            public string Lies;
            /// <summary>How it lies after dark, where it can be found at any hour (null: the same words; a night-only place's
            /// words are already the night's).</summary>
            public string LiesNight;
        }

        public sealed class Folio
        {
            /// <summary>The time Idris wrote in the corner, as he timed everything (the Margin writes "11.58").</summary>
            public string Time;
            /// <summary>Whose hand: "Idris" or "Noor".</summary>
            public string Hand;
            /// <summary>The words, with &lt;s&gt; around what the writer crossed out.</summary>
            public string Text;
            /// <summary>What Ishia and Kai say over it.</summary>
            public string Ishia, Kai;
        }

        /// <summary>Four scraps, four places; the hour they show at is part of finding them.</summary>
        public static readonly Place[] Places =
        {
            new Place { Id = "well", X = 34.35f, When = Hour.Any, Lies = "A torn corner of a page, folded small and wedged between two stones of the well’s lip.",
                LiesNight = "Something pale between two stones of the well’s lip, the only light thing on it after dark: a torn corner of a page, folded small." },
            new Place { Id = "forge", X = 21.55f, When = Hour.Night, Lies = "With the forge banked, something pale shows in the crack of the smithy door: a folded page." },
            new Place { Id = "steps", X = 42.85f, When = Hour.Day, Lies = "Under the first tread of the dye-makers’ stair, a page gone blue at one edge from the vats." },
            new Place { Id = "scar", X = 51.20f, When = Hour.Any, Lies = "Pinned under a loose cobble where the street looks out at the Eastern Scar, a page folded in four.",
                LiesNight = "Pinned under a loose cobble where the Eastern Scar is only a darker dark, a page folded in four." },
        };

        /// <summary>Newest first: index 0 is the first folio found, whichever place it was found at.</summary>
        public static readonly Folio[] Folios =
        {
            new Folio
            {
                Time = "11.58", Hand = "Idris",
                Text = "We sealed the shutters. It is still copying.",
                Ishia = "That’s Dad’s hand. He timed everything.",
                Kai = "Two minutes to twelve. He was still writing.",
            },
            new Folio
            {
                Time = "11.40", Hand = "Idris",
                Text = "Forty sheets an hour from the high window at noon. Ninety since dark. I have stopped counting the ones I cannot see.",
                Ishia = "He was counting the smooth pages. All day.",
                Kai = "Earlier than the last one. They’re going backwards.",
            },
            new Folio
            {
                Time = "11.19", Hand = "Idris",
                Text = "N. says tell them tonight. I said after. She wrote AFTER on the back of my hand so I could not pretend I hadn’t.",
                Ishia = "Tell us what?",
                Kai = "Whatever it was, he still had it on his hand.",
            },
            new Folio
            {
                Time = "11.03", Hand = "Noor",
                Text = "<s>Tell them.</s> <s>Tell them when</s> Tell them when they can carry it.",
                Ishia = "Mum. Three tries at one line.",
                Kai = "She crossed it out twice. She kept the third.",
            },
        };

        /// <summary>What the siblings say once every folio this quarter holds has been read.</summary>
        public const string AllReadIshia = "Each one is earlier. The last one we find will be the first thing they wrote.";
        public const string AllReadKai = "Then the rest of the hour isn’t down here.";

        public static Folio ByFindOrder(int index) => index >= 0 && index < Folios.Length ? Folios[index] : null;

        public static Place PlaceById(string id)
        {
            foreach (var p in Places) if (p.Id == id) return p;
            return null;
        }

        /// <summary>Whether the scrap at a place shows at this hour (night: the night's weight past half).</summary>
        public static bool Shows(Place p, bool night) => p.When == Hour.Any || (p.When == Hour.Night) == night;
    }
}
