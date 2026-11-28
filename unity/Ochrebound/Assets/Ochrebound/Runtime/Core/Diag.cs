using System;
using System.Collections.Generic;

namespace Ochrebound.Core
{
    /// <summary>
    /// Where a fallback reports the failure it recovers from (owner, 28 Nov 2026: no error is ever swallowed). Each call
    /// site logs its first failure in full and then its running count at the 10th, 100th and 1000th, so a fallback that
    /// fails every frame is seen without flooding the log. The game routes it to Unity's console (DiagHook); engine-free
    /// code and tests fall back to the standard error stream.
    /// </summary>
    public static class Diag
    {
        public static Action<string> Warn = s => Console.Error.WriteLine(s);
        static readonly Dictionary<string, int> counts = new Dictionary<string, int>();

        public static void Fallback(string site, Exception e)
        {
            int n;
            lock (counts) { counts.TryGetValue(site, out n); n++; counts[site] = n; }
            if (n == 1) Warn?.Invoke($"Ochrebound: {site} failed, carrying on without it: {e?.GetType().Name}: {e?.Message}");
            else if (n == 10 || n == 100 || n == 1000) Warn?.Invoke($"Ochrebound: {site} has now failed {n} times (first failure logged above)");
        }

        /// <summary>How many times a site has failed so far (tests and probes).</summary>
        public static int Count(string site) { lock (counts) return counts.TryGetValue(site, out int n) ? n : 0; }
    }
}
