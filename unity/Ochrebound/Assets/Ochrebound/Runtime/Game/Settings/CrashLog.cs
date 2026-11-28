using System;
using System.IO;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>Errors and exceptions go to ochrebound.log beside the save (newest half kept past 512 KB), each line
    /// stamped with the build, so a problem a player meets can be traced without asking them to reproduce it.</summary>
    public static class CrashLog
    {
        static string path; static bool installed;
        public static string Path => path;

        public static void Install()
        {
            if (installed) return;
            installed = true;
            try { path = System.IO.Path.Combine(Application.persistentDataPath, "ochrebound.log"); } catch (System.Exception e) { Debug.LogWarning("Ochrebound: no crash log (no writable data folder): " + e.Message); return; }
            Application.logMessageReceivedThreaded += OnLog;
        }

        static readonly object gate = new object();

        static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            lock (gate)
            {
                try
                {
                    if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024)
                    {
                        var text = File.ReadAllText(path);
                        File.WriteAllText(path, text.Substring(text.Length / 2));
                    }
                    File.AppendAllText(path, $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z [{BuildInfo.Label}] {type}: {message}\n{stack}\n");
                }
                catch { /* the log must never become the crash */ }
            }
        }
    }
}
