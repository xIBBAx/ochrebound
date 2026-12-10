using System;

namespace Ochrebound.Core.Story
{
    /// <summary>
    /// One lesson at the Listening Desk, as data: who brought the page, the page and what the Desk proposes for it, every
    /// line said around it, the Proof-Seal it presses and the beats it moves the story through. Chapter 1 is the first;
    /// Chapters 2 and 3 ("Things that hold weight", docs/STORY.md) are the next two: a sum a bridgewright can check with
    /// sand sacks, an index a pressman can check with his finger. Each is a real problem in the town, its guess is a
    /// different way a confident tool goes wrong, and each one is finished by the townspeople, never by the children.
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
        public Proposal Proposal;
        public DeskLine[] Arrival = Array.Empty<DeskLine>(), Greeting = Array.Empty<DeskLine>(), Handover = Array.Empty<DeskLine>();
        public DeskLine[] PageTrue = Array.Empty<DeskLine>(), PageFalse = Array.Empty<DeskLine>(), PageKeptMistake = Array.Empty<DeskLine>();
        public DeskLine[] Sealed = Array.Empty<DeskLine>(), Coda = Array.Empty<DeskLine>();

        /// <summary>Every line of the lesson, for checks.</summary>
        public DeskLine[][] AllLines => new[] { Arrival, Greeting, Handover, PageTrue, PageFalse, PageKeptMistake, Sealed, Coda };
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

        public static readonly DeskLesson[] All = { One, Two, Three };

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
