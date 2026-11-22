using System;

namespace Ochrebound.Core.Cinema
{
    /// <summary>
    /// "Before the choice": the illustrated prologue between the title and the choice of traveller (research steer,
    /// 22 Nov). Three painted tableaux in layered planes (tools/blender/prologue_kit.py), each held long enough to read,
    /// each moving one restrained thing, each cut motivated by light, sound or a page (the Injustice 2 endings method:
    /// sketch, timed animatic, colour layers, composite; Atomhawk). Pure functions of time, like UncheckedPage.
    ///   0 - 11.5   "the print":      lamplight moves across a checked plan and finds its ochre thumbprint; the push is slow
    ///   11.5 - 24  "the copyhouse":   the chained Copyhouse, then down to two copies of one plan, one without a print;
    ///                                 the smooth copy's corner lifts in the draught
    ///   24 - 37    "the two":        Ishia reading, Kai watching the far cliff at dawn; a slow drift toward the Copyhouse
    ///   37 - 38.6  a paper wash back to the title's paper, where the choice is made
    /// Cuts: the lamp dims off the print (light), the wind carries the page from t2 into t3 (sound and paper), the wash.
    /// Reduced Motion: no camera travel and no parallax; the tableaux cross-fade under the paper wash.
    /// </summary>
    public static class Prologue
    {
        public const double Length = 38.6;
        public static readonly double[] Starts = { 0.0, 11.5, 24.0 };
        public static readonly double[] Ends = { 11.5, 24.0, 37.0 };
        public const double WashStart = 37.0;
        public const double Fade = 0.7;                     // each cut is a short dissolve on its cause

        public struct Line { public double In, Out; public string Text; }
        /// <summary>The words, few and plain, read on a quiet slip; never more than one at a time.</summary>
        public static readonly Line[] Lines =
        {
            new Line { In = 2.2, Out = 8.6, Text = "In the Margin, whoever checks a plan presses an ochre thumbprint onto it." },
            new Line { In = 13.0, Out = 18.2, Text = "The Copyhouse copied every line perfectly, and smoothed every print away." },
            new Line { In = 18.6, Out = 23.0, Text = "Its pages look right. Nobody has checked them." },
            new Line { In = 25.2, Out = 31.0, Text = "Ishia and Kai keep what their parents left: a scarf, a coat, the habit of the print." },
            new Line { In = 31.4, Out = 36.4, Text = "This morning, a smooth page is loose in the town." },
        };

        static double S(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }

        /// <summary>Opacity of tableau i at time t (dissolves of Fade seconds centred on each cut).</summary>
        public static double Weight(int i, double t)
        {
            double a = i == 0 ? 1.0 : S((t - (Starts[i] - Fade / 2)) / Fade);
            double b = i == Starts.Length - 1 ? 1.0 - S((t - WashStart) / 1.2) : 1.0 - S((t - (Ends[i] - Fade / 2)) / Fade);
            return Math.Max(0, Math.Min(a, b));
        }

        /// <summary>Local progress 0..1 through tableau i.</summary>
        public static double Local(int i, double t) => Math.Max(0, Math.Min(1, (t - Starts[i]) / (Ends[i] - Starts[i])));

        /// <summary>The camera in tableau i at time t: offset in the plane's units (x, y) and a zoom factor (1 = the
        /// framing it was painted for). Full motion only; Reduced holds the painted framing.</summary>
        public static (double x, double y, double zoom) Camera(int i, double t, bool full)
        {
            if (!full) return (0, 0, 1);
            double u = S(Local(i, t));
            switch (i)
            {
                case 0: return (0.55 * u, -0.08 * u, 1.0 + 0.09 * u);          // the slow push toward the print
                case 1: return (-0.25 * u, -0.85 * u, 1.0 + 0.05 * u);        // from the chained building down to the two copies
                default: return (0.9 * u, 0.12 * u, 1.0 + 0.03 * u);           // a drift toward the Copyhouse on the far cliff
            }
        }

        /// <summary>Lamplight across the print in tableau 1: 0 = far left of the sheet, 1 = on the print; it dims off at the cut.</summary>
        public static (double pos, double strength) Lamp(double t)
        {
            double pos = S((t - 1.0) / 7.5);
            double strength = 0.25 + 0.75 * S((t - 0.6) / 1.6) - 0.85 * S((t - 10.2) / 1.2);
            return (pos, Math.Max(0, strength));
        }

        /// <summary>The smooth copy's lifting corner in tableau 2 (0 flat .. 1 up), on the draught before the cut.</summary>
        public static double PageCorner(double t)
        {
            if (t < 19.5) return 0.05 * Math.Sin(t * 2.1) * S((t - 14) / 2);
            return S((t - 19.5) / 3.2) * (0.85 + 0.15 * Math.Sin(t * 5.0));
        }

        public static string LineAt(double t)
        {
            foreach (var l in Lines) if (t >= l.In && t < l.Out) return l.Text;
            return null;
        }

        /// <summary>Opacity of the current line (short fades so the eye is never asked to read a half-drawn word).</summary>
        public static double LineAlpha(double t)
        {
            foreach (var l in Lines)
                if (t >= l.In && t < l.Out) return Math.Min(S((t - l.In) / 0.45), 1 - S((t - (l.Out - 0.45)) / 0.45));
            return 0;
        }

        /// <summary>The paper wash at the end (0 clear .. 1 the title's paper), which also covers Reduced Motion's cuts.</summary>
        public static double Wash(double t, bool full)
        {
            double end = S((t - WashStart) / 1.4);
            if (full) return end;
            double cut = 0;
            foreach (var s in new[] { Starts[1], Starts[2] }) cut = Math.Max(cut, 1 - Math.Abs(t - s) / 0.6);
            return Math.Max(end, Math.Max(0, cut));
        }

        public static readonly Caption[] SoundCaptions =
        {
            new Caption { Start = 0.4, End = 3.0, Text = "[a lamp burns quietly]" },
            new Caption { Start = 11.8, End = 14.0, Text = "[chains stir in the wind]" },
            new Caption { Start = 20.0, End = 23.5, Text = "[paper lifts in the draught]" },
            new Caption { Start = 24.2, End = 27.0, Text = "[morning wind over the roofs]" },
        };
    }
}
