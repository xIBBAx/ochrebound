using System;
using System.Collections.Generic;

namespace Ochrebound.Core.Story
{
    /// <summary>
    /// A page to trace (Chapter 5, "The smooth page"; docs/STORY.md): not a proposal to press or strike, but a page whose
    /// every line has to be traced to where it came from, among the pages the children have read themselves. Each line
    /// has exactly one source that holds it: a townsperson's page, the page by the arch, what only the Desk ever proposed,
    /// or nowhere at all. The siblings write the source beside the line, in the margin (a gloss, though nobody says so
    /// yet), and the page is laid out once every line has one.
    ///
    /// Fairness is part of the data and is checked (<see cref="Validate"/>): each line carries the words that tie it to
    /// its source (its keys), every key is in the line and in that source, and every other source lacks at least one of
    /// them, so a careful reader comparing the line with each source can always find the one answer. The line from
    /// nowhere has keys no source holds.
    /// </summary>
    public sealed class Provenance
    {
        /// <summary>The id of "nowhere we have read".</summary>
        public const string Nowhere = "nowhere";

        public sealed class Source
        {
            public string Id;
            /// <summary>As the margin names it ("Orrin’s board").</summary>
            public string Name;
            /// <summary>What it says, line by line, as the siblings can compare it (empty for nowhere).</summary>
            public string[] Lines = Array.Empty<string>();
        }

        public sealed class Line
        {
            /// <summary>The line as the page has it; &lt;s&gt; around a line written and crossed out.</summary>
            public string Text;
            /// <summary>The id of the one source that holds it (<see cref="Nowhere"/> for none).</summary>
            public string From;
            /// <summary>The words that tie it to its source and tell it from every other.</summary>
            public string[] Keys = Array.Empty<string>();
            /// <summary>What one of the siblings says when it has been traced anywhere else.</summary>
            public DeskLine Miss;
            public bool Crossed => Text != null && Text.StartsWith("<s>", StringComparison.Ordinal);
            /// <summary>The words without the crossing-out marks.</summary>
            public string Words => Crossed ? Text.Replace("<s>", "").Replace("</s>", "") : Text;
        }

        public string Title;
        /// <summary>Where a line can be traced to, in the order the margin offers them; the last is always nowhere.</summary>
        public Source[] Sources = Array.Empty<Source>();
        public Line[] Lines = Array.Empty<Line>();

        public Source SourceById(string id)
        {
            foreach (var s in Sources) if (s.Id == id) return s;
            return null;
        }

        public int IndexOfSource(string id)
        {
            for (int i = 0; i < Sources.Length; i++) if (Sources[i].Id == id) return i;
            return -1;
        }

        static bool Holds(Source s, string key)
        {
            foreach (var l in s.Lines) if (l.IndexOf(key, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        /// <summary>Well made when the sources are distinct and end with nowhere, every line's source exists, every key is
        /// in its line and its source, every other source lacks one of its keys, and exactly one line comes from nowhere,
        /// crossed out, its keys held by no source. Returns why not.</summary>
        public string Validate()
        {
            if (Sources.Length < 3) return "too few sources to trace among";
            if (Sources[Sources.Length - 1].Id != Nowhere) return "the last source is not nowhere";
            var ids = new HashSet<string>();
            foreach (var s in Sources) if (!ids.Add(s.Id)) return $"{s.Id}: twice";
            int fromNowhere = 0;
            for (int i = 0; i < Lines.Length; i++)
            {
                var l = Lines[i];
                if (string.IsNullOrEmpty(l.Text)) return $"line {i}: empty";
                if (l.Miss == null || string.IsNullOrEmpty(l.Miss.Text)) return $"line {i}: nobody says what is wrong with it";
                var from = SourceById(l.From);
                if (from == null) return $"line {i}: no source {l.From}";
                if (l.Keys.Length == 0) return $"line {i}: nothing ties it to a source";
                foreach (var k in l.Keys)
                {
                    if (l.Words.IndexOf(k, StringComparison.Ordinal) < 0) return $"line {i}: its key \"{k}\" is not in it";
                    if (from.Id != Nowhere && !Holds(from, k)) return $"line {i}: \"{k}\" is not in {from.Id}";
                }
                if (from.Id == Nowhere)
                {
                    fromNowhere++;
                    if (!l.Crossed) return $"line {i}: from nowhere but not crossed out";
                    foreach (var s in Sources) foreach (var k in l.Keys) if (Holds(s, k)) return $"line {i}: \"{k}\" is in {s.Id}";
                    continue;
                }
                foreach (var s in Sources)
                {
                    if (s.Id == from.Id || s.Id == Nowhere) continue;
                    bool all = true;
                    foreach (var k in l.Keys) if (!Holds(s, k)) { all = false; break; }
                    if (all) return $"line {i}: {s.Id} holds it as well as {from.Id}";
                }
            }
            if (fromNowhere != 1) return $"{fromNowhere} lines from nowhere (one is the lesson)";
            return null;
        }
    }

    /// <summary>The siblings' tracing of a <see cref="Provenance"/> page: a source written beside each line, changed as
    /// often as they like, and laid out once every line has one. A wrong margin note is writing something false about
    /// where a line came from.</summary>
    public sealed class Trace
    {
        public readonly Provenance Page;
        readonly string[] traced;
        public int Readings { get; private set; } = 1;

        public Trace(Provenance p)
        {
            Page = p ?? throw new ArgumentNullException(nameof(p));
            traced = new string[p.Lines.Length];
        }

        public int Count => traced.Length;
        /// <summary>The source written beside a line (null: not yet traced).</summary>
        public string TracedTo(int i) => traced[i];
        /// <summary>Write a source beside a line (false for one the page does not offer).</summary>
        public bool Set(int i, string sourceId)
        {
            if (i < 0 || i >= traced.Length || Page.SourceById(sourceId) == null) return false;
            traced[i] = sourceId;
            return true;
        }
        public bool AllTraced { get { foreach (var t in traced) if (t == null) return false; return true; } }
        public int TracedCount { get { int n = 0; foreach (var t in traced) if (t != null) n++; return n; } }
        public bool Right(int i) => traced[i] == Page.Lines[i].From;

        public Review.Outcome Verdict()
        {
            if (!AllTraced) return Review.Outcome.Open;
            for (int i = 0; i < traced.Length; i++) if (!Right(i)) return Review.Outcome.WroteSomethingFalse;
            return Review.Outcome.True;
        }

        /// <summary>The first line (in page order) traced wrong; -1 when none is.</summary>
        public int Culprit()
        {
            if (!AllTraced) return -1;
            for (int i = 0; i < traced.Length; i++) if (!Right(i)) return i;
            return -1;
        }

        /// <summary>How many lines came from somewhere other than the quarter's own true pages (the Desk's guesses or
        /// nowhere), once traced right: what the siblings argue over.</summary>
        public int NotFromTheQuarter(string deskId)
        {
            int n = 0;
            for (int i = 0; i < traced.Length; i++) if (Right(i) && (traced[i] == deskId || traced[i] == Provenance.Nowhere)) n++;
            return n;
        }

        /// <summary>Lay it out again: the margin notes stay, the siblings look again.</summary>
        public void Again() => Readings++;
    }
}
