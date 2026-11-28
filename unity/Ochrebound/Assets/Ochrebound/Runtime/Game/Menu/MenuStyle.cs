using TMPro;
using UnityEngine;

namespace Ochrebound.Game.Menu
{
    /// <summary>The menu's fonts and painted layers (Resources/Menu/MenuStyle.asset, made by Editor/MenuAssets). The plate
    /// is tools/art/menu_plate.py's: base (its clouds lifted off), the clouds as sprites, the land over them.</summary>
    /// The 28 Nov 2026 Folio: PlateBase = the ink drawing on parchment; PlateColour + Bleed = its watercolour twin and the order
    /// pigment arrives in (Shaders/UI/InkBleed); SketchMaterial = the pause page's sepia sketch (Shaders/UI/SepiaSketch).
    [CreateAssetMenu(menuName = "Ochrebound/Menu Style")]
    public sealed class MenuStyle : ScriptableObject
    {
        public TMP_FontAsset Serif, SerifItalic;
        public Texture2D PlateBase, PlateLand;
        public Texture2D PlateColour, Bleed;      // the Folio's watercolour twin and its bleed order (the way into the game)
        public Texture2D Wordmark;                // the engraved OCHREBOUND logotype (tools/web/brand.py), drawn, never typed
        public Material BleedMaterial, SketchMaterial;
        public Texture2D[] Clouds;
        public TextAsset Layers;          // layers.json: plate size and where each layer sits (px)
        public Sprite[] Birds;            // the street's ink birds' wingbeat
        public TextAsset Chronicle;       // Resources/Story/chronicle_act1.json

        static MenuStyle cached;
        public static MenuStyle Load() { if (cached == null) cached = Resources.Load<MenuStyle>("Menu/MenuStyle"); return cached; }
    }

    /// <summary>The manuscript's inks (docs/ART_DIRECTION.md: gouache washes, warm parchment, hand-inked serif, restraint)
    /// and the few textures the pages draw with, made once in code (no glow, no bloom).</summary>
    public static class Ink
    {
        public static readonly Color Black = new Color32(0x2A, 0x1C, 0x14, 0xFF);     // iron-gall ink
        public static readonly Color Brown = new Color32(0x5B, 0x3F, 0x2C, 0xFF);     // faded ink
        public static readonly Color Rubric = new Color32(0x9A, 0x3B, 0x22, 0xFF);    // the scribe's red
        public static readonly Color Vellum = new Color32(0xF4, 0xEC, 0xDD, 0xFF);
        public static readonly Color Parchment = new Color32(0xF1, 0xE6, 0xD0, 0xFF);
        public static readonly Color Night = new Color32(0x12, 0x0C, 0x09, 0xFF);
        public static readonly Color Gold = new Color32(0xF3, 0xC7, 0x7A, 0xFF);

        public static Color A(Color c, float a) { c.a = a; return c; }

        static Texture2D hairline, washLeft, radial, paper, goldVeil;

        static Texture2D Make(int w, int h, string name, TextureWrapMode wrap = TextureWrapMode.Clamp)
            => new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = wrap, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };

        /// <summary>A hand-drawn rule: tapered at both ends, its weight breathing a little along the stroke.</summary>
        public static Texture2D Hairline()
        {
            if (hairline != null) return hairline;
            const int W = 512, H = 16; var t = Make(W, H, "Ink hairline"); var px = new Color32[W * H];
            for (int x = 0; x < W; x++)
            {
                float u = x / (W - 1f);
                float taper = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.22f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.12f));
                float weight = (1.15f + 0.35f * Mathf.Sin(u * 7.1f + 0.6f) + 0.15f * Mathf.Sin(u * 23f)) * taper;
                float mid = H * 0.5f + 0.6f * Mathf.Sin(u * 3.3f);
                for (int y = 0; y < H; y++)
                {
                    float d = Mathf.Abs(y + 0.5f - mid);
                    float a = Mathf.Clamp01(weight + 0.5f - d) * Mathf.Clamp01(weight * 1.2f);
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(a)));
                }
            }
            t.SetPixels32(px); t.Apply(false, true); return hairline = t;
        }

        /// <summary>A wash that fades out to the right (behind the menu's words, so they read over any sky).</summary>
        public static Texture2D WashLeft()
        {
            if (washLeft != null) return washLeft;
            const int W = 256, H = 4; var t = Make(W, H, "Ink wash left"); var px = new Color32[W * H];
            for (int x = 0; x < W; x++)
            {
                float a = 1f - Mathf.SmoothStep(0f, 1f, x / (W - 1f));
                for (int y = 0; y < H; y++) px[y * W + x] = new Color32(255, 255, 255, (byte)(255 * a * a));
            }
            t.SetPixels32(px); t.Apply(false, true); return washLeft = t;
        }

        /// <summary>A soft round falloff (the chronicle's wash, the gold's breath).</summary>
        public static Texture2D Radial()
        {
            if (radial != null) return radial;
            const int N = 128; var t = Make(N, N, "Ink radial"); var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float a = 1f - Mathf.SmoothStep(0.25f, 1f, Mathf.Sqrt(dx * dx + dy * dy));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(255 * a));
            }
            t.SetPixels32(px); t.Apply(false, true); return radial = t;
        }

        /// <summary>Paper tooth: a quiet value noise for the ledger's parchment (tiled).</summary>
        public static Texture2D Paper()
        {
            if (paper != null) return paper;
            const int N = 256; var t = Make(N, N, "Ink paper", TextureWrapMode.Repeat); var px = new Color32[N * N];
            var rng = new System.Random(7);
            var g = new float[(N / 8 + 1) * (N / 8 + 1)]; for (int i = 0; i < g.Length; i++) g[i] = (float)rng.NextDouble();
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                int gx = x / 8, gy = y / 8; float fx = (x % 8) / 8f, fy = (y % 8) / 8f; int s = N / 8 + 1;
                float v = Mathf.Lerp(Mathf.Lerp(g[gy * s + gx], g[gy * s + Mathf.Min(gx + 1, s - 1)], fx), Mathf.Lerp(g[Mathf.Min(gy + 1, s - 1) * s + gx], g[Mathf.Min(gy + 1, s - 1) * s + Mathf.Min(gx + 1, s - 1)], fx), fy);
                float fine = (float)rng.NextDouble();
                byte c = (byte)(255 * (0.955f + 0.03f * v + 0.015f * fine));
                px[y * N + x] = new Color32(c, c, c, 255);
            }
            t.SetPixels32(px); t.Apply(false, true); return paper = t;
        }

        /// <summary>The golden breath between the menu, the film and the street (the web page's #gold, the same colours).</summary>
        public static Texture2D GoldVeil()
        {
            if (goldVeil != null) return goldVeil;
            const int N = 128; var t = Make(N, N, "Ink gold veil"); var px = new Color32[N * N];
            Color c0 = new Color32(0xFF, 0xF4, 0xD6, 0xFF), c1 = Gold, c2 = new Color32(0xB9, 0x79, 0x2A, 0xFF);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f + 0.1f;
                float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 1.2f);
                Color c = r < 0.42f ? Color.Lerp(c0, c1, r / 0.42f) : Color.Lerp(c1, c2, (r - 0.42f) / 0.58f);
                px[y * N + x] = c;
            }
            t.SetPixels32(px); t.Apply(false, true); return goldVeil = t;
        }
    }
}
