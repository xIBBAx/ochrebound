using System;
using System.Collections.Generic;
using System.Linq;
using Ochrebound.Core.Progress;

namespace Ochrebound.Core.World
{
    /// <summary>
    /// The town learns alongside the player. Every district has upgrade slots; a stage manifest says which
    /// variant each slot shows at each stage; world events (knowledge carried back into town) raise a
    /// district's stage. Upgrades swap slot variants in place, so the level is never rebuilt.
    /// Milestone 1: the player-facing cap is Stage 0. Only the dev simulator may raise it.
    /// </summary>
    public sealed class StageManifest
    {
        public sealed class Slot
        {
            public string Id;               // "market.lamps"
            public string[] VariantByStage; // index = stage
        }

        public readonly Dictionary<string, Slot[]> Districts = new Dictionary<string, Slot[]>();
        public readonly Dictionary<string, (string district, int toStage)> Events = new Dictionary<string, (string, int)>();

        public static StageManifest Margin()
        {
            var m = new StageManifest();
            m.Districts["market"] = new[]
            {
                new Slot { Id = "market.lamps", VariantByStage = new[] { "oil_lamps", "lantern_line", "lantern_line", "gas_mantles", "gas_mantles" } },
                new Slot { Id = "market.board", VariantByStage = new[] { "notice_board", "checked_board", "checked_board", "press_board", "press_board" } },
            };
            m.Districts["bridge"] = new[]
            {
                new Slot { Id = "bridge.rails", VariantByStage = new[] { "rope_rails", "braced_rails", "braced_rails", "iron_rails", "iron_rails" } },
                new Slot { Id = "bridge.lift", VariantByStage = new[] { "none", "rope_lift", "rope_lift", "brass_lift", "brass_lift" } },
            };
            m.Events["market.lanterns_hung"] = ("market", 1);
            m.Events["bridge.handrails_braced"] = ("bridge", 1);
            return m;
        }
    }

    public sealed class WorldEvolutionService
    {
        public const int PlayerFacingCapM1 = 0;
        readonly StageManifest manifest;
        public int Cap { get; }

        public WorldEvolutionService(StageManifest m, int cap = PlayerFacingCapM1) { manifest = m; Cap = cap; }

        /// <summary>A district's stage is the highest stage any applied event grants it, capped.</summary>
        public int StageOf(string district, State s)
        {
            int st = 0;
            foreach (var e in s.WorldEvents)
                if (manifest.Events.TryGetValue(e, out var g) && g.district == district) st = Math.Max(st, g.toStage);
            return Math.Min(st, Cap);
        }

        public string VariantOf(string slotId, State s)
        {
            foreach (var kv in manifest.Districts)
            {
                var slot = kv.Value.FirstOrDefault(x => x.Id == slotId);
                if (slot != null) return slot.VariantByStage[Math.Min(StageOf(kv.Key, s), slot.VariantByStage.Length - 1)];
            }
            throw new KeyNotFoundException(slotId);
        }

        public IEnumerable<(string slot, string variant)> Resolve(State s) =>
            manifest.Districts.SelectMany(kv => kv.Value.Select(x => (x.Id, VariantOf(x.Id, s))));
    }

    /// <summary>Dev-only: proves Stage 0 -> 1, persistence through a save, and idempotency. Never reachable
    /// from normal play (the game's service always uses the Stage 0 cap).</summary>
    public static class WorldSimulator
    {
        public static List<string> Run(string savePath)
        {
            var log = new List<string>();
            var c = Catalog.Milestone1();
            var m = StageManifest.Margin();
            var dev = new WorldEvolutionService(m, cap: 4);
            var player = new WorldEvolutionService(m);
            var p = new Progression(c);
            log.Add($"start: market.lamps={dev.VariantOf("market.lamps", p.State)} stage={dev.StageOf("market", p.State)}");
            bool first = p.TryRecord(new LedgerEvent(EventKind.WorldEvent, "market.lanterns_hung"), out _);
            bool again = p.TryRecord(new LedgerEvent(EventKind.WorldEvent, "market.lanterns_hung"), out string why);
            log.Add($"apply market.lanterns_hung: {first}; apply again: {again} ({why})");
            log.Add($"dev view: market.lamps={dev.VariantOf("market.lamps", p.State)} stage={dev.StageOf("market", p.State)}");
            log.Add($"player view (M1 cap 0): market.lamps={player.VariantOf("market.lamps", p.State)}");
            var store = new SaveStore(savePath);
            store.Write(p.Ledger, c);
            var loaded = store.Load(c, out var st, out _);
            var p2 = new Progression(c, loaded);
            log.Add($"after save/load ({st}): market.lamps={dev.VariantOf("market.lamps", p2.State)} events={p2.State.WorldEvents.Count}");
            return log;
        }
    }
}
