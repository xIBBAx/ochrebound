using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// The compact wardrobe: dyes for the garments each character actually wears. A dye re-colours one paint
    /// class of every drawing at runtime (Ochrebound/Sprite-Lit-Dye), so every item animates exactly like the
    /// original in every state (idle, run, skid, jump, wind) by construction: no extra frames, nothing to clip.
    /// </summary>
    public static class Wardrobe
    {
        public sealed class Dye { public string Item, Character, Slot, Class; public Color Srgb; public bool Original; }

        static Dye D(string item, string ch, string slot, string cls, string hex)
        {
            ColorUtility.TryParseHtmlString(hex ?? "#ffffff", out var c);
            return new Dye { Item = item, Character = ch, Slot = slot, Class = cls, Srgb = c, Original = hex == null };
        }

        public static readonly List<Dye> Dyes = new List<Dye>
        {
            D("scarf_vermilion", "ishia", "scarf", "scarf", null),
            D("scarf_saffron",   "ishia", "scarf", "scarf", "#d29a35"),
            D("scarf_indigo",    "ishia", "scarf", "scarf", "#3e548f"),
            D("tunic_teal",      "ishia", "tunic", "tunic", null),
            D("tunic_madder",    "ishia", "tunic", "tunic", "#8c3b2f"),
            D("tunic_ochre",     "ishia", "tunic", "tunic", "#b7812f"),
            D("coat_indigo",     "kai",   "coat",  "coat",  null),
            D("coat_forest",     "kai",   "coat",  "coat",  "#3d5a3e"),
            D("coat_oxblood",    "kai",   "coat",  "coat",  "#682c2a"),
            D("scarf_rust",      "kai",   "scarf", "scarf", null),
            D("scarf_ash",       "kai",   "scarf", "scarf", "#8d8985"),
        };

        public static IEnumerable<Dye> For(string character, string slot)
        {
            foreach (var d in Dyes) if (d.Character == character && d.Slot == slot) yield return d;
        }

        static readonly string[] kaiSlots = { "coat", "scarf" }, ishiaSlots = { "scarf", "tunic" };
        /// <summary>The character's dye slots. Shared arrays (DyeApplier reads them every frame): read, never modify.</summary>
        public static string[] Slots(string character) => character == "kai" ? kaiSlots : ishiaSlots;

        /// <summary>The dye with this item id, or null (a plain loop: called every frame, no closure).</summary>
        public static Dye Find(string item)
        {
            for (int i = 0; i < Dyes.Count; i++) if (Dyes[i].Item == item) return Dyes[i];
            return null;
        }
    }
}
