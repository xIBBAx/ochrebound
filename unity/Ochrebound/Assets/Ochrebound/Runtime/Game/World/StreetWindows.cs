namespace Ochrebound.Game.World
{
    /// <summary>
    /// The street's lit windows at night, measured on the panel paintings themselves (10 Dec 2026). The first lights
    /// (art/spec/world/night_lights.json, fourteen of them) were placed on night captures: most sat roughly on their
    /// windows, but the printer's lit rectangle hung 16 cm above its window (the bottom of the lattice stayed dark), the
    /// potter's shutters were lit 11 cm to the right in a box too tall and too narrow, the banked oven's glow was too wide
    /// and off its mouth, and the smith's shutters were 8 cm high. Worse, every light was a flat rectangle laid over arched,
    /// latticed and shuttered windows, so the frames, the bars and the shutter boards glowed as much as the glass.
    /// Each window here was boxed on a 5 cm grid over its panel and its opening's dark pixels found (the brightness
    /// ramp Lo..Hi, display values 0..1): the NightPane shader lights only those, so the light takes the window's shape.
    /// Six windows the bake had left unlit were added (one on L4, five on L3); the crane tower's window under the balcony
    /// plate is left dark. Every centre is on an opaque pixel of its panel (EditMode: StreetWindowTests).
    /// Positions are plane-local metres, the same coordinates as night_lights.json (whose boxes now agree with these).
    /// NightOfTheBasin moves the baked lights onto these boxes and builds the new ones when the scene starts.
    /// </summary>
    public static class StreetWindows
    {
        public enum Kind { Window, Shutter, Door, Embers }

        public readonly struct Light
        {
            public readonly string Name, Plane, Panel;
            public readonly float X, Y, W, H, Lo, Hi;
            public readonly Kind Kind;
            public Light(string name, string plane, string panel, Kind kind, float x, float y, float w, float h, float lo, float hi)
            { Name = name; Plane = plane; Panel = panel; Kind = kind; X = x; Y = y; W = w; H = h; Lo = lo; Hi = hi; }
        }

        /// <summary>The pane quad is this much larger than the opening, so the edge fade falls on the frame.</summary>
        public const float PaneMargin = 1.12f;

        /// <summary>The spill on the wall round a lit window (times the opening).</summary>
        public const float SpillW = 2.6f, SpillH = 1.8f;

        /// <summary>A banked oven's glow (times its mouth).</summary>
        public const float EmbersW = 1.3f, EmbersH = 1.15f;

        /// <summary>How bright each kind's pane and spill are at full night (the lamps' weight scales both).</summary>
        public static float PaneAlpha(Kind k) => k == Kind.Door ? 1.0f : k == Kind.Shutter ? 0.90f : k == Kind.Embers ? 0f : 0.95f;
        public static float SpillAlpha(Kind k) => k == Kind.Window ? 0.20f : k == Kind.Embers ? 0.36f : 0.24f;

        const string L4 = "Plane L4", L3 = "Plane L3";

        public static readonly Light[] All =
        {
            new Light("printer's window",                     L4, "L4",           Kind.Window,   1.777f, 5.332f, 0.456f, 0.917f, 0.196f, 0.358f),
            new Light("smith's shutters",                     L4, "L4 (panel 2)", Kind.Shutter, 22.610f, 5.565f, 0.680f, 0.830f, 0.183f, 0.266f),
            new Light("round house door",                     L4, "L4 (panel 2)", Kind.Door,    25.930f, 2.675f, 0.260f, 0.850f, 0.400f, 0.560f),
            new Light("round house window",                   L4, "L4 (panel 2)", Kind.Window,  26.825f, 3.378f, 0.237f, 0.474f, 0.291f, 0.389f),
            new Light("bakery's upper window",                L4, "L4 (panel 2)", Kind.Window,  28.898f, 5.922f, 0.260f, 0.684f, 0.220f, 0.311f),
            new Light("scribe's slit",                        L4, "L4 (panel 3)", Kind.Window,  31.302f, 5.111f, 0.087f, 0.274f, 0.220f, 0.311f),
            new Light("arched window over the well's passage", L4, "L4 (panel 3)", Kind.Window, 33.370f, 4.513f, 0.155f, 0.392f, 0.206f, 0.358f),
            new Light("potter's shutters",                    L4, "L4 (panel 3)", Kind.Shutter, 36.320f, 3.690f, 0.500f, 0.720f, 0.246f, 0.335f),
            new Light("potter's upper window",                L4, "L4 (panel 3)", Kind.Window,  38.236f, 5.341f, 0.347f, 0.743f, 0.274f, 0.389f),
            new Light("second oven, banked",                  L4, "L4 (panel 4)", Kind.Embers,  45.820f, 3.180f, 0.800f, 0.740f, 0f, 0f),
            new Light("mid terrace arched window",            L3, "L3",           Kind.Window,   0.747f, 2.899f, 0.237f, 0.575f, 0.621f, 0.717f),
            new Light("mid terrace twin arches",              L3, "L3",           Kind.Window,   3.604f, 2.810f, 0.278f, 0.534f, 0.557f, 0.671f),
            new Light("crane house upper window",             L3, "L3",           Kind.Window,   4.922f, 3.316f, 0.160f, 0.351f, 0.408f, 0.546f),
            new Light("courtyard shuttered window",           L3, "L3",           Kind.Window,   7.646f, 0.802f, 0.201f, 0.283f, 0.418f, 0.530f),
            new Light("hillside cottage window",              L3, "L3",           Kind.Window,  11.743f, 1.955f, 0.269f, 0.337f, 0.495f, 0.577f),
            new Light("green-shuttered window, lower court",  L3, "L3",           Kind.Window,   4.165f, 1.032f, 0.178f, 0.278f, 0.425f, 0.530f),
            new Light("small window by the steps",            L3, "L3",           Kind.Window,   5.471f, 0.895f, 0.128f, 0.260f, 0.486f, 0.577f),
            new Light("small window over the steps",          L3, "L3",           Kind.Window,   5.854f, 1.180f, 0.146f, 0.219f, 0.511f, 0.592f),
            new Light("shuttered window, east court",         L3, "L3",           Kind.Window,   9.541f, 1.030f, 0.251f, 0.347f, 0.518f, 0.608f),
            new Light("grilled window by the arch door",      L3, "L3",           Kind.Window,  15.389f, 0.567f, 0.219f, 0.223f, 0.335f, 0.421f),
        };
    }
}
