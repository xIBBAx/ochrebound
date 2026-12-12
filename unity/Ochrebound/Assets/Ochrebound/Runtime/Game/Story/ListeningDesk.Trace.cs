using Ochrebound.Core.Story;
using Ochrebound.Game.Menu;
using UnityEngine;

namespace Ochrebound.Game.Story
{
    /// <summary>
    /// The Desk's second way of reading (Chapter 5, "The smooth page"): not changes to press or strike, but a page whose
    /// every line is traced to where it came from. The page's own lines are the rows. The chosen line opens the pages the
    /// children have read beside it, one at a time (left and right, or the « and » beside its name), so the line can be
    /// compared with each in full; E writes the one it came from in the margin, in rubric, and the reading moves on to
    /// the next line with nothing beside it. A note can be written again as often as needed. Once every line has one, the
    /// page is laid out (the row under the last line). A note that does not hold comes back struck through in the margin,
    /// with the line chosen, and the rest stay as written: the puzzle is in the comparing, never in remembering.
    /// </summary>
    public sealed partial class ListeningDesk
    {
        /// <summary>QA: the page shown for comparison beside the chosen line (its index in the page's sources; -1 when
        /// no page is being traced or the row under the lines is chosen).</summary>
        public static int ComparingWith
        {
            get
            {
                var d = Instance;
                if (d == null || !d.Tracing || d.selRow < 0 || d.selRow >= d.cand.Length) return -1;
                return d.cand[d.selRow];
            }
        }

        /// <summary>QA: the line whose note the page sent back, struck through until it is written again (-1: none).</summary>
        public static int HeldWrong => Instance != null ? Instance.heldWrong : -1;

        const float MarginW = 290f;
        static readonly string[] TraceActs = { "«", "", "»" };
        const string CompareWord = "Compare it with";

        int[] cand = System.Array.Empty<int>();
        int heldWrong = -1;

        bool Tracing => session != null && session.Trace != null;

        /// <summary>A traced page opens on its first line with nothing beside it, comparing with the page already
        /// written there; read again, it opens on the line whose note did not hold.</summary>
        void BeginTrace()
        {
            var t = session.Trace;
            if (cand.Length != t.Count) cand = new int[t.Count];
            for (int i = 0; i < t.Count; i++)
            {
                string at = t.TracedTo(i);
                cand[i] = at != null ? Mathf.Max(0, t.Page.IndexOfSource(at)) : 0;
            }
            heldWrong = t.Readings > 1 ? t.Culprit() : -1;
            selRow = heldWrong >= 0 ? heldWrong : FirstUntraced();
            selAct = 1;
        }

        int FirstUntraced()
        {
            var t = session.Trace;
            for (int i = 0; i < t.Count; i++) if (t.TracedTo(i) == null) return i;
            return t.Count;
        }

        void TickTrace(bool ready)
        {
            if (!ready) return;
            Nav(out int v, out int h);
            int n = session.Trace.Count;
            bool moved = false;
            if (v != 0) { selRow = Mathf.Clamp(selRow + v, 0, n); selAct = 1; moved = true; }
            if (h != 0 && selRow < n) { Compare(selRow, h); selAct = 1; moved = true; }
            if (moved) Layout();
            if (ConfirmPressed())
            {
                if (selRow >= n) Send();
                else if (selAct == 1) Write(selRow);
                else { Compare(selRow, selAct == 0 ? -1 : 1); Layout(); }
            }
        }

        /// <summary>Turn to the next (or the previous) page to compare the line with; the pages go round.</summary>
        void Compare(int row, int step)
        {
            int k = session.Trace.Page.Sources.Length;
            cand[row] = ((cand[row] + step) % k + k) % k;
        }

        /// <summary>Write the page being compared beside the line, then go on to the next line with nothing beside it.</summary>
        void Write(int row)
        {
            var t = session.Trace;
            t.Set(row, t.Page.Sources[cand[row]].Id);
            if (row == heldWrong) heldWrong = -1;
            int next = FirstUntraced();
            selRow = next < t.Count ? next : t.Count;
            selAct = 1;
            if (t.AllTraced) nudge = false;
            Layout();
        }

        /// <summary>QA and the pointer: write a source beside one line of the page being traced.</summary>
        public void TraceLine(int row, string sourceId)
        {
            if (!Tracing || session.Now != DeskSession.Phase.Review) return;
            var t = session.Trace;
            if (turning) TurnLeaf();
            int at = t.Page.IndexOfSource(sourceId);
            if (row < 0 || row >= t.Count || at < 0) return;
            cand[row] = at;
            Write(row);
        }

        /// <summary>The pointer on a traced line's three words: « the page before, its name (write it), » the next.</summary>
        void DoTrace(int row, int act)
        {
            if (row < 0 || row >= session.Trace.Count) return;
            selRow = row; selAct = act;
            if (act == 1) { Write(row); return; }
            Compare(row, act == 0 ? -1 : 1);
            Layout();
        }

        /// <summary>The traced page on the vellum: while it is read, its lines are the rows with the margin beside them;
        /// once it comes back, the page whole with every note in rubric, the first that does not hold struck through
        /// and its line underlined.</summary>
        void LayoutTrace(bool review)
        {
            var t = session.Trace;
            var p = t.Page;
            pageTitle.text = p.Title;
            sendWord.text = "LAY IT OUT";
            if (review)
            {
                pageLines.text = "";
                reviewHint.text = t.Readings == 1 ? session.Lesson.ReviewHint : "Check the source struck through in the margin.";
            }
            else
            {
                int culprit = session.LastVerdict == Review.Outcome.True ? -1 : t.Culprit();
                var sb = new System.Text.StringBuilder(512);
                for (int i = 0; i < p.Lines.Length; i++)
                {
                    if (i > 0) sb.Append('\n');
                    if (i == culprit) sb.Append("<u><color=").Append(RubricHex).Append('>').Append(p.Lines[i].Text).Append("</color></u>");
                    else sb.Append(p.Lines[i].Text);
                    var at = p.SourceById(t.TracedTo(i) ?? "");
                    if (at == null) continue;
                    sb.Append("   <color=").Append(RubricHex).Append('>');
                    if (i == culprit) sb.Append("<s>").Append(at.Name).Append("</s>"); else sb.Append(at.Name);
                    sb.Append("</color>");
                }
                pageLines.text = sb.ToString();
            }
        }

        float LayoutTraceRow(int i)
        {
            var t = session.Trace;
            var v = PrepareRow(i, t.Page.Lines[i].Text);
            string at = t.TracedTo(i);
            v.From.gameObject.SetActive(at != null);
            float y = TypeScale.Stack(v.After, Left, 0, CW - MarginW - Left - Space, 0);
            if (at != null)
            {
                string name = t.Page.SourceById(at).Name;
                v.From.text = i == heldWrong ? "<s>" + name + "</s>" : name;
                v.From.color = i == heldWrong ? Ink.Brown : Ink.Rubric;
                y = Mathf.Max(y, TypeScale.Stack(v.From, CW - MarginW, 0, MarginW - Gap, 0));
            }
            if (i != selRow) return y;
            var source = t.Page.Sources[cand[i]];
            v.Before.text = CompareWord;
            float w = Mathf.Ceil(v.Before.preferredWidth) + Gap;
            float line = TypeScale.Stack(v.Before, Left, y + Gap, w);
            y = Mathf.Max(line, ActionLine(v, Left + w + Inset, y + Gap, source.Name.ToUpperInvariant()));
            v.Why.text = SourceText(source, at == source.Id);
            return TypeScale.Stack(v.Why, Left, y, CW - Left * 2);
        }

        static string SourceText(Provenance.Source s, bool written)
        {
            var sb = new System.Text.StringBuilder(320);
            if (s.Lines.Length == 0) sb.Append("Not one page you have read says it.");
            for (int i = 0; i < s.Lines.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(s.Lines[i]);
            }
            if (written) sb.Append("\n<color=").Append(RubricHex).Append(">Written beside the line.</color>");
            return sb.ToString();
        }
    }
}
