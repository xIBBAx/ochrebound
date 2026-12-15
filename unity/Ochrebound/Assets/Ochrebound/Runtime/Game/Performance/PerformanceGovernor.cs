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
    ///   * Auto: a silent watchdog (Core.FrameWatchdog) steps one tier down on a sustained 95th-percentile breach of the
    ///     tier's frame budget, and back up (never above the machine's own tier) only after 25 s of measured headroom on
    ///     desktop, at most twice a session and never again once a step up failed to hold (no ping-pong).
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
        public static int PressureSteps { get; private set; }
        public static string PressureReason { get; private set; } = "";
        public static bool StoodDown { get; private set; }
        public static bool Sleeping { get; private set; }
        public static bool HiddenSleeping { get; private set; }
        public static event Action Changed;

        /// <summary>Share of ground motes the FX spawn (1 = all).</summary>
        public static float GroundFxDensity => StoodDown ? 1f : Current.GroundFxDensity;
        public static MotionDensity Motion => StoodDown ? MotionDensity.Full : Current.Motion;

        public const int SleepFps = 8;
        public const int HiddenSleepFps = 2;
        readonly FrameWatchdog dog = new FrameWatchdog();
        readonly PressureAdvisor advisor = new PressureAdvisor();
        EnvSnapshot liveEnv;
        bool hasLiveEnv;
        float desktopPollTimer;
        bool appFocused = true;
        int lastInterval = -1;
        // the web interval is re-sent once a second (8 Dec 2026, peak pass): Emscripten stores a timing set before the engine's
        // main loop exists and then resets it to every frame when Unity starts that loop (setMainLoop -> set_main_loop_timing
        // (1, 1)), so the governor's first interval was silently lost and, cached in lastInterval, never sent again: every tier
        // ran at the display rate (measured on a 144 Hz panel: Eco 127 fps instead of 36). One cheap call a second restores the
        // tier's cap whatever reset it (startup, a main-loop pause and resume).
        float intervalReassert;
        float budgetNow = 1f / 60f, upBudgetNow;               // the active tier's frame budget and the richer tier's (0: none)
        static readonly FrameTiming[] timings = new FrameTiming[1];
#if UNITY_WEBGL && !UNITY_EDITOR
        bool pageActive = true, pageHidden = false; float lastDpr = -1f, lastSupersample = -1f;
#endif

        [Serializable]
        sealed class WebPressureMsg
        {
            public bool batteryKnown, onBattery, lowBattery;
            public int tabs = 1;
            public int pressure;
            public bool memPressure, ctxLost;
        }

        // what the scene had before any tier touched it (restored when the editor leaves Play mode)
        static bool captured; static float authoredScale = 1f; static int authoredMsaa = 4;
        static readonly Dictionary<ParticleSystem, float> authoredRates = new Dictionary<ParticleSystem, float>();
        static int authoredMoving = -1, authoredStill = -1;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OchreSetFrameInterval(int n);
        [DllImport("__Internal")] static extern void OchreSetMaxDpr(float x, float supersampleWidth);
        [DllImport("__Internal")] static extern float OchreCanvasScale();
        [DllImport("__Internal")] static extern int OchrePageActive();
        [DllImport("__Internal")] static extern int OchrePageHidden();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null; WatchdogSteps = 0; PressureSteps = 0; PressureReason = ""; StoodDown = false; Sleeping = false; HiddenSleeping = false; Changed = null; captured = false;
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
            liveEnv = HardwareProfiler.InitialEnv;
            hasLiveEnv = true;
            int initSteps = Math.Max(0, (int)HardwareProfiler.BaseDetected - (int)HardwareProfiler.Detected);
            advisor.Seed(initSteps, initSteps > 0 ? HardwareProfiler.Reason : "");
            PressureSteps = advisor.PressureSteps;
            PressureReason = advisor.ActiveReason;
            SettingsService.Changed += OnSettingsDomains;
            SceneManager.sceneLoaded += OnScene;
            Apply();
        }

        void OnDestroy()
        {
            SettingsService.Changed -= OnSettingsDomains;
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

        /// <summary>Settings changed: acts only when its own domains did (the tier and its overrides; Reduced Motion gates the
        /// heat shimmer). A volume, the interface size, the hour or a key binding never re-resolves the tier, resets the
        /// watchdog or touches a render target (4 Dec 2026).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d)
        {
            if ((d & (Ochrebound.Core.Settings.SettingsDomain.Graphics | Ochrebound.Core.Settings.SettingsDomain.Accessibility)) == 0) return;
            SettingsApplies++;
            Apply();
            if ((d & Ochrebound.Core.Settings.SettingsDomain.Graphics) != 0) TextureBudget.Apply(ActiveTier, "the picture was changed");
        }
        /// <summary>How many settings changes re-resolved the picture (the tests read it: a volume or the hour never does).</summary>
        public static int SettingsApplies { get; private set; }

        /// <summary>Re-resolve and apply now (Options call it through SettingsService.Changed; immediate, no reload).</summary>
        public void Apply()
        {
            if (StoodDown) return;
            var c = Choices();
            int effectiveSteps = Math.Max(WatchdogSteps, PressureSteps);
            ActiveTier = TierResolver.ActiveTier(c.Preset, HardwareProfiler.BaseDetected, effectiveSteps);
            Current = TierResolver.Resolve(ActiveTier, c);
            var u = Urp;
            if (u != null) u.renderScale = Current.RenderScale;
            CinemaPrint.Mode = Current.Print;
            GiantActor.CullOffscreen = Current.CullOffscreenVideo;
            ApplyShaderBudgets();
            ApplyFrameRate();
            ApplyDpr();
            ApplyMsaa();
            ApplyScene();
            budgetNow = Budget(Current.FpsCap);
            upBudgetNow = c.Preset == QualityPreset.Auto && WatchdogSteps > 0 && PressureSteps < WatchdogSteps && ActiveTier < HardwareProfiler.BaseDetected
                ? Budget(TierResolver.Resolve(ActiveTier + 1, c).FpsCap) : 0f;
            dog.Reset();
            Changed?.Invoke();
        }

        /// <summary>QA only (12 Dec 2026): ?ochre-msaa=1, 2 or 4 draws the chosen tier's picture with that many MSAA samples,
        /// so what the samples cost can be measured against the same picture. The page strips every ochre-* switch from a
        /// visitor's address, so no player can reach it.</summary>
        static int QaMsaa => int.TryParse(LaunchArgs.Value("ochre-msaa"), out int n) && (n == 1 || n == 2 || n == 4) ? n : 0;

        static readonly int ReliefScaleId = Shader.PropertyToID("_OchreReliefScale"), HeatScaleId = Shader.PropertyToID("_OchreHeatScale"),
            DelitId = Shader.PropertyToID("_OchreDelit");

        /// <summary>Gate shader-local architectural relief and Forge/Oven heat shimmer by tier (0 on Eco / Reduced Motion).</summary>
        void ApplyShaderBudgets()
        {
            float relief = StoodDown ? 1f : ActiveTier switch
            {
                QualityTier.Eco => 0f,
                QualityTier.LaptopCool => 0.65f,
                QualityTier.Balanced => 0.85f,
                _ => 1f,
            };
            bool reduced = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            float heat = (!StoodDown && (ActiveTier == QualityTier.Eco || reduced)) ? 0f : 1f;
            Shader.SetGlobalFloat(ReliefScaleId, relief);
            Shader.SetGlobalFloat(HeatScaleId, heat);
            // the night's delit (WorldLit: the painting's own afternoon sun taken out of its walls under the moon) costs one
            // more read of each plate texel at night, so it follows the relief's tiers
            Shader.SetGlobalFloat(DelitId, relief);
        }

        /// <summary>Re-apply scene budgets (called when AmbientDirector initializes after scene load).</summary>
        public static void RefreshScene() { if (Instance != null) Instance.ApplyScene(); }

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
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include))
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
            int cap = HiddenSleeping ? HiddenSleepFps : Sleeping ? SleepFps : Current.FpsCap;
            float hz = HardwareProfiler.DisplayHz;
#if UNITY_WEBGL && !UNITY_EDITOR
            int n = cap <= 0 ? 1 : HardwareClassifier.SwapInterval(hz, cap);
            if (HiddenSleeping) n = Mathf.Clamp(Mathf.RoundToInt(hz / HiddenSleepFps), 10, 30);
            else if (Sleeping) n = Mathf.Max(1, Mathf.RoundToInt(hz / SleepFps));
            // Boot applies the title preset before the browser has a main loop. Commit the
            // most recent request on the next running frame, then keep the usual watchdog.
            if (n != lastInterval) { lastInterval = n; intervalReassert = 1f; }
#else
            if (cap <= 0) { QualitySettings.vSyncCount = 1; Application.targetFrameRate = -1; return; }
            int n = HardwareClassifier.SwapInterval(hz, cap);
            float rate = hz / n;
            if (!Sleeping && !HiddenSleeping && n <= 4 && Mathf.Abs(rate - cap) <= cap * 0.2f * (1f + HardwareClassifier.HzSlack)) { QualitySettings.vSyncCount = n; Application.targetFrameRate = -1; }
            else { QualitySettings.vSyncCount = 0; Application.targetFrameRate = cap; }
            lastInterval = n;
#endif
        }

        /// <summary>The canvas's backing pixels per screen pixel, as the page last set them (1 off the web).</summary>
        float canvasScale = 1f;
        /// <summary>The same, for the systems that size their own targets by the screen (OchreShadowSystem): 2 when a chosen
        /// Painterly High draws the web canvas at twice the screen's pixels, 1 everywhere else.</summary>
        public static float CanvasScale { get; private set; } = 1f;
        int lastMsaa = -1;

        /// <summary>The tier's MSAA, or none where the canvas is rendered at twice the screen's pixels or more
        /// (TierResolver.MsaaUnder); a QA ?ochre-msaa wins. Never above the pipeline asset's authored MSAA.</summary>
        void ApplyMsaa()
        {
            var u = Urp; if (u == null) return;
            int msaa = Mathf.Min(QaMsaa > 0 ? QaMsaa : TierResolver.MsaaUnder(Current.Msaa, canvasScale), authoredMsaa);
            if (u.msaaSampleCount != msaa) u.msaaSampleCount = msaa;
            if (msaa != lastMsaa)
            {
                lastMsaa = msaa;
                if (msaa < Current.Msaa && QaMsaa == 0) Debug.Log($"[Ochrebound] MSAA off: the canvas is drawn at {canvasScale:0.0}x the screen's pixels");
            }
        }

        void ApplyDpr(bool force = false)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            float d = Current.MaxDevicePixelRatio, ss = Current.SupersampleWidth;
            if (force || Mathf.Abs(d - lastDpr) > 0.001f || Mathf.Abs(ss - lastSupersample) > 0.5f)
            {
                lastDpr = d; lastSupersample = ss;
                try { OchreSetMaxDpr(d, ss); canvasScale = OchreCanvasScale(); CanvasScale = canvasScale; } catch (Exception e) { Ochrebound.Core.Diag.Fallback("web canvas pixel ratio", e); }
            }
#endif
        }

        /// <summary>A tier's real paced frame budget (s): accounts for whole-refresh swap pacing so 45 fps on a 60 Hz display
        /// (SwapInterval = 2 -> 30 fps) is judged against 33.3 ms rather than falsely demoting Laptop Cool to Eco.</summary>
        static float Budget(int cap)
        {
            float hz = HardwareProfiler.DisplayHz;
            float safeHz = hz > 1f ? hz : 60f;
#if UNITY_WEBGL && !UNITY_EDITOR
            int n = cap <= 0 ? 1 : HardwareClassifier.SwapInterval(safeHz, cap);
            return n / safeHz;
#else
            if (cap > 0)
            {
                int n = HardwareClassifier.SwapInterval(safeHz, cap);
                float rate = safeHz / n;
                if (n <= 4 && Mathf.Abs(rate - cap) <= cap * 0.2f * (1f + HardwareClassifier.HzSlack)) return n / safeHz;
                return 1f / cap;
            }
            return 1f / Mathf.Clamp(safeHz, 30f, 60f);
#endif
        }

        /// <summary>The last frame's real work (s): the larger of the main thread's work (without the wait for present), the
        /// render thread and the GPU, from the engine's frame timings. Negative where they are not measured (the web, a
        /// driver without GPU timings): the watchdog then never steps up.</summary>
        static float WorkTime()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return -1f;
#else
            if (!FrameTimingManager.IsFeatureEnabled()) return -1f;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) < 1) return -1f;
            var f = timings[0];
            double main = f.cpuMainThreadFrameTime - f.cpuMainThreadPresentWaitTime;
            double w = Math.Max(main, Math.Max(f.cpuRenderThreadFrameTime, f.gpuFrameTime));
            return f.gpuFrameTime > 0 && w > 0 ? (float)(w / 1000.0) : -1f;      // no GPU time: not a full measure
#endif
        }

        void OnApplicationFocus(bool focus) { appFocused = focus; }

        /// <summary>Web: the page's Options ledger changed (SendMessage "Ochrebound Governor" PageOptions json).</summary>
        public void PageOptions(string json) => WebOptions.FromPage(json, false);
        /// <summary>Web: the page's ledger is showing a change that is not saved yet (applied, never written).</summary>
        public void PagePreview(string json) => WebOptions.FromPage(json, true);
        /// <summary>Web: the page's film plays over the street (1) or has ended (0): the street rests at SleepFps meanwhile, so
        /// an engine started behind the film never competes with it for the graphics card (4 Dec 2026).</summary>
        public void PageBackdrop(string on) { backdrop = on == "1"; }
        bool backdrop;
        /// <summary>Web: window blurred or tab hidden (clear held input state immediately so keys never stick).</summary>
        public void PageBlur(string _)
        {
            Ochrebound.Game.InputGuard.TriggerFocusReset("page blur");
            Ochrebound.Game.Menu.MenuRoot.Instance?.CancelRebindListen();
        }
        /// <summary>Web: browser DPR or display zoom changed (re-apply canvas DPR ceiling).</summary>
        public void PageDpr(string _) { ApplyDpr(force: true); ApplyMsaa(); }
        /// <summary>Web: display refresh rate re-measured (e.g. window moved across monitors).</summary>
        public void PageDisplayHz(string hzText)
        {
            if (float.TryParse(hzText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float measured))
            {
                HardwareProfiler.SetDisplayHz(measured);
                ApplyFrameRate();
                budgetNow = Budget(Current.FpsCap);
            }
        }
        /// <summary>Web: live browser contention / open-tab / battery / heap / context-recovery telemetry pushed from webgl_living.html.</summary>
        public void PagePressure(string json)
        {
            if (StoodDown || string.IsNullOrEmpty(json)) return;
            try
            {
                var m = JsonUtility.FromJson<WebPressureMsg>(json);
                if (m == null) return;
                liveEnv = new EnvSnapshot
                {
                    BatteryKnown = m.batteryKnown, OnBattery = m.onBattery, LowBattery = m.lowBattery,
                    SameOriginTabs = Math.Max(1, m.tabs), PressureLevel = Math.Max(0, Math.Min(3, m.pressure)),
                    MemoryPressure = m.memPressure, ContextLostBefore = m.ctxLost,
                    NoBptc = HardwareProfiler.Profile.NoBptc, SmallMaxTex = HardwareProfiler.Profile.SmallMaxTex,
                };
                hasLiveEnv = true;
            }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("web pressure telemetry", e); }
        }

        void Update()
        {
            if (StoodDown) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { pageActive = OchrePageActive() != 0; } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page focus", e); pageActive = true; }
            try { pageHidden = OchrePageHidden() != 0; } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page visibility", e); pageHidden = false; }
            bool sleep = !pageActive || backdrop;
            bool hiddenSleep = pageHidden;
            intervalReassert += Time.unscaledDeltaTime;
            if (intervalReassert >= 1f && lastInterval > 0 && Time.frameCount > 1)
            {
                intervalReassert = 0f;
                try { OchreSetFrameInterval(lastInterval); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("web frame interval", e); }
            }
#elif UNITY_EDITOR
            bool sleep = false;                                   // the editor's Game view loses focus to every inspector click
            bool hiddenSleep = false;
#else
            bool sleep = !appFocused;
            bool hiddenSleep = false;
            desktopPollTimer += Time.unscaledDeltaTime;
            if (desktopPollTimer >= 5f)
            {
                desktopPollTimer = 0f;
                var bat = SystemInfo.batteryStatus;
                float lvl = SystemInfo.batteryLevel;
                liveEnv.BatteryKnown = bat != BatteryStatus.Unknown;
                liveEnv.OnBattery = bat == BatteryStatus.Discharging;
                liveEnv.LowBattery = liveEnv.OnBattery && lvl >= 0f && lvl <= 0.25f;
                hasLiveEnv = true;
            }
#endif
            if (sleep != Sleeping || hiddenSleep != HiddenSleeping)
            {
                Sleeping = sleep;
                HiddenSleeping = hiddenSleep;
                ApplyFrameRate();
                Debug.Log(hiddenSleep ? $"[Ochrebound] tab hidden: {HiddenSleepFps} fps deep rest until visible"
                    : sleep && backdrop ? $"[Ochrebound] behind the page's film: {SleepFps} fps until it ends"
                    : sleep ? $"[Ochrebound] out of focus: {SleepFps} fps until you come back"
                    : "[Ochrebound] back in focus: " + HardwareClassifier.Label(ActiveTier));
                dog.Reset();
                advisor.ResetHolds();
            }
            if (Sleeping || HiddenSleeping || Time.timeScale == 0f) { dog.Reset(); return; }
            if ((QualityPreset)SettingsService.Current.Quality != QualityPreset.Auto) return;

            float udt = Time.unscaledDeltaTime;
            // Proactive browser / system contention & battery adaptation (runs before frames stall, and recovers smoothly when load clears)
            if (hasLiveEnv)
            {
                bool frameHealthy = dog.SlowFraction < 0.01f;
                // late frames: half the watchdog's own step-down share over its full window (the load signals then
                // corroborate it, so the advisor may act before the watchdog's 5 %; never on the game's own load hitches)
                bool framesSuffering = dog.WindowFull && dog.SlowFraction > FrameWatchdog.SlowShare * 0.5f;
                if (advisor.Step(udt, HardwareProfiler.BaseDetected, liveEnv, frameHealthy, framesSuffering))
                {
                    int prev = PressureSteps;
                    PressureSteps = advisor.PressureSteps;
                    PressureReason = advisor.ActiveReason;
                    Debug.Log(PressureSteps > prev
                        ? $"[Ochrebound] system contention advisor: stepping down ({PressureReason}) -> {HardwareClassifier.Label(TierResolver.ActiveTier(QualityPreset.Auto, HardwareProfiler.BaseDetected, Math.Max(WatchdogSteps, PressureSteps)))}"
                        : $"[Ochrebound] system contention advisor: load eased, stepping back up -> {HardwareClassifier.Label(TierResolver.ActiveTier(QualityPreset.Auto, HardwareProfiler.BaseDetected, Math.Max(WatchdogSteps, PressureSteps)))} (step-up {advisor.Ups} of {PressureAdvisor.MaxUps})");
                    Apply();
                    return;
                }
            }

            if (ActiveTier == QualityTier.Eco && WatchdogSteps == 0) return;      // nothing lower, nothing to give back
            var v = dog.Step(udt, budgetNow, upBudgetNow, upBudgetNow > 0f ? WorkTime() : -1f);
            if (v == WatchdogVerdict.StepDown && ActiveTier > QualityTier.Eco)
            {
                WatchdogSteps = Math.Max(WatchdogSteps, PressureSteps) + 1;
                Debug.Log($"[Ochrebound] frame-rate watchdog: over {FrameWatchdog.SlowShare:P0} of the frames slower than {budgetNow * FrameWatchdog.SlowFactor * 1000f:0} ms for {FrameWatchdog.Window} s, stepping down from {HardwareClassifier.Label(ActiveTier)}{(dog.UpLocked ? " (no more steps up this session)" : "")}");
                Apply();
            }
            else if (v == WatchdogVerdict.StepUp && WatchdogSteps > 0)
            {
                WatchdogSteps--;
                Debug.Log($"[Ochrebound] frame-rate watchdog: {FrameWatchdog.UpHold} s with the work under {FrameWatchdog.UpHeadroom:P0} of the richer tier's budget, stepping back up from {HardwareClassifier.Label(ActiveTier)} (step-up {dog.Ups} of {FrameWatchdog.MaxUps})");
                Apply();
            }
        }
    }
}
