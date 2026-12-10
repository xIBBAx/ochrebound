using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Core.Settings;
using Ochrebound.Core.Soundtrack;
using Ochrebound.Game;
using Ochrebound.Game.Audio;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Soundtrack;
using Ochrebound.Game.Story;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The Sound Folio (10 Dec 2026), opened from the title of the live street (HeroFrame_OldQuarter) with simulated keys and
    /// a simulated pad: every piece and the machine that plays it, the transport, the poster, and the way back, with the
    /// title's music where it was left and no key of the folio's still listening.
    /// Run: tests-run PlayMode, testClass Ochrebound.Tests.SoundFolioTests.
    /// </summary>
    public class SoundFolioTests : InputTestFixture
    {
        const string StreetPath = "Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity";
        static readonly string[] Prefs = { "ochre.folio.volume", "ochre.folio.mute", "ochre.folio.mode" };
        Keyboard kb; Gamepad pad;
        string savedSettings; bool hadSettings; string settingsFile; bool hadSettingsFile;
        readonly Dictionary<string, object> prefs = new Dictionary<string, object>();

        public override void Setup()
        {
            base.Setup();
            kb = InputSystem.AddDevice<Keyboard>(); pad = InputSystem.AddDevice<Gamepad>();
            GameControls.Fresh();
            Time.captureDeltaTime = 1f / 60f;
            hadSettings = PlayerPrefs.HasKey("ochre.settings"); savedSettings = PlayerPrefs.GetString("ochre.settings", "");
            hadSettingsFile = File.Exists(SettingsService.FilePath); settingsFile = hadSettingsFile ? File.ReadAllText(SettingsService.FilePath) : null;
            SettingsService.Preview(s => { s.SunHour = GameSettings.SunAfternoon; s.HourFromClock = false; s.ReducedMotion = false; s.Soundtrack = GameSettings.SoundtrackOriginal; });
            prefs.Clear();
            foreach (var k in Prefs) if (PlayerPrefs.HasKey(k)) prefs[k] = k.EndsWith("volume") ? (object)PlayerPrefs.GetFloat(k) : PlayerPrefs.GetInt(k);
            foreach (var k in Prefs) PlayerPrefs.DeleteKey(k);
            StoryService.Sandboxed();
        }

        public override void TearDown()
        {
            if (MenuRoot.Instance != null) Object.DestroyImmediate(MenuRoot.Instance.gameObject);
            StoryService.Sandboxed();
            Time.captureDeltaTime = 0f; Time.timeScale = 1f; AudioListener.pause = false;
            foreach (var k in Prefs)
            {
                PlayerPrefs.DeleteKey(k);
                if (prefs.TryGetValue(k, out var v)) { if (v is float f) PlayerPrefs.SetFloat(k, f); else PlayerPrefs.SetInt(k, (int)v); }
            }
            if (hadSettings) PlayerPrefs.SetString("ochre.settings", savedSettings); else PlayerPrefs.DeleteKey("ochre.settings");
            if (hadSettingsFile) File.WriteAllText(SettingsService.FilePath, settingsFile); else if (File.Exists(SettingsService.FilePath)) File.Delete(SettingsService.FilePath);
            PlayerPrefs.Save(); SettingsService.Load(); SettingsService.Apply();
            base.TearDown();
        }

        // ---------------------------------------------------------------- helpers

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        /// <summary>Until it is so, or too much real time has gone by: the recordings play by the real clock, whatever the
        /// frames do.</summary>
        static IEnumerator Until(System.Func<bool> so, float real, string what)
        {
            float from = Time.realtimeSinceStartup;
            while (!so() && Time.realtimeSinceStartup - from < real) yield return null;
            Assert.That(so(), Is.True, what + $" (waited {real} s)");
        }

        static IEnumerator Real(float s) { float from = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - from < s) yield return null; }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl key)
        {
            Press(key, queueEventOnly: true); yield return null; yield return null;
            Release(key, queueEventOnly: true); yield return null;
        }

        static IEnumerator Title()
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(StreetPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(MenuRoot.StreetScene);
#endif
            yield return null; yield return null;
            yield return Frames(90);
            typeof(MenuRoot).GetMethod("Boot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            Assert.That(MenuRoot.Instance, Is.Not.Null, "the menu boots over the street");
            yield return Frames(30);
        }

        static SoundFolio Folio => MenuRoot.Folio;
        static AudioSource MenuMusic => (AudioSource)typeof(MenuRoot).GetField("menuMusic", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(MenuRoot.Instance);

        IEnumerator OpenFromTheTitle()
        {
            yield return Title();
            yield return Tap(kb.downArrowKey);                          // from WANDER down to SOUNDTRACK
            yield return Tap(kb.enterKey);
            Assert.That(MenuRoot.FolioOpen, Is.True, "SOUNDTRACK opens the Sound Folio");
            yield return Until(() => Folio.Alpha > 0.99f, 4f, "the folio is all there");
        }

        static bool SoundingIs(SoundtrackTrack t) => Folio.Sounding != null && Folio.Sounding.isPlaying && Folio.Sounding.clip != null && Folio.Sounding.clip.name == Path.GetFileName(ScoreRecordings.ResourcePath(t.Id));

        // ---------------------------------------------------------------- the tests

        [UnityTest]
        public IEnumerator EveryPieceComesUpOnItsOwnMachine()
        {
            yield return OpenFromTheTitle();
            Assert.That(MenuRoot.Blocking, Is.True, "the street holds still behind it");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            var machines = new HashSet<FolioMechanism>(); var pieces = new HashSet<string>();
            for (int i = 1; i < SoundtrackCatalog.Shelf.Count; i++)
            {
                var t = SoundtrackCatalog.Shelf[i];
                Assert.That(Folio.Transport.Chosen, Is.EqualTo(i), t.Catalog + " is in hand");
                Assert.That(Folio.Stage.Kind, Is.EqualTo(t.Mechanism.Kind), t.Catalog + "'s own machine is on the stage");
                Assert.That(Folio.Jacket.Showing, Is.SameAs(t), t.Catalog + "'s jacket");
                yield return Until(() => SoundingIs(t), 6f, t.Title + " plays");
                yield return Until(() => Folio.Transport.Position > 0.15f, 4f, t.Title + " moves along");
                yield return Until(() => Mathf.Abs(Folio.Stage.Speed) > 0f, 4f, t.Mechanism.Name + " turns");
                machines.Add(Folio.Stage.Kind); pieces.Add(Folio.Sounding.clip.name);
                yield return Tap(kb.rightArrowKey);
            }
            Assert.That(pieces.Count, Is.EqualTo(SoundtrackCatalog.Tracks.Count), "every recording is its own");
            Assert.That(Folio.Transport.Chosen, Is.EqualTo(1), "after the last comes the first, past the bound folio");
            yield return Tap(kb.homeKey);
            Assert.That(Folio.Transport.Chosen, Is.EqualTo(0), "Home takes up the bound folio");
            Assert.That(Folio.Stage.Kind, Is.EqualTo(SoundtrackCatalog.Master.Mechanism.Kind));
            machines.Add(Folio.Stage.Kind);
            Assert.That(machines.Count, Is.EqualTo(SoundtrackCatalog.Shelf.Count), "no two machines are the same");
            yield return Tap(kb.qKey);
            Assert.That(Folio.Transport.Chosen, Is.EqualTo(0), "the bound folio stays in hand while its pieces change");
            Assert.That(Folio.Transport.Sounding, Is.EqualTo(SoundtrackCatalog.Shelf.Count - 1));
            yield return Until(() => Folio.Jacket.Live > 0.9f, 12f, "its jacket comes alive");
        }

        [UnityTest]
        public IEnumerator TheTransportPlaysPausesScrubsAndShowsThePoster()
        {
            yield return OpenFromTheTitle();
            var t = SoundtrackCatalog.Shelf[1];
            yield return Until(() => SoundingIs(t), 6f, "the first piece plays");
            yield return Until(() => Folio.Transport.Position > 0.5f, 5f, "it moves along");

            yield return Tap(kb.spaceKey);
            Assert.That(Folio.Transport.Playing, Is.False, "Space pauses");
            yield return Until(() => !Folio.Sounding.isPlaying, 3f, "the recording stops");
            float at = Folio.Transport.Position; yield return Real(0.4f);
            Assert.That(Folio.Transport.Position, Is.EqualTo(at).Within(0.01f), "and holds its place");
            yield return Tap(kb.spaceKey);
            Assert.That(Folio.Transport.Playing, Is.True, "Space plays");
            yield return Until(() => Folio.Sounding.isPlaying && Folio.Transport.Position > at + 0.2f, 4f, "from where it was");
            Assert.That(Folio.Transport.Position, Is.LessThan(at + 4f), "not from anywhere else");

            at = Folio.Transport.Position;
            yield return Tap(kb.dKey);
            Assert.That(Folio.Transport.Position, Is.EqualTo(at + 10f).Within(1.5f), "D goes ten seconds on");
            yield return Tap(kb.aKey);
            Assert.That(Folio.Transport.Position, Is.EqualTo(at).Within(2f), "A comes ten seconds back");
            Folio.SeekTo(90f); yield return Until(() => Folio.Sounding.isPlaying && Folio.Sounding.time > 89f, 4f, "a scrub moves the recording");
            Assert.That(Folio.Sounding.time, Is.LessThan(96f));
            Folio.SeekTo(99999f); yield return null;
            Assert.That(Folio.Transport.Position, Is.LessThan(Folio.Transport.Length), "a scrub past the end stays inside");
            Folio.SeekTo(5f); yield return Frames(3);

            var first = Folio.Transport.Repeat;
            yield return Tap(kb.rKey); var second = Folio.Transport.Repeat;
            yield return Tap(kb.rKey); var third = Folio.Transport.Repeat;
            yield return Tap(kb.rKey);
            Assert.That(new HashSet<FolioTransport.Mode> { first, second, third }.Count, Is.EqualTo(3), "R goes through all three");
            Assert.That(Folio.Transport.Repeat, Is.EqualTo(first), "and round");

            yield return Tap(kb.mKey);
            Assert.That(Folio.Muted, Is.True); yield return Until(() => Folio.Sounding.volume < 0.001f, 2f, "M is silence");
            yield return Tap(kb.mKey); yield return Until(() => Folio.Sounding.volume > 0.1f, 2f, "and back");
            float v = Folio.Volume; yield return Tap(kb.downArrowKey); Assert.That(Folio.Volume, Is.EqualTo(v - 0.1f).Within(0.011f), "Down is quieter");
            yield return Tap(kb.upArrowKey); Assert.That(Folio.Volume, Is.EqualTo(v).Within(0.011f), "Up is louder");

            float small = Folio.Jacket.Rt.rect.width;
            yield return Tap(kb.fKey); yield return Until(() => Folio.Jacket.Rt.rect.width > small * 1.6f, 3f, "F brings the jacket forward");
            Assert.That(Folio.PosterUp, Is.True);
            yield return Tap(kb.escapeKey); yield return Frames(3);
            Assert.That(Folio.PosterUp, Is.False, "Esc puts the poster back");
            Assert.That(MenuRoot.FolioOpen, Is.True, "and only the poster");
            yield return Until(() => Folio.Jacket.Rt.rect.width < small * 1.01f, 3f, "the jacket goes back");

            // the pad
            yield return Tap(pad.buttonSouth); Assert.That(Folio.Transport.Playing, Is.False, "South pauses");
            yield return Tap(pad.buttonSouth); Assert.That(Folio.Transport.Playing, Is.True, "South plays");
            yield return Tap(pad.rightShoulder); Assert.That(Folio.Transport.Chosen, Is.EqualTo(2), "RB is the next");
            yield return Tap(pad.leftShoulder); Assert.That(Folio.Transport.Chosen, Is.EqualTo(1), "LB is the one before");
            yield return Tap(pad.buttonNorth); Assert.That(Folio.PosterUp, Is.True, "North is the poster");
            yield return Tap(pad.buttonEast); Assert.That(Folio.PosterUp, Is.False, "East puts it back");
            yield return Tap(pad.buttonEast); yield return Frames(3);
            Assert.That(MenuRoot.FolioOpen, Is.False, "East shuts the folio");
        }

        [UnityTest]
        public IEnumerator ShuttingItGivesTheTitleItsMusicBackAndLeavesNothingListening()
        {
            yield return Title();
            var theme = MenuMusic; Assert.That(theme, Is.Not.Null, "the title has its theme");
            yield return Until(() => theme.isPlaying && theme.volume > 0.3f && theme.time > 1.5f, 10f, "the title's theme is up");
            yield return Tap(kb.downArrowKey); yield return Tap(kb.enterKey);
            Assert.That(MenuRoot.FolioOpen, Is.True);
            yield return Until(() => !theme.isPlaying, 4f, "the title's theme stands aside");
            float left = theme.time; float full = 0f;
            yield return Until(() => Folio.Sounding != null && Folio.Sounding.isPlaying && Folio.Sounding.volume > 0.2f, 6f, "the folio plays");
            yield return Real(1.5f);
            Assert.That(theme.isPlaying, Is.False, "the two are never heard together");
            Assert.That(theme.time, Is.EqualTo(left).Within(0.05f), "and the theme keeps its place");

            yield return Tap(kb.escapeKey); yield return Frames(3);
            Assert.That(MenuRoot.FolioOpen, Is.False, "Esc shuts the folio");
            Assert.That(MenuRoot.Blocking, Is.True, "onto the title, not into the street");
            yield return Until(() => { full = Mathf.Max(full, theme.volume); return theme.isPlaying && theme.volume > 0.3f; }, 5f, "the title's theme comes back");
            Assert.That(theme.time, Is.InRange(left - 0.1f, left + 6f), "from where it was");
            yield return Until(() => Folio.Sounding == null && Folio.Art.Held == 0, 4f, "the recording and the pictures go back");

            // its keys are not listening any more
            int chosen = Folio.Transport.Chosen; float volume = Folio.Volume; bool muted = Folio.Muted; var mode = Folio.Transport.Repeat;
            foreach (var k in new[] { kb.rightArrowKey, kb.eKey, kb.mKey, kb.rKey, kb.fKey }) yield return Tap(k);
            yield return Tap(pad.rightShoulder); yield return Tap(pad.buttonNorth);
            Assert.That(Folio.Transport.Chosen, Is.EqualTo(chosen)); Assert.That(Folio.Volume, Is.EqualTo(volume)); Assert.That(Folio.Muted, Is.EqualTo(muted)); Assert.That(Folio.Transport.Repeat, Is.EqualTo(mode));
            Assert.That(Folio.PosterUp, Is.False); Assert.That(Folio.Transport.Playing, Is.False); Assert.That(MenuRoot.FolioOpen, Is.False); Assert.That(Folio.Sounding, Is.Null);
            if (StreetMusic.Instance != null) Assert.That(StreetMusic.Instance.Floor.Asks & ScoreFloor.Ask.Folio, Is.EqualTo(ScoreFloor.Ask.None), "the street's music is not still being held");

            // and it opens again, on the same jacket
            yield return Tap(kb.enterKey); yield return Until(() => MenuRoot.FolioOpen, 2f, "SOUNDTRACK opens it again");
            yield return Until(() => Folio.Sounding != null && Folio.Sounding.isPlaying, 6f, "and it plays");
            Assert.That(Folio.Transport.Chosen, Is.EqualTo(chosen));
        }

        [UnityTest]
        public IEnumerator TheWebPagesSoundtrackOpensItOverTheHeldStreet()
        {
            yield return Title();
            MenuRoot.Instance.PageMode("soundtrack");
            Assert.That(MenuRoot.FolioOpen, Is.True, "the page's word opens the folio");
            Assert.That(Time.timeScale, Is.EqualTo(0f), "over a street that holds still");
            yield return Until(() => Folio.Sounding != null && Folio.Sounding.isPlaying, 6f, "it plays");
            yield return Until(() => Folio.Alpha > 0.99f, 4f, "it is all there");
            yield return Tap(kb.escapeKey); yield return Frames(5);
            Assert.That(MenuRoot.FolioOpen, Is.False); Assert.That(MenuRoot.Blocking, Is.True, "back to the page's own title, the street still held");
            MenuRoot.Instance.PageMode("wander");
            yield return Until(() => !MenuRoot.Blocking, 6f, "and WANDER leads into the street");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return Until(() => StreetMusic.Instance != null && StreetMusic.Instance.ThemeVolume > 0.1f, 8f, "with its music");
        }
    }
}
