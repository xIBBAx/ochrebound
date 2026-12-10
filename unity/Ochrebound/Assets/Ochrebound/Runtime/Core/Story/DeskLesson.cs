using System;
using System.Collections.Generic;

namespace Ochrebound.Core.Story
{
    /// <summary>
    /// A proposal from the other page (Chapter 1, "The Desk wakes"; docs/STORY.md: the tools "explain what they are about
    /// to do, show the change, and wait for a person before acting"). The Desk never edits a page: it proposes changes,
    /// line by line, each with its reason and where that reason came from, and changes nothing until a person presses
    /// a thumbprint beside it. The player reads each change and decides:
    ///   ask    where the change comes from (the Desk always says, including when the answer is "a guess of mine");
    ///   press  a thumbprint beside it: it goes into the page;
    ///   strike it out: the line stays as it was written.
    /// The page that comes back has exactly the pressed changes and no others. The lesson is learned, and the Proof-Seal
    /// pressed, only when the page that comes back is true: every change that can be checked against the page itself is
    /// in, and the one that cannot (a confident guess with nothing under it, a smooth line) is not. Anything else is
    /// shown plainly for what it did, and the same proposal can be read again; nobody is scored, nothing is lost.
    /// </summary>
    public sealed class Proposal
    {
        public enum Kind
        {
            /// <summary>Checkable against the page itself, and right: the page is wrong without it.</summary>
            Needed,
            /// <summary>Neither right nor wrong: a tidier way to say the same thing. Pressing or striking it are both fine.</summary>
            Harmless,
            /// <summary>Confident, plausible, and with nothing under it: pressing it writes something false into the page.</summary>
            Smooth,
        }

        public sealed class Change
        {
            public string Id;
            /// <summary>The page's line as written, and as the Desk would have it.</summary>
            public string Before, After;
            /// <summary>The Desk's reason, and where that reason came from (shown only when asked).</summary>
            public string Why, From;
            public Kind Kind;
        }

        public string Title;
        /// <summary>The page as the siblings wrote it, line by line.</summary>
        public string[] Page = Array.Empty<string>();
        public Change[] Changes = Array.Empty<Change>();

        /// <summary>The page with a given set of changes pressed (each replaces its Before line exactly once).</summary>
        public string[] Apply(ICollection<string> pressed)
        {
            var lines = (string[])Page.Clone();
            foreach (var c in Changes)
            {
                if (!pressed.Contains(c.Id)) continue;
                int i = Array.IndexOf(lines, c.Before);
                if (i >= 0) lines[i] = c.After;
            }
            return lines;
        }

        /// <summary>A proposal is well made when every change replaces a line that is on the page exactly once, the
        /// changes touch different lines, it has at least one needed change and exactly one smooth one. Returns why not.</summary>
        public string Validate()
        {
            if (Changes.Length == 0) return "no changes";
            var used = new HashSet<string>();
            int needed = 0, smooth = 0;
            foreach (var c in Changes)
            {
                int n = 0; foreach (var l in Page) if (l == c.Before) n++;
                if (n != 1) return $"{c.Id}: its line is on the page {n} times";
                if (!used.Add(c.Before)) return $"{c.Id}: another change touches the same line";
                if (c.Before == c.After) return $"{c.Id}: changes nothing";
                if (string.IsNullOrEmpty(c.Why) || string.IsNullOrEmpty(c.From)) return $"{c.Id}: says neither why nor where from";
                if (c.Kind == Kind.Needed) needed++;
                if (c.Kind == Kind.Smooth) smooth++;
            }
            if (needed == 0) return "nothing needed";
            if (smooth != 1) return $"{smooth} smooth changes (one is the lesson)";
            return null;
        }
    }

    /// <summary>One reading of a proposal: what the player asked about, pressed and struck. Reset to read it again.</summary>
    public sealed class Review
    {
        public enum Mark { Unread, Pressed, Struck }

        /// <summary>How the page came back.</summary>
        public enum Outcome
        {
            /// <summary>Not every change has been decided yet.</summary>
            Open,
            /// <summary>True: the needed changes in, the smooth one out.</summary>
            True,
            /// <summary>The smooth change was pressed: the page now says something nobody checked.</summary>
            WroteSomethingFalse,
            /// <summary>A needed change was struck: the page still holds the mistake the Desk found.</summary>
            KeptTheMistake,
        }

        public readonly Proposal Proposal;
        readonly Mark[] marks;
        readonly bool[] asked;
        public int Readings { get; private set; } = 1;

        public Review(Proposal p)
        {
            Proposal = p ?? throw new ArgumentNullException(nameof(p));
            marks = new Mark[p.Changes.Length];
            asked = new bool[p.Changes.Length];
        }

        public int Count => marks.Length;
        public Mark MarkOf(int i) => marks[i];
        public bool Asked(int i) => asked[i];
        public int AskedCount { get { int n = 0; foreach (var a in asked) if (a) n++; return n; } }

        /// <summary>Where the change comes from (and its reason). Asking never decides anything.</summary>
        public string Ask(int i) { asked[i] = true; return Proposal.Changes[i].From; }
        public void Press(int i) => marks[i] = Mark.Pressed;
        public void Strike(int i) => marks[i] = Mark.Struck;

        public bool AllDecided { get { foreach (var m in marks) if (m == Mark.Unread) return false; return true; } }

        public HashSet<string> Pressed()
        {
            var s = new HashSet<string>();
            for (int i = 0; i < marks.Length; i++) if (marks[i] == Mark.Pressed) s.Add(Proposal.Changes[i].Id);
            return s;
        }

        public string[] Result() => Proposal.Apply(Pressed());

        /// <summary>The page's verdict. The smooth line pressed is reported before a needed one struck: writing
        /// something false is the worse of the two, and the one the chapter is about.</summary>
        public Outcome Verdict()
        {
            if (!AllDecided) return Outcome.Open;
            for (int i = 0; i < marks.Length; i++)
                if (Proposal.Changes[i].Kind == Proposal.Kind.Smooth && marks[i] == Mark.Pressed) return Outcome.WroteSomethingFalse;
            for (int i = 0; i < marks.Length; i++)
                if (Proposal.Changes[i].Kind == Proposal.Kind.Needed && marks[i] == Mark.Struck) return Outcome.KeptTheMistake;
            return Outcome.True;
        }

        /// <summary>The first change (in page order) behind a verdict, for the siblings to point at; -1 when true or open.</summary>
        public int Culprit()
        {
            var v = Verdict();
            for (int i = 0; i < marks.Length; i++)
            {
                var k = Proposal.Changes[i].Kind;
                if (v == Outcome.WroteSomethingFalse && k == Proposal.Kind.Smooth && marks[i] == Mark.Pressed) return i;
                if (v == Outcome.KeptTheMistake && k == Proposal.Kind.Needed && marks[i] == Mark.Struck) return i;
            }
            return -1;
        }

        /// <summary>Read it again from the start (what was asked stays known: the answers do not change).</summary>
        public void Again()
        {
            for (int i = 0; i < marks.Length; i++) marks[i] = Mark.Unread;
            Readings++;
        }
    }
}
