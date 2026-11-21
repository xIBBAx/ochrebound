using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ochrebound.Core.Progress;

namespace Ochrebound.Tests
{
    /// <summary>
    /// Every state Milestone 1's economy can reach, explored to closure (not sampled), with every invariant checked at
    /// every state. One reduction, sound by symmetry: the eight Inkmark claims are interchangeable (same value, no
    /// preconditions, independent), so they are taken in a fixed order; every other event is tried in every state.
    /// No Proof-Seal events: Milestone 1 has no chapter, so the game cannot record one. A second pass then grants the
    /// seals from every reachable state to prove no purchase can ever block a mandatory Pillar.
    /// </summary>
    public class EconomyInvariantTests
    {
        static string Key(State s) =>
            $"{s.Character}|{s.Inkmarks}|{string.Join(",", s.Claims.OrderBy(x => x, StringComparer.Ordinal))}|{string.Join(",", s.Seals.OrderBy(x => x, StringComparer.Ordinal))}|" +
            $"{string.Join(",", s.Owned.OrderBy(x => x, StringComparer.Ordinal))}|{string.Join(",", s.Equipped.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + kv.Value))}|" +
            $"{string.Join(",", s.Pillars.OrderBy(x => x, StringComparer.Ordinal))}|{string.Join(",", s.WorldEvents.OrderBy(x => x, StringComparer.Ordinal))}";

        static List<LedgerEvent> Alphabet(Catalog c)
        {
            var a = new List<LedgerEvent>();
            foreach (var ch in c.Characters) a.Add(new LedgerEvent(EventKind.CharacterChosen, ch));
            a.Add(new LedgerEvent(EventKind.CharacterChosen, "nobody"));
            foreach (var it in c.Items.Keys) { a.Add(new LedgerEvent(EventKind.ItemPurchased, it)); foreach (var ch in c.Characters) a.Add(new LedgerEvent(EventKind.ItemEquipped, it, ch)); }
            a.Add(new LedgerEvent(EventKind.ItemPurchased, "no_such_item"));
            foreach (var p in c.Pillars.Keys) a.Add(new LedgerEvent(EventKind.PillarUnlocked, p));
            foreach (var w in c.WorldEvents) a.Add(new LedgerEvent(EventKind.WorldEvent, w));
            return a;
        }

        [Test]
        public void EveryReachableStateKeepsTheRules()
        {
            var c = Catalog.Milestone1();
            var alphabet = Alphabet(c);
            var claims = c.InkmarkClaims.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
            var starters = new HashSet<string>(c.Items.Values.Where(i => i.Price == 0 && i.RequiresSeals.Length == 0).Select(i => i.Id));
            var seen = new Dictionary<string, List<LedgerEvent>>();
            var queue = new Queue<List<LedgerEvent>>();
            seen[Key(Rules.Fresh(c))] = new List<LedgerEvent>(); queue.Enqueue(new List<LedgerEvent>());
            long transitions = 0, refusals = 0;
            while (queue.Count > 0)
            {
                Assert.That(seen.Count, Is.LessThan(2_000_000), "the state space is finite and small; this guards the loop");
                var path = queue.Dequeue();
                var s = Rules.Replay(c, path, out int bad, out string why);
                Assert.That(s, Is.Not.Null, $"a path the explorer built is legal (event {bad}: {why})");

                // invariants
                int spent = s.Owned.Where(i => !starters.Contains(i)).Sum(i => c.Items[i].Price);
                Assert.That(s.Inkmarks, Is.GreaterThanOrEqualTo(0));
                Assert.That(s.Inkmarks, Is.EqualTo(s.Claims.Sum(x => c.InkmarkClaims[x]) - spent), "Inkmarks are exactly earned minus spent");
                Assert.That(s.Pillars.Contains("codex") || s.Pillars.Contains("opencode"), Is.False, "Codex and OpenCode never open without Proof-Seals");
                Assert.That(s.Owned.Any(i => c.Items[i].RequiresSeals.Length > 0), Is.False, "no seal item is ever owned without its seal");
                foreach (var kv in s.Equipped)
                {
                    var it = c.Items[kv.Value]; var parts = kv.Key.Split('/');
                    Assert.That(s.Owned.Contains(kv.Value) && it.Slot == parts[1] && (it.Character == "any" || it.Character == parts[0]), Is.True, kv.Key);
                }

                // successors: claims in order (symmetry), every other event in every state
                var next = new List<LedgerEvent>();
                int ci = s.Claims.Count; if (ci < claims.Count) next.Add(new LedgerEvent(EventKind.InkmarkClaimed, claims[ci]));
                if (ci > 0) Assert.That(Rules.Check(c, s, new LedgerEvent(EventKind.InkmarkClaimed, claims[0])), Is.Not.Null, "a claim is taken once");
                next.AddRange(alphabet);
                foreach (var e in next)
                {
                    if (Rules.Check(c, s, e) != null) { refusals++; continue; }
                    transitions++;
                    var p2 = new List<LedgerEvent>(path) { e };
                    var s2 = Rules.Replay(c, p2, out _, out _);
                    string k = Key(s2);
                    if (!seen.ContainsKey(k)) { seen[k] = p2; queue.Enqueue(p2); }
                }
            }

            // no purchase ever blocks a mandatory Pillar: from every reachable state, the seals open Codex, then OpenCode
            var claude = c.Seals.Where(x => x.StartsWith("seal_claude")).ToList();
            var codex = c.Seals.Where(x => x.StartsWith("seal_codex")).ToList();
            foreach (var path in seen.Values)
            {
                var p = new List<LedgerEvent>(path);
                p.AddRange(claude.Select(x => new LedgerEvent(EventKind.ProofSealEarned, x)));
                var s = Rules.Replay(c, p, out _, out _);
                Assert.That(Rules.Check(c, s, new LedgerEvent(EventKind.PillarUnlocked, "codex")), Is.Null);
                p.Add(new LedgerEvent(EventKind.PillarUnlocked, "codex"));
                p.AddRange(codex.Select(x => new LedgerEvent(EventKind.ProofSealEarned, x)));
                s = Rules.Replay(c, p, out _, out _);
                Assert.That(Rules.Check(c, s, new LedgerEvent(EventKind.PillarUnlocked, "opencode")), Is.Null);
            }
            TestContext.WriteLine($"Economy closure: {seen.Count} reachable states, {transitions} legal transitions, {refusals} refused events, every invariant held");
            Assert.That(seen.Count, Is.GreaterThan(500), "the exploration is not trivial");
        }
    }
}
