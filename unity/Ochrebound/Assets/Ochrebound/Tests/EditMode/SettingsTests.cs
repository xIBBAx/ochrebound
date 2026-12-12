using NUnit.Framework;
using Ochrebound.Core.Settings;

namespace Ochrebound.Tests
{
    public class SettingsTests
    {
        [Test]
        public void SettingsSurviveARoundTrip()
        {
            var s = new GameSettings { ReducedMotion = true, SoundCaptions = true, CaptionScale = 1.5f, Master = 0.7f, Ambience = 0.3f, World = 0.9f,
                                       Interface = 0.2f, Fullscreen = false, Width = 1600, Height = 900, Bindings = "{\"bindings\":[{\"path\":\"<Keyboard>/k\"}]}" };
            var back = GameSettings.Parse(s.Serialize());
            Assert.That(back.Serialize(), Is.EqualTo(s.Serialize()));
            Assert.That(back.Bindings, Is.EqualTo(s.Bindings), "binding overrides kept exactly (stored base64, so no '=' or newline can break the file)");
        }

        [Test]
        public void ABrokenSettingsFileFallsBackPerValue()
        {
            var s = GameSettings.Parse("reduced_motion=maybe\ncaption_scale=9\nmaster=-3\nambience=NaN\nresolution=12x\nbindings=%%%\nnonsense\n=1\nunknown=4");
            Assert.That(s.ReducedMotion, Is.False);
            Assert.That(s.CaptionScale, Is.EqualTo(2f), "clamped to 200 %");
            Assert.That(s.Master, Is.EqualTo(0f));
            Assert.That(s.Ambience, Is.EqualTo(1f).Or.EqualTo(0.8f));
            Assert.That(s.Width, Is.EqualTo(0)); Assert.That(s.Bindings, Is.EqualTo(""));
            Assert.That(GameSettings.Parse(null).Serialize(), Is.EqualTo(new GameSettings().Serialize()));
        }

        [Test]
        public void MenuStepsStayInRange()
        {
            Assert.That(GameSettings.StepVolume(0.95f, 1), Is.EqualTo(1f));
            Assert.That(GameSettings.StepVolume(0.05f, -1), Is.EqualTo(0f));
            Assert.That(GameSettings.StepVolume(0.5f, 1), Is.EqualTo(0.6f).Within(1e-6));
            Assert.That(GameSettings.Step(GameSettings.CaptionScales, 2f, 1), Is.EqualTo(2f));
            Assert.That(GameSettings.Step(GameSettings.CaptionScales, 1.24f, 1), Is.EqualTo(1.5f));
        }
    
        [Test]
        public void SoundtrackAndGpuSurviveARoundTripAndClamp()
        {
            var s = new GameSettings { Soundtrack = GameSettings.SoundtrackLoFi, Gpu = "NVIDIA GeForce GTX 1660 Ti" };
            var back = GameSettings.Parse(s.Serialize());
            Assert.That(back.Soundtrack, Is.EqualTo(GameSettings.SoundtrackLoFi));
            Assert.That(back.Gpu, Is.EqualTo("NVIDIA GeForce GTX 1660 Ti"));
            Assert.That(GameSettings.Parse("soundtrack=7").Soundtrack, Is.EqualTo(GameSettings.SoundtrackOriginal), "unknown soundtrack -> Original Score");
            Assert.That(GameSettings.Parse("soundtrack=2").Soundtrack, Is.EqualTo(GameSettings.SoundtrackOff));
            StringAssert.StartsWith("schema_version=2\n", s.Serialize(), "the version line comes first");
        }

        [Test]
        public void TheShakeSurvivesARoundTripClampsAndDefaultsToFull()
        {
            Assert.That(new GameSettings().Shake, Is.EqualTo(GameSettings.ShakeFull), "as authored until a player chooses");
            var s = new GameSettings { Shake = GameSettings.ShakeSoft };
            Assert.That(GameSettings.Parse(s.Serialize()).Shake, Is.EqualTo(GameSettings.ShakeSoft));
            Assert.That(GameSettings.Parse("shake=0").Shake, Is.EqualTo(GameSettings.ShakeOff));
            Assert.That(GameSettings.Parse("shake=9").Shake, Is.EqualTo(GameSettings.ShakeFull), "an unknown value: Full");
            Assert.That(GameSettings.Parse("reduced_motion=1").Shake, Is.EqualTo(GameSettings.ShakeFull), "an older file: Full");
            Assert.That(GameSettings.ShakeShare(GameSettings.ShakeOff), Is.EqualTo(0f));
            Assert.That(GameSettings.ShakeShare(GameSettings.ShakeSoft), Is.EqualTo(0.5f));
            Assert.That(GameSettings.ShakeShare(GameSettings.ShakeFull), Is.EqualTo(1f));
        }

        [Test]
        public void LoadFreshUnreadableAndNewerVersionsGiveTheDefaults()
        {
            var a = GameSettings.Load(null, "GPU A", out var oa);
            Assert.That(oa, Is.EqualTo(GameSettings.LoadOutcome.Fresh)); Assert.That(a.Gpu, Is.EqualTo("GPU A"));
            var b = GameSettings.Load("\u0000\u0001garbage%%%\n===\nnot a setting", "GPU A", out var ob);
            Assert.That(ob, Is.EqualTo(GameSettings.LoadOutcome.ResetUnreadable));
            Assert.That(b.Serialize(), Is.EqualTo(new GameSettings { Gpu = "GPU A" }.Serialize()));
            var c = GameSettings.Load("schema_version=99\nquality=0\nmaster=0.1", "GPU A", out var oc);
            Assert.That(oc, Is.EqualTo(GameSettings.LoadOutcome.ResetNewerVersion));
            Assert.That(c.Quality, Is.EqualTo(-1)); Assert.That(c.Master, Is.EqualTo(1f));
            GameSettings.Load("schema_version=banana\nquality=0", "GPU A", out var od);
            Assert.That(od, Is.EqualTo(GameSettings.LoadOutcome.ResetUnreadable));
        }

        [Test]
        public void LoadMigratesTheOldLayoutKeepingItsValues()
        {
            var s = GameSettings.Load("quality=1\nfps_cap=30\nmaster=0.4\nui_scale=1.15", "GPU A", out var o);
            Assert.That(o, Is.EqualTo(GameSettings.LoadOutcome.Migrated));
            Assert.That(s.Quality, Is.EqualTo(1)); Assert.That(s.FpsCap, Is.EqualTo(30)); Assert.That(s.Master, Is.EqualTo(0.4f).Within(1e-6));
            Assert.That(s.Soundtrack, Is.EqualTo(GameSettings.SoundtrackOriginal)); Assert.That(s.Gpu, Is.EqualTo("GPU A"));
        }

        [Test]
        public void ANewGraphicsCardResetsOnlyThePerformanceChoices()
        {
            var old = new GameSettings { Gpu = "Intel(R) UHD Graphics 620", Quality = 0, FpsCap = 30, RenderScale = 0.6f, Print = 2, Motion = 0, CoolLaptop = true,
                                         Master = 0.3f, UiScale = 1.3f, Soundtrack = GameSettings.SoundtrackOff, ReducedMotion = true };
            var s = GameSettings.Load(old.Serialize(), "NVIDIA GeForce RTX 4080", out var o);
            Assert.That(o, Is.EqualTo(GameSettings.LoadOutcome.ResetPerformanceNewGpu));
            Assert.That(s.Quality, Is.EqualTo(-1)); Assert.That(s.FpsCap, Is.EqualTo(-1)); Assert.That(s.RenderScale, Is.EqualTo(0f));
            Assert.That(s.Print, Is.EqualTo(-1)); Assert.That(s.Motion, Is.EqualTo(-1)); Assert.That(s.CoolLaptop, Is.False);
            Assert.That(s.Master, Is.EqualTo(0.3f).Within(1e-6)); Assert.That(s.UiScale, Is.EqualTo(1.3f).Within(1e-6));
            Assert.That(s.Soundtrack, Is.EqualTo(GameSettings.SoundtrackOff)); Assert.That(s.ReducedMotion, Is.True);
            Assert.That(s.Gpu, Is.EqualTo("NVIDIA GeForce RTX 4080"));
            var same = GameSettings.Load(old.Serialize(), "Intel(R) UHD Graphics 620", out var o2);
            Assert.That(o2, Is.EqualTo(GameSettings.LoadOutcome.Loaded)); Assert.That(same.Quality, Is.EqualTo(0));
        }
    }
}
