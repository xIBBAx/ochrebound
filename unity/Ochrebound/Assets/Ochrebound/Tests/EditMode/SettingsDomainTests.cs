using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Core.Settings;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The settings' domains (4 Dec 2026, owner: "changing ONE option must never break ANY unrelated subsystem"): every field
    /// of GameSettings belongs to exactly one domain, a change is reported as exactly the domains it touched, and a field
    /// added later without a domain fails here before it can be applied with a blanket.
    /// </summary>
    public class SettingsDomainTests
    {
        static readonly Dictionary<string, (Action<GameSettings> Change, SettingsDomain Domain)> Fields = new Dictionary<string, (Action<GameSettings>, SettingsDomain)>
        {
            ["ReducedMotion"] = (s => s.ReducedMotion = !s.ReducedMotion, SettingsDomain.Accessibility),
            ["Shake"] = (s => s.Shake = GameSettings.ShakeSoft, SettingsDomain.Accessibility),
            ["SoundCaptions"] = (s => s.SoundCaptions = !s.SoundCaptions, SettingsDomain.Accessibility),
            ["CaptionScale"] = (s => s.CaptionScale = 1.5f, SettingsDomain.Accessibility),
            ["Master"] = (s => s.Master = 0.4f, SettingsDomain.Audio),
            ["Ambience"] = (s => s.Ambience = 0.3f, SettingsDomain.Audio),
            ["World"] = (s => s.World = 0.2f, SettingsDomain.Audio),
            ["Interface"] = (s => s.Interface = 0.1f, SettingsDomain.Audio),
            ["Soundtrack"] = (s => s.Soundtrack = GameSettings.SoundtrackOff, SettingsDomain.Audio),
            ["MusicOff"] = (s => s.MusicOff = true, SettingsDomain.Audio),
            ["EffectsOff"] = (s => s.EffectsOff = true, SettingsDomain.Audio),
            ["Fullscreen"] = (s => s.Fullscreen = !s.Fullscreen, SettingsDomain.Display),
            ["Width"] = (s => s.Width = 1280, SettingsDomain.Display),
            ["Height"] = (s => s.Height = 720, SettingsDomain.Display),
            ["Bindings"] = (s => s.Bindings = "{\"bindings\":[]}", SettingsDomain.Controls),
            ["Quality"] = (s => s.Quality = 0, SettingsDomain.Graphics),
            ["FpsCap"] = (s => s.FpsCap = 30, SettingsDomain.Graphics),
            ["RenderScale"] = (s => s.RenderScale = 0.75f, SettingsDomain.Graphics),
            ["Print"] = (s => s.Print = 2, SettingsDomain.Graphics),
            ["Motion"] = (s => s.Motion = 0, SettingsDomain.Graphics),
            ["CoolLaptop"] = (s => s.CoolLaptop = !s.CoolLaptop, SettingsDomain.Graphics),
            ["Gpu"] = (s => s.Gpu = "another card", SettingsDomain.Graphics),
            ["UiScale"] = (s => s.UiScale = 1.3f, SettingsDomain.Hud),
            ["SunHour"] = (s => s.SunHour = GameSettings.SunDusk, SettingsDomain.World),
            ["WindMood"] = (s => s.WindMood = GameSettings.WindGusts, SettingsDomain.World),
            ["HourFromClock"] = (s => s.HourFromClock = !s.HourFromClock, SettingsDomain.World),
        };

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void IndependentAudioChoicesSurviveSerialization(bool music, bool effects)
        {
            var original = new GameSettings { MusicOff = !music, EffectsOff = !effects, Soundtrack = GameSettings.SoundtrackLoFi };
            var restored = GameSettings.Parse(original.Serialize());
            Assert.That(restored.MusicEnabled, Is.EqualTo(music));
            Assert.That(!restored.EffectsOff, Is.EqualTo(effects));
            restored.ToggleMusic();
            Assert.That(restored.MusicEnabled, Is.EqualTo(!music));
            Assert.That(!restored.EffectsOff, Is.EqualTo(effects));
            Assert.That(restored.Soundtrack, Is.EqualTo(GameSettings.SoundtrackLoFi));
        }

        [Test]
        public void LegacySoundtrackOffKeepsMusicMutedWithEffectsEnabled()
        {
            var restored = GameSettings.Parse("soundtrack=2\n");
            Assert.That(restored.MusicEnabled, Is.False);
            Assert.That(restored.EffectsOff, Is.False);
            restored.ToggleMusic();
            Assert.That(restored.MusicEnabled, Is.True);
        }

        [Test]
        public void EveryFieldBelongsToADomain()
        {
            foreach (var f in typeof(GameSettings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                Assert.That(Fields.ContainsKey(f.Name), Is.True, $"GameSettings.{f.Name} has no domain here, so none in GameSettings.DiffFrom");
        }

        [Test]
        public void EachFieldChangesExactlyItsOwnDomain()
        {
            foreach (var kv in Fields)
            {
                var a = new GameSettings(); var b = new GameSettings();
                kv.Value.Change(b);
                Assert.That(b.DiffFrom(a), Is.EqualTo(kv.Value.Domain), kv.Key);
                Assert.That(a.DiffFrom(b), Is.EqualTo(kv.Value.Domain), kv.Key + " (the other way)");
                Assert.That(a.SameAs(b), Is.False, kv.Key + ": SameAs sees the change DiffFrom reports");
            }
        }

        [Test]
        public void NothingChangedIsNoDomainAndNothingAppliedYetIsAll()
        {
            var a = new GameSettings();
            Assert.That(a.DiffFrom(a.Clamped()), Is.EqualTo(SettingsDomain.None));
            Assert.That(a.DiffFrom(null), Is.EqualTo(SettingsDomain.All));
        }

        [Test]
        public void SeveralDomainsAtOnceAreAllReportedAndNoOther()
        {
            var b = new GameSettings { Master = 0.5f, Quality = 3, UiScale = 1.15f };
            Assert.That(b.DiffFrom(new GameSettings()), Is.EqualTo(SettingsDomain.Audio | SettingsDomain.Graphics | SettingsDomain.Hud));
        }
    }
}
