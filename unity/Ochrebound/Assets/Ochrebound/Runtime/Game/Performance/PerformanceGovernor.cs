using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Ochrebound.Core.Performance;
using Ochrebound.Game.Rendering;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.Performance
{
    /// <summary>
    /// Applies the active quality tier live (owner, 28 Nov 2026: "low-end PCs and laptops run cool and never hang"):
    ///   * the frame rate is always capped: desktop by whole display refreshes (vSyncCount) when that lands within 20 % of
    ///     the cap, else by Application.targetFrameRate; web by the browser's own refresh (rAF every n-th frame via
    ///     HardwareProbe.jslib), never by Unity's setTimeout timing (uneven pacing);
    ///   * URP render scale and MSAA (the pipeline asset as authored is Painterly High: 1.0 and 4x);
    ///   * the film print (CinemaPrint: full, still grain, off), the web canvas's pixel ratio;
    ///   * background life (Motion: how many artisans perform at once, the ambient petals/pollen/motes/bokeh);
    ///   * ground FX density and off-screen giant clips (GiantActor.CullOffscreen);
    ///   * focus: alt-tab / minimise drops to ~8 fps at once and comes back on return (not in the editor);
    ///   * Auto: a silent watchdog steps one tier down when the last 4 s average stays under 24 fps (Core.FrameWatchdog).
    /// It stands down entirely on the automation routes (performance runs, captures, scripted QA, print proofs), so they
    /// measure the game as authored.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public sealed class PerformanceGovernor : MonoBehaviour
    {
        public static PerformanceGovernor Instance { get; private set; }
        public static TierSettings Current { get; private set; } = HardwareClassifier.Settings(QualityTier.PainterlyHigh);
        public static QualityTier ActiveTier { get; private set; } = QualityTier.PainterlyHigh;
        public static int WatchdogSteps { get; private set; }
        public static bool StoodDown { get; private set; }
        public static bool Sleeping { get; private set; }
        public static event Action Changed;

        /// <summary>Share of ground motes the FX spawn (1 = all).</summary>
        public static float GroundFxDensity => StoodDown ? 1f : Current.GroundFxDensity;
        public static MotionDensity Motion => StoodDown ? MotionDensity.Full : Current.Motion;

        public const int SleepFps = 8;
        readonly FrameWatchdog dog = new FrameWatchdog();
        bool appFocused = true, pageActive = true;
        int lastInterval = -1; float lastDpr = -1f;

        // what the scene had before any tier touched it (restored when the editor leaves Play mode)
        static bool captured; static float authoredScale = 1f; static int authoredMsaa = 4;
        static readonly Dictionary<ParticleSystem, float> authoredRates = new Dictionary<ParticleSystem, float>();
        static int authoredMoving = -1, authoredStill = -1;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OchreSetFrameInterval(int n);
        [DllImport("__Internal")] static extern void OchreSetMaxDpr(float x);
        [DllImport("__Internal")] static extern int OchrePageActive();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null; WatchdogSteps = 0; StoodDown = false; Sleeping = false; Changed = null; captured = false;
            authoredRates.Clear(); authoredMoving = authoredStill = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Ochrebound Governor");
            DontDestroyOnLoad(go);
            go.AddComponent<PerformanceGovernor>();
        }

        void Awake()
        {
            Instance = this;
            StoodDown = LaunchArgs.Automated;
            if (StoodDown) { Debug.Log("[Ochrebound] performance governor stands down (automation route): the game runs as authored"); return; }
            Capture();
            SettingsService.Changed += Apply;
            SceneManager.sceneLoaded += OnScene;
            Apply();
        }

        void OnDestroy()
        {
            SettingsService.Changed -= Apply;
            SceneManager.sceneLoaded -= OnScene;
            if (Instance == this) Instance = null;
#if UNITY_EDITOR
            RestoreAuthored();
#endif
        }

        void OnScene(Scene s, LoadSceneMode m) { authoredRates.Clear(); authoredMoving = authoredStill = -1; ApplyScene(); }

        static UniversalRenderPipelineAsset Urp => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        static void Capture()
        {
            if (captured) return;
            var u = Urp; if (u == null) return;
            captured = true; authoredScale = u.renderScale; authoredMsaa = u.msaaSampleCount;
        }

        static void RestoreAuthored()
        {
            var u = Urp;
            if (captured && u != null) { u.renderScale = authoredScale; u.msaaSampleCount = authoredMsaa; }
            CinemaPrint.Mode = PrintMode.Full;
            GiantActor.CullOffscreen = false;
        }

        /// <summary>The player's choices as Options stores them.</summary>
        public static PerfChoices Choices()
        {
            var s = SettingsService.Current;
            return new PerfChoices { Preset = (QualityPreset)s.Quality, FpsCap = s.FpsCap, RenderScale = s.RenderScale, Print = s.Print, Motion = s.Motion, CoolLaptop = s.CoolLaptop };
        }

        /// <summary>Re-resolve and apply now (Options call it through SettingsService.Changed; immediate, no reload).</summary>
        public void Apply()
        {
            if (StoodDown) return;
            var c = Choices();
            ActiveTier = TierResolver.ActiveTier(c.Preset, HardwareProfiler.Detected, WatchdogSteps);
            Current = TierResolver.Resolve(ActiveTier, c);
            var u = Urp;
            if (u != null) { u.renderScale = Current.RenderScale; u.msaaSampleCount = Mathf.Min(Current.Msaa, authoredMsaa); }   // never above the authored MSAA
            CinemaPrint.Mode = Current.Print;
            GiantActor.CullOffscreen = Current.CullOffscreenVideo;
            ApplyFrameRate();
            ApplyDpr();
            ApplyScene();
            dog.Reset();
            Changed?.Invoke();
        }

        /// <summary>Background life in the street: artisans at once, ambient particle rates.</summary>
        void ApplyScene()
        {
            if (StoodDown) return;
            float k = Current.Motion == MotionDensity.Minimal ? 0.35f : Current.Motion == MotionDensity.Standard ? 0.7f : 1f;
            var amb = AmbientDirector.Instance;
            if (amb != null)
            {
                if (authoredMoving < 0) { authoredMoving = amb.BudgetMoving; authoredStill = amb.BudgetStill; }
                amb.BudgetMoving = Current.Motion == MotionDensity.Full ? authoredMoving : 1;
                amb.BudgetStill = Current.Motion == MotionDensity.Minimal ? 1 : Current.Motion == MotionDensity.Standard ? Mathf.Max(1, authoredStill - 1) : authoredStill;
            }
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string n = ps.name.ToLowerInvariant();
                if (!(n.Contains("petal") || n.Contains("pollen") || n.Contains("bokeh") || n.Contains("mote"))) continue;   // ambience only: never smoke, sparks or story light
                var em = ps.emission;
                if (!authoredRates.TryGetValue(ps, out float r)) { r = em.rateOverTimeMultiplier; authoredRates[ps] = r; }
                em.rateOverTimeMultiplier = r * k;
            }
        }

        void ApplyFrameRate()
        {
            if (StoodDown) return;
            int cap = Sleeping ? SleepFps : Current.FpsCap;
            float hz = HardwareProfiler.DisplayHz;
#if UNITY_WEBGL && !UNITY_EDITOR
            int n = cap <= 0 ? 1 : HardwareClassifier.SwapInterval(hz, cap);
            if (Sleeping) n = Mathf.Max(1, Mathf.RoundToInt(hz / SleepFps));
            if (n != lastInterval) { lastInterval = n; try { OchreSetFrameInterval(n); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("web frame interval", e); } }
#else
            if (cap <= 0) { QualitySettings.vSyncCount = 1; Application.targetFrameRate = -1; return; }
            int n = HardwareClassifier.SwapInterval(hz, cap);
            float rate = hz / n;
            if (!Sleeping && n <= 4 && Mathf.Abs(rate - cap) <= cap * 0.2f) { QualitySettings.vSyncCount = n; Application.targetFrameRate = -1; }
            else { QualitySettings.vSyncCount = 0; Application.targetFrameRate = cap; }
            lastInterval = n;
#endif
        }

        void ApplyDpr()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            float d = Current.MaxDevicePixelRatio;
            if (Mathf.Abs(d - lastDpr) > 0.001f) { lastDpr = d; try { OchreSetMaxDpr(d); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("web canvas pixel ratio", e); } }
#endif
        }

        void OnApplicationFocus(bool focus) { appFocused = focus; }

        /// <summary>Web: the page's Options ledger changed (SendMessage "Ochrebound Governor" PageOptions json).</summary>
        public void PageOptions(string json) => WebOptions.FromPage(json, false);
        /// <summary>Web: the page's ledger is showing a change that is not saved yet (applied, never written).</summary>
        public void PagePreview(string json) => WebOptions.FromPage(json, true);

        void Update()
        {
            if (StoodDown) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { pageActive = OchrePageActive() != 0; } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page focus", e); pageActive = true; }
            bool sleep = !pageActive;
#elif UNITY_EDITOR
            bool sleep = false;                                   // the editor's Game view loses focus to every inspector click
#else
            bool sleep = !appFocused;
#endif
            if (sleep != Sleeping)
            {
                Sleeping = sleep;
                ApplyFrameRate();
                Debug.Log(sleep ? $"[Ochrebound] out of focus: {SleepFps} fps until you come back" : "[Ochrebound] back in focus: " + HardwareClassifier.Label(ActiveTier));
                dog.Reset();
            }
            if (Sleeping || Time.timeScale == 0f) { dog.Reset(); return; }
            if ((QualityPreset)SettingsService.Current.Quality != QualityPreset.Auto || ActiveTier == QualityTier.Eco) return;
            if (dog.Step(Time.unscaledDeltaTime))
            {
                WatchdogSteps++;
                Debug.Log($"[Ochrebound] frame-rate watchdog: under {FrameWatchdog.MinFps} fps for {FrameWatchdog.Window} s, stepping down from {HardwareClassifier.Label(ActiveTier)}");
                Apply();
            }
        }
    }
}
