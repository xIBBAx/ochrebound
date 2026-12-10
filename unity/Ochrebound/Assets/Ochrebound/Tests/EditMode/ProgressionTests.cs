using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Ochrebound.Core.Cinema;
using Ochrebound.Core.Progress;
using Ochrebound.Core.World;

namespace Ochrebound.Tests
{
    public class ProgressionTests
    {
        static LedgerEvent E(EventKind k, string id, string arg = "") => new LedgerEvent(k, id, arg);
        static readonly string[] AllSeals = Catalog.Milestone1().Seals.OrderBy(s => s).ToArray();

        [Test]
        public void InkmarksAloneNeverOpenAPillar()
        {
            var p = new Progression(Catalog.Milestone1());
            foreach (var claim in p.Catalog.InkmarkClaims.Keys) Assert.IsTrue(p.TryRecord(E(EventKind.InkmarkClaimed, claim), out _));
            Assert.IsFalse(p.TryRecord(E(EventKind.PillarUnlocked, "codex"), out string why));
            StringAssert.Contains("Proof-Seals", why);
            Assert.IsFalse(p.TryRecord(E(EventKind.PillarUnlocked, "opencode"), out _));
            CollectionAssert.Contains(p.State.Pillars.ToList(), "claude_code");   // open-signalled from the start
        }

        [Test]
        public void ClaimsAreOneTimeAndBalancesNeverGoNegative()
        {
            var p = new Progression(Catalog.Milestone1());
            Assert.IsTrue(p.TryRecord(E(EventKind.InkmarkClaimed, "margin_token_0"), out _));
            Assert.IsFalse(p.TryRecord(E(EventKind.InkmarkClaimed, "margin_token_0"), out string why));
            Assert.AreEqual("already claimed", why);
            Assert.IsFalse(p.TryRecord(E(EventKind.ItemPurchased, "scarf_indigo"), out why));   // 25 > 5
            Assert.AreEqual("not enough Inkmarks", why);
            Assert.AreEqual(5, p.State.Inkmarks);
        }

        [Test]
        public void SealsAreEarnedOnceAndGatedItemsWaitForThem()
        {
            var p = new Progression(Catalog.Milestone1());
            foreach (var claim in p.Catalog.InkmarkClaims.Keys) p.TryRecord(E(EventKind.InkmarkClaimed, claim), out _);
            Assert.IsFalse(p.TryRecord(E(EventKind.ItemPurchased, "tunic_ochre"), out string why));
            Assert.AreEqual("requires a Proof-Seal", why);
            Assert.IsTrue(p.TryRecord(E(EventKind.ProofSealEarned, "seal_claude_1"), out _));
            Assert.IsFalse(p.TryRecord(E(EventKind.ProofSealEarned, "seal_claude_1"), out _));
            Assert.IsTrue(p.TryRecord(E(EventKind.ItemPurchased, "tunic_ochre"), out _));
        }

        [Test]
        public void EquipRequiresOwnershipAndTheRightCharacter()
        {
            var p = new Progression(Catalog.Milestone1());
            Assert.IsFalse(p.TryRecord(E(EventKind.ItemEquipped, "scarf_saffron", "ishia"), out _));
            Assert.IsFalse(p.TryRecord(E(EventKind.ItemEquipped, "coat_indigo", "ishia"), out string why));
            Assert.AreEqual("item belongs to the other character", why);
            Assert.AreEqual("scarf_vermilion", p.State.Equipped["ishia/scarf"]);
            Assert.AreEqual("coat_indigo", p.State.Equipped["kai/coat"]);
        }

        /// <summary>Property test: thousands of random, adversarial event orders. Whatever the player buys,
        /// equips or claims, finishing the chapters (earning the seals) always opens every Pillar.</summary>
        [Test]
        public void RandomPurchaseOrdersNeverSoftLockThePillars([Values(1, 2, 3, 4, 5)] int seed)
        {
            var c = Catalog.Milestone1();
            var rng = new Random(seed);
            var pool = new List<LedgerEvent>();
            pool.AddRange(c.InkmarkClaims.Keys.Select(k => E(EventKind.InkmarkClaimed, k)));
            pool.AddRange(c.Items.Keys.Select(k => E(EventKind.ItemPurchased, k)));
            pool.AddRange(c.Items.Keys.SelectMany(k => new[] { E(EventKind.ItemEquipped, k, "ishia"), E(EventKind.ItemEquipped, k, "kai") }));
            pool.AddRange(c.Seals.Select(k => E(EventKind.ProofSealEarned, k)));
            pool.AddRange(c.Pillars.Keys.Select(k => E(EventKind.PillarUnlocked, k)));
            for (int run = 0; run < 400; run++)
            {
                var p = new Progression(c);
                int spent = 0, earned = 0;
                for (int step = 0; step < 60; step++)
                {
                    var e = pool[rng.Next(pool.Count)];
                    int before = p.State.Inkmarks;
                    if (p.TryRecord(e, out _))
                    {
                        if (e.Kind == EventKind.ItemPurchased) spent += before - p.State.Inkmarks;
                        if (e.Kind == EventKind.InkmarkClaimed) earned += p.State.Inkmarks - before;
                    }
                    Assert.GreaterOrEqual(p.State.Inkmarks, 0);
                    Assert.AreEqual(earned - spent, p.State.Inkmarks);
                    Assert.IsTrue(p.State.Pillars.All(id => c.Pillars[id].RequiresSeals.All(p.State.Seals.Contains)), "a Pillar opened without its seals");
                }
                foreach (var s in AllSeals) p.TryRecord(E(EventKind.ProofSealEarned, s), out _);
                foreach (var id in c.Pillars.Keys)
                    Assert.IsTrue(p.State.Pillars.Contains(id) || p.TryRecord(E(EventKind.PillarUnlocked, id), out _), $"soft-lock: {id}");
                Assert.AreEqual(c.Pillars.Count, p.State.Pillars.Count);
                // and the rebuilt state from the ledger is identical (determinism of replay)
                var re = Rules.Replay(c, p.Ledger, out int bad, out _);
                Assert.AreEqual(-1, bad);
                Assert.AreEqual(p.State.Inkmarks, re.Inkmarks);
                CollectionAssert.AreEquivalent(p.State.Owned, re.Owned);
            }
        }

        /// <summary>Exhaustive state-space check. The 8 Stage 0 tokens are interchangeable (5 Inkmarks each), so
        /// a state is (tokens claimed, items bought, seals earned): at most 9 x 2^7 x 2^11 states (eleven seals: the First
        /// Pillar's five, then three each), all explored by BFS.
        /// In every reachable state the balance is non-negative and every Pillar stays reachable.</summary>
        [Test]
        public void EveryReachableEconomyStateKeepsEveryPillarReachable()
        {
            var c = Catalog.Milestone1();
            var buyable = c.Items.Values.Where(i => i.Price > 0 || i.RequiresSeals.Length > 0).OrderBy(i => i.Id).ToArray();
            var seals = AllSeals;
            int value = c.InkmarkClaims.Values.First();
            Assert.IsTrue(c.InkmarkClaims.Values.All(v => v == value), "abstraction needs equal token values");
            int nTok = c.InkmarkClaims.Count;
            var seen = new HashSet<long>();
            var q = new Queue<(int tok, int owned, int seal)>();
            q.Enqueue((0, 0, 0)); seen.Add(0);
            int states = 0;
            while (q.Count > 0)
            {
                var (tok, owned, seal) = q.Dequeue();
                states++;
                int spent = 0;
                for (int i = 0; i < buyable.Length; i++) if ((owned >> i & 1) != 0) spent += buyable[i].Price;
                int balance = tok * value - spent;
                Assert.GreaterOrEqual(balance, 0);
                // soft-lock freedom: from here, earning the missing seals unlocks every Pillar, independent of purchases
                int allSeals = (1 << seals.Length) - 1;
                foreach (var pl in c.Pillars.Values)
                    Assert.IsTrue(pl.RequiresSeals.All(r => (allSeals >> Array.IndexOf(seals, r) & 1) != 0));
                void Push(int t, int o, int s) { long key = ((long)t << 40) | ((long)o << 20) | (uint)s; if (seen.Add(key)) q.Enqueue((t, o, s)); }
                if (tok < nTok) Push(tok + 1, owned, seal);
                for (int i = 0; i < seals.Length; i++) if ((seal >> i & 1) == 0) Push(tok, owned, seal | 1 << i);
                for (int i = 0; i < buyable.Length; i++)
                {
                    if ((owned >> i & 1) != 0 || buyable[i].Price > balance) continue;
                    if (buyable[i].RequiresSeals.Any(r => (seal >> Array.IndexOf(seals, r) & 1) == 0)) continue;
                    Push(tok, owned | 1 << i, seal);
                }
            }
            Assert.AreEqual(states, seen.Count);
            // every token count x every seal combination is reachable with no purchases at all
            Assert.GreaterOrEqual(states, (nTok + 1) * (1 << seals.Length));
            TestContext.WriteLine($"reachable economy states explored: {states}");
        }

        [Test]
        public void ZeroCosmeticAndBuyEverythingRunsBothFinish()
        {
            var c = Catalog.Milestone1();
            foreach (bool buyAll in new[] { false, true })
            {
                var p = new Progression(c);
                foreach (var k in c.InkmarkClaims.Keys) p.TryRecord(E(EventKind.InkmarkClaimed, k), out _);
                foreach (var s in AllSeals)
                {
                    p.TryRecord(E(EventKind.ProofSealEarned, s), out _);
                    if (buyAll) foreach (var it in c.Items.Keys) p.TryRecord(E(EventKind.ItemPurchased, it), out _);
                }
                foreach (var id in p.UnlockablePillars().ToList()) Assert.IsTrue(p.TryRecord(E(EventKind.PillarUnlocked, id), out _));
                Assert.AreEqual(3, p.State.Pillars.Count);
            }
        }
    }

    public class SaveTests
    {
        string dir;
        [SetUp] public void Setup() { dir = Path.Combine(Path.GetTempPath(), "ochre_save_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); }
        [TearDown] public void Teardown() { try { Directory.Delete(dir, true); } catch (System.Exception e) { UnityEngine.Debug.LogWarning("ProgressionTests: temp folder not removed: " + e.Message); } }

        static List<LedgerEvent> Sample()
        {
            var p = new Progression(Catalog.Milestone1());
            p.TryRecord(new LedgerEvent(EventKind.CharacterChosen, "kai"), out _);
            for (int i = 0; i < 4; i++) p.TryRecord(new LedgerEvent(EventKind.InkmarkClaimed, $"margin_token_{i}"), out _);
            p.TryRecord(new LedgerEvent(EventKind.ItemPurchased, "coat_forest"), out _);
            p.TryRecord(new LedgerEvent(EventKind.ItemEquipped, "coat_forest", "kai"), out _);
            return p.Ledger;
        }

        [Test]
        public void RoundTripRebuildsTheSameState()
        {
            var c = Catalog.Milestone1();
            var s = new SaveStore(Path.Combine(dir, "save.ochre"));
            s.Write(Sample(), c);
            var back = s.Load(c, out var st, out _);
            Assert.AreEqual(LoadStatus.Loaded, st);
            var p = new Progression(c, back);
            Assert.AreEqual("kai", p.State.Character);
            Assert.AreEqual(0, p.State.Inkmarks);
            Assert.AreEqual("coat_forest", p.State.Equipped["kai/coat"]);
        }

        [Test]
        public void TornOrDamagedSaveFallsBackToTheLastGoodOne()
        {
            var c = Catalog.Milestone1();
            var path = Path.Combine(dir, "save.ochre");
            var s = new SaveStore(path);
            var a = Sample();
            s.Write(a.Take(3).ToList(), c);
            s.Write(a, c);                                   // first good file is now the .bak
            var bytes = File.ReadAllBytes(path);
            File.WriteAllBytes(path, bytes.Take(bytes.Length / 2).ToArray());   // torn write
            var back = s.Load(c, out var st, out _);
            Assert.AreEqual(LoadStatus.RecoveredFromBackup, st);
            Assert.AreEqual(3, back.Count);
            bytes[bytes.Length / 3] ^= 0x20;                 // flipped bit, full length
            File.WriteAllBytes(path, bytes);
            s.Load(c, out st, out _);
            Assert.AreEqual(LoadStatus.RecoveredFromBackup, st);
        }

        [Test]
        public void HandEditedImpossibleStatesAreRefused()
        {
            var c = Catalog.Milestone1();
            var forged = new List<LedgerEvent> { new LedgerEvent(EventKind.PillarUnlocked, "codex") };
            string text = SaveStore.Serialize(forged);                   // valid checksum, impossible ledger
            Assert.IsNull(SaveStore.Parse(text, c, out string why));
            StringAssert.Contains("impossible state", why);
            var twice = new List<LedgerEvent> { new LedgerEvent(EventKind.InkmarkClaimed, "margin_token_1"), new LedgerEvent(EventKind.InkmarkClaimed, "margin_token_1") };
            Assert.IsNull(SaveStore.Parse(SaveStore.Serialize(twice), c, out _));
            var path = Path.Combine(dir, "save.ochre");
            File.WriteAllText(path, text);
            new SaveStore(path).Load(c, out var st, out _);
            Assert.AreEqual(LoadStatus.CorruptStartedFresh, st);
        }

        [Test]
        public void OldSchemaMigratesForward()
        {
            var c = Catalog.Milestone1();
            string body = "OCHREBOUND-SAVE 0\nInkmark|margin_token_2\n";
            string text = body + "SHA256 " + Hash(body) + "\n";
            var ev = SaveStore.Parse(text, c, out string why);
            Assert.IsNotNull(ev, why);
            Assert.AreEqual(EventKind.InkmarkClaimed, ev[0].Kind);
        }

        static string Hash(string s)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return string.Concat(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s)).Select(b => b.ToString("x2")));
        }
    }

    public class WorldAndCinemaTests
    {
        [Test]
        public void StageZeroToOneIsIdempotentPersistentAndCappedForPlayers()
        {
            var path = Path.Combine(Path.GetTempPath(), "ochre_world_" + Guid.NewGuid().ToString("N"));
            var log = WorldSimulator.Run(path);
            foreach (var l in log) TestContext.WriteLine(l);
            StringAssert.Contains("market.lamps=oil_lamps stage=0", log[0]);
            StringAssert.Contains("apply market.lanterns_hung: True; apply again: False", log[1]);
            StringAssert.Contains("market.lamps=lantern_line stage=1", log[2]);
            StringAssert.Contains("player view (M1 cap 0): market.lamps=oil_lamps", log[3]);
            StringAssert.Contains("(Loaded): market.lamps=lantern_line events=1", log[4]);
            File.Delete(path);
        }

        [Test]
        public void HoldToSkipJumpsToTheEndAndHandsBackCleanly()
        {
            var s = new CinematicSession(10.0, new[] { new Caption { Start = 1, End = 3, Text = "Morning, one page." } });
            s.Play();
            Assert.IsTrue(s.InputLocked);
            for (int i = 0; i < 30; i++) s.Tick(1 / 60.0, false);
            Assert.AreEqual("Morning, one page.", s.CaptionAt(2.0));
            Assert.IsNull(s.CaptionAt(4.0));
            int steps = 0;
            while (s.Phase == SessionPhase.Playing) { s.Tick(1 / 60.0, true); steps++; }
            Assert.AreEqual(60, steps, 1, "one second of holding skips");
            Assert.IsTrue(s.WasSkipped);
            s.Tick(1 / 60.0, true);
            Assert.AreEqual(SessionPhase.HandingBack, s.Phase);
            Assert.AreEqual(10.0, s.Time);
            for (int i = 0; i < 30; i++) s.Tick(1 / 60.0, false);
            Assert.AreEqual(SessionPhase.Done, s.Phase);
            Assert.IsFalse(s.InputLocked);
        }

        [Test]
        public void ParallaxAndReducedMotionKeepComposition()
        {
            Assert.AreEqual(-10.0, CinematicSession.ParallaxOffset(10, 0), 1e-9);    // play plane moves with the world
            Assert.AreEqual(0.0, CinematicSession.ParallaxOffset(10, 1), 1e-9);      // sky fixed to the camera
            Assert.AreEqual(-2.0, CinematicSession.ParallaxOffset(10, 0.8), 1e-9);
            Assert.AreEqual(0.35, CinematicSession.DampMotion(1.0, 0.35), 1e-9);
            Assert.AreEqual(0.0, CinematicSession.DampMotion(1.0, 0.0), 1e-9);
        }
    }
}
