using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Ochrebound.Core.Settings
{
    /// <summary>
    /// The player's settings (engine-free, unit-tested): what the pause menu changes and the game applies. Stored as
    /// plain key=value lines; reading is tolerant (unknown keys ignored, damaged values fall back to their defaults, every
    /// number clamped), so a broken settings file can never break the game.
    /// </summary>
    public sealed class GameSettings
    {
        public bool ReducedMotion;
        public bool SoundCaptions;
        public float CaptionScale = 1f;          // 1.0 .. 2.0 (Game Accessibility Guidelines: 100-200 %)
        public float Master = 1f, Ambience = 0.8f, World = 1f, Interface = 0.8f;
        public bool Fullscreen = true;
        public int Width, Height;                // 0 = the display's own resolution
        public string Bindings = "";             // Input System binding overrides (JSON)

        public static readonly float[] CaptionScales = { 1f, 1.25f, 1.5f, 1.75f, 2f };

        static float Clamp01(float v) => float.IsNaN(v) ? 1f : Math.Max(0f, Math.Min(1f, v));

        public GameSettings Clamped()
        {
            var c = (GameSettings)MemberwiseClone();
            c.CaptionScale = float.IsNaN(CaptionScale) ? 1f : Math.Max(1f, Math.Min(2f, CaptionScale));
            c.Master = Clamp01(Master); c.Ambience = Clamp01(Ambience); c.World = Clamp01(World); c.Interface = Clamp01(Interface);
            c.Width = Math.Max(0, Math.Min(16384, Width)); c.Height = Math.Max(0, Math.Min(16384, Height));
            if (c.Width == 0 || c.Height == 0) { c.Width = 0; c.Height = 0; }
            c.Bindings = Bindings ?? "";
            return c;
        }

        public string Serialize()
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("reduced_motion=").Append(ReducedMotion ? 1 : 0).Append('\n');
            sb.Append("sound_captions=").Append(SoundCaptions ? 1 : 0).Append('\n');
            sb.Append("caption_scale=").Append(CaptionScale.ToString("0.###", ci)).Append('\n');
            sb.Append("master=").Append(Master.ToString("0.###", ci)).Append('\n');
            sb.Append("ambience=").Append(Ambience.ToString("0.###", ci)).Append('\n');
            sb.Append("world=").Append(World.ToString("0.###", ci)).Append('\n');
            sb.Append("interface=").Append(Interface.ToString("0.###", ci)).Append('\n');
            sb.Append("fullscreen=").Append(Fullscreen ? 1 : 0).Append('\n');
            sb.Append("resolution=").Append(Width).Append('x').Append(Height).Append('\n');
            sb.Append("bindings=").Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(Bindings ?? ""))).Append('\n');
            return sb.ToString();
        }

        public static GameSettings Parse(string text)
        {
            var s = new GameSettings();
            if (string.IsNullOrEmpty(text)) return s;
            var ci = CultureInfo.InvariantCulture;
            foreach (var raw in text.Split('\n'))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                bool B(bool d) => v == "1" ? true : v == "0" ? false : d;
                float F(float d) => float.TryParse(v, NumberStyles.Float, ci, out var f) ? f : d;
                switch (k)
                {
                    case "reduced_motion": s.ReducedMotion = B(s.ReducedMotion); break;
                    case "sound_captions": s.SoundCaptions = B(s.SoundCaptions); break;
                    case "caption_scale": s.CaptionScale = F(s.CaptionScale); break;
                    case "master": s.Master = F(s.Master); break;
                    case "ambience": s.Ambience = F(s.Ambience); break;
                    case "world": s.World = F(s.World); break;
                    case "interface": s.Interface = F(s.Interface); break;
                    case "fullscreen": s.Fullscreen = B(s.Fullscreen); break;
                    case "resolution":
                        var p = v.Split('x');
                        if (p.Length == 2 && int.TryParse(p[0], NumberStyles.None, ci, out int w) && int.TryParse(p[1], NumberStyles.None, ci, out int h)) { s.Width = w; s.Height = h; }
                        break;
                    case "bindings":
                        try { s.Bindings = Encoding.UTF8.GetString(Convert.FromBase64String(v)); } catch (FormatException) { s.Bindings = ""; }
                        break;
                }
            }
            return s.Clamped();
        }

        /// <summary>The next value in a cycle (for left/right in the menu).</summary>
        public static float Step(float[] values, float current, int dir)
        {
            int i = 0; float best = float.MaxValue;
            for (int k = 0; k < values.Length; k++) { float d = Math.Abs(values[k] - current); if (d < best) { best = d; i = k; } }
            return values[Math.Max(0, Math.Min(values.Length - 1, i + dir))];
        }

        /// <summary>Volume steps of 10 %, as the menu shows them.</summary>
        public static float StepVolume(float v, int dir) => (float)Math.Round(Math.Max(0, Math.Min(1, v + 0.1 * dir)) * 10) / 10f;
    }
}
