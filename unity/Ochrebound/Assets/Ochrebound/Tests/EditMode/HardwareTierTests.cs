using NUnit.Framework;
using Ochrebound.Core.Performance;

namespace Ochrebound.Tests
{
    /// <summary>The hardware profiler's tier rules (owner, 28 Nov 2026), on mocked machines; the per-tier settings; the
    /// even-pacing frame interval; and the frame-rate watchdog that steps a struggling machine down.</summary>
    public class HardwareTierTests
    {
        static HardwareProfile Desktop(string gpu, int threads, int ramGb, int vramMb, bool battery = false, bool batteryKnown = false) =>
            new HardwareProfile { IsWeb = false, GpuName = gpu, LogicalCores = threads, SystemMemoryMB = ramGb * 1024, GraphicsMemoryMB = vramMb,
                                  BatteryKnown = batteryKnown, OnBattery = battery, WebGpuTier = -1 };

        static HardwareProfile Web(string gpu, int threads, int deviceMemoryGb, int detectTier, float dpr = 1f) =>
            new HardwareProfile { IsWeb = true, GpuName = gpu, LogicalCores = threads, SystemMemoryMB = deviceMemoryGb * 1024, WebGpuTier = detectTier, DevicePixelRatio = dpr };

        /// <summary>12 Dec 2026: MSAA comes off only where the canvas is drawn at twice the screen's pixels or more (a chosen
        /// Painterly High in a window up to 1920 wide); a wide window, a Retina or 4K screen and every other tier keep theirs.</summary>
        [Test]
        public void ASupersampledCanvasDrawsWithoutMsaaAndNothingElseLosesIt()
        {
            int high = HardwareClassifier.Settings(QualityTier.PainterlyHigh).Msaa;
            Assert.That(high, Is.EqualTo(4), "Painterly High is authored with 4x MSAA");
            Assert.That(TierResolver.MsaaUnder(high, 2f), Is.EqualTo(1), "2x the screen's pixels: four samples under every pixel already");
            Assert.That(TierResolver.MsaaUnder(high, 2.5f), Is.EqualTo(1));
            Assert.That(TierResolver.MsaaUnder(high, 1.5f), Is.EqualTo(4), "a 2560 wide window is drawn at 1.5x: MSAA stays");
            Assert.That(TierResolver.MsaaUnder(high, 1.333f), Is.EqualTo(4), "a Retina screen keeps its MSAA");
            Assert.That(TierResolver.MsaaUnder(high, 1f), Is.EqualTo(4), "no supersample: the tier's own MSAA");
            Assert.That(TierResolver.MsaaUnder(HardwareClassifier.Settings(QualityTier.Balanced).Msaa, 1f), Is.EqualTo(2), "Balanced keeps its 2x");
            Assert.That(TierResolver.MsaaUnder(1, 2f), Is.EqualTo(1));
        }

        [Test]
        public void AFourCoreIntelUhdLaptopOnBatteryRunsEco()
        {
            var p = Desktop("Intel(R) UHD Graphics 620", 4, 8, 128, battery: true, batteryKnown: true);
            Assert.That(HardwareClassifier.Classify(p), Is.EqualTo(QualityTier.Eco));
        }

        [Test]
        public void AnIntelLaptopWithRoomRunsLaptopCoolAndIsCappedThereOnBattery()
        {
            var plugged = Desktop("Intel(R) Iris(R) Xe Graphics", 8, 16, 128, battery: false, batteryKnown: true);
            Assert.That(HardwareClassifier.Classify(plugged), Is.EqualTo(QualityTier.LaptopCool));
            var rtxOnBattery = Desktop("NVIDIA GeForce RTX 4060 Laptop GPU", 16, 32, 8192, battery: true, batteryKnown: true);
            Assert.That(HardwareClassifier.Classify(rtxOnBattery), Is.EqualTo(QualityTier.LaptopCool));
        }

        [Test]
        public void SoftwareRenderersRunEcoEverywhere()
        {
            Assert.That(HardwareClassifier.Classify(Web("ANGLE (Google, Vulkan 1.3.0 (SwiftShader Device (Subzero) (0x0000C0DE)), SwiftShader driver)", 16, 8, 3)), Is.EqualTo(QualityTier.Eco));
            Assert.That(HardwareClassifier.Classify(Desktop("llvmpipe (LLVM 15.0.7, 256 bits)", 16, 32, 0)), Is.EqualTo(QualityTier.Eco));
            Assert.That(HardwareClassifier.Classify(Desktop("Microsoft Basic Render Driver", 8, 16, 0)), Is.EqualTo(QualityTier.Eco));
        }

        [Test]
        public void ADedicatedRtxDesktopRunsPainterlyHigh()
        {
            Assert.That(HardwareClassifier.Classify(Desktop("NVIDIA GeForce RTX 4070", 16, 32, 12282)), Is.EqualTo(QualityTier.PainterlyHigh));
            // the owner's laptop (GTX 1660 Ti, 6 GB, 12 threads, 15.8 GB) plugged in
            Assert.That(HardwareClassifier.Classify(Desktop("NVIDIA GeForce GTX 1660 Ti", 12, 16, 5980, battery: false, batteryKnown: true)), Is.EqualTo(QualityTier.PainterlyHigh));
        }

        [Test]
        public void SmallOrModestDedicatedCardsLandBelowTheTop()
        {
            Assert.That(HardwareClassifier.Classify(Desktop("NVIDIA GeForce GTX 1050", 4, 8, 2048)), Is.EqualTo(QualityTier.LaptopCool));
            Assert.That(HardwareClassifier.Classify(Desktop("AMD Radeon RX 580", 6, 16, 8192)), Is.EqualTo(QualityTier.Balanced));
        }

        [Test]
        public void TheBrowsersBenchmarkTierCapsTheWebResult()
        {
            Assert.That(HardwareClassifier.Classify(Web("ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 Direct3D11 vs_5_0 ps_5_0, D3D11)", 16, 8, 3)), Is.EqualTo(QualityTier.PainterlyHigh));
            Assert.That(HardwareClassifier.Classify(Web("ANGLE (NVIDIA, NVIDIA GeForce RTX 3080 Direct3D11 vs_5_0 ps_5_0, D3D11)", 16, 8, 1)), Is.EqualTo(QualityTier.LaptopCool));
            Assert.That(HardwareClassifier.Classify(Web("ANGLE (Intel, Intel(R) UHD Graphics 620 Direct3D11 vs_5_0 ps_5_0, D3D11)", 4, 8, 1)), Is.EqualTo(QualityTier.Eco));
            // masked renderer (Firefox/Safari "WebKit WebGL"): decided by threads and memory
            Assert.That(HardwareClassifier.Classify(Web("WebKit WebGL", 8, 8, -1)), Is.EqualTo(QualityTier.Balanced));
            Assert.That(HardwareClassifier.Classify(Web("WebKit WebGL", 4, 4, -1)), Is.EqualTo(QualityTier.LaptopCool));
        }

        [Test]
        public void EveryTierCapsTheFrameRateAndScalesTheWorkDown()
        {
            int lastFps = int.MaxValue; float lastScale = 2f;
            foreach (var t in new[] { QualityTier.PainterlyHigh, QualityTier.Balanced, QualityTier.LaptopCool, QualityTier.Eco })
            {
                var s = HardwareClassifier.Settings(t);
                Assert.That(s.FpsCap, Is.InRange(30, 60), t.ToString());
                Assert.That(s.FpsCap, Is.LessThanOrEqualTo(lastFps)); Assert.That(s.RenderScale, Is.LessThanOrEqualTo(lastScale));
                lastFps = s.FpsCap; lastScale = s.RenderScale;
            }
            var eco = HardwareClassifier.Settings(QualityTier.Eco);
            Assert.That(eco.FpsCap, Is.EqualTo(30)); Assert.That(eco.RenderScale, Is.EqualTo(0.65f)); Assert.That(eco.Print, Is.EqualTo(PrintMode.Off));
            Assert.That(eco.Msaa, Is.EqualTo(1)); Assert.That(eco.MaxDevicePixelRatio, Is.EqualTo(1f));
            var cool = HardwareClassifier.Settings(QualityTier.LaptopCool);
            Assert.That(cool.FpsCap, Is.EqualTo(45)); Assert.That(cool.RenderScale, Is.EqualTo(0.80f)); Assert.That(cool.Print, Is.EqualTo(PrintMode.StillGrain));
            Assert.That(cool.MaxDevicePixelRatio, Is.EqualTo(1.25f));
            Assert.That(HardwareClassifier.Settings(QualityTier.Balanced).RenderScale, Is.EqualTo(0.90f));
            Assert.That(HardwareClassifier.Settings(QualityTier.PainterlyHigh).RenderScale, Is.EqualTo(1f));
        }

        [Test]
        public void TheFrameIntervalKeepsPacingEvenAndNeverFarOverTheCap()
        {
            Assert.That(HardwareClassifier.SwapInterval(60f, 60), Is.EqualTo(1));
            Assert.That(HardwareClassifier.SwapInterval(144f, 60), Is.EqualTo(2));      // 72 fps
            Assert.That(HardwareClassifier.SwapInterval(144f, 45), Is.EqualTo(3));      // 48 fps
            Assert.That(HardwareClassifier.SwapInterval(60f, 45), Is.EqualTo(2));       // 30 fps, never 60
            Assert.That(HardwareClassifier.SwapInterval(144f, 30), Is.EqualTo(4));      // 36 fps
            Assert.That(HardwareClassifier.SwapInterval(60f, 30), Is.EqualTo(2));
            Assert.That(HardwareClassifier.SwapInterval(0f, 60), Is.EqualTo(1));
            // a real panel's reported rate sits a hair over nominal (the owner's 144 Hz laptop: 580080000/4028320 Hz)
            const float real144 = 144.000477f;
            Assert.That(HardwareClassifier.SwapInterval(real144, 60), Is.EqualTo(2));   // 72 fps, not 48
            Assert.That(HardwareClassifier.SwapInterval(real144, 45), Is.EqualTo(3));   // 48 fps
            Assert.That(HardwareClassifier.SwapInterval(real144, 30), Is.EqualTo(4));   // 36 fps on vsync, not off it
            Assert.That(HardwareClassifier.SwapInterval(60.0024f, 60), Is.EqualTo(1));
            Assert.That(HardwareClassifier.SwapInterval(145f, 60), Is.EqualTo(3));      // a genuinely faster panel still never runs 72.5
            for (float hz = 50f; hz <= 240f; hz += 1f)
                foreach (int cap in new[] { 30, 45, 60 })
                    Assert.That(hz / HardwareClassifier.SwapInterval(hz, cap), Is.LessThanOrEqualTo(cap * 1.2f + 1e-3f), $"{hz} Hz at {cap}");
        }

        [Test]
        public void TheWatchdogStepsDownOnlyOnASustainedSlump()
        {
            var w = new FrameWatchdog();
            bool fired = false;
            for (int i = 0; i < 60 * 20; i++) fired |= w.Step(1f / 60f);                // 20 s at 60 fps: never
            Assert.That(fired, Is.False);
            w.Reset(); fired = false;
            for (int i = 0; i < 60 * 2; i++) fired |= w.Step(1f / 60f);
            for (int i = 0; i < 3; i++) fired |= w.Step(0.5f);                          // three long hitches: not a trend
            for (int i = 0; i < 60 * 3; i++) fired |= w.Step(1f / 60f);
            Assert.That(fired, Is.False, "a few hitches are not a slump");
            w.Reset(); int when = -1;
            for (int i = 0; i < 20 * 12; i++) if (w.Step(1f / 20f) && when < 0) when = i;   // 20 fps
            Assert.That(when, Is.GreaterThanOrEqualTo(0), "a sustained 20 fps must step down");
            Assert.That(when * (1f / 20f), Is.GreaterThanOrEqualTo(FrameWatchdog.Settle - 0.1f), "not before the settle time");
        }
    
        [Test]
        public void AutoFollowsTheMachineAndTheWatchdogOnlyEverLowersIt()
        {
            Assert.That(TierResolver.ActiveTier(QualityPreset.Auto, QualityTier.PainterlyHigh, 0), Is.EqualTo(QualityTier.PainterlyHigh));
            Assert.That(TierResolver.ActiveTier(QualityPreset.Auto, QualityTier.PainterlyHigh, 2), Is.EqualTo(QualityTier.LaptopCool));
            Assert.That(TierResolver.ActiveTier(QualityPreset.Auto, QualityTier.LaptopCool, 5), Is.EqualTo(QualityTier.Eco), "never below Eco");
            Assert.That(TierResolver.ActiveTier(QualityPreset.Balanced, QualityTier.Eco, 3), Is.EqualTo(QualityTier.Balanced), "a fixed preset is the player's: the watchdog leaves it");
        }

        [Test]
        public void ThePlayersOwnPicksReplaceTheTiersAndUnsetOnesKeepIt()
        {
            var keep = TierResolver.Resolve(QualityTier.Balanced, PerfChoices.Default);
            var tier = HardwareClassifier.Settings(QualityTier.Balanced);
            Assert.That(keep.FpsCap, Is.EqualTo(tier.FpsCap)); Assert.That(keep.RenderScale, Is.EqualTo(tier.RenderScale));
            Assert.That(keep.Print, Is.EqualTo(tier.Print)); Assert.That(keep.Motion, Is.EqualTo(tier.Motion));
            var c = PerfChoices.Default; c.FpsCap = 30; c.RenderScale = 0.6f; c.Print = (int)PrintMode.StillGrain; c.Motion = (int)MotionDensity.Minimal;
            var s = TierResolver.Resolve(QualityTier.Balanced, c);
            Assert.That(s.FpsCap, Is.EqualTo(30)); Assert.That(s.RenderScale, Is.EqualTo(0.6f).Within(1e-6f));
            Assert.That(s.Print, Is.EqualTo(PrintMode.StillGrain)); Assert.That(s.Motion, Is.EqualTo(MotionDensity.Minimal));
            c = PerfChoices.Default; c.FpsCap = 0;
            Assert.That(TierResolver.Resolve(QualityTier.Eco, c).FpsCap, Is.EqualTo(0), "VSync is the display's own rate, never uncapped");
            c.FpsCap = 120;
            Assert.That(TierResolver.Resolve(QualityTier.Eco, c).FpsCap, Is.EqualTo(30), "a value the Options never offer is ignored");
        }

        [Test]
        public void CoolLaptopModeHoldsEveryTierCool()
        {
            var c = PerfChoices.Default; c.CoolLaptop = true; c.FpsCap = 0;
            foreach (QualityTier t in new[] { QualityTier.Eco, QualityTier.LaptopCool, QualityTier.Balanced, QualityTier.PainterlyHigh })
            {
                var s = TierResolver.Resolve(t, c);
                Assert.That(s.CoolLaptop, Is.True);
                Assert.That(s.FpsCap, Is.InRange(1, 45), $"{t}: capped at 45 or less (VSync becomes 45)");
                Assert.That(s.Msaa, Is.EqualTo(1), $"{t}: no MSAA");
                Assert.That(s.Print, Is.EqualTo(PrintMode.Off), $"{t}: the print's four passes are skipped");
                Assert.That(s.RenderScale, Is.LessThanOrEqualTo(0.8f), $"{t}: render scale");
                Assert.That(s.MaxDevicePixelRatio, Is.LessThanOrEqualTo(1.25f), $"{t}: web canvas");
                Assert.That(s.CullOffscreenVideo, Is.True, $"{t}: off-screen giants hold");
            }
            var tierCap = PerfChoices.Default; tierCap.CoolLaptop = true;
            Assert.That(TierResolver.Resolve(QualityTier.Eco, tierCap).FpsCap, Is.EqualTo(30), "Eco's own 30 stays 30");
        }
    
        [Test]
        public void IntelArcIsADedicatedCardInTheBrowserToo()
        {
            // the browser names it "Intel(R) Arc(TM) A770 Graphics": once it fell to "graphics not identified" (tools/web/tier_check.mjs)
            var p = Web("ANGLE (Intel, Intel(R) Arc(TM) A770 Graphics Direct3D11)", 16, 8, -1);
            Assert.That(HardwareClassifier.IsIntegrated(p.GpuName), Is.False);
            Assert.That(HardwareClassifier.IsKnownDedicated(p.GpuName), Is.True);
            Assert.That(HardwareClassifier.Classify(p), Is.EqualTo(QualityTier.PainterlyHigh));
        }
        // ---- the watchdog's hysteresis (owner, 28 Nov 2026: down on a sustained breach, long hold before any step up, no ping-pong)
        const float B60 = 1f / 60f, B45 = 1f / 45f;
        static WatchdogVerdict Run(FrameWatchdog w, float seconds, float dt, float budget, float upBudget, float work, out float at)
        {
            at = -1f; float t = 0f;
            for (; t < seconds; t += dt) { var v = w.Step(dt, budget, upBudget, work); if (v != WatchdogVerdict.Hold) { at = t; return v; } }
            return WatchdogVerdict.Hold;
        }

        [Test]
        public void AStutterTheMeanHidesStillStepsDownOnItsP95()
        {
            // 54 fps on average, but every 10th frame takes 45 ms: the mean (18.5 ms) is fine, the 95th percentile is not
            var w = new FrameWatchdog(); WatchdogVerdict v = WatchdogVerdict.Hold; float t = 0f;
            for (int i = 0; i < 2000 && v == WatchdogVerdict.Hold; i++) { float dt = i % 10 == 9 ? 0.045f : 0.0155f; t += dt; v = w.Step(dt, B60, 0f, -1f); }
            Assert.That(v, Is.EqualTo(WatchdogVerdict.StepDown), "10 % of frames over 1.5x the budget is a breach");
            Assert.That(t, Is.GreaterThanOrEqualTo(FrameWatchdog.Settle - 0.05f), "judged only after the settle");
            // 4 % of frames slow: under the 5 % share, never a breach
            w = new FrameWatchdog(); v = WatchdogVerdict.Hold;
            for (int i = 0; i < 60 * 60 && v == WatchdogVerdict.Hold; i++) v = w.Step(i % 25 == 24 ? 0.045f : B60, B60, 0f, -1f);
            Assert.That(v, Is.EqualTo(WatchdogVerdict.Hold), "a 96th-percentile spike is not a breach");
        }

        [Test]
        public void ItNeverStepsUpWithin25SecondsOfAChangeNorWithoutMeasuredWork()
        {
            var w = new FrameWatchdog();
            Assert.That(Run(w, 24.5f, B45, B45, B60, 0.004f, out _), Is.EqualTo(WatchdogVerdict.Hold), "no step up before 25 s, however roomy");
            w = new FrameWatchdog();
            Assert.That(Run(w, 120f, B45, B45, B60, -1f, out _), Is.EqualTo(WatchdogVerdict.Hold), "the web gives no work time: never up");
            w = new FrameWatchdog();
            Assert.That(Run(w, 120f, B45, B45, B60, 0.0125f, out _), Is.EqualTo(WatchdogVerdict.Hold), "75 % of the richer budget leaves too little in hand");
            w = new FrameWatchdog();
            Assert.That(Run(w, 120f, B45, B45, 0f, 0.002f, out _), Is.EqualTo(WatchdogVerdict.Hold), "already at the machine's own tier: nothing above");
            w = new FrameWatchdog();
            var v = Run(w, 120f, B45, B45, B60, 0.006f, out float at);
            Assert.That(v, Is.EqualTo(WatchdogVerdict.StepUp), "measured headroom for 25 s: one step back up");
            Assert.That(at, Is.InRange(FrameWatchdog.UpHold - 0.05f, FrameWatchdog.UpHold + FrameWatchdog.Settle + 1f));
        }

        [Test]
        public void ABorderlineLaptopNeverPingPongs()
        {
            // a machine that is roomy at the lower tier and slow at the richer one, for ten minutes: down, at most one up, down
            // again within a minute, then locked; never more than three changes
            var w = new FrameWatchdog(); bool high = true; int changes = 0, ups = 0;
            for (float t = 0f; t < 600f; )
            {
                float dt = high ? 0.04f : B45;                                            // 25 fps on the rich tier; easy below
                var v = w.Step(dt, high ? B60 : B45, high ? 0f : B60, high ? 0.03f : 0.005f);
                t += dt;
                if (v == WatchdogVerdict.StepDown) { high = false; changes++; }
                else if (v == WatchdogVerdict.StepUp) { high = true; changes++; ups++; }
            }
            Assert.That(changes, Is.LessThanOrEqualTo(3), "down, up once, down again: then it holds");
            Assert.That(ups, Is.LessThanOrEqualTo(1));
            Assert.That(w.UpLocked, Is.True, "a step up that could not hold locks step-ups for the session");
            Assert.That(high, Is.False, "it ends on the tier the machine can hold");
        }

        [Test]
        public void ShortHitchesNeverCostATierButASustainedSlumpDoes()
        {
            // a giant's clip starting, a collection: six frames of 120-150 ms within a second of a smooth run (2.5 % of the window)
            var w = new FrameWatchdog();
            var v = Run(w, 10f, B60, B60, 0f, -1f, out _);
            for (int i = 0; i < 6 && v == WatchdogVerdict.Hold; i++) { v = w.Step(i % 2 == 0 ? 0.12f : 0.15f, B60, 0f, -1f); if (v == WatchdogVerdict.Hold) v = Run(w, 0.05f, B60, B60, 0f, -1f, out _); }
            if (v == WatchdogVerdict.Hold) v = Run(w, 8f, B60, B60, 0f, -1f, out _);
            Assert.That(v, Is.EqualTo(WatchdogVerdict.Hold), "a handful of hitches is not a trend");
            // 2.4 s at 5 fps in the window: a real slump (8 % of the frames, half the time)
            for (int i = 0; i < 12 && v == WatchdogVerdict.Hold; i++) v = w.Step(0.2f, B60, 0f, -1f);
            if (v == WatchdogVerdict.Hold) v = Run(w, 1.5f, B60, B60, 0f, -1f, out _);
            Assert.That(v, Is.EqualTo(WatchdogVerdict.StepDown), "2.4 s at 5 fps steps down");
        }

        [Test]
        public void EachTierDrawsItsOwnShadowSet()
        {
            // owner, 29 Nov 2026: four visibly different tiers; Eco draws the merged contact ovals only (no target at all)
            var want = new[] { ShadowSet.Contact, ShadowSet.Heroes, ShadowSet.Street, ShadowSet.Painterly };
            float lastCloud = -1f;
            for (int t = 0; t < 4; t++)
            {
                var s = HardwareClassifier.Settings((QualityTier)t);
                Assert.That(s.Shadows, Is.EqualTo(want[t]), HardwareClassifier.Label((QualityTier)t));
                Assert.That(s.CloudShadow, Is.GreaterThanOrEqualTo(lastCloud), "cloud shadows never thin out as the tier rises");
                lastCloud = s.CloudShadow;
            }
            Assert.That(HardwareClassifier.Settings(QualityTier.Eco).CloudShadow, Is.EqualTo(0f), "Eco: no cloud shadows");
            Assert.That(HardwareClassifier.Settings(QualityTier.PainterlyHigh).CloudShadow, Is.EqualTo(1f));
        }

        [Test]
        public void CoolLaptopModeKeepsTheShadowsCoolToo()
        {
            var c = PerfChoices.Default; c.CoolLaptop = true;
            var s = TierResolver.Resolve(QualityTier.PainterlyHigh, c);
            Assert.That(s.Shadows, Is.EqualTo(ShadowSet.Heroes), "no blurred full-resolution coverage on a hot laptop");
            Assert.That(s.CloudShadow, Is.LessThanOrEqualTo(0.6f));
            var eco = TierResolver.Resolve(QualityTier.Eco, c);
            Assert.That(eco.Shadows, Is.EqualTo(ShadowSet.Contact), "the cap never raises a tier's set");
        }

        [Test]
        public void OpenTabsBrowserPressureMemoryAndContextRecoveryCapAutoTier()
        {
            var rtx = Web("ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", 16, 8, 3);
            Assert.That(HardwareClassifier.Classify(rtx), Is.EqualTo(QualityTier.PainterlyHigh));

            var twoTabs = rtx; twoTabs.SameOriginTabs = 2;
            Assert.That(HardwareClassifier.Classify(twoTabs), Is.EqualTo(QualityTier.LaptopCool), "2 game tabs cap at Laptop Cool");
            var threeTabs = rtx; threeTabs.SameOriginTabs = 3;
            Assert.That(HardwareClassifier.Classify(threeTabs), Is.EqualTo(QualityTier.Eco), "3+ game tabs cap at Eco");

            var fair = rtx; fair.PressureLevel = 1;
            Assert.That(HardwareClassifier.Classify(fair), Is.EqualTo(QualityTier.Balanced), "fair browser contention steps down from Painterly High");
            var serious = rtx; serious.PressureLevel = 2;
            Assert.That(HardwareClassifier.Classify(serious), Is.EqualTo(QualityTier.LaptopCool), "heavy browser load caps at Laptop Cool");
            var crit = rtx; crit.PressureLevel = 3;
            Assert.That(HardwareClassifier.Classify(crit), Is.EqualTo(QualityTier.Eco), "critical system pressure caps at Eco");

            var lowBat = rtx; lowBat.BatteryKnown = true; lowBat.OnBattery = true; lowBat.LowBattery = true;
            Assert.That(HardwareClassifier.Classify(lowBat), Is.EqualTo(QualityTier.Eco), "low battery caps at Eco");

            var mem = rtx; mem.MemoryPressure = true;
            Assert.That(HardwareClassifier.Classify(mem), Is.EqualTo(QualityTier.LaptopCool), "JS heap pressure caps at Laptop Cool");

            var lost = rtx; lost.ContextLostBefore = true;
            Assert.That(HardwareClassifier.Classify(lost), Is.EqualTo(QualityTier.LaptopCool), "recovering from WebGL context loss caps cooler");

            var noBptc = rtx; noBptc.NoBptc = true;
            Assert.That(HardwareClassifier.Classify(noBptc), Is.EqualTo(QualityTier.LaptopCool), "missing EXT_texture_compression_bptc caps Auto at Laptop Cool");

            var smallTex = rtx; smallTex.SmallMaxTex = true;
            Assert.That(HardwareClassifier.Classify(smallTex), Is.EqualTo(QualityTier.LaptopCool), "4K MAX_TEXTURE_SIZE caps Auto at Laptop Cool");

            // Firefox & Safari omit navigator.deviceMemory (SystemMemoryMB == 0): must not falsely penalize dedicated / Apple Silicon
            Assert.That(HardwareClassifier.Classify(Web("ANGLE (NVIDIA, NVIDIA GeForce RTX 4080 Direct3D11)", 16, 0, -1)), Is.EqualTo(QualityTier.PainterlyHigh), "Firefox RTX without deviceMemory stays Painterly High");
            Assert.That(HardwareClassifier.Classify(Web("Apple M3 Pro", 12, 0, -1)), Is.EqualTo(QualityTier.PainterlyHigh), "Apple M3 Pro without deviceMemory gets Painterly High");
            Assert.That(HardwareClassifier.Classify(Web("Apple GPU", 8, 0, -1)), Is.EqualTo(QualityTier.Balanced), "Safari Apple GPU (8 cores) gets Balanced");

            Assert.That(Ochrebound.Game.Performance.TextureBudget.LimitFor(QualityTier.PainterlyHigh, noBptc: true), Is.EqualTo(1), "missing BC7 forces mipmap limit 1 to neutralize 4x RGBA32 fallback");
            Assert.That(Ochrebound.Game.Performance.TextureBudget.LimitFor(QualityTier.PainterlyHigh, smallMaxTex: true), Is.EqualTo(1), "4K max texture limit forces mipmap limit 1 so 8192 planes fit");
            Assert.That(Ochrebound.Game.Performance.TextureBudget.LimitFor(QualityTier.PainterlyHigh), Is.EqualTo(0), "capable desktop keeps full mip 0 on Painterly High");
        }

        [Test]
        public void PressureAdvisorHysteresisStepsDownOnSustainedLoadAndRecoversWhenTabsClose()
        {
            var adv = new PressureAdvisor();
            var nominal = new EnvSnapshot { SameOriginTabs = 1, PressureLevel = 0 };
            var heavy = new EnvSnapshot { SameOriginTabs = 1, PressureLevel = 2 };
            var critical = new EnvSnapshot { SameOriginTabs = 1, PressureLevel = 3 };

            // Brief 2-second spike when opening a tab: must NOT react
            bool changed = false;
            for (int i = 0; i < 4; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, heavy, false, true);
            Assert.That(changed, Is.False, "a 2 s spike must not trigger a tier change");
            Assert.That(adv.PressureSteps, Is.EqualTo(0));

            // Return to nominal -> hold resets
            adv.Step(0.5f, QualityTier.PainterlyHigh, nominal, true, false);

            // Sustained heavy browser load (5 s) -> steps down 1 tier first (not instant slam)
            for (int i = 0; i < 10; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, heavy, false, true);
            Assert.That(changed, Is.True);
            Assert.That(adv.PressureSteps, Is.EqualTo(1));

            // Continued heavy load (5 s more) -> reaches full target cap (Laptop Cool = 2 steps down)
            changed = false;
            for (int i = 0; i < 10; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, heavy, false, true);
            Assert.That(changed, Is.True);
            Assert.That(adv.PressureSteps, Is.EqualTo(2));

            // User closes all heavy Chrome tabs -> returns to nominal for 19 s: must NOT recover too early
            changed = false;
            for (int i = 0; i < 38; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, nominal, true, false);
            Assert.That(changed, Is.False, "must hold full UpHold (20 s) before stepping back up");

            // Past 20 s calm -> recovers ONE tier smoothly
            for (int i = 0; i < 4; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, nominal, true, false);
            Assert.That(changed, Is.True);
            Assert.That(adv.PressureSteps, Is.EqualTo(1));
            Assert.That(adv.Ups, Is.EqualTo(1));

            // If critical load hits immediately within PingPongWindow (60 s), steps down fast AND locks further step-ups
            changed = false;
            for (int i = 0; i < 5; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, critical, false, true);
            Assert.That(changed, Is.True, "critical load steps down within 2 s");
            Assert.That(adv.PressureSteps, Is.EqualTo(3));
            Assert.That(adv.UpLocked, Is.True, "relapse within PingPongWindow locks further pressure step-ups");
        }

        [Test]
        public void LoadNeverCostsATierWhileTheGamesOwnFramesAreOnTime()
        {
            // Measured live 2 Dec 2026: the street's own load hitches read as "browser load" while a GTX 1660 Ti held a steady
            // 145 fps, and the advisor stepped it down. Load alone (frames on time) must not lower the tier, however long.
            var adv = new PressureAdvisor();
            var heavy = new EnvSnapshot { SameOriginTabs = 1, PressureLevel = 2 };
            var critical = new EnvSnapshot { SameOriginTabs = 1, PressureLevel = 3 };
            bool changed = false;
            for (int i = 0; i < 60; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, heavy, true, false);
            for (int i = 0; i < 60; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, critical, false, false);
            Assert.That(changed, Is.False, "60 s of load with the game's frames on time keeps Painterly High");
            Assert.That(adv.PressureSteps, Is.EqualTo(0));

            // policies still apply whatever the frames do: a second game tab caps at Laptop Cool
            var twoTabs = new EnvSnapshot { SameOriginTabs = 2, PressureLevel = 0 };
            for (int i = 0; i < 20; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, twoTabs, true, false);   // one step per DownHold
            Assert.That(adv.PressureSteps, Is.EqualTo(2), "two game tabs cap at Laptop Cool with clean frames");
        }

        [Test]
        public void ATierLoweredUnderLoadWaitsForTheLoadToEaseBeforeSteppingUp()
        {
            var adv = new PressureAdvisor();
            var heavy = new EnvSnapshot { SameOriginTabs = 1, PressureLevel = 2 };
            var nominal = new EnvSnapshot { SameOriginTabs = 1, PressureLevel = 0 };
            for (int i = 0; i < 10; i++) adv.Step(0.5f, QualityTier.PainterlyHigh, heavy, false, true);
            Assert.That(adv.PressureSteps, Is.EqualTo(1), "late frames under load step down");
            // the cooler tier now keeps the frames on time, but the load is still there: no dither back up
            bool changed = false;
            for (int i = 0; i < 80; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, heavy, true, false);
            Assert.That(changed, Is.False, "40 s of clean frames under the same load holds the cooler tier");
            Assert.That(adv.PressureSteps, Is.EqualTo(1));
            // the load eases: back up after the full UpHold
            for (int i = 0; i < 42; i++) changed |= adv.Step(0.5f, QualityTier.PainterlyHigh, nominal, true, false);
            Assert.That(changed, Is.True);
            Assert.That(adv.PressureSteps, Is.EqualTo(0));
        }
            /// <summary>(3 Dec 2026, owner: "when someone turns on high ... the same crisp raw shown just like Unity but on web")
        /// Painterly High is the editor's own image: full render scale, 4x MSAA, the canvas at the display's native pixels
        /// (never upscaled), and the website's quality level is the one the editor and the Windows build use.</summary>
        [Test]
        public void PainterlyHighOnTheWebIsTheEditorsOwnImage()
        {
            var chosen = PerfChoices.Default; chosen.Preset = QualityPreset.PainterlyHigh;
            var s = TierResolver.Resolve(TierResolver.ActiveTier(chosen.Preset, QualityTier.Eco, 3), chosen);
            Assert.That(s.Tier, Is.EqualTo(QualityTier.PainterlyHigh), "a chosen High is High on any machine, whatever the watchdog saw");
            Assert.That(s.RenderScale, Is.EqualTo(1f), "full resolution");
            Assert.That(s.Msaa, Is.EqualTo(4));
            Assert.That(s.MaxDevicePixelRatio, Is.GreaterThanOrEqualTo(3f), "the display's native pixels on any real display");
            Assert.That(s.SupersampleWidth, Is.EqualTo(HardwareClassifier.EditorReferenceWidth), "rendered as wide as the editor's Game view (4K), scaled down by the browser");
            var auto = TierResolver.Resolve(TierResolver.ActiveTier(QualityPreset.Auto, QualityTier.PainterlyHigh, 0), PerfChoices.Default);
            Assert.That(auto.Tier, Is.EqualTo(QualityTier.PainterlyHigh));
            Assert.That(auto.SupersampleWidth, Is.EqualTo(0), "Auto never supersamples (its watchdog would step a capable machine down instead)");
            var cool = PerfChoices.Default; cool.Preset = QualityPreset.PainterlyHigh; cool.CoolLaptop = true;
            Assert.That(TierResolver.Resolve(QualityTier.PainterlyHigh, cool).SupersampleWidth, Is.EqualTo(0), "the thermal guard never supersamples");
            var qs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            Assert.That(qs, Is.Not.Empty);
            var map = new UnityEditor.SerializedObject(qs[0]).FindProperty("m_PerPlatformDefaultQuality");
            int web = -1, win = -1;
            for (int i = 0; i < map.arraySize; i++)
            {
                var e = map.GetArrayElementAtIndex(i);
                string k = e.FindPropertyRelative("first").stringValue; int v = e.FindPropertyRelative("second").intValue;
                if (k == "WebGL") web = v; else if (k == "Standalone") win = v;
            }
            Assert.That(web, Is.GreaterThanOrEqualTo(0)); Assert.That(win, Is.GreaterThanOrEqualTo(0));
            Assert.That(web, Is.EqualTo(win), "the website's quality level is the editor's and the Windows build's (skin weights, filtering, particles)");
        }

        [Test]
        public void QualityPresetsOrderLightestToHeaviestAndSyncCoolLaptopLabel()
        {
            Assert.That(HardwareClassifier.Label((QualityTier)0), Is.EqualTo("Eco"));
            Assert.That(HardwareClassifier.Label((QualityTier)1), Is.EqualTo("Laptop Cool"));
            Assert.That(HardwareClassifier.Label((QualityTier)2), Is.EqualTo("Balanced"));
            Assert.That(HardwareClassifier.Label((QualityTier)3), Is.EqualTo("Painterly High"));
            Assert.That(TierResolver.CoolLaptopLabel(false, QualityTier.Eco), Is.EqualTo("On (from preset)"));
            Assert.That(TierResolver.CoolLaptopLabel(false, QualityTier.LaptopCool), Is.EqualTo("On (from preset)"));
            Assert.That(TierResolver.CoolLaptopLabel(false, QualityTier.Balanced), Is.EqualTo("Off"));
            Assert.That(TierResolver.CoolLaptopLabel(false, QualityTier.PainterlyHigh), Is.EqualTo("Off"));
            Assert.That(TierResolver.CoolLaptopLabel(true, QualityTier.PainterlyHigh), Is.EqualTo("On"));
            Assert.That(TierResolver.CoolLaptopLabel(true, QualityTier.LaptopCool), Is.EqualTo("On"));
        }

        [Test]
        public void MenuRecordingReusesCanonicalWebShellUrl()
        {
            string url = Ochrebound.Game.Soundtrack.ScoreRecordings.ResolveWebUrl(
                "menu",
                "https://ochrebound.ibrahimsultan.com/StreamingAssets",
                "abcd1234",
                "StreamingAssets/soundtrack/music/menu.m4a?v=18cedc622a",
                "https://ochrebound.ibrahimsultan.com/");
            Assert.That(url, Is.EqualTo("https://ochrebound.ibrahimsultan.com/StreamingAssets/soundtrack/music/menu.m4a?v=18cedc622a"));
            string other = Ochrebound.Game.Soundtrack.ScoreRecordings.ResolveWebUrl(
                "night",
                "https://ochrebound.ibrahimsultan.com/StreamingAssets",
                "abcd1234",
                "StreamingAssets/soundtrack/music/menu.m4a?v=18cedc622a",
                "https://ochrebound.ibrahimsultan.com/");
            Assert.That(other, Is.EqualTo("https://ochrebound.ibrahimsultan.com/StreamingAssets/soundtrack/music/night.m4a?v=abcd1234"));
        }
    }
}
