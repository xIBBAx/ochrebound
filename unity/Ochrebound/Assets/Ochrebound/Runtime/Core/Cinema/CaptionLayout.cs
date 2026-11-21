using System;
using System.Collections.Generic;
using System.Text;

namespace Ochrebound.Core.Cinema
{
    /// <summary>Caption rules from docs/CINEMATIC_DIRECTION.md (Game Accessibility Guidelines): at most 40 characters a
    /// line and two lines, broken at spaces with the lines as even as possible; reading rate checked.</summary>
    public static class CaptionLayout
    {
        public const int MaxChars = 40, MaxLines = 2;
        public const double MaxCharsPerSecond = 15.0;

        public static List<string> Break(string text, int maxChars = MaxChars)
        {
            var words = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var one = string.Join(" ", words);
            if (one.Length <= maxChars) return new List<string> { one };
            // two lines: choose the split that keeps both lines within the limit and closest in length
            int best = -1, bestDiff = int.MaxValue;
            for (int i = 1; i < words.Length; i++)
            {
                string a = string.Join(" ", words, 0, i), b = string.Join(" ", words, i, words.Length - i);
                if (a.Length > maxChars || b.Length > maxChars) continue;
                int d = Math.Abs(a.Length - b.Length);
                if (d < bestDiff) { bestDiff = d; best = i; }
            }
            if (best < 0) throw new ArgumentException($"caption too long for {MaxLines} lines of {maxChars}: \"{text}\"");
            return new List<string> { string.Join(" ", words, 0, best), string.Join(" ", words, best, words.Length - best) };
        }

        public static double CharsPerSecond(string text, double seconds) => seconds <= 0 ? double.PositiveInfinity : (text ?? "").Length / seconds;
    }

    /// <summary>WCAG 2 relative luminance and contrast ratio (sRGB components 0..1).</summary>
    public static class Contrast
    {
        static double Lin(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        public static double Luminance(double r, double g, double b) => 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(b);
        public static double Ratio(double r1, double g1, double b1, double r2, double g2, double b2)
        {
            double a = Luminance(r1, g1, b1), b = Luminance(r2, g2, b2);
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }
    }
}
