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
    }
}
