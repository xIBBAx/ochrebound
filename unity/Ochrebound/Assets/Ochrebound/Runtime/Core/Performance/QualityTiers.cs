using System;

namespace Ochrebound.Core.Performance
{
    /// <summary>The four quality tiers (owner, 28 Nov 2026), from the coolest to the richest.</summary>
    public enum QualityTier { Eco = 0, LaptopCool = 1, Balanced = 2, PainterlyHigh = 3 }

    /// <summary>What the player picked in Options: Auto (the profiler decides, the watchdog may step it down) or a tier.</summary>
    public enum QualityPreset { Auto = -1, Eco = 0, LaptopCool = 1, Balanced = 2, PainterlyHigh = 3 }

    /// <summary>Frame-rate caps the Options offer. VSync = the display's own rate (never uncapped).</summary>
    public enum FrameCap { Fps30 = 30, Fps45 = 45, Fps60 = 60, VSync = 0 }

    /// <summary>The film print's three settings (CinemaPrint): full, still grain (reduced motion), off.</summary>
    public enum PrintMode { Full = 0, StillGrain = 1, Off = 2 }

    /// <summary>How much background life plays at once (artisans, birds, ground motes).</summary>
    public enum MotionDensity { Minimal = 0, Standard = 1, Full = 2 }

    /// <summary>What the machine is, as far as the engine (desktop) or the browser (web) can tell.</summary>
    public struct HardwareProfile
    {
        public bool IsWeb;
        public int LogicalCores;           // threads; 0 = unknown
        public int SystemMemoryMB;         // desktop: SystemInfo; web: navigator.deviceMemory x 1024 (browsers cap it at 8 GB)
        public int GraphicsMemoryMB;       // desktop only; 0 = unknown
        public string GpuName;             // SystemInfo.graphicsDeviceName / WEBGL_debug_renderer_info (may be masked)
        public string GpuVendor;
        public bool BatteryKnown, OnBattery;   // desktop: SystemInfo.batteryStatus == Discharging
        public float DevicePixelRatio;     // web only
        public int WebGpuTier;             // @pmndrs/detect-gpu tier 0..3 from the page, -1 = unknown / not run
        public int ScreenWidth, ScreenHeight;
    }

    /// <summary>Everything a tier sets (PerformanceGovernor applies it).</summary>
    public struct TierSettings
    {
        public QualityTier Tier;
        public int FpsCap;                 // 30 / 45 / 60
        public float RenderScale;          // URP renderScale
        public int Msaa;                   // 1 = off
        public PrintMode Print;
        public float MaxDevicePixelRatio;  // web canvas
        public MotionDensity Motion;
        public float GroundFxDensity;      // 0..1 share of ground motes
        public bool CullOffscreenVideo;    // never start a giant's next clip while he is well off screen
        public bool CoolLaptop;            // the thermal guard is on (Options)
    }

    /// <summary>What the player chose in Options; -1 / 0 = "as the tier says" (GameSettings stores the same numbers).</summary>
    public struct PerfChoices
    {
        public QualityPreset Preset;       // Auto or a fixed tier
        public int FpsCap;                 // -1 tier, 30 / 45 / 60, 0 = VSync
        public float RenderScale;          // 0 tier, else 0.6 .. 1
        public int Print;                  // -1 tier, else PrintMode
        public int Motion;                 // -1 tier, else MotionDensity
        public bool CoolLaptop;
        public static PerfChoices Default => new PerfChoices { Preset = QualityPreset.Auto, FpsCap = -1, RenderScale = 0f, Print = -1, Motion = -1 };
    }

    /// <summary>
    /// Turns the detected tier and the player's choices into the settings the governor applies. Auto takes the detected
    /// tier, lowered by any watchdog steps; a fixed preset is taken as it is (the watchdog never overrides the player).
    /// The player's own picks (frame cap, render scale, print, motion) replace the tier's; Cool Laptop mode then holds
    /// the frame rate at 45 or less, turns MSAA and the print off, keeps the render scale at 0.8 or less and the web
    /// canvas at 1.25x or less, and culls off-screen giant clips.
    /// </summary>
    public static class TierResolver
    {
        public static QualityTier ActiveTier(QualityPreset preset, QualityTier detected, int watchdogSteps)
        {
            if (preset != QualityPreset.Auto) return (QualityTier)(int)preset;
            int t = (int)detected - Math.Max(0, watchdogSteps);
            return (QualityTier)Math.Max(0, Math.Min(3, t));
        }

        public static TierSettings Resolve(QualityTier tier, PerfChoices c)
        {
            var s = HardwareClassifier.Settings(tier);
            if (c.FpsCap == 0 || c.FpsCap == 30 || c.FpsCap == 45 || c.FpsCap == 60) s.FpsCap = c.FpsCap;
            if (c.RenderScale > 0f) s.RenderScale = Math.Max(0.5f, Math.Min(1f, c.RenderScale));
            if (c.Print >= 0 && c.Print <= 2) s.Print = (PrintMode)c.Print;
            if (c.Motion >= 0 && c.Motion <= 2) s.Motion = (MotionDensity)c.Motion;
            if (c.CoolLaptop)
            {
                s.CoolLaptop = true;
                s.FpsCap = s.FpsCap == 0 ? 45 : Math.Min(s.FpsCap, 45);
                s.Msaa = 1;
                s.Print = PrintMode.Off;
                s.RenderScale = Math.Min(s.RenderScale, 0.8f);
                s.MaxDevicePixelRatio = Math.Min(s.MaxDevicePixelRatio, 1.25f);
                s.CullOffscreenVideo = true;
            }
            return s;
        }
    }

    /// <summary>
    /// Sorts a machine into a tier (owner, 28 Nov 2026: low-end PCs and thin laptops must run cool and never hang).
    /// Pure rules, unit-tested with mocked machines:
    ///   * a software renderer (SwiftShader, llvmpipe, Microsoft Basic Render, ...) -> Eco;
    ///   * an integrated GPU (Intel HD / UHD / Iris / Xe, AMD Radeon(TM) Graphics / Vega iGPUs) -> Laptop Cool, or Eco with
    ///     <= 4 threads or <= 8 GB of memory;
    ///   * a dedicated GPU: <= 2 GB of video memory -> Laptop Cool; >= 6 GB with >= 8 threads and >= 12 GB -> Painterly High;
    ///     otherwise Balanced;
    ///   * the browser: its detect-gpu tier (0..3) caps the tier above; an unknown or masked GPU -> Balanced with >= 8
    ///     threads and >= 8 GB, else Laptop Cool;
    ///   * running on battery caps the result at Laptop Cool.
    /// </summary>
    public static class HardwareClassifier
    {
        static bool Has(string s, string k) => s.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0;

        public static bool IsSoftwareRenderer(string gpu)
        {
            if (string.IsNullOrEmpty(gpu)) return false;
            return Has(gpu, "swiftshader") || Has(gpu, "llvmpipe") || Has(gpu, "softpipe") || Has(gpu, "basic render")
                || Has(gpu, "software adapter") || Has(gpu, "mesa offscreen") || Has(gpu, "microsoft basic");
        }

        public static bool IsIntegrated(string gpu)
        {
            if (string.IsNullOrEmpty(gpu)) return false;
            if (Has(gpu, "intel arc") || Has(gpu, "intel(r) arc") || Has(gpu, " arc(tm)")) return false;   // Intel Arc is a dedicated card
            if (Has(gpu, "intel") && (Has(gpu, "hd graphics") || Has(gpu, "uhd") || Has(gpu, "iris") || Has(gpu, "xe graphics") || Has(gpu, "(r) graphics")))
                return true;
            if (Has(gpu, "radeon(tm) graphics") || Has(gpu, "radeon graphics") || Has(gpu, "vega 3") || Has(gpu, "vega 6")
                || Has(gpu, "vega 8") || Has(gpu, "vega 10") || Has(gpu, "vega 11") || Has(gpu, "radeon(tm) r"))
                return true;
            return false;
        }

        public static bool IsKnownDedicated(string gpu)
        {
            if (string.IsNullOrEmpty(gpu)) return false;
            return Has(gpu, "geforce") || Has(gpu, "rtx") || Has(gpu, "gtx") || Has(gpu, "quadro") || Has(gpu, "radeon rx")
                || Has(gpu, "radeon pro") || Has(gpu, "intel arc") || Has(gpu, "intel(r) arc") || Has(gpu, " arc(tm)")   // "Intel(R) Arc(TM) A770" (28 Nov 2026, the page's parity check)
                || (Has(gpu, "nvidia") && !Has(gpu, "tegra"));
        }

        public static QualityTier Classify(HardwareProfile p, out string reason)
        {
            string gpu = p.GpuName ?? "";
            QualityTier t;
            if (IsSoftwareRenderer(gpu)) { reason = "software renderer"; return QualityTier.Eco; }
            if (IsIntegrated(gpu))
            {
                bool weak = (p.LogicalCores > 0 && p.LogicalCores <= 4) || (p.SystemMemoryMB > 0 && p.SystemMemoryMB <= 8 * 1024 - 512 && !p.IsWeb)
                            || (p.IsWeb && p.SystemMemoryMB > 0 && p.SystemMemoryMB <= 4 * 1024);
                t = weak ? QualityTier.Eco : QualityTier.LaptopCool;
                reason = weak ? "integrated graphics, few threads or little memory" : "integrated graphics";
            }
            else if (IsKnownDedicated(gpu) || (!p.IsWeb && p.GraphicsMemoryMB > 0))
            {
                if (!p.IsWeb && p.GraphicsMemoryMB > 0 && p.GraphicsMemoryMB <= 2048) { t = QualityTier.LaptopCool; reason = "dedicated graphics, 2 GB or less"; }
                else if ((p.IsWeb || p.GraphicsMemoryMB >= 6 * 1024 - 256) && p.LogicalCores >= 8 && (p.IsWeb ? p.SystemMemoryMB >= 8 * 1024 : p.SystemMemoryMB >= 12 * 1024 - 512))
                { t = QualityTier.PainterlyHigh; reason = "dedicated graphics, plenty of memory and threads"; }
                else { t = QualityTier.Balanced; reason = "dedicated graphics"; }
            }
            else
            {
                bool roomy = p.LogicalCores >= 8 && p.SystemMemoryMB >= 8 * 1024;
                t = roomy ? QualityTier.Balanced : QualityTier.LaptopCool;
                reason = "graphics not identified";
            }
            if (p.IsWeb && p.WebGpuTier >= 0)
            {
                var cap = p.WebGpuTier <= 0 ? QualityTier.Eco : p.WebGpuTier == 1 ? QualityTier.LaptopCool : p.WebGpuTier == 2 ? QualityTier.Balanced : QualityTier.PainterlyHigh;
                if (cap < t) { t = cap; reason += $", browser benchmark tier {p.WebGpuTier}"; }
            }
            if (p.BatteryKnown && p.OnBattery && t > QualityTier.LaptopCool) { t = QualityTier.LaptopCool; reason += ", on battery"; }
            return t;
        }

        public static QualityTier Classify(HardwareProfile p) => Classify(p, out _);

        public static TierSettings Settings(QualityTier t)
        {
            switch (t)
            {
                case QualityTier.Eco:
                    return new TierSettings { Tier = t, FpsCap = 30, RenderScale = 0.65f, Msaa = 1, Print = PrintMode.Off, MaxDevicePixelRatio = 1f,
                                              Motion = MotionDensity.Minimal, GroundFxDensity = 0.5f, CullOffscreenVideo = true };
                case QualityTier.LaptopCool:
                    return new TierSettings { Tier = t, FpsCap = 45, RenderScale = 0.80f, Msaa = 1, Print = PrintMode.StillGrain, MaxDevicePixelRatio = 1.25f,
                                              Motion = MotionDensity.Standard, GroundFxDensity = 0.75f, CullOffscreenVideo = true };
                case QualityTier.Balanced:
                    return new TierSettings { Tier = t, FpsCap = 60, RenderScale = 0.90f, Msaa = 2, Print = PrintMode.Full, MaxDevicePixelRatio = 1.5f,
                                              Motion = MotionDensity.Full, GroundFxDensity = 1f, CullOffscreenVideo = true };
                default:
                    return new TierSettings { Tier = QualityTier.PainterlyHigh, FpsCap = 60, RenderScale = 1f, Msaa = 4, Print = PrintMode.Full, MaxDevicePixelRatio = 2f,
                                              Motion = MotionDensity.Full, GroundFxDensity = 1f, CullOffscreenVideo = false };
            }
        }

        public static string Label(QualityTier t) => t == QualityTier.Eco ? "Eco" : t == QualityTier.LaptopCool ? "Laptop Cool" : t == QualityTier.Balanced ? "Balanced" : "Painterly High";

        /// <summary>
        /// The display-frame interval for a cap (render every n-th refresh): the smallest n whose rate is no more than 20 %
        /// over the cap, so pacing stays even (144 Hz at 60 -> every 2nd = 72; at 45 -> every 3rd = 48; 60 Hz at 45 ->
        /// every 2nd = 30, never 60). 0 or an unknown rate -> 1.
        /// </summary>
        public static int SwapInterval(float displayHz, int cap)
        {
            if (cap <= 0 || displayHz <= 1f) return 1;
            for (int n = 1; n <= 8; n++) if (displayHz / n <= cap * 1.2f) return n;
            return 8;
        }
    }

    /// <summary>
    /// The silent frame-rate watchdog (Auto mode): if the rolling 4 s average stays under 24 fps (frame time over 42 ms),
    /// step down one tier, then give the new tier 6 s before judging again. It never steps up on its own.
    /// </summary>
    public sealed class FrameWatchdog
    {
        public const float Window = 4f, MinFps = 24f, Settle = 6f;
        readonly float[] dts = new float[1024];               // 4 s at up to 250 fps
        int start, count; float sum, sinceChange;

        public void Reset() { start = count = 0; sum = 0f; sinceChange = 0f; }

        /// <summary>Feed one frame; true when the tier should step down now.</summary>
        public bool Step(float dt)
        {
            if (dt <= 0f || dt > 1f) return false;              // a hitch from loading or a paused tab is not a trend
            sinceChange += dt;
            int n = dts.Length;
            if (count == n) { sum -= dts[start]; start = (start + 1) % n; count--; }
            dts[(start + count) % n] = dt; count++; sum += dt;
            while (count > 1 && sum - dts[start] >= Window) { sum -= dts[start]; start = (start + 1) % n; count--; }   // the last Window s
            if (sinceChange < Settle || sum < Window * 0.95f) return false;
            if (count / sum < MinFps) { Reset(); return true; }
            return false;
        }
    }
}
