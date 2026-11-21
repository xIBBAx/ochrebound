using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// The game's switches (-ochre-script margin, -ochre-perf FILE, -ochre-character kai, -ochre-opening...), read from
    /// the command line on desktop and from the page address on the web (?ochre-script=margin&ochre-perf=1), so the same
    /// performance and test routes run in a browser.
    /// </summary>
    public static class LaunchArgs
    {
        static Dictionary<string, string> map;

        static void Build()
        {
            map = new Dictionary<string, string>(StringComparer.Ordinal);
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++)
                if (a[i].StartsWith("-ochre-", StringComparison.Ordinal))
                    map[a[i].Substring(1)] = i + 1 < a.Length && !a[i + 1].StartsWith("-", StringComparison.Ordinal) ? a[i + 1] : "1";
            string url = Application.absoluteURL ?? "";
            int q = url.IndexOf('?');
            if (q >= 0)
                foreach (var pair in url.Substring(q + 1).Split('&', '#'))
                {
                    var kv = pair.Split(new[] { '=' }, 2);
                    if (kv[0].StartsWith("ochre-", StringComparison.Ordinal)) map[kv[0]] = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : "1";
                }
        }

        public static bool Has(string key) { if (map == null) Build(); return map.ContainsKey(key); }
        public static string Value(string key) { if (map == null) Build(); return map.TryGetValue(key, out var v) ? v : null; }
        public static bool Web => Application.platform == RuntimePlatform.WebGLPlayer;
    }
}
