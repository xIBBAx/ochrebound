using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Ochrebound.Core.Progress
{
    public enum LoadStatus { Fresh, Loaded, RecoveredFromBackup, RecoveredInterruptedSave, CorruptStartedFresh }

    /// <summary>
    /// Offline save with honest guarantees (docs/PROGRESSION_AND_ECONOMY.md, "Saves").
    /// Format (UTF-8, LF): "OCHREBOUND-SAVE &lt;schema&gt;", one "Kind|Id|Arg" per event, then "SHA256 &lt;hex of everything above&gt;".
    /// Writing: the whole file goes to &lt;save&gt;.tmp, is flushed to the disk (fsync through FileStream.Flush(true)),
    /// read back and fully validated (checksum, schema, every event legal under Rules), and only then replaces the save
    /// atomically; the previous save becomes &lt;save&gt;.bak only if it was itself good, so a damaged file can never push a
    /// good backup out. A damaged save is moved aside as &lt;save&gt;.corrupt-&lt;utc&gt; (the three newest are kept), never deleted.
    /// Loading, in order: a fully written &lt;save&gt;.tmp that extends the save (a crash between writing and replacing: the
    /// player's newest progress is finished, not lost); the save; the backup; else a fresh start. Every outcome reports
    /// why. Data is never invented: whatever loads is exactly a ledger the game wrote and the rules accept.
    /// NOT anti-cheat: anyone with the file and a text editor can write any legal ledger. The checksum catches
    /// accidents (torn writes, disk damage), not intent. Directory entries cannot be fsynced from .NET, so a power cut
    /// in the instant of the rename can lose that last rename; the tmp/backup recovery above covers that window.
    /// </summary>
    public sealed class SaveStore
    {
        public const int Schema = 1;
        public const string Magic = "OCHREBOUND-SAVE ";
        public const int KeepQuarantined = 3;
        public readonly string Path;
        public string BackupPath => Path + ".bak";
        public string TempPath => Path + ".tmp";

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
            body.Append(Magic).Append(Schema).Append('\n');
            foreach (var e in ledger) body.Append(e.Kind).Append('|').Append(Escape(e.Id)).Append('|').Append(Escape(e.Arg)).Append('\n');
            string b = body.ToString();
            return b + "SHA256 " + Hash(b) + "\n";
        }

        static string Escape(string s) => s.Replace("|", "").Replace("\n", "").Replace("\r", "");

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

        /// <summary>Parse and verify; null (with the reason) if the text is damaged, of an unknown schema, or describes an
        /// impossible ledger.</summary>
        public static List<LedgerEvent> Parse(string text, Catalog c, out string why)
        {
            why = null;
            if (text == null) { why = "unreadable"; return null; }
            if (text.Length == 0) { why = "empty"; return null; }
            if (!text.StartsWith(Magic, StringComparison.Ordinal)) { why = "not an Ochrebound save"; return null; }
            int tail = text.LastIndexOf("\nSHA256 ", StringComparison.Ordinal);
            if (tail < 0) { why = "no checksum (torn write?)"; return null; }
            string body = text.Substring(0, tail + 1), sum = text.Substring(tail + 8);
            if (sum.EndsWith("\n", StringComparison.Ordinal)) sum = sum.Substring(0, sum.Length - 1);
            if (sum.Length != 64 || Hash(body) != sum) { why = "checksum mismatch"; return null; }
            var lines = new List<string>(body.Split('\n'));
            string header = lines[0].Substring(Magic.Length);
            if (!int.TryParse(header, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int schema)
                || schema > Schema || (schema < Schema && !Migrations.ContainsKey(schema)))
            { why = $"unknown schema '{header}'"; return null; }
            lines.RemoveAt(0);
            lines.RemoveAll(string.IsNullOrEmpty);
            for (int v = schema; v < Schema; v++)
            {
                if (!Migrations.TryGetValue(v, out var m)) { why = $"no migration from schema {v}"; return null; }
                lines = m(lines);
            }
            var events = new List<LedgerEvent>();
            foreach (var l in lines)
            {
                var p = l.Split('|');
                if (p.Length != 3 || !Enum.TryParse(p[0], false, out EventKind k) || !Enum.IsDefined(typeof(EventKind), k)) { why = "bad line"; return null; }
                events.Add(new LedgerEvent(k, p[1], p[2]));
            }
            if (Rules.Replay(c, events, out int bad, out string rule) == null) { why = $"impossible state at event {bad}: {rule}"; return null; }
            return events;
        }

        /// <summary>Atomic, validated write. Never removes the only good copy of the player's progress.</summary>
        public void Write(IReadOnlyList<LedgerEvent> ledger, Catalog c)
        {
            string text = Serialize(ledger);
            var bytes = Encoding.UTF8.GetBytes(text);
            using (var fs = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);                                    // fsync: the bytes are on the disk before any rename
            }
            if (Parse(SafeRead(TempPath), c, out string why) == null)
            {
                TryDelete(TempPath);
                throw new IOException("save failed validation: " + why);
            }
            if (File.Exists(Path))
            {
                if (Parse(SafeRead(Path), c, out _) != null) ReplaceKeepingBackup();
                else { Quarantine(Path); File.Move(TempPath, Path); }   // a damaged save never becomes the backup
            }
            else File.Move(TempPath, Path);
        }

        void ReplaceKeepingBackup()
        {
            try { File.Replace(TempPath, Path, BackupPath, true); }
            catch (Exception ex) when (ex is PlatformNotSupportedException || ex is IOException)
            {
                // file systems without an atomic replace: copy the good save to the backup (flushed), then rename
                File.Copy(Path, BackupPath + ".tmp", true);
                using (var f = new FileStream(BackupPath + ".tmp", FileMode.Open, FileAccess.ReadWrite)) f.Flush(true);
                TryDelete(BackupPath); File.Move(BackupPath + ".tmp", BackupPath);
                TryDelete(Path); File.Move(TempPath, Path);
            }
        }

        /// <summary>Move a damaged file aside (kept for hand recovery), keeping only the newest few.</summary>
        void Quarantine(string file)
        {
            string dest = $"{Path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmssfff}";
            for (int n = 1; File.Exists(dest); n++) dest = $"{Path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{n}";
            File.Move(file, dest);
            var dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path));
            var old = Directory.GetFiles(dir, System.IO.Path.GetFileName(Path) + ".corrupt-*").OrderByDescending(f => f, StringComparer.Ordinal).Skip(KeepQuarantined);
            foreach (var f in old) TryDelete(f);
        }

        public IEnumerable<string> QuarantinedFiles()
        {
            var dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path));
            return Directory.Exists(dir) ? Directory.GetFiles(dir, System.IO.Path.GetFileName(Path) + ".corrupt-*") : Array.Empty<string>();
        }

        static string SafeRead(string p) { try { return File.ReadAllText(p, new UTF8Encoding(false, false)); } catch (Exception e) { Diag.Fallback("save read " + System.IO.Path.GetFileName(p), e); return null; } }
        static void TryDelete(string p) { try { if (File.Exists(p)) File.Delete(p); } catch (Exception e) { Diag.Fallback("save delete " + System.IO.Path.GetFileName(p), e); } }

        static bool Extends(List<LedgerEvent> older, List<LedgerEvent> newer)
        {
            if (newer.Count <= older.Count) return false;
            for (int i = 0; i < older.Count; i++) if (!older[i].Equals(newer[i])) return false;
            return true;
        }

        public List<LedgerEvent> Load(Catalog c, out LoadStatus status, out string why)
        {
            bool anyFile = File.Exists(Path) || File.Exists(BackupPath) || File.Exists(TempPath);
            if (!anyFile) { status = LoadStatus.Fresh; why = null; return new List<LedgerEvent>(); }
            string whyMain = "missing", whyTemp = "none", whyBak = "missing";
            var main = File.Exists(Path) ? Parse(SafeRead(Path), c, out whyMain) : null;
            var tmp = File.Exists(TempPath) ? Parse(SafeRead(TempPath), c, out whyTemp) : null;
            // the ledger only grows, so a fully written temp that extends the save is the player's newest progress
            if (tmp != null && (main == null || Extends(main, tmp)))
            {
                status = LoadStatus.RecoveredInterruptedSave;
                why = main == null ? $"save: {whyMain}; an interrupted save was complete and is used" : "an interrupted save was complete and extends the save; it is used";
                return tmp;
            }
            if (tmp != null) whyTemp = "complete but not a continuation of the save (ignored)";
            if (main != null) { status = LoadStatus.Loaded; why = null; return main; }
            var bak = File.Exists(BackupPath) ? Parse(SafeRead(BackupPath), c, out whyBak) : null;
            if (bak != null) { status = LoadStatus.RecoveredFromBackup; why = $"save: {whyMain}"; return bak; }
            status = LoadStatus.CorruptStartedFresh;
            why = $"save: {whyMain}; backup: {whyBak}; interrupted save: {whyTemp}";
            return new List<LedgerEvent>();
        }
    }
}
