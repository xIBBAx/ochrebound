using System.Collections;
using System.Linq;
using NUnit.Framework;
using Ochrebound.Game;
using Ochrebound.Game.Cinema;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ochrebound.Tests
{
    /// <summary>
    /// What a player does, in the real scenes, with simulated devices (the Input System's own test fixture: real key and
    /// touch events, not method calls), at a fixed 1/60 s step. Nothing is recorded; the player's save is never written
    /// (only previews and settings, and the settings are restored after each test).
    /// </summary>
    public class PlayerFacingTests : InputTestFixture
    {
        Keyboard kb; string savedSettings; bool hadSettings; int savedRm, savedSc, savedPrologue;

        public override void Setup()
        {
            base.Setup();
            kb = InputSystem.AddDevice<Keyboard>();
            GameControls.Fresh();          // a map on this test's keyboard: Ensure() kept the last test's, so E went nowhere after another test
            Time.captureDeltaTime = 1f / 60f;
            hadSettings = PlayerPrefs.HasKey("ochre.settings"); savedSettings = PlayerPrefs.GetString("ochre.settings", "");
            savedRm = PlayerPrefs.GetInt("ochre.reduced_motion", 0); savedSc = PlayerPrefs.GetInt("ochre.sound_captions", 0);
            PlayerPrefs.SetInt("ochre.opening", 0);
            savedPrologue = PlayerPrefs.GetInt("ochre.prologue_seen", 0);
            PlayerPrefs.SetInt("ochre.prologue_seen", 1);          // these tests start after the first run's prologue
        }

        public override void TearDown()
        {
            Time.captureDeltaTime = 0f; Time.timeScale = 1f; AudioListener.pause = false;
            if (hadSettings) PlayerPrefs.SetString("ochre.settings", savedSettings); else PlayerPrefs.DeleteKey("ochre.settings");
            PlayerPrefs.SetInt("ochre.reduced_motion", savedRm); PlayerPrefs.SetInt("ochre.sound_captions", savedSc);
            PlayerPrefs.Save(); SettingsService.Load(); SettingsService.Apply();
            PlayerPrefs.DeleteKey("ochre.opening");
            PlayerPrefs.SetInt("ochre.prologue_seen", savedPrologue);
            base.TearDown();
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl key)
        {
            Press(key, queueEventOnly: true); yield return null; yield return null;
            Release(key, queueEventOnly: true); yield return null;
        }

        static IEnumerator Load(string scene) { SceneManager.LoadScene(scene); yield return null; yield return null; }

        [UnityTest]
        public IEnumerator TitleThenChoiceThenTheMargin()
        {
            PlayerPrefs.DeleteKey("ochre.branch_seen_ishia"); PlayerPrefs.DeleteKey("ochre.branch_seen_kai");
            yield return Load("CharacterSelect");
            yield return Tap(kb.spaceKey);                        // any key leaves the title
            yield return Frames(70);
            yield return Tap(kb.enterKey);                        // set off with the focused character
            bool sawMorning = false;                              // the chosen one's own film plays first (skippable)
            yield return UntilMargin(v => sawMorning |= v);
            Assert.That(sawMorning, Is.True, "choosing plays the chosen one's morning before the town");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("SunlitMargin"));
            yield return Frames(3);
            var dir = Object.FindAnyObjectByType<CinematicDirector>();
            Assert.That(dir != null && dir.Playing, Is.True, "arriving from the choice plays The Unchecked Page");
        }

        /// <summary>Wait for the town, holding Esc through any film on the way (reports whether one played).</summary>
        IEnumerator UntilMargin(System.Action<bool> sawFilm)
        {
            for (int i = 0; i < 900 && SceneManager.GetActiveScene().name != "SunlitMargin"; i++)
            {
                if (Ochrebound.Game.Cinema.FilmPlayer.Playing)
                {
                    sawFilm(true);
                    Press(kb.escapeKey, queueEventOnly: true); yield return Frames(75); Release(kb.escapeKey, queueEventOnly: true);
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator FirstRunTitleThenPrologueThenTheChoice()
        {
            PlayerPrefs.SetInt("ochre.prologue_seen", 0);
            yield return Load("CharacterSelect");
            var select = Object.FindAnyObjectByType<CharacterSelect>();
            Assert.That(select.Prologue, Is.Not.Null, "the title scene carries the prologue");
            yield return Tap(kb.spaceKey);                        // the title's first key
            yield return Frames(3);
            bool Opening() => Ochrebound.Game.Cinema.FilmPlayer.Playing || CinematicDirector.AnyPlaying;
            Assert.That(Opening(), Is.True, "the first run's first key plays the opening (the film; the painted prologue if it cannot)");
            yield return Frames(120);                             // two seconds in: still playing, nothing chosen
            Assert.That(Opening(), Is.True);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("CharacterSelect"));
            Press(kb.escapeKey, queueEventOnly: true);            // hold to skip
            for (int i = 0; i < 180 && Opening(); i++) yield return null;
            Release(kb.escapeKey, queueEventOnly: true);
            Assert.That(Opening(), Is.False, "holding Esc skips it");
            yield return Tap(kb.enterKey);                        // inside the quarantine: must not set off
            yield return Frames(10);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("CharacterSelect"), "the skip key does not also choose");
            Assert.That(PlayerPrefs.GetInt("ochre.prologue_seen", 0), Is.EqualTo(1), "the prologue is remembered as seen");
            yield return Frames(70);
            yield return Tap(kb.enterKey);                        // now the choice
            yield return UntilMargin(_ => { });
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("SunlitMargin"), "then the choice leads into the town");
        }

        [UnityTest]
        public IEnumerator PauseStopsTheWorldAndSettingsTakeEffect()
        {
            yield return Load("SunlitMargin");
            yield return Frames(5);
            yield return Tap(kb.escapeKey);
            Assert.That(PauseMenu.AnyOpen, Is.True); Assert.That(Time.timeScale, Is.EqualTo(0f)); Assert.That(PlayerInput2D.Blocked, Is.True);
            yield return Tap(kb.downArrowKey);                    // Settings
            yield return Tap(kb.enterKey);
            bool before = SettingsService.Current.ReducedMotion;
            yield return Tap(kb.rightArrowKey);                   // Reduced motion
            Assert.That(SettingsService.Current.ReducedMotion, Is.EqualTo(!before));
            Assert.That(PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 1, Is.EqualTo(!before), "the opening and the title read the same setting");
            yield return Tap(kb.escapeKey);                       // back to the main page
            yield return Tap(kb.escapeKey);                       // close
            Assert.That(PauseMenu.AnyOpen, Is.False); Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return Frames(15);
            Assert.That(PlayerInput2D.Blocked, Is.False, "controls return after the menu");
        }

        [UnityTest]
        public IEnumerator RecollectionsPlayAFilmAndComeBackToTheList()
        {
            yield return Load("SunlitMargin");                    // the prologue counts as seen (SetUp), so the row is there
            yield return Frames(5);
            yield return Tap(kb.escapeKey);
            var menu = Object.FindAnyObjectByType<PauseMenu>();
            Assert.That(PauseMenu.AnyOpen, Is.True);
            for (int i = 0; i < 3; i++) yield return Tap(kb.downArrowKey);   // Resume, Settings, Controls, Recollections
            yield return Tap(kb.enterKey);
            Assert.That(menu.CurrentPage, Is.EqualTo(PauseMenu.Page.Recollections));
            Assert.That(menu.TitleText, Is.EqualTo("Recollections"), "the page carries its own name");
            yield return Tap(kb.enterKey);                        // the first row: the opening
            yield return Frames(3);
            Assert.That(FilmPlayer.Playing, Is.True, "choosing a recollection plays it");
            Assert.That(PauseMenu.AnyOpen, Is.False, "the menu steps aside for the film");
            Assert.That(PlayerInput2D.Blocked, Is.True);
            var film = Object.FindAnyObjectByType<FilmPlayer>();
            film.TestSkip = true; yield return Frames(3); film.TestSkip = true;
            for (int i = 0; i < 30 && FilmPlayer.Playing; i++) yield return null;
            Assert.That(FilmPlayer.Playing, Is.False, "a recollection can be skipped like any film");
            Assert.That(PauseMenu.AnyOpen, Is.True, "after the film, the list again");
            Assert.That(menu.CurrentPage, Is.EqualTo(PauseMenu.Page.Recollections));
            Assert.That(Time.timeScale, Is.EqualTo(0f), "the world is still paused under the menu");
            yield return Tap(kb.escapeKey);                       // back to the main page
            yield return Tap(kb.escapeKey);                       // close
            Assert.That(PauseMenu.AnyOpen, Is.False); Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return Frames(15);
            Assert.That(PlayerInput2D.Blocked, Is.False, "controls return after the menu");
        }

        [UnityTest]
        public IEnumerator APlaceCardTeachesItsNameWhereThePlaceBegins()
        {
            yield return Load("SunlitMargin");
            var body = Object.FindAnyObjectByType<PlatformerController>();
            body.Teleport(new Vector2(12.2f, 0.4f));
            var cards = Object.FindAnyObjectByType<PlaceCards>();
            var card = cards.Cards.First(c => c.Id == "dar_at_tibaa");
            bool seen = false;
            for (int i = 0; i < 180 && !seen; i++) { yield return null; seen = card.Root.gameObject.activeSelf; }
            Assert.That(seen, Is.True, "Dār aṭ-Ṭibāʿa's card shows by the press");
        }

        [UnityTest]
        public IEnumerator TheNoticeBoardSaysTheStampAloud()
        {
            yield return Load("SunlitMargin");
            var body = Object.FindAnyObjectByType<PlatformerController>();
            body.Teleport(new Vector2(9.0f, 0.4f));
            yield return Frames(30);
            yield return Tap(kb.eKey);
            yield return Frames(5);
            var ip = Object.FindObjectsByType<InspectPoint>(FindObjectsSortMode.None).First(p => p.Id == "notice_board");
            string who = ProgressService.Instance.State.Character;
            Assert.That(StoryLane.Instance, Is.Not.Null, "lines are read in the story lane");
            Assert.That(ip.Reading, Is.True, "the notice board's line is the one on screen");
            Assert.That(StoryLane.Instance.Line.text, Is.EqualTo(InspectPoint.LineFor("notice_board", who)));
            StringAssert.Contains("UNCHECKED", StoryLane.Instance.Line.text);
        }

        [UnityTest]
        public IEnumerator TheDyerOpensTheAtelierAndTryingOnRedyesThePlayer()
        {
            yield return Load("SunlitMargin");
            var body = Object.FindAnyObjectByType<PlatformerController>();
            body.Teleport(new Vector2(6.3f, 0.4f));
            yield return Frames(30);
            yield return Tap(kb.eKey);
            yield return Frames(3);
            var at = Object.FindObjectsByType<Atelier>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(a => a.gameObject.scene == SceneManager.GetActiveScene());
            Assert.That(at.IsOpen, Is.True, "the dyer's stall opens the Atelier");
            yield return Tap(kb.downArrowKey);                    // the next row: a dye that is not the original
            yield return Frames(3);
            var dye = body.GetComponentInChildren<DyeApplier>();
            Assert.That(dye.Preview.Count, Is.GreaterThan(0), "trying on is live");
            var mpb = new MaterialPropertyBlock(); dye.GetComponent<SpriteRenderer>().GetPropertyBlock(mpb);
            Assert.That(mpb.GetVector("_DyeClass").x + mpb.GetVector("_DyeClass").y, Is.GreaterThan(0f), "the shader is told which class to dye");
            yield return Tap(kb.escapeKey);
            Assert.That(at.IsOpen, Is.False); Assert.That(dye.Preview.Count, Is.EqualTo(0), "closing takes the try-on off");
        }

        [UnityTest]
        public IEnumerator TheDevHookShowsStageOneArtInEverySlot()
        {
            yield return Load("SunlitMargin");
            string log = DevWorldStage.Apply(1);                  // editor and development builds only
            yield return null;
            var slots = Object.FindObjectsByType<WorldSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(slots.Length, Is.EqualTo(4));
            foreach (var s in slots)
            {
                var v = s.Variants.Find(x => x.Name == s.Showing);
                Assert.That(v != null && v.Root != null && v.Root.activeSelf && v.Root.GetComponentsInChildren<SpriteRenderer>().Length > 0, Is.True, $"{s.Id} shows {s.Showing} with art");
            }
            StringAssert.DoesNotContain("no art", log);
            Assert.That(DevWorldStage.LastReport.PlayerChanges, Is.Empty, "players still see Stage 0");
        }

        [UnityTest]
        public IEnumerator TouchTabsWalkTheCharacter()
        {
            var ts = InputSystem.AddDevice<Touchscreen>();
            yield return Load("SunlitMargin");
            yield return Frames(5);
            var tc = Object.FindAnyObjectByType<TouchControls>();
            var body = Object.FindAnyObjectByType<PlatformerController>();
            var cam = Camera.main;
            Vector2 at = cam.WorldToScreenPoint(tc.Right.Tab.transform.position);
            float x0 = body.Position.x;
            BeginTouch(1, at, queueEventOnly: true);
            for (int i = 0; i < 40; i++) { MoveTouch(1, at, queueEventOnly: true); yield return null; }
            EndTouch(1, at, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(TouchInput.Active, Is.True, "a touch shows the touch controls");
            Assert.That(body.Position.x - x0, Is.GreaterThan(0.3f), "holding the right tab walks right");
        }
    }
}
