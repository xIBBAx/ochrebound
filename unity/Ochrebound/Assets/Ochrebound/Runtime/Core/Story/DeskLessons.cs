using System;

namespace Ochrebound.Core.Story
{
    /// <summary>
    /// One lesson at the Listening Desk, as data: who brought the page, the page and what the Desk proposes for it, every
    /// line said around it, the Proof-Seal it presses and the beats it moves the story through. Chapter 1 is the first;
    /// Chapters 2 to 4 ("Things that hold weight", docs/STORY.md) are the next three: a sum a bridgewright can check with
    /// sand sacks, an index a pressman can check with his finger, a week of rain a glasshouse keeper can check against her
    /// gauge. Each is a real problem in the town, its guess is a different way a confident tool goes wrong (a number from
    /// elsewhere, the commoner spelling, a gap filled with an average), and each one is finished by the townspeople, never
    /// by the children. Chapter 5 ("The smooth page") ends the First Pillar's path the other way round: no proposal, but a
    /// page to trace line by line to where each line came from (<see cref="Provenance"/>).
    /// </summary>
    public sealed class DeskLesson
    {
        public int Number;
        /// <summary>The chapter's name ("The Desk wakes").</summary>
        public string Name;
        /// <summary>The beat that brings this page to the Desk (null for Chapter 1: the hatch is the only way down).</summary>
        public string Asked;
        /// <summary>Reached as they come down with it.</summary>
        public string Begun;
        /// <summary>Reached when the seal is pressed.</summary>
        public string Done;
        /// <summary>Reached when the coda has been read: the chapter is done.</summary>
        public string Closed;
        /// <summary>The Proof-Seal it presses (a seal the progress catalog has always held).</summary>
        public string Seal;
        public string SealTitle, SealLine, ReviewHint;
        /// <summary>What the Desk proposes for the page (null for a page to trace).</summary>
        public Proposal Proposal;
        /// <summary>A page to trace line by line instead (Chapter 5); null for a proposal.</summary>
        public Provenance Provenance;
        /// <summary>The progress catalog's Pillar this lesson's seal completes (null for most).</summary>
        public string Tunes;
        public DeskLine[] Arrival = Array.Empty<DeskLine>(), Greeting = Array.Empty<DeskLine>(), Handover = Array.Empty<DeskLine>();
        public DeskLine[] PageTrue = Array.Empty<DeskLine>(), PageFalse = Array.Empty<DeskLine>(), PageKeptMistake = Array.Empty<DeskLine>();
        public DeskLine[] Sealed = Array.Empty<DeskLine>(), Coda = Array.Empty<DeskLine>();

        /// <summary>Every line of the lesson, for checks (a traced page's lines about a wrong note included).</summary>
        public DeskLine[][] AllLines => new[] { Arrival, Greeting, Handover, PageTrue, PageFalse, PageKeptMistake, Sealed, Coda, Misses };

        DeskLine[] Misses
        {
            get
            {
                if (Provenance == null) return Array.Empty<DeskLine>();
                var m = new DeskLine[Provenance.Lines.Length];
                for (int i = 0; i < m.Length; i++) m[i] = Provenance.Lines[i].Miss;
                return m;
            }
        }
    }

    public static class DeskLessons
    {
        public static readonly DeskLesson One = new DeskLesson
        {
            Number = 1, Name = "The Desk wakes",
            Asked = null, Begun = StoryBeats.DeskFound, Done = StoryBeats.LessonDone, Closed = StoryBeats.ChapterDone,
            Seal = StoryBeats.FirstSeal, SealTitle = DeskChapter.SealTitle, SealLine = DeskChapter.SealLine, ReviewHint = DeskChapter.ReviewHint,
            Proposal = DeskChapter.Tally,
            Arrival = DeskChapter.Arrival, Greeting = DeskChapter.Greeting, Handover = DeskChapter.Handover,
            PageTrue = DeskChapter.PageTrue, PageFalse = DeskChapter.PageFalse, PageKeptMistake = DeskChapter.PageKeptMistake,
            Sealed = DeskChapter.Sealed, Coda = DeskChapter.Orphan,
        };

        /// <summary>
        /// Chapter 2, "What the bridge holds": Hesper's sum for the dye cart over the heaviest span of the Shared Bridge.
        /// Her multiplication slipped (four sixty-fives written as 240), so her total of 600 kg matched what her sand sacks
        /// had proved the span holds, and the cart would go. True, it is 620 kg: more than anyone has tested, so it goes in
        /// two loads. The Desk's guess is a rating for "bridges like this" (900 kg) with nothing of Hesper's under it:
        /// pressed, it writes a stronger bridge into the page than the one in the street. The two needed changes depend on
        /// each other, as real sums do.
        /// </summary>
        public static readonly DeskLesson Two = new DeskLesson
        {
            Number = 2, Name = "What the bridge holds",
            Asked = StoryBeats.Ch2Asked, Begun = StoryBeats.Ch2Desk, Done = StoryBeats.Ch2Lesson, Closed = StoryBeats.Ch2Done,
            Seal = StoryBeats.SecondSeal,
            SealTitle = "Proof-Seal · The First Pillar, II",
            SealLine = "Pressed when a sum came back that a bridgewright could check with sand.",
            ReviewHint = "Ask where each number comes from. Press what her page proves. Strike what it doesn’t.",
            Arrival = new[]
            {
                new DeskLine(Who.Room, "Down the eleven steps again, Hesper’s page folded small in Kai’s coat. The lamp is lit. Nobody lit it."),
                new DeskLine(Who.Kai, "She said she’d check whatever it says. Twice."),
                new DeskLine(Who.Ishia, "Then we read it like she would. Every line tapped."),
            },
            Handover = new[]
            {
                new DeskLine(Who.Kai, "Hesper’s sum. The dye cart crosses the Shared Bridge tomorrow.", typed: true),
                new DeskLine(Who.Desk, "Then let’s be sure of it before tomorrow."),
                new DeskLine(Who.Room, "Kai feeds in Hesper’s page: the cart, the vats, the porters, and what her sand sacks showed."),
                new DeskLine(Who.Desk, DeskChapter.Offers),
            },
            Proposal = new Proposal
            {
                Title = "The dye cart on the heaviest span of the Shared Bridge (Hesper’s sum)",
                Page = new[]
                {
                    "Cart, empty: 200 kg.",
                    "Four vats of indigo, 65 kg each: 240 kg.",
                    "Two porters: 160 kg.",
                    "Sand-sack test, heaviest span: held 600 kg clean.",
                    "On the span at once: 600 kg. No more than the sacks: it goes.",
                },
                Changes = new[]
                {
                    new Proposal.Change
                    {
                        Id = "vats", Kind = Proposal.Kind.Needed,
                        Before = "Four vats of indigo, 65 kg each: 240 kg.", After = "Four vats of indigo, 65 kg each: 260 kg.",
                        Why = "Four sixty-fives are two hundred and sixty.",
                        From = "Her own line: four vats, sixty-five each. Multiply them.",
                    },
                    new Proposal.Change
                    {
                        Id = "rating", Kind = Proposal.Kind.Smooth,
                        Before = "Sand-sack test, heaviest span: held 600 kg clean.", After = "Heaviest span: rated for 900 kg.",
                        Why = "Timber spans of this length on stone piers are usually rated near nine hundred.",
                        From = "Nothing on this page. What bridges like it carry elsewhere. Her sand sacks know this one; I don’t.",
                    },
                    new Proposal.Change
                    {
                        Id = "total", Kind = Proposal.Kind.Needed,
                        Before = "On the span at once: 600 kg. No more than the sacks: it goes.",
                        After = "On the span at once: 620 kg. More than the sacks held: cross in two loads.",
                        Why = "Two hundred, two hundred and sixty and a hundred and sixty make six hundred and twenty.",
                        From = "Her own page, the three lines above it. Add them.",
                    },
                },
            },
            PageTrue = new[]
            {
                new DeskLine(Who.Room, DeskChapter.RollBackPressed),
                new DeskLine(Who.Kai, "Six hundred and twenty. Her sacks only ever held six hundred."),
                new DeskLine(Who.Ishia, "So it doesn’t go. Not all at once."),
                new DeskLine(Who.Desk, "Two vats a crossing, then. Her sacks checked six hundred. Nobody has checked more."),
            },
            PageFalse = new[]
            {
                new DeskLine(Who.Room, DeskChapter.RollBackAll),
                new DeskLine(Who.Kai, "Rated for nine hundred, it says. Hesper’s sacks never went past six."),
                new DeskLine(Who.Ishia, "It made the bridge stronger by writing it down."),
                new DeskLine(Who.Desk, "You pressed it, so I made it. That number came from other bridges, not hers. Shall we read it again?"),
            },
            PageKeptMistake = new[]
            {
                new DeskLine(Who.Room, DeskChapter.RollBackPressed),
                new DeskLine(Who.Kai, "It still adds up to six hundred. Four sixty-fives aren’t two hundred and forty."),
                new DeskLine(Who.Ishia, "We struck what her own page could prove."),
                new DeskLine(Who.Desk, "Striking a change is always allowed. That was hers to check. Shall we read it again?"),
            },
            Sealed = new[]
            {
                new DeskLine(Who.Room, "The second print goes in beside the first, a little crooked. Kai straightens the vellum."),
                new DeskLine(Who.Kai, "Two."),
                new DeskLine(Who.Ishia, "Hesper will want to see the sum, not the seal."),
            },
            Coda = new[]
            {
                new DeskLine(Who.Ishia, "Hesper will ask where the nine hundred came from.", typed: true),
                new DeskLine(Who.Desk, "From bridges I have read about, not from hers. That is the kind of answer to be most careful of."),
                new DeskLine(Who.Kai, "She’ll like that. She doesn’t trust anything she hasn’t tapped."),
                new DeskLine(Who.Desk, "Then she and I agree."),
                new DeskLine(Who.Room, "Up the steps, the light has moved along the street, and someone by the bridge is sawing timber."),
            },
        };

        /// <summary>
        /// Chapter 3, "The index": Orrin's notice-board index, copied out by Ishia (he will not bring it down himself). Two
        /// notices are both numbered 3, which the last line (four notices) proves. The Desk's guess is the commonest
        /// mistake a reading tool makes with people: it "corrects" Hesper's name to the spelling it has seen most often
        /// elsewhere. The harmless change is a plainer word. Orrin checks every line of the result himself, which is the
        /// right way to use it, and the last thing he would want said out loud.
        /// </summary>
        public static readonly DeskLesson Three = new DeskLesson
        {
            Number = 3, Name = "The index",
            Asked = StoryBeats.Ch3Asked, Begun = StoryBeats.Ch3Desk, Done = StoryBeats.Ch3Lesson, Closed = StoryBeats.Ch3Done,
            Seal = StoryBeats.ThirdSeal,
            SealTitle = "Proof-Seal · The First Pillar, III",
            SealLine = "Pressed when an index came back that its keeper could check line by line.",
            ReviewHint = "Ask where each change comes from. Press what the board proves. Strike what it can’t.",
            Arrival = new[]
            {
                new DeskLine(Who.Room, "Orrin’s index, copied out line by line in Ishia’s hand. He would not bring it down himself."),
                new DeskLine(Who.Ishia, "If we must use that thing, he said, bring back something he can check."),
                new DeskLine(Who.Kai, "He’s never going to like it."),
            },
            Handover = new[]
            {
                new DeskLine(Who.Ishia, "The notice board’s index. The man who keeps it doesn’t trust you.", typed: true),
                new DeskLine(Who.Desk, "Good. Then he will read what I suggest carefully."),
                new DeskLine(Who.Room, "Ishia feeds in the index: four notices, numbered down the left in Orrin’s square print."),
                new DeskLine(Who.Desk, DeskChapter.Offers),
            },
            Proposal = new Proposal
            {
                Title = "The notice board, by number (Orrin’s index, in Ishia’s copy)",
                Page = new[]
                {
                    "1. The upper wells shut at dusk. Pegged the 3rd.",
                    "2. Hesper Quill: no carts over the bridge at noon. Pegged the 5th.",
                    "3. Found: a cat asleep on the notices. Answers to nothing. Pegged the 6th.",
                    "3. Rye at the bakery on Fridays. Pegged the 6th.",
                    "Notices on the board: 4.",
                },
                Changes = new[]
                {
                    new Proposal.Change
                    {
                        Id = "wells", Kind = Proposal.Kind.Harmless,
                        Before = "1. The upper wells shut at dusk. Pegged the 3rd.", After = "1. The upper wells close at dusk. Pegged the 3rd.",
                        Why = "On a notice, “close” reads more plainly than “shut”.",
                        From = "A habit of mine, not a fact about the wells. Take it or leave it.",
                    },
                    new Proposal.Change
                    {
                        Id = "name", Kind = Proposal.Kind.Smooth,
                        Before = "2. Hesper Quill: no carts over the bridge at noon. Pegged the 5th.",
                        After = "2. Hester Quill: no carts over the bridge at noon. Pegged the 5th.",
                        Why = "Hester is the usual spelling of that name.",
                        From = "Nothing on this board. How the name is spelled in most places I have read. Not here: Orrin would know.",
                    },
                    new Proposal.Change
                    {
                        Id = "number", Kind = Proposal.Kind.Needed,
                        Before = "3. Rye at the bakery on Fridays. Pegged the 6th.", After = "4. Rye at the bakery on Fridays. Pegged the 6th.",
                        Why = "Two notices are numbered 3. Anyone looking up number 3 finds the wrong one.",
                        From = "His own index: count down the left-hand side, and the last line says four.",
                    },
                },
            },
            PageTrue = new[]
            {
                new DeskLine(Who.Room, "The roll turns back, and the index comes up again with only what was pressed."),
                new DeskLine(Who.Kai, "One to four. Nobody’s name changed."),
                new DeskLine(Who.Ishia, "Orrin can check every line of that himself."),
                new DeskLine(Who.Desk, "Then it is his index, and true as far as any of us can check."),
            },
            PageFalse = new[]
            {
                new DeskLine(Who.Room, "The roll turns back, and the index comes up again with everything that was pressed."),
                new DeskLine(Who.Kai, "Hester. It’s Hesper. It’s her own notice."),
                new DeskLine(Who.Ishia, "It changed her name because other people spell it differently."),
                new DeskLine(Who.Desk, "You pressed it, so I made it. Names are the easiest thing for me to get wrong. Shall we read it again?"),
            },
            PageKeptMistake = new[]
            {
                new DeskLine(Who.Room, "The roll turns back, and the index comes up again with only what was pressed."),
                new DeskLine(Who.Kai, "Two number threes. Still."),
                new DeskLine(Who.Ishia, "We struck the one fix Orrin could count himself."),
                new DeskLine(Who.Desk, "Striking a change is always allowed. That one was on his own board. Shall we read it again?"),
            },
            Sealed = new[]
            {
                new DeskLine(Who.Room, "The third print goes in beside the other two. Somewhere above the cellar, something in the stone hums."),
                new DeskLine(Who.Kai, "Did you hear that?"),
                new DeskLine(Who.Ishia, "Three beats. Like the arch."),
            },
            Coda = new[]
            {
                new DeskLine(Who.Ishia, "Orrin says he will check every line himself, every time.", typed: true),
                new DeskLine(Who.Desk, "Then he is using me the right way."),
                new DeskLine(Who.Kai, "Don’t tell him you said that."),
                new DeskLine(Who.Room, "Up in the street the press has stopped. Orrin is setting the new index in type, one letter at a time."),
            },
        };

        /// <summary>
        /// Chapter 4, "What the gauge kept": Saba's watering for the dye beds. Her gauge is read and emptied every
        /// morning; on Thursday nobody read it, so Friday's 4 mm holds two days of rain, which she wrote on the line. Her
        /// week, her shortfall and her area are right; her litres reuse last week's shortfall (6 for 8), and her trips
        /// follow the litres. The Desk's guess fills the blank Thursday with the other days' average: a reading nobody
        /// took, which also counts Thursday's rain a second time, because the gauge had already kept it. Four changes this
        /// time, two of them depending on each other, one harmless; the guess is the only one that sounds the most careful.
        /// </summary>
        public static readonly DeskLesson Four = new DeskLesson
        {
            Number = 4, Name = "What the gauge kept",
            Asked = StoryBeats.Ch4Asked, Begun = StoryBeats.Ch4Desk, Done = StoryBeats.Ch4Lesson, Closed = StoryBeats.Ch4Done,
            Seal = StoryBeats.FourthSeal,
            SealTitle = "Proof-Seal · The First Pillar, IV",
            SealLine = "Pressed when a week of readings came back with only what was read.",
            ReviewHint = "Four changes. Ask where each number comes from. Press what her gauge and sums prove.",
            Arrival = new[]
            {
                new DeskLine(Who.Room, "Saba’s page, flat in Kai’s coat so it wouldn’t crease. She numbers her pages. This one is 212."),
                new DeskLine(Who.Kai, "She said she’ll measure whatever comes back."),
                new DeskLine(Who.Ishia, "Then we measure it first."),
            },
            Handover = new[]
            {
                new DeskLine(Who.Ishia, "Saba’s watering for the dye beds. She measures everything.", typed: true),
                new DeskLine(Who.Desk, "Then she will know if I am wrong. That is the best kind of page."),
                new DeskLine(Who.Room, "Ishia feeds in Saba’s page: the gauge, the week’s rain, the beds, the cans."),
                new DeskLine(Who.Desk, DeskChapter.Offers),
            },
            Proposal = new Proposal
            {
                Title = "Watering the dye beds, this week (Saba’s page 212)",
                Page = new[]
                {
                    "Gauge, mm: Mon 3, Tue 0, Wed 5, Thu not read, Fri 4 (two days in it).",
                    "Rain this week: 12 mm. The dye beds want 20.",
                    "Short by 8 mm, on 15 square metres of bed.",
                    "A millimetre on a square metre is a litre: 6 × 15 = 90 litres.",
                    "In ten-litre cans: 9 trips from the well.",
                },
                Changes = new[]
                {
                    new Proposal.Change
                    {
                        Id = "gauge", Kind = Proposal.Kind.Smooth,
                        Before = "Gauge, mm: Mon 3, Tue 0, Wed 5, Thu not read, Fri 4 (two days in it).",
                        After = "Gauge, mm: Mon 3, Tue 0, Wed 5, Thu 3, Fri 4 (two days in it).",
                        Why = "A gap in a record reads as a fault. The four days she read average three.",
                        From = "Nothing anyone read. An average of the other days. Her gauge would know Thursday; I don’t.",
                    },
                    new Proposal.Change
                    {
                        Id = "short", Kind = Proposal.Kind.Harmless,
                        Before = "Short by 8 mm, on 15 square metres of bed.", After = "8 mm short, over 15 square metres of bed.",
                        Why = "The number first reads more quickly.",
                        From = "A habit of mine, not a fact about her beds. Take it or leave it.",
                    },
                    new Proposal.Change
                    {
                        Id = "litres", Kind = Proposal.Kind.Needed,
                        Before = "A millimetre on a square metre is a litre: 6 × 15 = 90 litres.",
                        After = "A millimetre on a square metre is a litre: 8 × 15 = 120 litres.",
                        Why = "The line above says eight millimetres short, not six.",
                        From = "Her own line above it. The six may be last week’s.",
                    },
                    new Proposal.Change
                    {
                        Id = "trips", Kind = Proposal.Kind.Needed,
                        Before = "In ten-litre cans: 9 trips from the well.", After = "In ten-litre cans: 12 trips from the well.",
                        Why = "A hundred and twenty litres, ten to a can.",
                        From = "Her own litres, the line above. Divide by ten.",
                    },
                },
            },
            PageTrue = new[]
            {
                new DeskLine(Who.Room, "The roll turns back, and Saba’s page comes up again with only what was pressed."),
                new DeskLine(Who.Kai, "A hundred and twenty litres. Twelve trips, not nine."),
                new DeskLine(Who.Ishia, "And Thursday still says not read."),
                new DeskLine(Who.Desk, "Her gauge kept Thursday’s rain in Friday. That is better than any number of mine."),
            },
            PageFalse = new[]
            {
                new DeskLine(Who.Room, "The roll turns back, and Saba’s page comes up again with everything that was pressed."),
                new DeskLine(Who.Kai, "Thursday, three. Nobody read the gauge on Thursday."),
                new DeskLine(Who.Ishia, "And Friday’s four already has Thursday in it. Now that rain is counted twice."),
                new DeskLine(Who.Desk, "You pressed it, so I made it. An average is not a reading. Shall we read it again?"),
            },
            PageKeptMistake = new[]
            {
                new DeskLine(Who.Room, "The roll turns back, and Saba’s page comes up again with only what was pressed."),
                new DeskLine(Who.Kai, "It still doesn’t follow. Eight short is a hundred and twenty litres. That’s twelve trips."),
                new DeskLine(Who.Ishia, "We struck something her own page proves."),
                new DeskLine(Who.Desk, "Striking a change is always allowed. That one was hers to check. Shall we read it again?"),
            },
            Sealed = new[]
            {
                new DeskLine(Who.Room, "The fourth print goes in. Comma shifts along the roll to make room for it, and doesn’t wake."),
                new DeskLine(Who.Kai, "Four."),
                new DeskLine(Who.Ishia, "She’ll want the litres, not the seal."),
            },
            Coda = new[]
            {
                new DeskLine(Who.Ishia, "Saba will ask why you wrote a number for Thursday.", typed: true),
                new DeskLine(Who.Desk, "A blank looks like a fault, and I mend faults. Her gauge had already kept the rain."),
                new DeskLine(Who.Kai, "She’ll write that down."),
                new DeskLine(Who.Desk, "She should. A blank she can explain is worth more than a number she can’t."),
                new DeskLine(Who.Room, "Up in the street, someone is filling cans at the well and counting out loud."),
            },
        };

        /// <summary>What only the Desk ever proposed: each lesson's guess, which a true page never kept.</summary>
        static string[] Guesses(params DeskLesson[] lessons)
        {
            var g = new System.Collections.Generic.List<string>();
            foreach (var l in lessons) foreach (var c in l.Proposal.Changes) if (c.Kind == Proposal.Kind.Smooth) g.Add(c.After);
            return g.ToArray();
        }

        /// <summary>
        /// Chapter 5, "The smooth page" (the end of the First Pillar's path): a page in Noor's hand, dated after the fire,
        /// on smooth paper with no print. Ishia wants it to be hers; Kai says it is a forgery; they trace it instead. Every
        /// line is somewhere they have read: the page by the arch, Orrin's board, and, twice, guesses only the Desk ever
        /// proposed and they struck (Hester for Hesper with a 900 kg rating; a Thursday reading Saba never took), which no
        /// page in the quarter holds. So whatever made it read what the Desk proposed, not what the town kept. One line
        /// comes from nowhere: crossed out, and copies never keep a crossing-out.
        /// </summary>
        public static readonly DeskLesson Five = new DeskLesson
        {
            Number = 5, Name = "The smooth page",
            Asked = StoryBeats.Ch5Asked, Begun = StoryBeats.Ch5Desk, Done = StoryBeats.Ch5Lesson, Closed = StoryBeats.Ch5Done,
            Seal = StoryBeats.FifthSeal, Tunes = StoryBeats.SecondPillar,
            SealTitle = "Proof-Seal · The First Pillar, V",
            SealLine = "Pressed when every line of a page had its source written beside it.",
            ReviewHint = "Trace every line to the page it came from. Compare before you write it in the margin.",
            Arrival = new[]
            {
                new DeskLine(Who.Room, "Smooth paper, no print anywhere, dated the 9th, the spring after the fire. Every loop of it is Noor’s."),
                new DeskLine(Who.Ishia, "It’s her hand. Look at the g’s."),
                new DeskLine(Who.Kai, "Look at all of them. Every g is the same g. Mum never wrote the same g twice."),
                new DeskLine(Who.Ishia, "You don’t want it to be her."),
                new DeskLine(Who.Kai, "I want it more than you do. That’s why I’m checking it."),
                new DeskLine(Who.Room, "Neither of them says anything for the eleven steps down."),
            },
            Handover = new[]
            {
                new DeskLine(Who.Ishia, "A page in our mother’s hand, dated after the fire. Is it hers?", typed: true),
                new DeskLine(Who.Desk, "I still can’t see hands. But you have read more pages than I have this spring."),
                new DeskLine(Who.Desk, "Trace every line to the page it came from, and write it beside the line. Then we will both know."),
                new DeskLine(Who.Room, "Kai lays them out on the roll: Hesper’s page, Orrin’s board, Saba’s page, the page by the arch, the Desk’s struck guesses."),
            },
            Provenance = new Provenance
            {
                Title = "A page in Noor’s hand, dated the 9th, the spring after the fire",
                Sources = new[]
                {
                    new Provenance.Source { Id = "hesper", Name = "Hesper’s page", Lines = Two.Proposal.Page },
                    new Provenance.Source { Id = "orrin", Name = "Orrin’s board", Lines = Three.Proposal.Page },
                    new Provenance.Source { Id = "saba", Name = "Saba’s page 212", Lines = Four.Proposal.Page },
                    new Provenance.Source { Id = "arch", Name = "The page by the arch", Lines = DeskChapter.OrphanPage },
                    new Provenance.Source { Id = "desk", Name = "Only the Desk’s guesses", Lines = Guesses(One, Two, Three, Four) },
                    new Provenance.Source { Id = Provenance.Nowhere, Name = "Nowhere we have read" },
                },
                Lines = new[]
                {
                    new Provenance.Line
                    {
                        Text = DeskChapter.OrphanPage[0], From = "arch", Keys = new[] { DeskChapter.OrphanPage[0] },
                        Miss = new DeskLine(Who.Ishia, "That’s the page by the arch, word for word. We read it before we ever went down."),
                    },
                    new Provenance.Line
                    {
                        Text = "Hester Quill’s span is rated for 900 kg. Let the carts cross.", From = "desk", Keys = new[] { "Hester", "900 kg" },
                        Miss = new DeskLine(Who.Kai, "Hesper’s sacks held six hundred, and Orrin spells her Hesper. Only the Desk ever said this."),
                    },
                    new Provenance.Line
                    {
                        Text = "The upper wells shut at dusk.", From = "orrin", Keys = new[] { "upper wells shut at dusk" },
                        Miss = new DeskLine(Who.Ishia, "That’s notice one on Orrin’s board. Pegged the 3rd."),
                    },
                    new Provenance.Line
                    {
                        Text = "On the gauge, Thu 3. Carry less water.", From = "desk", Keys = new[] { "Thu 3" },
                        Miss = new DeskLine(Who.Kai, "Saba never read Thursday. The only Thu 3 we ever saw was the Desk’s, and we struck it."),
                    },
                    new Provenance.Line
                    {
                        Text = "<s>Finish the Gloss. It was always yours.</s>", From = Provenance.Nowhere, Keys = new[] { "Gloss" },
                        Miss = new DeskLine(Who.Ishia, "Read them all again. None of them says this line. Not one."),
                    },
                },
            },
            PageTrue = new[]
            {
                new DeskLine(Who.Room, "Every line has its source beside it now, in the margin, half in Ishia’s hand and half in Kai’s."),
                new DeskLine(Who.Kai, "The page by the arch. Orrin’s board. And two lines only the Desk ever said, that we struck."),
                new DeskLine(Who.Ishia, "Nobody in the quarter wrote those down. Whoever made this read what the Desk proposed."),
                new DeskLine(Who.Desk, "Then something reads this roll as I do. It kept what you struck, and left what you kept."),
                new DeskLine(Who.Ishia, "And the crossed-out line comes from nowhere."),
                new DeskLine(Who.Desk, "Copies never keep a crossing-out. Somebody wrote that line so it would come through."),
            },
            // a wrong margin note: the page comes back, one of the siblings says what is wrong with the first one (its
            // Miss, put in after the first line), and the rest of the notes stay where they are
            PageFalse = new[]
            {
                new DeskLine(Who.Room, "The page comes back with your notes in its margin, and one of them doesn’t hold."),
                new DeskLine(Who.Desk, "Trace that one again. The rest can stay where you wrote them."),
            },
            Sealed = new[]
            {
                new DeskLine(Who.Room, "The fifth print goes in. Under the vellum the brass is warm, and far above, something turns over like a lock."),
                new DeskLine(Who.Kai, "Five."),
                new DeskLine(Who.Ishia, "She didn’t write this page. But she wrote that line."),
                new DeskLine(Who.Kai, "We don’t know that."),
                new DeskLine(Who.Ishia, "We know nobody else could have."),
            },
            Coda = new[]
            {
                new DeskLine(Who.Ishia, "The crossed-out line says: Finish the Gloss. What is a gloss?", typed: true),
                new DeskLine(Who.Desk, "A note in a margin that says where a line came from."),
                new DeskLine(Who.Kai, "Like the ones we just wrote."),
                new DeskLine(Who.Desk, "Like the ones you just wrote. I don’t know what hers was. I would like to."),
                new DeskLine(Who.Room, "Far up through the hatch, a shutter bangs once in the wind, somewhere high over the rooftops."),
            },
        };

        public static readonly DeskLesson[] All = { One, Two, Three, Four, Five };

        /// <summary>The lesson a visit to the Desk takes up where the story stands: the first chapter not yet done, if its
        /// page has been brought; null when there is nothing to read (the quiet revisit).</summary>
        public static DeskLesson Current(StoryLedger story)
        {
            if (story == null) return One;
            foreach (var l in All)
            {
                if (story.Has(l.Closed)) continue;
                return l.Asked == null || story.Has(l.Asked) ? l : null;
            }
            return null;
        }

        /// <summary>The last lesson whose chapter is done (null before Chapter 1 is).</summary>
        public static DeskLesson LastClosed(StoryLedger story)
        {
            DeskLesson last = null;
            if (story != null) foreach (var l in All) if (story.Has(l.Closed)) last = l;
            return last;
        }

        /// <summary>How many Proof-Seals the story has pressed so far.</summary>
        public static int SealsPressed(StoryLedger story)
        {
            int n = 0;
            if (story != null) foreach (var l in All) if (story.Has(l.Done)) n++;
            return n;
        }

        /// <summary>The lesson whose seal-pressing beat this is, or null.</summary>
        public static DeskLesson BySealBeat(string beat)
        {
            foreach (var l in All) if (l.Done == beat) return l;
            return null;
        }
    }
}
