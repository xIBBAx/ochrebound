using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Ochrebound.Core.Settings
{
    /// <summary>
    /// The settings' independent domains (4 Dec 2026, owner: "changing ONE option must never break ANY unrelated
    /// subsystem"). A change is told to the game as the set of domains whose values changed, and each listener acts only
    /// on its own: a volume never re-resolves the quality tier, a tier never touches the audio buses or the key bindings.
    /// </summary>
    [Flags]
    public enum SettingsDomain
    {
        None = 0,
        /// <summary>The volumes and the soundtrack.</summary>
        Audio = 1,
        /// <summary>The quality tier and its overrides (frame cap, render scale, print, motion density, cool laptop, the card).</summary>
        Graphics = 2,
        /// <summary>The window: full screen and resolution (desktop).</summary>
        Display = 4,
        /// <summary>The key bindings.</summary>
        Controls = 8,
        /// <summary>The interface's size.</summary>
        Hud = 16,
        /// <summary>The quarter's hour and wind (the world's own atmosphere).</summary>
        World = 32,
        /// <summary>Reduced Motion, the shake and the sound captions.</summary>
        Accessibility = 64,
        All = Audio | Graphics | Display | Controls | Hud | World | Accessibility,
    }

    /// <summary>
    /// The player's settings (engine-free, unit-tested): what the pause menu changes and the game applies. Stored as
    /// plain key=value lines; reading is tolerant (unknown keys ignored, damaged values fall back to their defaults, every
    /// number clamped), so a broken settings file can never break the game.
    /// </summary>
    public sealed class GameSettings
    {
        public bool ReducedMotion;
        /// <summary>How hard the street shakes when a giant laughs (13 Dec 2026): 2 Full (as authored), 1 Soft (half), 0 Off.
        /// Reduced Motion stills it whatever this says.</summary>
        public int Shake = ShakeFull;
        public bool SoundCaptions;
        public float CaptionScale = 1f;          // 1.0 .. 2.0 (Game Accessibility Guidelines: 100-200 %)
        public float Master = 1f, Ambience = 0.8f, World = 1f, Interface = 0.8f;
        public bool Fullscreen = true;
        public int Width, Height;                // 0 = the display's own resolution
        public string Bindings = "";             // Input System binding overrides (JSON)
        // Performance & Display (owner, 28 Nov 2026: the Options ledger). -1 = "as the quality tier says".
        public int Quality = -1;                 // QualityPreset: -1 Auto, 0 Eco, 1 Laptop Cool, 2 Balanced, 3 Painterly High
        public int FpsCap = -1;                  // -1 tier, 30 / 45 / 60, 0 = VSync (never uncapped)
        public float RenderScale;                // 0 = tier, else 0.60 / 0.75 / 0.85 / 1.00
        public int Print = -1;                   // -1 tier, 0 Full, 1 Still grain, 2 Off
        public int Motion = -1;                  // -1 tier, 0 Minimal, 1 Standard, 2 Full
        public bool CoolLaptop;                  // thermal guard: <= 45 fps, no MSAA, the print off, video culling
        public float UiScale = 1f;               // 0.9 .. 1.3
        // the music (owner, 28 Nov 2026): 0 Original Score (the title theme, the film's own score, the street theme),
        // 1 Lo-Fi Ambient (the street's original lo-fi track everywhere), 2 Off
        public int Soundtrack;
        public bool MusicOff, EffectsOff;

        public bool MusicEnabled => !MusicOff && Soundtrack != SoundtrackOff;
        public void ToggleMusic()
        {
            MusicOff = MusicEnabled;
            if (Soundtrack == SoundtrackOff) Soundtrack = SoundtrackOriginal;
        }
        // Atmosphere (creative controls, Dec 2026): Hour of the Quarter & Basin Wind — defaults match authored painting 1:1
        public int SunHour;                      // 0 Golden Afternoon, 1 Early Morning, 2 Amber Dusk, 3 Silver Overcast, 4 Night
        public int WindMood = 1;                 // 0 Still, 1 Gentle (default), 2 Brisk, 3 Mountain Gusts
        /// <summary>"As outside" (8 Dec 2026): the hour follows the player's own clock (HourClock.HourAt), the way the night sky
        /// already shows tonight's real moon and meteor showers. Pressing H, or choosing an hour, hands the light back to them.</summary>
        public bool HourFromClock;
        /// <summary>The graphics device these settings were chosen on (a different card resets the performance choices).</summary>
        public string Gpu = "";

        /// <summary>The settings file's layout: 1 = before 28 Nov 2026 (no version line), 2 = Soundtrack, Gpu, the line itself.</summary>
        public const int SchemaVersion = 2;
        public const int SoundtrackOriginal = 0, SoundtrackLoFi = 1, SoundtrackOff = 2;
        public const int SunAfternoon = 0, SunMorning = 1, SunDusk = 2, SunOvercast = 3, SunNight = 4;
        /// <summary>The hours in the order H and the Options picker step through them.</summary>
        public static readonly int[] SunHours = { SunAfternoon, SunMorning, SunDusk, SunOvercast, SunNight };
        public const int WindStill = 0, WindGentle = 1, WindBrisk = 2, WindGusts = 3;
        public const int ShakeOff = 0, ShakeSoft = 1, ShakeFull = 2;
        /// <summary>The share of the authored shake each choice keeps (Off, Soft, Full).</summary>
        public static float ShakeShare(int shake) => shake <= ShakeOff ? 0f : shake == ShakeSoft ? 0.5f : 1f;

        public static readonly float[] CaptionScales = { 1f, 1.25f, 1.5f, 1.75f, 2f };
        public static readonly int[] FpsCaps = { -1, 30, 45, 60, 0 };
        public static readonly float[] RenderScales = { 0f, 0.6f, 0.75f, 0.85f, 1f };
        public static readonly float[] UiScales = { 0.9f, 1f, 1.15f, 1.3f };

        static float Clamp01(float v) => float.IsNaN(v) ? 1f : Math.Max(0f, Math.Min(1f, v));

        public GameSettings Clamped()
        {
            var c = (GameSettings)MemberwiseClone();
            c.CaptionScale = float.IsNaN(CaptionScale) ? 1f : Math.Max(1f, Math.Min(2f, CaptionScale));
            c.Master = Clamp01(Master); c.Ambience = Clamp01(Ambience); c.World = Clamp01(World); c.Interface = Clamp01(Interface);
            c.Width = Math.Max(0, Math.Min(16384, Width)); c.Height = Math.Max(0, Math.Min(16384, Height));
            if (c.Width == 0 || c.Height == 0) { c.Width = 0; c.Height = 0; }
            c.Bindings = Bindings ?? "";
            c.Quality = Quality < -1 || Quality > 3 ? -1 : Quality;
            c.FpsCap = Array.IndexOf(FpsCaps, FpsCap) < 0 ? -1 : FpsCap;
            c.RenderScale = float.IsNaN(RenderScale) || RenderScale <= 0f ? 0f : Math.Max(0.5f, Math.Min(1f, RenderScale));
            c.Print = Print < -1 || Print > 2 ? -1 : Print;
            c.Motion = Motion < -1 || Motion > 2 ? -1 : Motion;
            c.UiScale = float.IsNaN(UiScale) ? 1f : Math.Max(0.9f, Math.Min(1.3f, UiScale));
            c.Soundtrack = Soundtrack < 0 || Soundtrack > 2 ? SoundtrackOriginal : Soundtrack;
            c.SunHour = SunHour < 0 || SunHour > SunNight ? SunAfternoon : SunHour;
            c.WindMood = WindMood < 0 || WindMood > 3 ? WindGentle : WindMood;
            c.Shake = Shake < ShakeOff || Shake > ShakeFull ? ShakeFull : Shake;
            c.Gpu = Gpu ?? "";
            return c;
        }

        /// <summary>Allocation-free value comparison so Options / SettingsService.Dirty never allocates per frame.</summary>
        public bool SameAs(GameSettings o)
        {
            if (o == null) return false;
            return ReducedMotion == o.ReducedMotion && Shake == o.Shake && SoundCaptions == o.SoundCaptions
                && Math.Abs(CaptionScale - o.CaptionScale) < 1e-4f
                && Math.Abs(Master - o.Master) < 1e-4f && Math.Abs(Ambience - o.Ambience) < 1e-4f
                && Math.Abs(World - o.World) < 1e-4f && Math.Abs(Interface - o.Interface) < 1e-4f
                && Fullscreen == o.Fullscreen && Width == o.Width && Height == o.Height
                && string.Equals(Bindings ?? "", o.Bindings ?? "", StringComparison.Ordinal)
                && Quality == o.Quality && FpsCap == o.FpsCap
                && Math.Abs(RenderScale - o.RenderScale) < 1e-4f
                && Print == o.Print && Motion == o.Motion && CoolLaptop == o.CoolLaptop
                && Math.Abs(UiScale - o.UiScale) < 1e-4f
                && Soundtrack == o.Soundtrack && MusicOff == o.MusicOff && EffectsOff == o.EffectsOff && SunHour == o.SunHour && WindMood == o.WindMood && HourFromClock == o.HourFromClock
                && string.Equals(Gpu ?? "", o.Gpu ?? "", StringComparison.Ordinal);
        }

        /// <summary>The domains whose values differ from `o` (all of them when there is nothing to compare with). Field by field
        /// with the same tolerances as SameAs; every field belongs to exactly one domain (SettingsDomainTests).</summary>
        public SettingsDomain DiffFrom(GameSettings o)
        {
            if (o == null) return SettingsDomain.All;
            var d = SettingsDomain.None;
            static bool F(float a, float b) => Math.Abs(a - b) >= 1e-4f;
            if (F(Master, o.Master) || F(Ambience, o.Ambience) || F(World, o.World) || F(Interface, o.Interface) || Soundtrack != o.Soundtrack
                || MusicOff != o.MusicOff || EffectsOff != o.EffectsOff)
                d |= SettingsDomain.Audio;
            if (Quality != o.Quality || FpsCap != o.FpsCap || F(RenderScale, o.RenderScale) || Print != o.Print || Motion != o.Motion
                || CoolLaptop != o.CoolLaptop || !string.Equals(Gpu ?? "", o.Gpu ?? "", StringComparison.Ordinal))
                d |= SettingsDomain.Graphics;
            if (Fullscreen != o.Fullscreen || Width != o.Width || Height != o.Height) d |= SettingsDomain.Display;
            if (!string.Equals(Bindings ?? "", o.Bindings ?? "", StringComparison.Ordinal)) d |= SettingsDomain.Controls;
            if (F(UiScale, o.UiScale)) d |= SettingsDomain.Hud;
            if (SunHour != o.SunHour || WindMood != o.WindMood || HourFromClock != o.HourFromClock) d |= SettingsDomain.World;
            if (ReducedMotion != o.ReducedMotion || Shake != o.Shake || SoundCaptions != o.SoundCaptions || F(CaptionScale, o.CaptionScale)) d |= SettingsDomain.Accessibility;
            return d;
        }

        public string Serialize()
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("schema_version=").Append(SchemaVersion.ToString(ci)).Append('\n');
            sb.Append("reduced_motion=").Append(ReducedMotion ? 1 : 0).Append('\n');
            sb.Append("shake=").Append(Shake.ToString(ci)).Append('\n');
            sb.Append("sound_captions=").Append(SoundCaptions ? 1 : 0).Append('\n');
            sb.Append("caption_scale=").Append(CaptionScale.ToString("0.###", ci)).Append('\n');
            sb.Append("master=").Append(Master.ToString("0.###", ci)).Append('\n');
            sb.Append("ambience=").Append(Ambience.ToString("0.###", ci)).Append('\n');
            sb.Append("world=").Append(World.ToString("0.###", ci)).Append('\n');
            sb.Append("interface=").Append(Interface.ToString("0.###", ci)).Append('\n');
            sb.Append("fullscreen=").Append(Fullscreen ? 1 : 0).Append('\n');
            sb.Append("resolution=").Append(Width).Append('x').Append(Height).Append('\n');
            sb.Append("bindings=").Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(Bindings ?? ""))).Append('\n');
            sb.Append("quality=").Append(Quality.ToString(ci)).Append('\n');
            sb.Append("fps_cap=").Append(FpsCap.ToString(ci)).Append('\n');
            sb.Append("render_scale=").Append(RenderScale.ToString("0.###", ci)).Append('\n');
            sb.Append("print=").Append(Print.ToString(ci)).Append('\n');
            sb.Append("motion=").Append(Motion.ToString(ci)).Append('\n');
            sb.Append("cool_laptop=").Append(CoolLaptop ? 1 : 0).Append('\n');
            sb.Append("ui_scale=").Append(UiScale.ToString("0.###", ci)).Append('\n');
            sb.Append("soundtrack=").Append(Soundtrack.ToString(ci)).Append('\n');
            sb.Append("music_off=").Append(MusicOff ? 1 : 0).Append('\n');
            sb.Append("effects_off=").Append(EffectsOff ? 1 : 0).Append('\n');
            sb.Append("sun_hour=").Append(SunHour.ToString(ci)).Append('\n');
            sb.Append("wind_mood=").Append(WindMood.ToString(ci)).Append('\n');
            sb.Append("hour_clock=").Append(HourFromClock ? 1 : 0).Append('\n');
            sb.Append("gpu=").Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(Gpu ?? ""))).Append('\n');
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
                int I(int d) => int.TryParse(v, NumberStyles.Integer, ci, out var n) ? n : d;
                switch (k)
                {
                    case "reduced_motion": s.ReducedMotion = B(s.ReducedMotion); break;
                    case "shake": s.Shake = I(s.Shake); break;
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
                    case "quality": s.Quality = I(s.Quality); break;
                    case "fps_cap": s.FpsCap = I(s.FpsCap); break;
                    case "render_scale": s.RenderScale = F(s.RenderScale); break;
                    case "print": s.Print = I(s.Print); break;
                    case "motion": s.Motion = I(s.Motion); break;
                    case "cool_laptop": s.CoolLaptop = B(s.CoolLaptop); break;
                    case "ui_scale": s.UiScale = F(s.UiScale); break;
                    case "soundtrack": s.Soundtrack = I(s.Soundtrack); break;
                    case "music_off": s.MusicOff = B(s.MusicOff); break;
                    case "effects_off": s.EffectsOff = B(s.EffectsOff); break;
                    case "sun_hour": s.SunHour = I(s.SunHour); break;
                    case "wind_mood": s.WindMood = I(s.WindMood); break;
                    case "hour_clock": s.HourFromClock = B(s.HourFromClock); break;
                    case "gpu":
                        try { s.Gpu = Encoding.UTF8.GetString(Convert.FromBase64String(v)); } catch (FormatException e) { Diag.Fallback("settings: the saved graphics card name (re-detected)", e); s.Gpu = ""; }
                        break;
                    case "bindings":
                        try { s.Bindings = Encoding.UTF8.GetString(Convert.FromBase64String(v)); } catch (FormatException e) { Diag.Fallback("settings: the saved key bindings (defaults used)", e); s.Bindings = ""; }
                        break;
                }
            }
            return s.Clamped();
        }

        /// <summary>What <see cref="Load"/> did with a stored settings text.</summary>
        public enum LoadOutcome { Fresh, Loaded, Migrated, ResetUnreadable, ResetNewerVersion, ResetPerformanceNewGpu }

        /// <summary>
        /// Reads a stored settings text for this machine (28 Nov 2026: crash-proof, versioned): nothing stored -> the defaults;
        /// a text with no recognisable line, or a schema newer than this build knows -> the defaults (the caller logs it);
        /// version 1 (no version line) -> its values kept and lifted to this version; a different graphics device than the
        /// one the choices were made on -> the performance choices go back to Auto (recommended), everything else is kept.
        /// Never throws.
        /// </summary>
        public static GameSettings Load(string text, string currentGpu, out LoadOutcome outcome)
        {
            currentGpu = currentGpu ?? "";
            if (string.IsNullOrWhiteSpace(text)) { outcome = LoadOutcome.Fresh; return new GameSettings { Gpu = currentGpu }; }
            int version = 1; bool anyKnown = false;
            foreach (var raw in text.Split('\n'))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string k = raw.Substring(0, eq).Trim();
                if (k == "schema_version")
                {
                    if (!int.TryParse(raw.Substring(eq + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out version) || version < 1)
                    { outcome = LoadOutcome.ResetUnreadable; return new GameSettings { Gpu = currentGpu }; }
                    anyKnown = true;
                }
                else if (Known.Contains(k)) anyKnown = true;
            }
            if (!anyKnown) { outcome = LoadOutcome.ResetUnreadable; return new GameSettings { Gpu = currentGpu }; }
            if (version > SchemaVersion) { outcome = LoadOutcome.ResetNewerVersion; return new GameSettings { Gpu = currentGpu }; }
            var s = Parse(text);
            outcome = version < SchemaVersion ? LoadOutcome.Migrated : LoadOutcome.Loaded;
            if (!string.IsNullOrEmpty(s.Gpu) && !string.IsNullOrEmpty(currentGpu) && !string.Equals(s.Gpu, currentGpu, StringComparison.Ordinal))
            {
                s.ResetPerformance();
                outcome = LoadOutcome.ResetPerformanceNewGpu;
            }
            s.Gpu = currentGpu;
            return s;
        }

        static readonly HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal)
        {
            "reduced_motion", "sound_captions", "caption_scale", "master", "ambience", "world", "interface", "fullscreen", "resolution",
            "bindings", "quality", "fps_cap", "render_scale", "print", "motion", "cool_laptop", "ui_scale", "soundtrack", "music_off", "effects_off", "sun_hour", "wind_mood", "gpu",
        };

        /// <summary>The performance choices back to Auto (recommended): the tier picks them for this machine.</summary>
        public void ResetPerformance() { Quality = -1; FpsCap = -1; RenderScale = 0f; Print = -1; Motion = -1; CoolLaptop = false; }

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
