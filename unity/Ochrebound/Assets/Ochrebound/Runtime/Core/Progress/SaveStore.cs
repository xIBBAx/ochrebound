using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Ochrebound.Core.Progress
{
    public enum LoadStatus { Fresh, Loaded, RecoveredFromBackup, CorruptStartedFresh }

    /// <summary>
    /// Offline save with honest guarantees. Corruption resistance: atomic replace (temp, fsync, validate,
    /// keep the previous good file as .bak), a SHA-256 over the body to detect torn writes and disk damage,
    /// automatic fallback to .bak. Consistency: the body is the ledger; state is rebuilt through Rules, so an
    /// edited save holding an impossible state (negative balance, Codex without Claude seals, a token
    /// claimed twice) is refused. NOT anti-cheat: a person with the file and a text editor can write any
    /// legal ledger. The checksum catches accidents, not adversaries.
    /// Format (UTF-8 lines): "OCHREBOUND-SAVE &lt;schema&gt;", then one "Kind|Id|Arg" per event, then "SHA256 &lt;hex of body&gt;".
    /// </summary>
    public sealed class SaveStore
    {
        public const int Schema = 1;
        public readonly string Path;
        public string BackupPath => Path + ".bak";
        string TempPath => Path + ".tmp";

        /// <summary>Forward migrations: schema n -> n+1 over the raw event lines.</summary>
        public static readonly Dictionary<int, Func<List<string>, List<string>>> Migrations = new Dictionary<int, Func<List<string>, List<string>>>
        {
            // schema 0 (prototype) wrote "Inkmark|id" instead of "InkmarkClaimed|id|"
            { 0, lines => lines.ConvertAll(l => l.StartsWith("Inkmark|") ? "InkmarkClaimed|" + l.Substring(8) + "|" : l) },
        };

        public SaveStore(string path) { Path = path; }

        public static string Serialize(IReadOnlyList<LedgerEvent> ledger)
        {
            var body = new StringBuilder();
            body.Append("OCHREBOUND-SAVE ").Append(Schema).Append('\n');
            foreach (var e in ledger) body.Append(e.Kind).Append('|').Append(Escape(e.Id)).Append('|').Append(Escape(e.Arg)).Append('\n');
            string b = body.ToString();
            return b + "SHA256 " + Hash(b) + "\n";
        }

        static string Escape(string s) => s.Replace("|", "").Replace("\n", "");

        static string Hash(string s)
        {
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                var sb = new StringBuilder(64);
                foreach (var x in h) sb.Append(x.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>Parse and verify; null if the text is damaged, unknown, or describes an impossible ledger.</summary>
        public static List<LedgerEvent> Parse(string text, Catalog c, out string why)
        {
            why = null;
            if (string.IsNullOrEmpty(text)) { why = "empty"; return null; }
            int tail = text.LastIndexOf("SHA256 ", StringComparison.Ordinal);
            if (tail < 0) { why = "no checksum (torn write?)"; return null; }
            string body = text.Substring(0, tail), sum = text.Substring(tail + 7).Trim();
            if (Hash(body) != sum) { why = "checksum mismatch"; return null; }
            var lines = new List<string>(body.Split('\n'));
            if (lines.Count == 0 || !lines[0].StartsWith("OCHREBOUND-SAVE ", StringComparison.Ordinal)) { why = "not a save"; return null; }
            if (!int.TryParse(lines[0].Substring(16), out int schema) || schema > Schema) { why = "unknown schema"; return null; }
            lines.RemoveAt(0);
            lines.RemoveAll(string.IsNullOrEmpty);
            for (int v = schema; v < Schema; v++)
                if (Migrations.TryGetValue(v, out var m)) lines = m(lines);
            var events = new List<LedgerEvent>();
            foreach (var l in lines)
            {
                var p = l.Split('|');
                if (p.Length != 3 || !Enum.TryParse(p[0], out EventKind k)) { why = "bad line"; return null; }
                events.Add(new LedgerEvent(k, p[1], p[2]));
            }
            if (Rules.Replay(c, events, out int bad, out string rule) == null) { why = $"impossible state at event {bad}: {rule}"; return null; }
            return events;
        }

        /// <summary>Atomic write: temp file, flush to disk, read back and validate, then replace (old -> .bak).</summary>
        public void Write(IReadOnlyList<LedgerEvent> ledger, Catalog c)
        {
            string text = Serialize(ledger);
            var bytes = Encoding.UTF8.GetBytes(text);
            using (var fs = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (Parse(File.ReadAllText(TempPath, Encoding.UTF8), c, out string why) == null)
            {
                File.Delete(TempPath);
                throw new IOException("save failed validation: " + why);
            }
            if (File.Exists(Path))
            {
                bool currentGood = Parse(SafeRead(Path), c, out _) != null;
                if (currentGood) File.Replace(TempPath, Path, BackupPath, true);
                else { File.Delete(Path); File.Move(TempPath, Path); }   // never back up a damaged file over a good .bak
            }
            else File.Move(TempPath, Path);
        }

        static string SafeRead(string p) { try { return File.ReadAllText(p, Encoding.UTF8); } catch { return null; } }

        public List<LedgerEvent> Load(Catalog c, out LoadStatus status, out string why)
        {
            why = null;
            if (!File.Exists(Path) && !File.Exists(BackupPath)) { status = LoadStatus.Fresh; return new List<LedgerEvent>(); }
            var main = File.Exists(Path) ? Parse(SafeRead(Path), c, out why) : null;
            if (main != null) { status = LoadStatus.Loaded; return main; }
            var bak = File.Exists(BackupPath) ? Parse(SafeRead(BackupPath), c, out string whyBak) : null;
            if (bak != null) { status = LoadStatus.RecoveredFromBackup; return bak; }
            status = LoadStatus.CorruptStartedFresh;
            return new List<LedgerEvent>();
        }
    }
}
