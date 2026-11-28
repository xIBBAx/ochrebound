using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using Ochrebound.Core.Progress;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The save under every kind of damage that matters (docs/PROGRESSION_AND_ECONOMY.md, "Saves"). Each case writes real
    /// files and loads them: the outcome must be the right status, an honest reason, and exactly a ledger the game wrote
    /// and the rules accept. Nothing is ever invented.
    /// </summary>
    public class SaveHardeningTests
    {
        string dir;
        Catalog c;
        [SetUp] public void Make() { dir = Path.Combine(Path.GetTempPath(), "ochre_save_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); c = Catalog.Milestone1(); }
        [TearDown] public void Clean() { try { Directory.Delete(dir, true); } catch (System.Exception e) { UnityEngine.Debug.LogWarning("SaveHardeningTests: temp folder not removed: " + e.Message); } }

        SaveStore Store() => new SaveStore(Path.Combine(dir, "progress.ochre"));
        static List<LedgerEvent> Claims(int n) => Enumerable.Range(0, n).Select(i => new LedgerEvent(EventKind.InkmarkClaimed, $"margin_token_{i}")).ToList();
        static string Sha(string s) { using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(s)).Select(b => b.ToString("x2"))); }
        static string Signed(string body) => body + "SHA256 " + Sha(body) + "\n";

        List<LedgerEvent> Load(SaveStore s, out LoadStatus st, out string why) => s.Load(c, out st, out why);

        [Test] public void NoFilesIsAFreshStart()
        {
            var l = Load(Store(), out var st, out _);
            Assert.That(st, Is.EqualTo(LoadStatus.Fresh)); Assert.That(l, Is.Empty);
        }

        [Test] public void AGoodSaveLoadsExactly()
        {
            var s = Store(); s.Write(Claims(3), c);
            Assert.That(Load(s, out var st, out _), Is.EqualTo(Claims(3))); Assert.That(st, Is.EqualTo(LoadStatus.Loaded));
        }

        [Test] public void TruncatedSaveFallsBackToTheBackup()
        {
            var s = Store(); s.Write(Claims(2), c); s.Write(Claims(3), c);          // backup = 2 claims, save = 3
            var text = File.ReadAllText(s.Path); File.WriteAllText(s.Path, text.Substring(0, text.Length / 2));
            var l = Load(s, out var st, out var why);
            Assert.That(st, Is.EqualTo(LoadStatus.RecoveredFromBackup)); Assert.That(l, Is.EqualTo(Claims(2))); StringAssert.Contains("save:", why);
        }

        [Test] public void AFlippedByteIsCaughtByTheChecksum()
        {
            var s = Store(); s.Write(Claims(3), c);
            var b = File.ReadAllBytes(s.Path); b[b.Length / 3] ^= 0x20; File.WriteAllBytes(s.Path, b);
            var l = Load(s, out var st, out var why);
            Assert.That(st, Is.EqualTo(LoadStatus.CorruptStartedFresh)); Assert.That(l, Is.Empty); StringAssert.Contains("checksum", why);
        }

        [Test] public void GarbageAndEmptyFilesAreNotSaves()
        {
            var s = Store();
            File.WriteAllText(s.Path, "\u0001\u0002not a save at all");
            Load(s, out var st, out var why); Assert.That(st, Is.EqualTo(LoadStatus.CorruptStartedFresh)); StringAssert.Contains("not an Ochrebound save", why);
            File.WriteAllText(s.Path, "");
            Load(s, out st, out why); Assert.That(st, Is.EqualTo(LoadStatus.CorruptStartedFresh)); StringAssert.Contains("empty", why);
        }

        [Test] public void AMissingSaveWithABackupRecovers()
        {
            var s = Store(); s.Write(Claims(1), c); s.Write(Claims(2), c);
            File.Delete(s.Path);
            Assert.That(Load(s, out var st, out _), Is.EqualTo(Claims(1))); Assert.That(st, Is.EqualTo(LoadStatus.RecoveredFromBackup));
        }

        [Test] public void BothBadStartsFreshAndSaysWhy()
        {
            var s = Store(); s.Write(Claims(1), c); s.Write(Claims(2), c);
            File.WriteAllText(s.Path, "junk"); File.WriteAllText(s.BackupPath, "OCHREBOUND-SAVE 1\nInkmarkClaimed|margin_token_0|\n");   // no checksum
            var l = Load(s, out var st, out var why);
            Assert.That(st, Is.EqualTo(LoadStatus.CorruptStartedFresh)); Assert.That(l, Is.Empty);
            StringAssert.Contains("backup:", why);
        }

        [Test] public void AFutureSchemaIsRefusedNotGuessed()
        {
            var s = Store();
            File.WriteAllText(s.Path, Signed("OCHREBOUND-SAVE 99\nInkmarkClaimed|margin_token_0|\n"));
            Load(s, out var st, out var why);
            Assert.That(st, Is.EqualTo(LoadStatus.CorruptStartedFresh)); StringAssert.Contains("unknown schema", why);
        }

        [Test] public void AnImpossibleLedgerIsRefusedEvenWithAValidChecksum()
        {
            var s = Store();
            File.WriteAllText(s.Path, Signed("OCHREBOUND-SAVE 1\nItemPurchased|scarf_indigo|\n"));     // 25 Inkmarks never earned
            Load(s, out var st, out var why);
            Assert.That(st, Is.EqualTo(LoadStatus.CorruptStartedFresh)); StringAssert.Contains("impossible state", why);
            Assert.Throws<IOException>(() => s.Write(new List<LedgerEvent> { new LedgerEvent(EventKind.PillarUnlocked, "codex") }, c), "the game never writes an impossible ledger either");
        }

        [Test] public void ACrashBetweenWriteAndReplaceKeepsTheNewestProgress()
        {
            var s = Store(); s.Write(Claims(2), c);
            File.WriteAllText(s.TempPath, SaveStore.Serialize(Claims(3)));        // fully written, never renamed
            var l = Load(s, out var st, out _);
            Assert.That(st, Is.EqualTo(LoadStatus.RecoveredInterruptedSave)); Assert.That(l, Is.EqualTo(Claims(3)));
        }

        [Test] public void ATornOrUnrelatedTempIsIgnored()
        {
            var s = Store(); s.Write(Claims(3), c);
            var t = SaveStore.Serialize(Claims(4)); File.WriteAllText(s.TempPath, t.Substring(0, t.Length - 20));
            Assert.That(Load(s, out var st, out _), Is.EqualTo(Claims(3))); Assert.That(st, Is.EqualTo(LoadStatus.Loaded));
            File.WriteAllText(s.TempPath, SaveStore.Serialize(new List<LedgerEvent> { new LedgerEvent(EventKind.InkmarkClaimed, "margin_token_7") }));
            Assert.That(Load(s, out st, out _), Is.EqualTo(Claims(3)), "complete but not a continuation of the save");
        }

        [Test] public void ADamagedSaveNeverPushesOutAGoodBackup()
        {
            var s = Store(); s.Write(Claims(1), c); s.Write(Claims(2), c);            // backup = 1, save = 2
            File.WriteAllText(s.Path, "damaged");
            s.Write(Claims(4), c);
            Assert.That(SaveStore.Parse(File.ReadAllText(s.BackupPath), c, out _), Is.EqualTo(Claims(1)), "the good backup survives");
            Assert.That(Load(s, out var st, out _), Is.EqualTo(Claims(4))); Assert.That(st, Is.EqualTo(LoadStatus.Loaded));
            Assert.That(s.QuarantinedFiles().Count(), Is.EqualTo(1), "the damaged file is kept aside, not deleted");
        }

        [Test] public void OnlyTheNewestDamagedFilesAreKept()
        {
            var s = Store(); s.Write(Claims(1), c);
            for (int i = 0; i < 5; i++) { File.WriteAllText(s.Path, "damaged " + i); s.Write(Claims(1 + (i % 2)), c); System.Threading.Thread.Sleep(5); }
            Assert.That(s.QuarantinedFiles().Count(), Is.EqualTo(SaveStore.KeepQuarantined));
        }

        [Test] public void APrototypeSaveIsMigrated()
        {
            var s = Store();
            File.WriteAllText(s.Path, Signed("OCHREBOUND-SAVE 0\nInkmark|margin_token_0\nInkmark|margin_token_1\n"));
            Assert.That(Load(s, out var st, out _), Is.EqualTo(Claims(2))); Assert.That(st, Is.EqualTo(LoadStatus.Loaded));
        }
    }
}
