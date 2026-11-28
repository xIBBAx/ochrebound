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
    /// the unmasked WebGL renderer, devicePixelRatio, the display's refresh rate and the self-hosted detect-gpu tier),
    /// fetched through Plugins/WebGL/HardwareProbe.jslib. HardwareClassifier (Core, unit-tested) sorts it into a tier.
    /// </summary>
    public static class HardwareProfiler
    {
        static bool built;
        static HardwareProfile profile;
        static QualityTier detected;
        static string reason = "", cpu = "";
        static float hz = 60f;

        public static HardwareProfile Profile { get { Build(); return profile; } }
        public static QualityTier Detected { get { Build(); return detected; } }
        public static string Reason { get { Build(); return reason; } }
        /// <summary>The processor as the platform names it (desktop), or its thread count (the web cannot say more).</summary>
        public static string Cpu { get { Build(); return cpu; } }
        /// <summary>The display's refresh rate (Hz): the web's frame interval is a whole number of refreshes.</summary>
        public static float DisplayHz { get { Build(); return hz; } }

        [Serializable]
        sealed class WebProbe { public int cores; public float memory; public string gpu; public string vendor; public float dpr = 1f; public int tier = -1; public float hz = 60f; public int w, h; }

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
            };
            hz = w.hz > 20f && w.hz < 400f ? w.hz : 60f;
            cpu = w.cores > 0 ? $"{w.cores} threads" : "unknown";
#else
            var bat = SystemInfo.batteryStatus;
            var res = Screen.currentResolution;
            profile = new HardwareProfile
            {
                IsWeb = false, LogicalCores = SystemInfo.processorCount, SystemMemoryMB = SystemInfo.systemMemorySize,
                GraphicsMemoryMB = SystemInfo.graphicsMemorySize, GpuName = SystemInfo.graphicsDeviceName ?? "", GpuVendor = SystemInfo.graphicsDeviceVendor ?? "",
                BatteryKnown = bat != BatteryStatus.Unknown, OnBattery = bat == BatteryStatus.Discharging, WebGpuTier = -1,
                DevicePixelRatio = 1f, ScreenWidth = res.width, ScreenHeight = res.height,
            };
            double r = res.refreshRateRatio.value;
            hz = r > 20.0 && r < 400.0 ? (float)r : 60f;
            cpu = $"{SystemInfo.processorType} ({SystemInfo.processorCount} threads)";
#endif
            detected = HardwareClassifier.Classify(profile, out reason);
            Debug.Log($"[Ochrebound] hardware: {profile.GpuName}; {cpu}; {profile.SystemMemoryMB} MB; video {profile.GraphicsMemoryMB} MB; " +
                      $"battery {(profile.BatteryKnown ? (profile.OnBattery ? "discharging" : "plugged in") : "none")}; web tier {profile.WebGpuTier}; " +
                      $"{hz:0} Hz -> {HardwareClassifier.Label(detected)} ({reason})");
        }
    }
}
