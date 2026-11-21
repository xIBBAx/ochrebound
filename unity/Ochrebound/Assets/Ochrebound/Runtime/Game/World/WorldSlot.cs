using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// One upgrade slot of a district (docs/WORLD_DESIGN.md, "Stage 0 to Stage 4"): the variants it can show, swapped in
    /// place so the level is never rebuilt. Milestone 1 ships Stage 0 to players; only the dev hook (DevWorldStage, editor
    /// and development builds) ever asks a slot for another variant. A variant without art is simply not listed, and the
    /// hook reports it instead of drawing a placeholder.
    /// </summary>
    public sealed class WorldSlot : MonoBehaviour
    {
        [Serializable] public sealed class Variant { public string Name; public GameObject Root; }
        public string Id;                                   // "market.board"
        public List<Variant> Variants = new List<Variant>();
        public string Showing { get; private set; }

        /// <summary>Show this variant in place; false (nothing changed) if it has no art in this build.</summary>
        public bool Show(string variant)
        {
            var v = Variants.Find(x => x.Name == variant);
            if (v == null || v.Root == null) return false;
            foreach (var x in Variants) if (x.Root != null) x.Root.SetActive(x == v);
            Showing = variant;
            return true;
        }
    }
}
