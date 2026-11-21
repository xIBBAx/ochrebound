using System.Collections.Generic;
using System.Text;

namespace Ochrebound.Core.Text
{
    /// <summary>
    /// Arabic and Persian shaping for text that changes at runtime (engine-free, unit-tested against arabic_reshaper).
    /// TextMeshPro cannot shape, so letters are mapped to their contextual presentation forms (isolated, final, initial,
    /// medial) by the Unicode joining rules, lam + alef become one ligature, and Visual() orders a line right to left
    /// while numbers and Latin runs keep their own order. The town's fixed names use the better path, HarfBuzz plates
    /// with Amiri's full calligraphy (tools/art/arabic_plates.py); this is for anything written while the game runs.
    /// </summary>
    public static class ArabicShaper
    {
        // isolated, final, initial, medial (0 = the letter does not take that form)
        static readonly Dictionary<char, char[]> Forms = new Dictionary<char, char[]>
        {
            { 'ء', new[] { 'ﺀ', '\0', '\0', '\0' } },
            { 'آ', new[] { 'ﺁ', 'ﺂ', '\0', '\0' } }, { 'أ', new[] { 'ﺃ', 'ﺄ', '\0', '\0' } },
            { 'ؤ', new[] { 'ﺅ', 'ﺆ', '\0', '\0' } }, { 'إ', new[] { 'ﺇ', 'ﺈ', '\0', '\0' } },
            { 'ئ', new[] { 'ﺉ', 'ﺊ', 'ﺋ', 'ﺌ' } }, { 'ا', new[] { 'ﺍ', 'ﺎ', '\0', '\0' } },
            { 'ب', new[] { 'ﺏ', 'ﺐ', 'ﺑ', 'ﺒ' } }, { 'ة', new[] { 'ﺓ', 'ﺔ', '\0', '\0' } },
            { 'ت', new[] { 'ﺕ', 'ﺖ', 'ﺗ', 'ﺘ' } }, { 'ث', new[] { 'ﺙ', 'ﺚ', 'ﺛ', 'ﺜ' } },
            { 'ج', new[] { 'ﺝ', 'ﺞ', 'ﺟ', 'ﺠ' } }, { 'ح', new[] { 'ﺡ', 'ﺢ', 'ﺣ', 'ﺤ' } },
            { 'خ', new[] { 'ﺥ', 'ﺦ', 'ﺧ', 'ﺨ' } }, { 'د', new[] { 'ﺩ', 'ﺪ', '\0', '\0' } },
            { 'ذ', new[] { 'ﺫ', 'ﺬ', '\0', '\0' } }, { 'ر', new[] { 'ﺭ', 'ﺮ', '\0', '\0' } },
            { 'ز', new[] { 'ﺯ', 'ﺰ', '\0', '\0' } }, { 'س', new[] { 'ﺱ', 'ﺲ', 'ﺳ', 'ﺴ' } },
            { 'ش', new[] { 'ﺵ', 'ﺶ', 'ﺷ', 'ﺸ' } }, { 'ص', new[] { 'ﺹ', 'ﺺ', 'ﺻ', 'ﺼ' } },
            { 'ض', new[] { 'ﺽ', 'ﺾ', 'ﺿ', 'ﻀ' } }, { 'ط', new[] { 'ﻁ', 'ﻂ', 'ﻃ', 'ﻄ' } },
            { 'ظ', new[] { 'ﻅ', 'ﻆ', 'ﻇ', 'ﻈ' } }, { 'ع', new[] { 'ﻉ', 'ﻊ', 'ﻋ', 'ﻌ' } },
            { 'غ', new[] { 'ﻍ', 'ﻎ', 'ﻏ', 'ﻐ' } }, { 'ف', new[] { 'ﻑ', 'ﻒ', 'ﻓ', 'ﻔ' } },
            { 'ق', new[] { 'ﻕ', 'ﻖ', 'ﻗ', 'ﻘ' } }, { 'ك', new[] { 'ﻙ', 'ﻚ', 'ﻛ', 'ﻜ' } },
            { 'ل', new[] { 'ﻝ', 'ﻞ', 'ﻟ', 'ﻠ' } }, { 'م', new[] { 'ﻡ', 'ﻢ', 'ﻣ', 'ﻤ' } },
            { 'ن', new[] { 'ﻥ', 'ﻦ', 'ﻧ', 'ﻨ' } }, { 'ه', new[] { 'ﻩ', 'ﻪ', 'ﻫ', 'ﻬ' } },
            { 'و', new[] { 'ﻭ', 'ﻮ', '\0', '\0' } }, { 'ى', new[] { 'ﻯ', 'ﻰ', 'ﯨ', 'ﯩ' } },
            { 'ي', new[] { 'ﻱ', 'ﻲ', 'ﻳ', 'ﻴ' } },
            { 'پ', new[] { 'ﭖ', 'ﭗ', 'ﭘ', 'ﭙ' } }, { 'چ', new[] { 'ﭺ', 'ﭻ', 'ﭼ', 'ﭽ' } },
            { 'ژ', new[] { 'ﮊ', 'ﮋ', '\0', '\0' } }, { 'ک', new[] { 'ﮎ', 'ﮏ', 'ﮐ', 'ﮑ' } },
            { 'گ', new[] { 'ﮒ', 'ﮓ', 'ﮔ', 'ﮕ' } }, { 'ی', new[] { 'ﯼ', 'ﯽ', 'ﯾ', 'ﯿ' } },
            { 'ـ', new[] { 'ـ', 'ـ', 'ـ', 'ـ' } },
        };
        // lam + (alef with madda, hamza above, hamza below, plain): isolated, final
        static readonly Dictionary<char, char[]> LamAlef = new Dictionary<char, char[]>
        {
            { 'آ', new[] { 'ﻵ', 'ﻶ' } }, { 'أ', new[] { 'ﻷ', 'ﻸ' } },
            { 'إ', new[] { 'ﻹ', 'ﻺ' } }, { 'ا', new[] { 'ﻻ', 'ﻼ' } },
        };

        /// <summary>Every character the shaper can output, plus the base Arabic block and the marks: what an Amiri atlas
        /// must hold for runtime text (TypeBuilder builds it; a test checks it).</summary>
        public static string AllForms
        {
            get
            {
                var set = new SortedSet<char>();
                for (char c = '\u0600'; c <= '\u06FF'; c++) set.Add(c);
                foreach (var f in Forms.Values) foreach (var c in f) if (c != '\0') set.Add(c);
                foreach (var f in LamAlef.Values) foreach (var c in f) set.Add(c);
                return string.Concat(set);
            }
        }

        static bool Transparent(char c) => (c >= 'ً' && c <= 'ٟ') || c == 'ٰ';
        static bool Letter(char c) => Forms.ContainsKey(c);
        static bool JoinsNext(char c) => Forms.TryGetValue(c, out var f) && f[2] != '\0';     // dual-joining (has an initial form)
        static bool JoinsPrev(char c) => Forms.TryGetValue(c, out var f) && f[1] != '\0';     // takes a final form

        /// <summary>Contextual forms in logical order (marks kept after their letter).</summary>
        public static string Shape(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!Letter(c)) { sb.Append(c); continue; }
                int p = i - 1; while (p >= 0 && Transparent(s[p])) p--;
                int n = i + 1; while (n < s.Length && Transparent(s[n])) n++;
                bool prev = p >= 0 && Letter(s[p]) && JoinsNext(s[p]) && JoinsPrev(c);
                if (c == 'ل' && n < s.Length && LamAlef.TryGetValue(s[n], out var la))
                {
                    sb.Append(la[prev ? 1 : 0]);
                    for (int k = i + 1; k < n; k++) sb.Append(s[k]);        // marks between lam and alef stay
                    i = n; continue;
                }
                bool next = n < s.Length && Letter(s[n]) && JoinsNext(c) && JoinsPrev(s[n]);
                var f = Forms[c];
                char form = prev && next ? f[3] : next ? f[2] : prev ? f[1] : f[0];
                sb.Append(form != '\0' ? form : f[0]);
            }
            return sb.ToString();
        }

        static bool StrongRtl(char c) => (c >= '؀' && c <= 'ۿ') || (c >= 'ﭐ' && c <= '﷿') || (c >= 'ﹰ' && c <= '﻿');
        static bool StrongLtr(char c) => char.IsLetterOrDigit(c) && !StrongRtl(c);

        /// <summary>One shaped line in display order for a left-to-right renderer: runs of Latin and numbers keep their
        /// order, the line reads right to left, and neutral characters between two runs follow the line.</summary>
        public static string Visual(string logical)
        {
            string s = Shape(logical);
            var runs = new List<(bool ltr, string text)>();
            int i = 0;
            while (i < s.Length)
            {
                if (StrongLtr(s[i]))
                {
                    int j = i; while (j < s.Length && (StrongLtr(s[j]) || ((s[j] == '.' || s[j] == ',' || s[j] == ':' || s[j] == '-') && j + 1 < s.Length && StrongLtr(s[j + 1])))) j++;
                    runs.Add((true, s.Substring(i, j - i))); i = j;
                }
                else
                {
                    int j = i; while (j < s.Length && !StrongLtr(s[j])) j++;
                    runs.Add((false, s.Substring(i, j - i))); i = j;
                }
            }
            var sb = new StringBuilder(s.Length);
            for (int r = runs.Count - 1; r >= 0; r--)
            {
                if (runs[r].ltr) { sb.Append(runs[r].text); continue; }
                var t = runs[r].text;
                // reverse by cluster: a letter and the marks after it stay together
                var clusters = new List<string>();
                for (int k = 0; k < t.Length; k++)
                {
                    int e = k + 1; while (e < t.Length && Transparent(t[e])) e++;
                    clusters.Add(t.Substring(k, e - k)); k = e - 1;
                }
                for (int k = clusters.Count - 1; k >= 0; k--) sb.Append(Mirror(clusters[k]));
            }
            return sb.ToString();
        }

        static string Mirror(string c) => c == "(" ? ")" : c == ")" ? "(" : c == "[" ? "]" : c == "]" ? "[" : c == "«" ? "»" : c == "»" ? "«" : c;
    }
}
