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
    }
}
