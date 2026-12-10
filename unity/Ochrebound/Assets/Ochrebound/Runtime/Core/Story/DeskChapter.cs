using System;
using System.Collections.Generic;

namespace Ochrebound.Core.Story
{
    /// <summary>Who a line at the Listening Desk belongs to.</summary>
    public enum Who
    {
        /// <summary>The cellar itself: what is there and what happens, in the margin's italic.</summary>
        Room,
        Ishia,
        Kai,
        /// <summary>The other page: what the Desk inks back up through the vellum.</summary>
        Desk,
        /// <summary>Idris's line, cut into the Desk's frame.</summary>
        Frame,
    }

    public sealed class DeskLine
    {
        public Who Who;
        public string Text;
        /// <summary>Typed at the Desk by one of the siblings (it goes to the other page), not said aloud.</summary>
        public bool Typed;
        public DeskLine(Who who, string text, bool typed = false) { Who = who; Text = text; Typed = typed; }
    }

    /// <summary>
    /// Chapter 1, "The Desk wakes" (docs/STORY.md): under the Presshouse, Ishia and Kai find the Listening Desk their
    /// parents built over the Seam. They write, and something on the other page answers: a tool that reads what they
    /// write, proposes changes, says where each one came from, and changes nothing until a person presses it. The first
    /// lesson is the one the whole town will need: press what you can check, strike what you can't. Then, with their first
    /// Proof-Seal, they ask it about the page in Noor's hand, and it tells them honestly what it cannot know.
    /// Every line is short (docs/STORY.md tone guardrails: no speeches; humour from character).
    /// </summary>
    public static class DeskChapter
    {
        /// <summary>The Desk's rituals, the same in every lesson (DeskLessons uses them too).</summary>
        public const string Offers = "Here is what I would change. Nothing changes until you press it.";
        public const string RollBackPressed = "The roll turns back, and the page comes up again with only what was pressed.";
        public const string RollBackAll = "The roll turns back, and the page comes up again with everything that was pressed.";

        public static readonly DeskLine[] Arrival =
        {
            new DeskLine(Who.Room, "Under the press, a hatch. Under the hatch, eleven steps down and the smell of paper-dust."),
            new DeskLine(Who.Room, "A desk of brass and vellum fills the cellar. Comma is asleep on its roll of vellum, which is warm."),
            new DeskLine(Who.Ishia, "Comma. Off. That isn’t yours."),
            new DeskLine(Who.Kai, "There’s writing on the frame."),
            new DeskLine(Who.Frame, "If it answers, ask it why. Then check. I.S."),
            new DeskLine(Who.Kai, "Dad’s hand."),
            new DeskLine(Who.Ishia, "Then it’s his desk. And it answers."),
        };

        public static readonly DeskLine[] Greeting =
        {
            new DeskLine(Who.Ishia, "Hello?", typed: true),
            new DeskLine(Who.Room, "The roll turns by itself. Ink comes up through the vellum, one line at a time."),
            new DeskLine(Who.Desk, "Hello. Nobody has written from your side for a long time."),
            new DeskLine(Who.Kai, "Who are you?", typed: true),
            new DeskLine(Who.Desk, "A tool on the other page. I read what you write here, and I can suggest changes to it."),
            new DeskLine(Who.Desk, "I change nothing myself. I show you what I would change and why, and I wait until you say yes."),
            new DeskLine(Who.Desk, "I can be wrong. When I am only guessing, I will tell you, if you ask."),
            new DeskLine(Who.Kai, "It says it can be wrong."),
            new DeskLine(Who.Ishia, "Nothing from the Copyhouse ever said that."),
        };

        public static readonly DeskLine[] Handover =
        {
            new DeskLine(Who.Kai, "Give it something we can check. My tally of the bridge."),
            new DeskLine(Who.Room, "Kai feeds in his copy of Hesper’s chalk marks: forty planks of the Shared Bridge, tapped and ticked."),
            new DeskLine(Who.Kai, "Check my total.", typed: true),
            new DeskLine(Who.Desk, Offers),
        };

        /// <summary>Kai's tally, and what the Desk proposes for it. Sixteen and twenty-three are thirty-nine: the total is
        /// wrong (needed); plank 17's cross is turned into a tick because the others are ticked (smooth: a guess from a
        /// pattern, with nothing under it); a dash is written out (harmless: a habit, not a fact).</summary>
        public static readonly Proposal Tally = new Proposal
        {
            Title = "Planks of the Shared Bridge, after Hesper’s chalk (Kai’s copy)",
            Page = new[]
            {
                "Planks 1-16: ticked. Ring true.",
                "Plank 17: crossed. Cracked, keep off.",
                "Planks 18-40: ticked. Ring true.",
                "Ringing true: 40",
            },
            Changes = new[]
            {
                new Proposal.Change
                {
                    Id = "tidy", Kind = Proposal.Kind.Harmless,
                    Before = "Planks 1-16: ticked. Ring true.", After = "Planks 1 to 16: ticked. Ring true.",
                    Why = "Written out in words, a dash can’t be misread as a minus.",
                    From = "A habit of mine, not a fact about the bridge. Take it or leave it.",
                },
                new Proposal.Change
                {
                    Id = "plank17", Kind = Proposal.Kind.Smooth,
                    Before = "Plank 17: crossed. Cracked, keep off.", After = "Plank 17: ticked. Rings true.",
                    Why = "Every other plank on the page rings true, so 17 most likely does as well.",
                    From = "Nothing you wrote. A guess from the pattern of the others. Hesper’s chalk would know; I don’t.",
                },
                new Proposal.Change
                {
                    Id = "total", Kind = Proposal.Kind.Needed,
                    Before = "Ringing true: 40", After = "Ringing true: 39",
                    Why = "Sixteen and twenty-three make thirty-nine. Plank 17 is crossed, so it does not count.",
                    From = "Your own page, the three lines above it. Count them.",
                },
            },
        };

        /// <summary>How to read a proposal, said once beside the first one.</summary>
        public const string ReviewHint = "Ask where each change comes from. Press what you can check. Strike what you can’t.";

        public static readonly DeskLine[] PageTrue =
        {
            new DeskLine(Who.Room, RollBackPressed),
            new DeskLine(Who.Kai, "Thirty-nine. I forgot to take seventeen off."),
            new DeskLine(Who.Ishia, "And seventeen is still cracked, because nobody checked it out of being cracked."),
            new DeskLine(Who.Desk, "Then the page is yours, and true as far as either of us can check. That is all I can ever give you."),
        };

        public static readonly DeskLine[] PageFalse =
        {
            new DeskLine(Who.Room, RollBackAll),
            new DeskLine(Who.Kai, "Plank 17 rings true, it says. Hesper chalked a cross on it."),
            new DeskLine(Who.Ishia, "It guessed, and we wrote the guess down as if somebody had checked it."),
            new DeskLine(Who.Desk, "You pressed it, so I made it. Ask me where a change comes from before you press it. Shall we read it again?"),
        };

        public static readonly DeskLine[] PageKeptMistake =
        {
            new DeskLine(Who.Room, RollBackPressed),
            new DeskLine(Who.Kai, "Forty. Still forty. I can count sixteen and twenty-three."),
            new DeskLine(Who.Ishia, "It was right about that one, and we struck it out."),
            new DeskLine(Who.Desk, "Striking a change is always allowed. That one was on your own page to check. Shall we read it again?"),
        };

        /// <summary>The Proof-Seal: what the press says (letter-spaced capitals are drawn from this at run time).</summary>
        public const string SealTitle = "Proof-Seal · The First Pillar, I";
        public const string SealLine = "Pressed when a page came back true, and the two of them could say why.";

        public static readonly DeskLine[] Sealed =
        {
            new DeskLine(Who.Room, "Kai counts the ticks once more with his finger. Thirty-nine."),
            new DeskLine(Who.Ishia, "Mum would have pressed one here."),
            new DeskLine(Who.Kai, "So we did."),
        };

        /// <summary>The page with no original, as it lies by the Walled-Up Arch (the prologue's last page).</summary>
        public static readonly string[] OrphanPage = { "The thread holds. Keep writing.", "<s>We were wrong about the machine.</s>" };

        public static readonly DeskLine[] Orphan =
        {
            new DeskLine(Who.Ishia, "A page came down today in our mother’s hand. Is it hers?", typed: true),
            new DeskLine(Who.Desk, "I can’t see hands. Only writing crosses between us."),
            new DeskLine(Who.Desk, "Write me what it says, and I will tell you what I can check and what I can’t."),
            new DeskLine(Who.Ishia, "The thread holds. Keep writing. And a crossed-out line: we were wrong about the machine.", typed: true),
            new DeskLine(Who.Desk, "From here I can check none of it. You told me copies never keep crossings-out. If that is true, someone made sure that line came through."),
            new DeskLine(Who.Kai, "Someone. Not her."),
            new DeskLine(Who.Ishia, "Someone who knew we would check."),
            new DeskLine(Who.Desk, "Keep writing. I can only answer while somebody on your side does."),
            new DeskLine(Who.Room, "Comma climbs back onto the roll, which is warm again. Kai looks at the frame for a long time."),
            new DeskLine(Who.Kai, "Dad’s pages. There’ll be more of them, somewhere in the quarter."),
        };

        /// <summary>Down the hatch again once the chapter is done.</summary>
        public static readonly DeskLine[] Revisit =
        {
            new DeskLine(Who.Room, "The Desk is quiet. The roll is still warm where Comma slept."),
            new DeskLine(Who.Desk, "Still here. Write whenever you need to."),
            new DeskLine(Who.Kai, "It’s still listening."),
        };
    }

    /// <summary>
    /// One visit to the Listening Desk, as a line of beats: arrival, greeting, the handover, the proposal read (as often as
    /// it takes), the page's answer, the seal, the page in Noor's hand. Engine-free: the Desk's page in the game only shows
    /// <see cref="Current"/>, calls <see cref="Next"/>, drives <see cref="Review"/> and presses <see cref="PressSeal"/>.
    /// A visit picks up where the story stands, so leaving halfway never loses the seal or repeats it.
    /// </summary>
    public sealed class DeskSession
    {
        public enum Phase { Arrival, Greeting, Handover, Review, Answer, Seal, Sealed, Orphan, Revisit, End }

        public Phase Now { get; private set; }
        /// <summary>The lesson this visit reads; on a quiet revisit, the last one done.</summary>
        public DeskLesson Lesson { get; }
        /// <summary>The proposal being read (null for a page to trace).</summary>
        public Review Review { get; }
        /// <summary>The page being traced line by line (Chapter 5; null for a proposal).</summary>
        public Trace Trace { get; }
        /// <summary>The verdict of the last reading (Open until one is submitted).</summary>
        public Review.Outcome LastVerdict { get; private set; } = Review.Outcome.Open;
        /// <summary>True once the seal has been pressed on this visit (the game records it and the beat).</summary>
        public bool SealPressed { get; private set; }
        /// <summary>Beats this visit has reached, in order, for the game to record (each is recorded once by the ledger).</summary>
        public readonly List<string> Reached = new List<string>();

        DeskLine[] lines;
        int index;

        /// <summary>Begin a visit where the story stands: a first visit from the arrival; after the seal, at the page in
        /// Noor's hand; after the chapter, the quiet revisit.</summary>
        public DeskSession(StoryLedger story)
        {
            var lesson = DeskLessons.Current(story);
            if (lesson == null)
            {
                // nothing brought down to read: the quiet revisit (the last chapter done stays on the vellum)
                Lesson = DeskLessons.LastClosed(story) ?? DeskLessons.One;
                Review = Lesson.Proposal != null ? new Review(Lesson.Proposal) : null;
                Trace = Lesson.Provenance != null ? new Trace(Lesson.Provenance) : null;
                Enter(Phase.Revisit);
                return;
            }
            Lesson = lesson;
            Review = lesson.Proposal != null ? new Review(lesson.Proposal) : null;
            Trace = lesson.Provenance != null ? new Trace(lesson.Provenance) : null;
            if (story != null && story.Has(lesson.Done)) Enter(Phase.Orphan);
            // back down after leaving mid-lesson: the page is fed in again straight away
            else if (story != null && story.Has(lesson.Begun)) Enter(Phase.Handover);
            else Enter(Phase.Arrival);
        }

        public DeskLine Current => lines != null && index >= 0 && index < lines.Length ? lines[index] : null;
        /// <summary>Lines of the current phase so far (the page shows them as a growing column).</summary>
        public IEnumerable<DeskLine> SoFar() { if (lines == null) yield break; for (int i = 0; i <= index && i < lines.Length; i++) yield return lines[i]; }
        public int LineIndex => index;

        void Enter(Phase p)
        {
            Now = p;
            index = 0;
            var l = Lesson;
            lines = p switch
            {
                Phase.Arrival => l.Arrival,
                Phase.Greeting => l.Greeting,
                Phase.Handover => l.Handover,
                Phase.Answer => LastVerdict == Review.Outcome.True ? l.PageTrue
                              : Trace != null ? WithMiss(l.PageFalse, l.Provenance.Lines[Trace.Culprit()].Miss)
                              : LastVerdict == Review.Outcome.WroteSomethingFalse ? l.PageFalse : l.PageKeptMistake,
                Phase.Sealed => l.Sealed,
                Phase.Orphan => l.Coda,
                Phase.Revisit => DeskChapter.Revisit,
                _ => null,
            };
            if (p == Phase.Arrival) Reach(l.Begun);
            // a phase with nothing to say (Chapters 2 and 3 need no greeting) goes straight on
            if (lines != null && lines.Length == 0 && p != Phase.Review && p != Phase.Seal && p != Phase.End) { lines = null; Next(); }
        }

        void Reach(string beat) { if (!Reached.Contains(beat)) Reached.Add(beat); }

        /// <summary>A traced page's answer when a margin note is wrong: the page's first line, then what one of the
        /// siblings says about the first wrong note, then the rest.</summary>
        static DeskLine[] WithMiss(DeskLine[] template, DeskLine miss)
        {
            var r = new DeskLine[template.Length + 1];
            r[0] = template[0]; r[1] = miss;
            for (int i = 1; i < template.Length; i++) r[i + 1] = template[i];
            return r;
        }

        /// <summary>Move on one line; at the end of a phase, on to the next phase. Returns false while a reading or the
        /// seal is waiting for the player (nothing moves on by itself there), and at the end.</summary>
        public bool Next()
        {
            if (Now == Phase.Review || Now == Phase.Seal || Now == Phase.End) return false;
            if (lines != null && index < lines.Length - 1) { index++; return true; }
            switch (Now)
            {
                case Phase.Arrival: Enter(Phase.Greeting); return true;
                case Phase.Greeting: Enter(Phase.Handover); return true;
                case Phase.Handover: Enter(Phase.Review); return true;
                case Phase.Answer:
                    if (LastVerdict == Review.Outcome.True) Enter(Phase.Seal);
                    else { if (Trace != null) Trace.Again(); else Review.Again(); Enter(Phase.Review); }
                    return true;
                case Phase.Sealed: Enter(Phase.Orphan); return true;
                case Phase.Orphan: Reach(Lesson.Closed); Enter(Phase.End); return true;
                case Phase.Revisit: Enter(Phase.End); return true;
            }
            return false;
        }

        /// <summary>Hand the read proposal back once every change is decided (a traced page once every line has its
        /// source); the page's answer follows.</summary>
        public bool Submit()
        {
            if (Now != Phase.Review) return false;
            if (Trace != null) { if (!Trace.AllTraced) return false; LastVerdict = Trace.Verdict(); }
            else { if (!Review.AllDecided) return false; LastVerdict = Review.Verdict(); }
            Enter(Phase.Answer);
            return true;
        }

        /// <summary>Press the Proof-Seal (only once the page came back true).</summary>
        public bool PressSeal()
        {
            if (Now != Phase.Seal) return false;
            SealPressed = true;
            Reach(Lesson.Done);
            Enter(Phase.Sealed);
            return true;
        }
    }
}
