using Ochrebound.Core.Performance;
using UnityEngine;

namespace Ochrebound.Game.Performance
{
    /// <summary>
    /// The textures' budget by tier (4 Dec 2026, owner: "slash the VRAM and the Eco/Low texture upload"): on Eco and Laptop
    /// Cool the engine uploads every mipmapped texture from its second mip (QualitySettings.globalTextureMipmapLimit = 1:
    /// a quarter of the memory and of the upload), set before the street's scene loads, so its textures are never uploaded
    /// whole first. Nothing those tiers draw loses detail: their picture is at most 1920 px across inside (Eco 0.65 x 1.0,
    /// Laptop Cool 0.8 x 1.25 of a 1080p window) and draws the 4096 px planes and the children's 4096 px sheets at half
    /// size or less, so their first mip was never sampled; textures without mipmaps (the interface, the type, the dye
    /// classes, the flow fields) are never limited. Balanced and Painterly High keep every texture whole.
    /// The limit changes with a chosen picture only (the Options), never with the watchdog's own steps: a change makes the
    /// engine upload every texture again, a pause the player asked for, never one in the middle of play.
    /// Players only: the editor shows the full picture (the reference image).
    /// </summary>
    public static class TextureBudget
    {
        /// <summary>The mipmap limit for a tier: 1 (half size, quarter VRAM) on Eco, Laptop Cool, or any WebGL GPU that lacks
        /// native BC7 hardware compression (where Unity software-decompresses BC7 to RGBA32, 4x VRAM) or has MAX_TEXTURE_SIZE
        /// below 8192 (Panel 4 L4 is 8192x2048); 0 (whole) otherwise.</summary>
        public static int LimitFor(QualityTier t, bool noBptc = false, bool smallMaxTex = false) => (t <= QualityTier.LaptopCool || noBptc || smallMaxTex) ? 1 : 0;

        /// <summary>The limit set last (-1: none yet), for the tests and the console.</summary>
        public static int Applied { get; private set; } = -1;

        static int savedQuality;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Applied = -1; }

        /// <summary>Before the first scene loads: the tier the governor will start on (the player's choice, else the machine's,
        /// with the boot environment's own steps), so the street's textures are uploaded at that budget the first time.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            int quality = WebOptions.PageQuality() ?? SettingsService.Current.Quality;     // the web page's choice wins, as it will after the load
            int steps = Mathf.Max(0, (int)HardwareProfiler.BaseDetected - (int)HardwareProfiler.Detected);
            var tier = TierResolver.ActiveTier((QualityPreset)quality, HardwareProfiler.BaseDetected, steps);
            Apply(tier, "the street's first load");
            savedQuality = quality;
            SettingsService.Saved -= OnSave;
            SettingsService.Saved += OnSave;
        }

        // Preview and Cancel only change the picture. Save precedes Changed, so resolve
        // from the committed choice even if the governor hasn't seen it yet.
        static void OnSave()
        {
            int quality = SettingsService.Current.Quality;
            if (quality == savedQuality) return;
            savedQuality = quality;
            int steps = Mathf.Max(PerformanceGovernor.WatchdogSteps, PerformanceGovernor.PressureSteps);
            Apply(TierResolver.ActiveTier((QualityPreset)quality, HardwareProfiler.BaseDetected, steps), "the picture was saved");
        }

        static void Apply(QualityTier tier, string why)
        {
            var p = HardwareProfiler.Profile;
            int limit = LimitFor(tier, p.NoBptc, p.SmallMaxTex);
            if (limit == Applied) return;
            Applied = limit;
#if !UNITY_EDITOR
            if (QualitySettings.globalTextureMipmapLimit != limit)
            {
                QualitySettings.globalTextureMipmapLimit = limit;
                string capNote = p.NoBptc ? ", no BC7 hardware compression" : p.SmallMaxTex ? ", 4K texture size limit" : "";
                Debug.Log($"[Ochrebound] textures: {(limit == 0 ? "whole" : "from their second mip (a quarter of the memory)")} on {HardwareClassifier.Label(tier)}{capNote} ({why})");
            }
#endif
        }
    }
}
