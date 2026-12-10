using System;
using System.Collections.Generic;
using System.Linq;

namespace Ochrebound.Core.Progress
{
    /// <summary>What happened, in order. Balances and unlocks are never stored: they are recomputed by
    /// replaying this list through <see cref="Rules"/>, so a save can only hold states the rules allow.</summary>
    public enum EventKind { CharacterChosen, InkmarkClaimed, ProofSealEarned, ItemPurchased, ItemEquipped, PillarUnlocked, WorldEvent }

    public readonly struct LedgerEvent : IEquatable<LedgerEvent>
    {
        public readonly EventKind Kind;
        public readonly string Id;      // claim id, seal id, item id, pillar id, world event id, character id
        public readonly string Arg;     // equip: the character the item is equipped on; otherwise empty
        public LedgerEvent(EventKind kind, string id, string arg = "") { Kind = kind; Id = id ?? ""; Arg = arg ?? ""; }
        public bool Equals(LedgerEvent o) => Kind == o.Kind && Id == o.Id && Arg == o.Arg;
        public override bool Equals(object o) => o is LedgerEvent e && Equals(e);
        public override int GetHashCode() => (Kind, Id, Arg).GetHashCode();
        public override string ToString() => $"{Kind}:{Id}:{Arg}";
    }

    public sealed class Item
    {
        public string Id, Slot, Character, Name;   // Character "any" or "ishia"/"kai"
        public int Price;                          // Inkmarks; 0 = starter (owned from the start)
        public string[] RequiresSeals = Array.Empty<string>();
    }

    public sealed class Pillar
    {
        public string Id;
        public string[] RequiresSeals = Array.Empty<string>();   // never Inkmarks: see PROGRESSION_AND_ECONOMY.md
        public bool OpenFromStart;
    }

    /// <summary>The whole economy as data. Two currencies that never mix:
    /// Inkmarks (spendable; only cosmetics cost them) and Proof-Seals (earned once per mandatory chapter;
    /// never spent; the only thing Pillars require).</summary>
    public sealed class Catalog
    {
        public readonly Dictionary<string, int> InkmarkClaims = new Dictionary<string, int>();   // one-time sources
        public readonly HashSet<string> Seals = new HashSet<string>();
        public readonly Dictionary<string, Item> Items = new Dictionary<string, Item>();
        public readonly Dictionary<string, Pillar> Pillars = new Dictionary<string, Pillar>();
        public readonly HashSet<string> WorldEvents = new HashSet<string>();
        public readonly HashSet<string> Characters = new HashSet<string> { "ishia", "kai" };

        /// <summary>The First Pillar's path is five mandatory chapters (docs/STORY.md: the Desk wakes, three things that
        /// hold weight, the smooth page), one Proof-Seal each; the Second and Third Pillars' paths are planned at three.</summary>
        public const int FirstPillarSeals = 5, LaterPillarSeals = 3;

        /// <summary>Milestone 1's catalog: the Stage 0 practice tokens, the Pillars' chapter seals (the First Pillar's are
        /// pressed by the story's chapters; the others are planned), a compact wardrobe of dyes, and the three Pillars.</summary>
        public static Catalog Milestone1()
        {
            var c = new Catalog();
            for (int i = 0; i < 8; i++) c.InkmarkClaims[$"margin_token_{i}"] = 5;          // 40 in Stage 0
            foreach (var p in new[] { "claude", "codex", "opencode" })
                for (int i = 1; i <= (p == "claude" ? FirstPillarSeals : LaterPillarSeals); i++) c.Seals.Add($"seal_{p}_{i}");
            string[] Path(string p, int n) { var r = new string[n]; for (int i = 0; i < n; i++) r[i] = $"seal_{p}_{i + 1}"; return r; }
            void Add(string id, string slot, string ch, string name, int price, params string[] seals) =>
                c.Items[id] = new Item { Id = id, Slot = slot, Character = ch, Name = name, Price = price, RequiresSeals = seals };
            Add("scarf_vermilion", "scarf", "ishia", "Vermilion wool (Noor's knitting)", 0);
            Add("scarf_saffron", "scarf", "ishia", "Saffron-dyed wool", 15);
            Add("scarf_indigo", "scarf", "ishia", "Indigo-dyed wool", 25);
            Add("tunic_teal", "tunic", "ishia", "Teal tunic", 0);
            Add("tunic_madder", "tunic", "ishia", "Madder-red tunic", 20);
            Add("tunic_ochre", "tunic", "ishia", "Ochre tunic, gold thread", 30, "seal_claude_1");
            Add("coat_indigo", "coat", "kai", "Indigo drafting coat (Idris's)", 0);
            Add("coat_forest", "coat", "kai", "Forest-green coat", 20);
            Add("coat_oxblood", "coat", "kai", "Oxblood coat", 30, "seal_claude_1");
            Add("scarf_rust", "scarf", "kai", "Rust wool", 0);
            Add("scarf_ash", "scarf", "kai", "Ash-grey wool", 15);
            c.Pillars["claude_code"] = new Pillar { Id = "claude_code", OpenFromStart = true };
            // the whole First Pillar path tunes the second channel; the first two paths tune the third
            c.Pillars["codex"] = new Pillar { Id = "codex", RequiresSeals = Path("claude", FirstPillarSeals) };
            c.Pillars["opencode"] = new Pillar { Id = "opencode", RequiresSeals = Path("claude", FirstPillarSeals).Concat(Path("codex", LaterPillarSeals)).ToArray() };
            c.WorldEvents.Add("market.lanterns_hung");
            c.WorldEvents.Add("bridge.handrails_braced");
            return c;
        }
    }

    public sealed class State
    {
        public string Character = "ishia";
        public int Inkmarks;
        public readonly HashSet<string> Claims = new HashSet<string>();
        public readonly HashSet<string> Seals = new HashSet<string>();
        public readonly HashSet<string> Owned = new HashSet<string>();
        public readonly Dictionary<string, string> Equipped = new Dictionary<string, string>();   // "ishia/scarf" -> item
        public readonly HashSet<string> Pillars = new HashSet<string>();
        public readonly HashSet<string> WorldEvents = new HashSet<string>();
    }

    /// <summary>The only place progress rules live. Check() says whether an event is legal now;
    /// Replay() rebuilds a State from a ledger and refuses any ledger containing an illegal event.</summary>
    public static class Rules
    {
        public static State Fresh(Catalog c)
        {
            var s = new State();
            foreach (var it in c.Items.Values.Where(i => i.Price == 0 && i.RequiresSeals.Length == 0))
            {
                s.Owned.Add(it.Id);
                foreach (var ch in it.Character == "any" ? c.Characters.ToArray() : new[] { it.Character })
                    if (!s.Equipped.ContainsKey($"{ch}/{it.Slot}")) s.Equipped[$"{ch}/{it.Slot}"] = it.Id;
            }
            foreach (var p in c.Pillars.Values.Where(p => p.OpenFromStart)) s.Pillars.Add(p.Id);
            return s;
        }

        public static string Check(Catalog c, State s, LedgerEvent e)
        {
            switch (e.Kind)
            {
                case EventKind.CharacterChosen:
                    return c.Characters.Contains(e.Id) ? null : "unknown character";
                case EventKind.InkmarkClaimed:
                    if (!c.InkmarkClaims.ContainsKey(e.Id)) return "unknown claim";
                    return s.Claims.Contains(e.Id) ? "already claimed" : null;
                case EventKind.ProofSealEarned:
                    if (!c.Seals.Contains(e.Id)) return "unknown seal";
                    return s.Seals.Contains(e.Id) ? "seal already earned" : null;
                case EventKind.ItemPurchased:
                {
                    if (!c.Items.TryGetValue(e.Id, out var it)) return "unknown item";
                    if (s.Owned.Contains(e.Id)) return "already owned";
                    if (it.RequiresSeals.Any(x => !s.Seals.Contains(x))) return "requires a Proof-Seal";
                    return s.Inkmarks < it.Price ? "not enough Inkmarks" : null;
                }
                case EventKind.ItemEquipped:
                {
                    if (!c.Items.TryGetValue(e.Id, out var it)) return "unknown item";
                    if (!s.Owned.Contains(e.Id)) return "not owned";
                    if (!c.Characters.Contains(e.Arg)) return "unknown character";
                    return it.Character != "any" && it.Character != e.Arg ? "item belongs to the other character" : null;
                }
                case EventKind.PillarUnlocked:
                {
                    if (!c.Pillars.TryGetValue(e.Id, out var p)) return "unknown pillar";
                    if (s.Pillars.Contains(e.Id)) return "already unlocked";
                    return p.RequiresSeals.Any(x => !s.Seals.Contains(x)) ? "requires Proof-Seals" : null;
                }
                case EventKind.WorldEvent:
                    if (!c.WorldEvents.Contains(e.Id)) return "unknown world event";
                    return s.WorldEvents.Contains(e.Id) ? "already applied" : null;
            }
            return "unknown event";
        }

        public static void Apply(Catalog c, State s, LedgerEvent e)
        {
            switch (e.Kind)
            {
                case EventKind.CharacterChosen: s.Character = e.Id; break;
                case EventKind.InkmarkClaimed: s.Claims.Add(e.Id); s.Inkmarks += c.InkmarkClaims[e.Id]; break;
                case EventKind.ProofSealEarned: s.Seals.Add(e.Id); break;
                case EventKind.ItemPurchased: s.Owned.Add(e.Id); s.Inkmarks -= c.Items[e.Id].Price; break;
                case EventKind.ItemEquipped: s.Equipped[$"{e.Arg}/{c.Items[e.Id].Slot}"] = e.Id; break;
                case EventKind.PillarUnlocked: s.Pillars.Add(e.Id); break;
                case EventKind.WorldEvent: s.WorldEvents.Add(e.Id); break;
            }
        }

        /// <summary>Rebuild state; returns null and the index of the first illegal event if the ledger is impossible.</summary>
        public static State Replay(Catalog c, IReadOnlyList<LedgerEvent> ledger, out int badIndex, out string why)
        {
            var s = Fresh(c);
            for (int i = 0; i < ledger.Count; i++)
            {
                why = Check(c, s, ledger[i]);
                if (why != null) { badIndex = i; return null; }
                Apply(c, s, ledger[i]);
            }
            badIndex = -1; why = null;
            return s;
        }
    }

    /// <summary>A ledger plus its current state; the game's single entry point for progress changes.</summary>
    public sealed class Progression
    {
        public readonly Catalog Catalog;
        public readonly List<LedgerEvent> Ledger = new List<LedgerEvent>();
        public State State { get; private set; }

        public Progression(Catalog c, IEnumerable<LedgerEvent> ledger = null)
        {
            Catalog = c;
            State = Rules.Fresh(c);
            if (ledger == null) return;
            foreach (var e in ledger) if (!TryRecord(e, out var why)) throw new InvalidOperationException($"impossible ledger: {e} ({why})");
        }

        public bool TryRecord(LedgerEvent e, out string why)
        {
            why = Rules.Check(Catalog, State, e);
            if (why != null) return false;
            Rules.Apply(Catalog, State, e);
            Ledger.Add(e);
            return true;
        }

        /// <summary>Pillars whose requirements are met but which are not yet recorded as unlocked.</summary>
        public IEnumerable<string> UnlockablePillars() =>
            Catalog.Pillars.Values.Where(p => !State.Pillars.Contains(p.Id) && p.RequiresSeals.All(State.Seals.Contains)).Select(p => p.Id);
    }
}
