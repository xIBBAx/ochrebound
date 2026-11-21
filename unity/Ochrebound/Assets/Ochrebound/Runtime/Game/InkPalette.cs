using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// The inks text is printed in. Hierarchy is carried by ink colour at full opacity, never by transparency: this
    /// project blends in linear light, where 15 % paper showing through dark ink takes it from ~10:1 to ~4.2:1. Every
    /// ink holds >= 4.5:1 on the lit paper slip (tools/qa/type_check.py measures each text against what is behind it).
    /// </summary>
    public static class InkPalette
    {
        public static readonly Color Ink = new Color(0.165f, 0.11f, 0.09f);      // primary
        public static readonly Color Soft = new Color(0.33f, 0.25f, 0.20f);      // secondary: notes, meanings, hints
        public static readonly Color Muted = new Color(0.36f, 0.30f, 0.26f);     // locked items (still readable)
        public static readonly Color Stamp = new Color(0.72f, 0.2f, 0.14f);      // the rubber stamp (a decal)
    }
}
