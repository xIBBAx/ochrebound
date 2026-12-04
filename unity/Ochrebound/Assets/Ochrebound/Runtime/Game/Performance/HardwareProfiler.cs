using System;
using System.Runtime.InteropServices;
using Ochrebound.Core.Performance;
using UnityEngine;

namespace Ochrebound.Game.Performance
{
    /// <summary>
    /// What this machine is (owner, 28 Nov 2026: low-end PCs and thin laptops must run cool and never hang), read once at
    /// boot. Desktop: SystemInfo (threads, memory, video memory, the graphics device's name, the battery). Web: the page's
    /// pre-boot probe (tools/web/webgl_living.html -> window.ochreHardware: navigator.hardwareConcurrency, deviceMemory,
    /// the unmasked WebGL renderer, devicePixelRatio, the display's refresh rate, self-hosted detect-gpu tier, live
    /// battery state, same-origin open tabs, Compute Pressure / LoAF contention, heap pressure, and context-loss flag),
    /// fetched through Plugins/WebGL/HardwareProbe.jslib. HardwareClassifier (Core, unit-tested) sorts it into a tier.
    /// </summary>
    public static class HardwareProfiler
    {
        static bool built;
        static HardwareProfile profile;
        static QualityTier baseDetected, detected;
        static EnvSnapshot initialEnv;
        static string reason = "", baseReason = "", cpu = "";
        static float hz = 60f;

        public static HardwareProfile Profile { get { Build(); return profile; } }
        /// <summary>Hardware-only baseline tier (before transient battery / multi-tab / browser pressure caps).</summary>
        public static QualityTier BaseDetected { get { Build(); return baseDetected; } }
        /// <summary>Initial tier including boot-time battery, open-tab and browser pressure signals.</summary>
        public static QualityTier Detected { get { Build(); return detected; } }
        public static EnvSnapshot InitialEnv { get { Build(); return initialEnv; } }
        public static string Reason { get { Build(); return reason; } }
        public static string BaseReason { get { Build(); return baseReason; } }
        /// <summary>The processor as the platform names it (desktop), or its thread count (the web cannot say more).</summary>
        public static string Cpu { get { Build(); return cpu; } }
        /// <summary>The display's refresh rate (Hz): the web's frame interval is a whole number of refreshes.</summary>
        public static float DisplayHz { get { Build(); return hz; } }

        /// <summary>Updates the measured display refresh rate (e.g. when the browser window moves to another monitor).</summary>
        public static void SetDisplayHz(float measuredHz)
        {
            Build();
            if (measuredHz > 20f && measuredHz < 400f) hz = measuredHz;
        }

        [Serializable]
        sealed class WebProbe
        {
            public int cores;
            public float memory;
            public string gpu;
            public string vendor;
            public float dpr = 1f;
            public int tier = -1;
            public float hz = 60f;
            public int w, h;
            public bool batteryKnown, onBattery, lowBattery;
            public int tabs = 1;
            public int pressure;
            public bool memPressure, ctxLost, noBptc, smallMaxTex;
            public int maxTex;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string OchreHardwareJson();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { built = false; }

        static void Build()
        {
            if (built) return;
            built = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            WebProbe w = null;
            try { w = JsonUtility.FromJson<WebProbe>(OchreHardwareJson()); }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("web hardware probe", e); }
            if (w == null) w = new WebProbe();
            profile = new HardwareProfile
            {
                IsWeb = true, LogicalCores = w.cores, SystemMemoryMB = Mathf.RoundToInt(w.memory * 1024f), GpuName = w.gpu ?? "",
                GpuVendor = w.vendor ?? "", DevicePixelRatio = w.dpr > 0f ? w.dpr : 1f, WebGpuTier = w.tier, ScreenWidth = w.w, ScreenHeight = w.h,
                BatteryKnown = w.batteryKnown, OnBattery = w.onBattery, LowBattery = w.lowBattery,
                SameOriginTabs = Math.Max(1, w.tabs), PressureLevel = Math.Max(0, Math.Min(3, w.pressure)),
                MemoryPressure = w.memPressure, ContextLostBefore = w.ctxLost,
                NoBptc = w.noBptc, SmallMaxTex = w.smallMaxTex,
            };
            hz = w.hz > 20f && w.hz < 400f ? w.hz : 60f;
            cpu = w.cores > 0 ? $"{w.cores} threads" : "unknown";
#else
            var bat = SystemInfo.batteryStatus;
            float batLvl = SystemInfo.batteryLevel;
            bool batKnown = bat != BatteryStatus.Unknown;
            bool onBat = bat == BatteryStatus.Discharging;
            bool lowBat = onBat && batLvl >= 0f && batLvl <= 0.25f;
            var res = Screen.currentResolution;
            profile = new HardwareProfile
            {
                IsWeb = false, LogicalCores = SystemInfo.processorCount, SystemMemoryMB = SystemInfo.systemMemorySize,
                GraphicsMemoryMB = SystemInfo.graphicsMemorySize, GpuName = SystemInfo.graphicsDeviceName ?? "", GpuVendor = SystemInfo.graphicsDeviceVendor ?? "",
                BatteryKnown = batKnown, OnBattery = onBat, LowBattery = lowBat, WebGpuTier = -1,
                DevicePixelRatio = 1f, ScreenWidth = res.width, ScreenHeight = res.height,
                SameOriginTabs = 1, PressureLevel = 0,
            };
            double r = res.refreshRateRatio.value;
            hz = r > 20.0 && r < 400.0 ? (float)r : 60f;
            cpu = $"{SystemInfo.processorType} ({SystemInfo.processorCount} threads)";
#endif
            initialEnv = new EnvSnapshot
            {
                BatteryKnown = profile.BatteryKnown, OnBattery = profile.OnBattery, LowBattery = profile.LowBattery,
                SameOriginTabs = profile.SameOriginTabs, PressureLevel = profile.PressureLevel,
                MemoryPressure = profile.MemoryPressure, ContextLostBefore = profile.ContextLostBefore,
                NoBptc = profile.NoBptc, SmallMaxTex = profile.SmallMaxTex,
            };
            // Baseline hardware tier without transient environment contention (allows PressureAdvisor to step back up when load clears)
            var baseProfile = profile;
            baseProfile.BatteryKnown = false; baseProfile.OnBattery = false; baseProfile.LowBattery = false;
            baseProfile.SameOriginTabs = 1; baseProfile.PressureLevel = 0; baseProfile.MemoryPressure = false; baseProfile.ContextLostBefore = false;
            baseDetected = HardwareClassifier.Classify(baseProfile, out baseReason);
            // The starting tier ignores load: at boot the CPU pressure and long frames are this page's own loading (live
            // 2 Dec 2026: "pressure 2" at boot started a GTX 1660 Ti at Laptop Cool). Live load is the advisor's job,
            // judged against the game's own frames. Tabs, battery, memory and context recovery still cap it here.
            var bootProfile = profile;
            bootProfile.PressureLevel = 0;
            detected = HardwareClassifier.Classify(bootProfile, out reason);
            Debug.Log($"[Ochrebound] hardware: {profile.GpuName}; {cpu}; {profile.SystemMemoryMB} MB; video {profile.GraphicsMemoryMB} MB; " +
                      $"battery {(profile.BatteryKnown ? (profile.LowBattery ? "low" : profile.OnBattery ? "discharging" : "plugged in") : "none")}; " +
                      $"tabs {profile.SameOriginTabs}; pressure {profile.PressureLevel}; web tier {profile.WebGpuTier}; " +
                      $"{hz:0} Hz -> {HardwareClassifier.Label(detected)} ({reason})");
        }
    }
}
