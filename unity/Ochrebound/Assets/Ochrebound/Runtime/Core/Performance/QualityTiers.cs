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

    /// <summary>The street's shadows per tier (owner, 29 Nov 2026; OchreShadowSystem draws them, all merged into one coverage,
    /// so overlapping shadows never darken twice):
    ///   Contact   the children's and the porter's contact shadows only, merged in one draw (no render target);
    ///   Heroes    + Kai's and Ishia's directional silhouettes along the afternoon sun, crisp; light cloud shadows;
    ///   Street    + every working figure's silhouette, soft falloff, shadows cast by the forge, oven and Door lights,
    ///             dappled light under the fig, full cloud shadows;
    ///   Painterly + ultra-soft height-aware penumbrae at full resolution, perched birds, the giants' shadows sweeping the
    ///             street when they loom and laugh.</summary>
    public enum ShadowSet { Contact = 0, Heroes = 1, Street = 2, Painterly = 3 }

    /// <summary>What the machine is, as far as the engine (desktop) or the browser (web) can tell.</summary>
    public struct HardwareProfile
    {
        public bool IsWeb;
        public int LogicalCores;           // threads; 0 = unknown
        public int SystemMemoryMB;         // desktop: SystemInfo; web: navigator.deviceMemory x 1024 (browsers cap it at 8 GB)
        public int GraphicsMemoryMB;       // desktop only; 0 = unknown
        public string GpuName;             // SystemInfo.graphicsDeviceName / WEBGL_debug_renderer_info (may be masked)
        public string GpuVendor;
        public bool BatteryKnown, OnBattery, LowBattery;   // discharging / <= 25% discharging (desktop & web getBattery)
        public float DevicePixelRatio;     // web only
        public int WebGpuTier;             // @pmndrs/detect-gpu tier 0..3 from the page, -1 = unknown / not run
        public int ScreenWidth, ScreenHeight;
        // Live browser / system contention signals (0 / false when nominal or unavailable)
        public int SameOriginTabs;         // open Ochrebound tabs (BroadcastChannel / heartbeat); <= 1 = solo
        public int PressureLevel;          // 0 nominal, 1 fair/moderate contention, 2 serious/heavy load, 3 critical
        public bool MemoryPressure;        // JS heap > 78% of limit or saveData on <= 4 GB
        public bool ContextLostBefore;     // session recovered from a WebGL context loss (VRAM exhaustion)
        public bool NoBptc;                // WebGL lacks EXT_texture_compression_bptc (BC7 software-decompresses to RGBA32)
        public bool SmallMaxTex;           // WebGL MAX_TEXTURE_SIZE < 8192 (Panel 4 L4 is 8192x2048)
    }

    /// <summary>Live runtime environment snapshot pushed from the browser (PagePressure) or desktop battery polling.</summary>
    public struct EnvSnapshot
    {
        public bool BatteryKnown, OnBattery, LowBattery;
        public int SameOriginTabs;         // >= 1
        public int PressureLevel;          // 0 nominal .. 3 critical
        public bool MemoryPressure;
        public bool ContextLostBefore;
        public bool NoBptc;
        public bool SmallMaxTex;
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
        public ShadowSet Shadows;          // OchreShadowSystem
        public float CloudShadow;          // share of the painted planes' drifting cloud shadows (WorldLit _CloudShadow), 0..1
        public bool CoolLaptop;            // the thermal guard is on (Options)
        public int SupersampleWidth;       // web canvas: render at least this many pixels wide, the browser downsamples (0 = off)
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
    /// canvas at 1.25x or less, culls off-screen giant clips, and keeps the shadows at the Laptop Cool set at most.
    /// </summary>
    public static class TierResolver
    {
        /// <summary>The MSAA to draw with when the web canvas is rendered <paramref name="supersample"/> times the screen's own
        /// pixels across (12 Dec 2026, owner's yes). At 2x or more every pixel shown is the mean of four or more rendered ones,
        /// which already smooths every edge MSAA would, and the painted alpha edges it cannot, so the multisampled target only
        /// costs (measured on live: 2.0 ms a frame at night on a GTX 1660 Ti, 14 % on an Intel UHD). Below 2x (a wide window,
        /// a Retina or 4K screen, every tier but a chosen Painterly High) the tier's own MSAA stays.</summary>
        public static int MsaaUnder(int msaa, float supersample) => supersample >= 1.99f ? 1 : msaa;

        public static QualityTier ActiveTier(QualityPreset preset, QualityTier detected, int watchdogSteps)
        {
            if (preset != QualityPreset.Auto) return (QualityTier)(int)preset;
            int t = (int)detected - Math.Max(0, watchdogSteps);
            return (QualityTier)Math.Max(0, Math.Min(3, t));
        }

        /// <summary>Display label for the Cool laptop row: explicit On wins, otherwise Eco and Laptop Cool already enforce it.</summary>
        public static string CoolLaptopLabel(bool coolLaptop, QualityTier activeTier) =>
            coolLaptop ? "On" : activeTier <= QualityTier.LaptopCool ? "On (from preset)" : "Off";

        public static TierSettings Resolve(QualityTier tier, PerfChoices c)
        {
            var s = HardwareClassifier.Settings(tier);
            if (c.FpsCap == 0 || c.FpsCap == 30 || c.FpsCap == 45 || c.FpsCap == 60) s.FpsCap = c.FpsCap;
            if (c.RenderScale > 0f) s.RenderScale = Math.Max(0.5f, Math.Min(1f, c.RenderScale));
            if (c.Print >= 0 && c.Print <= 2) s.Print = (PrintMode)c.Print;
            if (c.Motion >= 0 && c.Motion <= 2) s.Motion = (MotionDensity)c.Motion;
            // a CHOSEN Painterly High is the editor's own image: rendered at least as wide as the editor's Game view and
            // scaled down by the browser (Auto never supersamples: its watchdog would step a capable machine down instead)
            if (c.Preset == QualityPreset.PainterlyHigh && tier == QualityTier.PainterlyHigh) s.SupersampleWidth = HardwareClassifier.EditorReferenceWidth;
            if (c.CoolLaptop)
            {
                s.CoolLaptop = true;
                s.FpsCap = s.FpsCap == 0 ? 45 : Math.Min(s.FpsCap, 45);
                s.Msaa = 1;
                s.Print = PrintMode.Off;
                s.RenderScale = Math.Min(s.RenderScale, 0.8f);
                s.MaxDevicePixelRatio = Math.Min(s.MaxDevicePixelRatio, 1.25f);
                s.SupersampleWidth = 0;
                s.CullOffscreenVideo = true;
                if (s.Shadows > ShadowSet.Heroes) s.Shadows = ShadowSet.Heroes;
                s.CloudShadow = Math.Min(s.CloudShadow, 0.6f);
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
        /// <summary>Painterly High's web canvas ceiling: the display's native pixel ratio on any real display.</summary>
        public const float NativeDpr = 4f;
        /// <summary>The width the editor's Game view renders the street at (4K UHD, shown scaled down in its panel: 2x
        /// supersampled on a 1080p screen). A chosen Painterly High on the web renders at least this wide and lets the
        /// browser scale it down to the screen, so the web shows the image the owner sees in Unity (3 Dec 2026).</summary>
        public const int EditorReferenceWidth = 3840;
        /// <summary>The most a canvas is supersampled (a small window never renders absurdly many pixels).</summary>
        public const float MaxSupersample = 2f;

        static bool Has(string s, string k) => s.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0;

        public static bool IsSoftwareRenderer(string gpu)
        {
            if (string.IsNullOrEmpty(gpu)) return false;
            return Has(gpu, "swiftshader") || Has(gpu, "llvmpipe") || Has(gpu, "softpipe") || Has(gpu, "basic render")
                || Has(gpu, "software adapter") || Has(gpu, "mesa offscreen") || Has(gpu, "microsoft basic");
        }

        public static bool IsAppleSilicon(string gpu)
        {
            if (string.IsNullOrEmpty(gpu)) return false;
            return Has(gpu, "apple m1") || Has(gpu, "apple m2") || Has(gpu, "apple m3") || Has(gpu, "apple m4") || Has(gpu, "apple m5") || Has(gpu, "apple gpu");
        }

        public static bool IsIntegrated(string gpu)
        {
            if (string.IsNullOrEmpty(gpu)) return false;
            if (Has(gpu, "intel arc") || Has(gpu, "intel(r) arc") || Has(gpu, " arc(tm)") || IsAppleSilicon(gpu)) return false;   // Intel Arc & Apple Silicon handled separately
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
            bool webRoomyMem = p.SystemMemoryMB == 0 || p.SystemMemoryMB >= 8 * 1024;   // Firefox & Safari omit navigator.deviceMemory (0 = unknown)
            if (IsSoftwareRenderer(gpu)) { reason = "software renderer"; return QualityTier.Eco; }
            if (IsIntegrated(gpu))
            {
                bool weak = (p.LogicalCores > 0 && p.LogicalCores <= 4) || (p.SystemMemoryMB > 0 && p.SystemMemoryMB <= 8 * 1024 - 512 && !p.IsWeb)
                            || (p.IsWeb && p.SystemMemoryMB > 0 && p.SystemMemoryMB <= 4 * 1024);
                t = weak ? QualityTier.Eco : QualityTier.LaptopCool;
                reason = weak ? "integrated graphics, few threads or little memory" : "integrated graphics";
            }
            else if (IsAppleSilicon(gpu))
            {
                bool pro = Has(gpu, "pro") || Has(gpu, "max") || Has(gpu, "ultra") || p.LogicalCores >= 10;
                if (pro && (!p.IsWeb || webRoomyMem)) t = QualityTier.PainterlyHigh;
                else if (p.LogicalCores >= 8 || p.LogicalCores == 0) t = QualityTier.Balanced;
                else t = QualityTier.LaptopCool;
                reason = "Apple Silicon graphics";
            }
            else if (IsKnownDedicated(gpu) || (!p.IsWeb && p.GraphicsMemoryMB > 0))
            {
                if (!p.IsWeb && p.GraphicsMemoryMB > 0 && p.GraphicsMemoryMB <= 2048) { t = QualityTier.LaptopCool; reason = "dedicated graphics, 2 GB or less"; }
                else if ((p.IsWeb || p.GraphicsMemoryMB >= 6 * 1024 - 256) && p.LogicalCores >= 8 && (p.IsWeb ? webRoomyMem : p.SystemMemoryMB >= 12 * 1024 - 512))
                { t = QualityTier.PainterlyHigh; reason = "dedicated graphics, plenty of memory and threads"; }
                else { t = QualityTier.Balanced; reason = "dedicated graphics"; }
            }
            else
            {
                bool roomy = p.LogicalCores >= 8 && (p.IsWeb ? webRoomyMem : p.SystemMemoryMB >= 8 * 1024);
                t = roomy ? QualityTier.Balanced : QualityTier.LaptopCool;
                reason = "graphics not identified";
            }
            if (p.IsWeb && p.WebGpuTier >= 0)
            {
                var cap = p.WebGpuTier <= 0 ? QualityTier.Eco : p.WebGpuTier == 1 ? QualityTier.LaptopCool : p.WebGpuTier == 2 ? QualityTier.Balanced : QualityTier.PainterlyHigh;
                if (cap < t) { t = cap; reason += $", browser benchmark tier {p.WebGpuTier}"; }
            }
            t = ApplyEnvironment(t, new EnvSnapshot
            {
                BatteryKnown = p.BatteryKnown, OnBattery = p.OnBattery, LowBattery = p.LowBattery,
                SameOriginTabs = p.SameOriginTabs, PressureLevel = p.PressureLevel,
                MemoryPressure = p.MemoryPressure, ContextLostBefore = p.ContextLostBefore,
                NoBptc = p.NoBptc, SmallMaxTex = p.SmallMaxTex,
            }, ref reason);
            return t;
        }

        /// <summary>Applies live battery, multi-tab, browser compute-pressure, memory-pressure, GPU texture capability and
        /// WebGL context-recovery caps on top of a baseline hardware tier. Kept in lockstep parity with tools/web/menu/tiers.js.</summary>
        public static QualityTier ApplyEnvironment(QualityTier baseTier, EnvSnapshot e, ref string reason)
        {
            var t = baseTier;
            if (e.NoBptc && t > QualityTier.LaptopCool)
            {
                t = QualityTier.LaptopCool;
                reason += ", no BC7 hardware compression";
            }
            if (e.SmallMaxTex && t > QualityTier.LaptopCool)
            {
                t = QualityTier.LaptopCool;
                reason += ", 4K texture size limit";
            }
            if (e.BatteryKnown && e.LowBattery && t > QualityTier.Eco)
            {
                t = QualityTier.Eco;
                reason += ", low battery";
            }
            else if (e.BatteryKnown && e.OnBattery && t > QualityTier.LaptopCool)
            {
                t = QualityTier.LaptopCool;
                reason += ", on battery";
            }
            if (e.SameOriginTabs >= 3 && t > QualityTier.Eco)
            {
                t = QualityTier.Eco;
                reason += $", {e.SameOriginTabs} game tabs open";
            }
            else if (e.SameOriginTabs == 2 && t > QualityTier.LaptopCool)
            {
                t = QualityTier.LaptopCool;
                reason += ", 2 game tabs open";
            }
            if (e.PressureLevel >= 3 && t > QualityTier.Eco)
            {
                t = QualityTier.Eco;
                reason += ", critical system load";
            }
            else if (e.PressureLevel == 2 && t > QualityTier.LaptopCool)
            {
                t = QualityTier.LaptopCool;
                reason += ", heavy browser load";
            }
            else if (e.PressureLevel == 1 && t > QualityTier.Balanced)
            {
                t = QualityTier.Balanced;
                reason += ", browser load";
            }
            if (e.MemoryPressure)
            {
                var cap = t <= QualityTier.LaptopCool ? QualityTier.Eco : QualityTier.LaptopCool;
                if (cap < t) { t = cap; reason += ", memory pressure"; }
            }
            if (e.ContextLostBefore)
            {
                var cap = t <= QualityTier.LaptopCool ? QualityTier.Eco : QualityTier.LaptopCool;
                if (cap < t) { t = cap; reason += ", graphics recovery"; }
            }
            return t;
        }

        public static QualityTier Classify(HardwareProfile p) => Classify(p, out _);

        public static TierSettings Settings(QualityTier t)
        {
            switch (t)
            {
                case QualityTier.Eco:
                    return new TierSettings { Tier = t, FpsCap = 30, RenderScale = 0.65f, Msaa = 1, Print = PrintMode.Off, MaxDevicePixelRatio = 1f,
                                              Motion = MotionDensity.Minimal, GroundFxDensity = 0.5f, CullOffscreenVideo = true, Shadows = ShadowSet.Contact, CloudShadow = 0f };
                case QualityTier.LaptopCool:
                    return new TierSettings { Tier = t, FpsCap = 45, RenderScale = 0.80f, Msaa = 1, Print = PrintMode.StillGrain, MaxDevicePixelRatio = 1.25f,
                                              Motion = MotionDensity.Standard, GroundFxDensity = 0.75f, CullOffscreenVideo = true, Shadows = ShadowSet.Heroes, CloudShadow = 0.6f };
                case QualityTier.Balanced:
                    return new TierSettings { Tier = t, FpsCap = 60, RenderScale = 0.90f, Msaa = 2, Print = PrintMode.Full, MaxDevicePixelRatio = 1.5f,
                                              Motion = MotionDensity.Full, GroundFxDensity = 1f, CullOffscreenVideo = true, Shadows = ShadowSet.Street, CloudShadow = 1f };
                default:
                    // Painterly High is the editor's own image on the web (owner, 3 Dec 2026: "the same crisp raw ... just like
                    // Unity"): full render scale, 4x MSAA, and the canvas at the display's native pixel ratio (4 covers every
                    // real display; the page clamps to window.devicePixelRatio), never upscaled
                    return new TierSettings { Tier = QualityTier.PainterlyHigh, FpsCap = 60, RenderScale = 1f, Msaa = 4, Print = PrintMode.Full, MaxDevicePixelRatio = NativeDpr,
                                              Motion = MotionDensity.Full, GroundFxDensity = 1f, CullOffscreenVideo = false, Shadows = ShadowSet.Painterly, CloudShadow = 1f };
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
            for (int n = 1; n <= 8; n++) if (displayHz / n <= cap * 1.2f * (1f + HzSlack)) return n;
            return 8;
        }

        /// <summary>How far a reported refresh may sit over its nominal rate and still count as that rate. Real panels report
        /// a hair over: the owner's "144 Hz" laptop is 580080000/4028320 = 144.00047 Hz, which put a 60 cap on every 3rd
        /// refresh (48 fps instead of 72) and a 30 cap off vsync altogether (29 Nov 2026, measured in the Win64 player).</summary>
        public const float HzSlack = 1e-3f;
    }

    /// <summary>What the watchdog says after a frame.</summary>
    public enum WatchdogVerdict { Hold = 0, StepDown = 1, StepUp = 2 }

    /// <summary>
    /// The silent frame-rate watchdog (Auto mode), with asymmetric hysteresis (owner, 28 Nov 2026: step down on a sustained
    /// breach, hold long before ever stepping up, and never let a borderline laptop ping-pong):
    ///   * down: over a whole Window (4.5 s) more than 5 % of the frames take longer than 1.5x the tier's frame budget (the
    ///     95th percentile is over it: a stutter the mean hides counts), judged only once the tier has had Settle (6 s);
    ///   * up: only where the real work of a frame is known (desktop: the larger of CPU and GPU time from the engine's
    ///     frame timings; a browser gives none, so the web never steps up): after UpHold (25 s) since the last change, and
    ///     UpHold of continuous proof that the work stays under UpHeadroom (60 %) of the richer tier's budget with no
    ///     slow frames, i.e. the richer tier would still keep 20-30 % in hand;
    ///   * ping-pong cap: at most MaxUps step-ups a session, and a step down within PingPongWindow (60 s) of a step up
    ///     locks step-ups for the rest of the session.
    /// Counting is incremental (a ring of the last frames with their flags), allocation-free after construction.
    /// </summary>
    public sealed class FrameWatchdog
    {
        public const float Window = 4.5f, Settle = 6f, SlowFactor = 1.5f, SlowShare = 0.05f;
        public const float UpHold = 25f, UpHeadroom = 0.6f, PingPongWindow = 60f;
        public const int MaxUps = 2;
        const int N = 4096;                                   // 4.5 s at up to ~900 fps
        readonly float[] dts = new float[N];
        readonly bool[] slow = new bool[N], roomy = new bool[N];
        int start, count, slowCount, roomyCount; float sum, sinceChange, healthyFor, clock, lastUpAt = float.NegativeInfinity;

        public int Ups { get; private set; }
        public bool UpLocked { get; private set; }
        /// <summary>Share of the window's frames over 1.5x the budget (0..1), for diagnostics and tests.</summary>
        public float SlowFraction => count > 0 ? (float)slowCount / count : 0f;
        public float HealthyFor => healthyFor;
        /// <summary>The window holds (nearly) its full Window seconds of frames, so SlowFraction is a trend, not a few frames.</summary>
        public bool WindowFull => sum >= Window * 0.95f;

        /// <summary>Forget the frames (a new tier, a pause, focus back). The session's step-up count and lock stay.</summary>
        public void Reset() { start = count = slowCount = roomyCount = 0; sum = 0f; sinceChange = 0f; healthyFor = 0f; }

        /// <summary>The original single-budget form (a 60 fps tier, no work time): true when the tier should step down.</summary>
        public bool Step(float dt) => Step(dt, 1f / 60f, 0f, -1f) == WatchdogVerdict.StepDown;

        /// <summary>Feed one frame. budget: the active tier's frame budget (s); upBudget: the richer tier's budget, 0 when
        /// there is none to go back to; work: the frame's real work (s, the larger of CPU and GPU), negative when unknown.</summary>
        public WatchdogVerdict Step(float dt, float budget, float upBudget, float work)
        {
            if (dt <= 0f || dt > 1f || budget <= 0f) return WatchdogVerdict.Hold;   // a load hitch or a paused tab is not a trend
            clock += dt; sinceChange += dt;
            bool isSlow = dt > budget * SlowFactor;
            bool isRoomy = upBudget > 0f && work >= 0f && work <= upBudget * UpHeadroom && !isSlow;
            if (count == N) Drop();
            int i = (start + count) % N;
            dts[i] = dt; slow[i] = isSlow; roomy[i] = isRoomy; count++; sum += dt;
            if (isSlow) slowCount++; if (isRoomy) roomyCount++;
            while (count > 1 && sum - dts[start] >= Window) Drop();                   // the last Window seconds
            bool full = sum >= Window * 0.95f;
            if (!full || sinceChange < Settle) { healthyFor = 0f; return WatchdogVerdict.Hold; }
            if ((float)slowCount / count > SlowShare)
            {
                if (clock - lastUpAt < PingPongWindow) UpLocked = true;               // it could not hold what it stepped up to
                Reset(); return WatchdogVerdict.StepDown;
            }
            bool healthy = upBudget > 0f && slowCount == 0 && roomyCount == count;
            healthyFor = healthy ? healthyFor + dt : 0f;
            if (healthy && !UpLocked && Ups < MaxUps && sinceChange >= UpHold && healthyFor >= UpHold)
            {
                Ups++; lastUpAt = clock; Reset(); return WatchdogVerdict.StepUp;
            }
            return WatchdogVerdict.Hold;
        }

        void Drop()
        {
            sum -= dts[start]; if (slow[start]) slowCount--; if (roomy[start]) roomyCount--;
            start = (start + 1) % N; count--;
        }
    }

    /// <summary>
    /// Live runtime system-contention & environment governor (2 Dec 2026) with asymmetric anti-ping-pong hysteresis.
    /// Responds proactively to open-tab load (Compute Pressure API, LoAF / longtask, event-loop jitter, duplicate game
    /// tabs, JS heap pressure, WebGL context recovery, and live battery plug/unplug) without ever twitching on 1 s
    /// spikes or oscillating on a borderline machine:
    ///   * step down: after DownHoldFast (2.0 s) on Critical load / Low battery / Context recovery, or DownHold (4.5 s)
    ///     on sustained Fair/Serious load, 2+ game tabs, memory pressure, or battery unplug; load (not the policies) counts
    ///     only while this game's own frames are late, so the game's own loading never costs a machine its tier;
    ///   * step up (recover): one tier at a time after UpHold (20.0 s) of continuous calmer environment (when the user
    ///     closes heavy tabs or plugs in power, the load itself having eased), at most MaxUps (3) times per session; a relapse within
    ///     PingPongWindow (60 s) of stepping up locks further pressure step-ups for the rest of the session.
    /// Pure, allocation-free, unit-tested in HardwareTierTests.
    /// </summary>
    public sealed class PressureAdvisor
    {
        public const float DownHold = 4.5f, DownHoldFast = 2.0f, UpHold = 20.0f, PingPongWindow = 60f;
        public const int MaxUps = 3;

        float clock, downFor, upFor, lastUpAt = float.NegativeInfinity;
        int currentSteps;

        public int PressureSteps => currentSteps;
        public int Ups { get; private set; }
        public bool UpLocked { get; private set; }
        public string ActiveReason { get; private set; } = "";

        public void Seed(int initialSteps, string reason = "")
        {
            currentSteps = Math.Max(0, Math.Min(3, initialSteps));
            ActiveReason = reason ?? "";
            downFor = upFor = 0f;
        }

        public void ResetHolds() { downFor = upFor = 0f; }

        /// <summary>Advance by dt seconds with the baseline (hardware-only) tier and latest live EnvSnapshot.
        /// frameHealthy: this game's frames are clean (allows a step back up); framesSuffering: they are visibly late.
        /// Load (PressureLevel: CPU pressure, long frames, event-loop drift) only lowers the tier while this game's own
        /// frames suffer: the page's long frames are mostly the game's own loading, and the OS CPU state counts the game
        /// itself, so a machine that still renders every frame keeps its tier (measured live 2 Dec 2026: a GTX 1660 Ti at a
        /// steady 145 fps was stepped to Balanced, and with capture stalls to Eco, by the street's own load hitches).
        /// Policies (game tabs, battery, memory, context recovery) apply whatever the frames do. A step back up waits for
        /// the load itself to ease, so a tier lowered under load does not dither back while that load lasts.
        /// Returns true when PressureSteps changed (caller should re-apply PerformanceGovernor).</summary>
        public bool Step(float dt, QualityTier hardwareBase, EnvSnapshot env, bool frameHealthy, bool framesSuffering)
        {
            if (dt <= 0f || dt > 2f) return false;
            clock += dt;
            string why = "", whyFull = "";
            var downEnv = env;
            if (!framesSuffering) downEnv.PressureLevel = 0;
            var targetTier = HardwareClassifier.ApplyEnvironment(hardwareBase, downEnv, ref why);
            int wantSteps = Math.Max(0, (int)hardwareBase - (int)targetTier);
            int fullSteps = Math.Max(0, (int)hardwareBase - (int)HardwareClassifier.ApplyEnvironment(hardwareBase, env, ref whyFull));
            bool urgent = downEnv.PressureLevel >= 3 || (env.BatteryKnown && env.LowBattery) || env.ContextLostBefore || env.SameOriginTabs >= 3;

            if (wantSteps > currentSteps)
            {
                upFor = 0f;
                downFor += dt;
                float need = urgent ? DownHoldFast : DownHold;
                if (downFor >= need)
                {
                    if (clock - lastUpAt < PingPongWindow) UpLocked = true;
                    currentSteps = urgent ? wantSteps : Math.Min(wantSteps, currentSteps + 1);
                    ActiveReason = why.TrimStart(',', ' ');
                    downFor = 0f;
                    return true;
                }
            }
            else if (fullSteps < currentSteps)
            {
                downFor = 0f;
                if (!UpLocked && Ups < MaxUps && frameHealthy)
                {
                    upFor += dt;
                    if (upFor >= UpHold)
                    {
                        currentSteps = Math.Max(fullSteps, currentSteps - 1);
                        ActiveReason = currentSteps > 0 ? whyFull.TrimStart(',', ' ') : "";
                        Ups++;
                        lastUpAt = clock;
                        upFor = 0f;
                        return true;
                    }
                }
                else upFor = 0f;
            }
            else
            {
                downFor = 0f;
                upFor = 0f;
            }
            return false;
        }
    }
}
