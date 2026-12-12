using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Core.Settings;
using Ochrebound.Core.Story;
using Ochrebound.Core.Ui;
using Ochrebound.Game;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Soundtrack;
using Ochrebound.Game.Story;
using Ochrebound.Game.World;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The pages over the live street (HeroFrame_OldQuarter), with simulated keys, pad and mouse (11 Dec 2026):
    ///  * the Options' leaf names keep the focus on RIGHT / LEFT even with the pointer resting where the new lines appear
    ///    (the fault: the line built under the pointer took the focus, and the next RIGHT changed a value);
    ///  * the backdrops close a page only for a press begun and ended outside its card, and nothing behind is touched;
    ///  * Back closes one page per press, and the focus comes back to the word that opened it;
    ///  * every Options change made during play leaves the street as it was (the children's places, the night, the frozen
    ///    clock), and the clock runs again on Resume;
    ///  * the Viewfinder's Back never opens the pause page too; a lost window lets go of every held key;
    ///  * a second street (a new run) takes the same Options without a listener left over from the first.
    /// Run: tests-run PlayMode, testClass Ochrebound.Tests.MenuLayersTests.
    /// </summary>
    public class MenuLayersTests : InputTestFixture
    {
        const string StreetPath = "Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity";
        Keyboard kb; Gamepad pad; Mouse mouse;
        string settingsFile; bool hadSettingsFile, hadSettings; string savedSettings;

        public override void Setup()
        {
            base.Setup();
            kb = InputSystem.AddDevice<Keyboard>(); pad = InputSystem.AddDevice<Gamepad>(); mouse = InputSystem.AddDevice<Mouse>();
            GameControls.Fresh();
            Time.captureDeltaTime = 1f / 60f;
            hadSettings = PlayerPrefs.HasKey("ochre.settings"); savedSettings = PlayerPrefs.GetString("ochre.settings", "");
            hadSettingsFile = File.Exists(SettingsService.FilePath); settingsFile = hadSettingsFile ? File.ReadAllText(SettingsService.FilePath) : null;
            SettingsService.Preview(s => { s.SunHour = GameSettings.SunAfternoon; s.HourFromClock = false; s.ReducedMotion = false; });
            SettingsService.Commit();
            StoryService.Sandboxed();
            WorldTime.Clear();
        }

        public override void TearDown()
        {
            if (MenuRoot.Instance != null) Object.DestroyImmediate(MenuRoot.Instance.gameObject);
            StoryService.Sandboxed();
            Time.captureDeltaTime = 0f; WorldTime.Clear(); AudioListener.pause = false;
            if (hadSettings) PlayerPrefs.SetString("ochre.settings", savedSettings); else PlayerPrefs.DeleteKey("ochre.settings");
            if (hadSettingsFile) File.WriteAllText(SettingsService.FilePath, settingsFile); else if (File.Exists(SettingsService.FilePath)) File.Delete(SettingsService.FilePath);
            PlayerPrefs.Save(); SettingsService.Load(); SettingsService.Apply();
            base.TearDown();
        }

        // ---------------------------------------------------------------- helpers

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        static IEnumerator Until(System.Func<bool> so, float real, string what)
        {
            float from = Time.realtimeSinceStartup;
            while (!so() && Time.realtimeSinceStartup - from < real) yield return null;
            Assert.That(so(), Is.True, what + $" (waited {real} s)");
        }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl key)
        {
            Press(key, queueEventOnly: true); yield return null; yield return null;
            Release(key, queueEventOnly: true); yield return null;
        }

        // The pointer is driven the way UGUI's input module drives it (raycast at the point, the top object's handlers):
        // the module itself ignores the pointer while the editor's window is not focused (a minimised or batch run), and
        // the keys must not be the only thing tested. The simulated mouse moves too, so the pages' HoverGate sees it.
        static GameObject TopAt(Vector2 screen, out RaycastResult hit)
        {
            var ped = new PointerEventData(EventSystem.current) { position = screen };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(ped, hits);
            hit = hits.Count > 0 ? hits[0] : default; return hits.Count > 0 ? hits[0].gameObject : null;
        }

        static PointerEventData Ped(Vector2 at, RaycastResult hit, PointerEventData.InputButton button = PointerEventData.InputButton.Left)
            => new PointerEventData(EventSystem.current) { position = at, pointerCurrentRaycast = hit, pointerPressRaycast = hit, button = button };

        /// <summary>The pointer arrives at a point (moved = the mouse really moved; false = a page was rebuilt or slid under a
        /// resting pointer, and the module sends its enter all the same).</summary>
        IEnumerator PointerTo(Vector2 screen, bool moved = true)
        {
            if (moved) { Move(mouse.position, screen, queueEventOnly: true); yield return null; }
            var go = TopAt(screen, out var hit);
            if (go != null)
            {
                var e = Ped(screen, hit);
                ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerEnterHandler);
                if (moved) ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerMoveHandler);
            }
            yield return null; yield return null;
        }

        /// <summary>A whole press: down at one point, up at another (a drag when they differ), with UGUI's rules: the up goes
        /// to the object that took the down, the click only when the release lands on the same click handler.</summary>
        IEnumerator PressRelease(Vector2 down, Vector2 up, PointerEventData.InputButton button = PointerEventData.InputButton.Left)
        {
            Move(mouse.position, down, queueEventOnly: true); yield return null;
            var downGo = TopAt(down, out var downHit);
            var e = Ped(down, downHit, button);
            var pressed = downGo != null ? ExecuteEvents.ExecuteHierarchy(downGo, e, ExecuteEvents.pointerDownHandler) : null;
            if (pressed == null && downGo != null) pressed = ExecuteEvents.GetEventHandler<IPointerClickHandler>(downGo);
            yield return null;
            Move(mouse.position, up, queueEventOnly: true); yield return null;
            var upGo = TopAt(up, out var upHit);
            e.position = up; e.pointerCurrentRaycast = upHit;
            if (pressed != null) ExecuteEvents.Execute(pressed, e, ExecuteEvents.pointerUpHandler);
            var clickOn = upGo != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(upGo) : null;
            if (clickOn != null && downGo != null && clickOn == ExecuteEvents.GetEventHandler<IPointerClickHandler>(downGo)) ExecuteEvents.Execute(clickOn, e, ExecuteEvents.pointerClickHandler);
            yield return null; yield return null;
        }

        static Vector2 Screen(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
        static Vector2 Corner => new Vector2(12f, 12f);                                // the backdrop, far from every card

        static IEnumerator Boot()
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

        IEnumerator TitleTo(string word)
        {
            int to = MenuRoot.TitleIndexOf(word);
            Assert.That(to, Is.GreaterThanOrEqualTo(0), word + " is on the title");
            while (MenuRoot.TitleChoice < to) yield return Tap(kb.downArrowKey);
            while (MenuRoot.TitleChoice > to) yield return Tap(kb.upArrowKey);
            yield return Tap(kb.enterKey);
        }

        /// <summary>The street in play (Wander), the menu's title gone.</summary>
        IEnumerator Playing()
        {
            yield return Boot();
            MenuRoot.Instance.PageMode("wander");
            yield return Frames(60);
            Assert.That(MenuRoot.PageName, Is.EqualTo("None"), "the street is in play");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        IEnumerator Pause()
        {
            yield return Tap(kb.escapeKey);
            yield return Until(() => MenuRoot.PageName == "Pause" && !MenuRoot.Busy, 3f, "Esc in the street pauses it");
        }

        static PlatformerController Ishia()
        {
            foreach (var pc in Object.FindObjectsByType<PlatformerController>()) if (pc.GetComponent<Companion>() == null) return pc;
            Assert.Fail("Ishia is in the street"); return null;
        }

        static OptionsLedger Options => MenuRoot.OptionsPage;

        // ---------------------------------------------------------------- the Options' leaf names (the reported fault)

        [UnityTest]
        public IEnumerator TheLeafNamesKeepTheFocusUnderARestingPointer()
        {
            yield return Boot();
            yield return TitleTo("Options");
            Assert.That(MenuRoot.PageName, Is.EqualTo("Options"));
            yield return Until(() => Options.Group.alpha > 0.99f, 3f, "the Options are up");
            // the pointer rests on the second line, where every leaf builds a line
            Vector2 rest = Screen(Options.RowRect(1));
            yield return PointerTo(rest);
            Assert.That(Options.Zone, Is.EqualTo(FocusZone.Rows)); Assert.That(Options.FocusedRow, Is.EqualTo(1), "a moving pointer takes the focus");
            yield return Tap(kb.upArrowKey); yield return Tap(kb.upArrowKey);
            Assert.That(Options.Zone, Is.EqualTo(FocusZone.Tabs), "UP from the first line goes to the leaf names");
            Assert.That(Options.Tab, Is.EqualTo(0));
            int[] right = { 1, 2, 0, 1, 2 };
            foreach (int want in right)
            {
                yield return Tap(kb.rightArrowKey);
                yield return Frames(20);                                        // the new leaf's lines drift in under the pointer
                yield return PointerTo(rest, moved: false);                     // and the module tells the line under it "enter"
                Assert.That(Options.Tab, Is.EqualTo(want), "RIGHT turns to the next leaf");
                Assert.That(Options.Zone, Is.EqualTo(FocusZone.Tabs), $"the focus stays on the names (leaf {want}), never on a line under the pointer");
            }
            foreach (int want in new[] { 1, 0, 2 })
            {
                yield return Tap(kb.leftArrowKey); yield return Frames(20); yield return PointerTo(rest, moved: false);
                Assert.That(Options.Tab, Is.EqualTo(want)); Assert.That(Options.Zone, Is.EqualTo(FocusZone.Tabs));
            }
            // Controls: Down to its first key; Left / Right have nothing to step and keep the focus
            yield return Tap(kb.downArrowKey);
            Assert.That(Options.Zone, Is.EqualTo(FocusZone.Rows)); Assert.That(Options.FocusedRow, Is.EqualTo(0));
            string binds = SettingsService.Current.Bindings;
            yield return Tap(kb.rightArrowKey);
            Assert.That(Options.FocusedRow, Is.EqualTo(0)); Assert.That(Options.Tab, Is.EqualTo(2)); Assert.That(SettingsService.Current.Bindings, Is.EqualTo(binds));
            // Performance: Down to Quality, Right steps it, Left steps it back, Up returns to the names
            yield return Tap(kb.upArrowKey); yield return Tap(kb.rightArrowKey); yield return Frames(20);
            Assert.That(Options.Tab, Is.EqualTo(0));
            yield return Tap(kb.downArrowKey);
            int q = SettingsService.Current.Quality;
            yield return Tap(kb.rightArrowKey);
            Assert.That(SettingsService.Current.Quality, Is.Not.EqualTo(q), "RIGHT on Quality steps it");
            Assert.That(Options.Zone, Is.EqualTo(FocusZone.Rows)); Assert.That(Options.FocusedRow, Is.EqualTo(0), "and keeps the focus on it");
            yield return Tap(kb.leftArrowKey);
            Assert.That(SettingsService.Current.Quality, Is.EqualTo(q));
            yield return Tap(kb.upArrowKey);
            Assert.That(Options.Zone, Is.EqualTo(FocusZone.Tabs));
            // the pointer that moves takes the focus again
            yield return PointerTo(Screen(Options.RowRect(2)) + new Vector2(8f, 0f));
            Assert.That(Options.Zone, Is.EqualTo(FocusZone.Rows)); Assert.That(Options.FocusedRow, Is.EqualTo(2));
            // Esc: the title again, the focus on OPTIONS
            yield return Tap(kb.escapeKey);
            Assert.That(MenuRoot.PageName, Is.EqualTo("Title"), "Esc closes the Options (nothing unsaved)");
            Assert.That(MenuRoot.TitleChoice, Is.EqualTo(MenuRoot.TitleIndexOf("Options")), "the focus returns to the word that opened them");
        }

        [UnityTest]
        public IEnumerator HeldRightTurnsTheLeavesOnAndOn()
        {
            yield return Boot();
            yield return TitleTo("Options");
            yield return Until(() => Options.Group.alpha > 0.99f, 3f, "the Options are up");
            yield return Tap(kb.upArrowKey);
            Assert.That(Options.Zone, Is.EqualTo(FocusZone.Tabs));
            int turns = 0, last = Options.Tab;
            Press(kb.rightArrowKey, queueEventOnly: true);
            for (int i = 0; i < 60; i++) { yield return null; if (Options.Tab != last) { turns++; last = Options.Tab; } Assert.That(Options.Zone, Is.EqualTo(FocusZone.Tabs)); }
            Release(kb.rightArrowKey, queueEventOnly: true); yield return null;
            Assert.That(turns, Is.GreaterThanOrEqualTo(3), "one turn on the press, then a steady repeat (the focus never went into the lines)");
        }

        /// <summary>A tap that goes down and up inside one frame (a quick finger, a slow frame, a macro key, automation) still steps
        /// once: the held-key repeat (12 Dec 2026) had read only keys still held, and four such taps on the live pause page moved
        /// nothing.</summary>
        [UnityTest]
        public IEnumerator AQuickTapStepsTheMenuOnce()
        {
            yield return Boot();
            int at = MenuRoot.TitleChoice;
            Press(kb.downArrowKey, queueEventOnly: true); Release(kb.downArrowKey, queueEventOnly: true);   // down and up in one frame
            yield return null; yield return null;
            Assert.That(MenuRoot.TitleChoice, Is.EqualTo(at + 1), "one quick tap, one step");
            yield return Frames(30);
            Assert.That(MenuRoot.TitleChoice, Is.EqualTo(at + 1), "and no repeat from a key no longer held");
            yield return TitleTo("Options");
            yield return Until(() => Options.Group.alpha > 0.99f, 3f, "the Options are up");
            Press(kb.upArrowKey, queueEventOnly: true); Release(kb.upArrowKey, queueEventOnly: true); yield return null; yield return null;
            Assert.That(Options.Zone, Is.EqualTo(FocusZone.Tabs));
            Press(kb.rightArrowKey, queueEventOnly: true); Release(kb.rightArrowKey, queueEventOnly: true); yield return null; yield return null;
            Assert.That(Options.Tab, Is.EqualTo(1), "a quick RIGHT on the names turns the leaf");
            Assert.That(Options.Zone, Is.EqualTo(FocusZone.Tabs));
        }

        /// <summary>Two taps inside one frame step twice, as two taps a frame apart do (13 Dec 2026): on a slow picture (an
        /// integrated card at about four frames a second) the second of two quick taps was lost, so a menu needed more presses
        /// than it showed.</summary>
        [UnityTest]
        public IEnumerator TwoTapsInsideOneFrameStepTwice()
        {
            yield return Boot();
            int at = MenuRoot.TitleChoice;
            yield return Tap(kb.downArrowKey); yield return Tap(kb.downArrowKey);
            int two = MenuRoot.TitleChoice;
            yield return Tap(kb.upArrowKey); yield return Tap(kb.upArrowKey);
            Assert.That(MenuRoot.TitleChoice, Is.EqualTo(at), "back where it began");
            for (int i = 0; i < 2; i++) { Press(kb.downArrowKey, queueEventOnly: true); Release(kb.downArrowKey, queueEventOnly: true); }
            yield return Frames(3);
            Assert.That(MenuRoot.TitleChoice, Is.EqualTo(two), "two taps inside one frame: two steps");
            yield return Frames(30);
            Assert.That(MenuRoot.TitleChoice, Is.EqualTo(two), "and no more");
        }

        // ---------------------------------------------------------------- the backdrops

        [UnityTest]
        public IEnumerator TheOptionsCloseOnlyForAPressBegunAndEndedOutside()
        {
            yield return Boot();
            yield return TitleTo("Options");
            yield return Until(() => Options.Group.alpha > 0.99f, 3f, "the Options are up");
            var card = Options.Card;
            Vector2 inCard = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(new Vector3(card.rect.xMin + 30f, card.rect.center.y, 0f)));
            yield return PressRelease(inCard, inCard);
            Assert.That(MenuRoot.PageName, Is.EqualTo("Options"), "a press on the card's own paper closes nothing");
            yield return PressRelease(Screen(Options.RowRect(2)), Corner);
            Assert.That(MenuRoot.PageName, Is.EqualTo("Options"), "a drag from a line released outside closes nothing");
            yield return PressRelease(Corner, inCard);
            Assert.That(MenuRoot.PageName, Is.EqualTo("Options"), "a press outside released on the card closes nothing");
            yield return PressRelease(Corner, Corner + new Vector2(4f, 0f));
            Assert.That(MenuRoot.PageName, Is.EqualTo("Title"), "a press begun and ended outside closes the Options");
            yield return Frames(10);
            Assert.That(MenuRoot.PageName, Is.EqualTo("Title"), "and the click reached nothing on the title behind them");
        }

        [UnityTest]
        public IEnumerator UnsavedOptionsAskBeforeTheBackdropClosesThem()
        {
            yield return Boot();
            yield return TitleTo("Options");
            yield return Until(() => Options.Group.alpha > 0.99f, 3f, "the Options are up");
            yield return Tap(kb.rightArrowKey);                                 // Quality steps: unsaved
            Assert.That(SettingsService.Dirty, Is.True);
            yield return PressRelease(Corner, Corner);
            Assert.That(MenuRoot.PageName, Is.EqualTo("Options"), "unsaved changes are never lost to a stray click");
            Assert.That(Options.Asking, Is.True, "the footer asks");
            yield return Tap(kb.escapeKey);
            Assert.That(Options.Asking, Is.False, "Esc while asked keeps editing");
            yield return Tap(kb.leftArrowKey);
            Assert.That(SettingsService.Dirty, Is.False);
            yield return Tap(kb.escapeKey);
            Assert.That(MenuRoot.PageName, Is.EqualTo("Title"));
        }

        [UnityTest]
        public IEnumerator TheFullSizeJacketStepsBackOneLayerAtATime()
        {
            yield return Boot();
            yield return TitleTo("Soundtrack");
            Assert.That(MenuRoot.FolioOpen, Is.True);
            yield return Until(() => MenuRoot.Folio.Alpha > 0.99f, 4f, "the folio is all there");
            var folio = MenuRoot.Folio;
            var jacket = (RectTransform)typeof(SoundFolio).GetField("jacketRt", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(folio);
            yield return Tap(kb.fKey); yield return Frames(45);
            Assert.That(folio.PosterUp, Is.True, "F shows the jacket full size");
            yield return PressRelease(Screen(jacket), Corner);
            Assert.That(folio.PosterUp, Is.True, "a drag from the jacket released outside keeps it");
            yield return PressRelease(Corner, Corner);
            Assert.That(folio.PosterUp, Is.False, "a press outside the jacket puts it back");
            Assert.That(MenuRoot.FolioOpen, Is.True, "and only the jacket: the folio is still open");
            yield return Frames(40);
            yield return Tap(kb.fKey); yield return Frames(45);
            Assert.That(folio.PosterUp, Is.True);
            yield return Tap(kb.escapeKey);
            Assert.That(folio.PosterUp, Is.False, "Esc puts the jacket back first");
            Assert.That(MenuRoot.FolioOpen, Is.True, "one layer per Esc");
            yield return Tap(kb.escapeKey);
            Assert.That(MenuRoot.FolioOpen, Is.False, "the second Esc closes the folio");
            Assert.That(MenuRoot.PageName, Is.EqualTo("Title"));
            Assert.That(MenuRoot.TitleChoice, Is.EqualTo(MenuRoot.TitleIndexOf("Soundtrack")), "the focus is back on SOUNDTRACK");
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator WanderKeepsTheChapterClosedFromTitleToStreet()
        {
            // A normal editor session starts outside the rehearsal sandbox. Ensure()
            // still uses memory only, so this does not exercise the owner's save.
            typeof(StoryService).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            yield return Boot();
            Assert.IsFalse(StoryService.ChapterAvailable);
            Assert.AreEqual("Title", MenuRoot.PageName);
            Assert.AreEqual(0, MenuRoot.TitleChoice);
            Assert.AreEqual(0, MenuRoot.TitleIndexOf("Wander"));
            Assert.AreEqual(1, MenuRoot.TitleIndexOf("Chapter 1"));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var menu = MenuRoot.Instance;
            var words = (WordList)typeof(MenuRoot).GetField("titleWords", flags).GetValue(menu);
            var chapter = words.Items[1];
            Assert.IsNull(chapter.Do);
            Assert.IsNotNull(chapter.Mark, "chapter lock");
            Assert.IsFalse(chapter.Mark.raycastTarget);
            Assert.AreEqual("Lock", chapter.Mark.name);
            yield return Tap(kb.downArrowKey);
            Assert.AreEqual(MenuRoot.TitleIndexOf("Soundtrack"), MenuRoot.TitleChoice);
            yield return Tap(pad.dpad.up);
            Assert.AreEqual(0, MenuRoot.TitleChoice);

            int read = Session.BeatsSeen;
            foreach (string stale in new[] { "chapter-1", "story", "continue", "story-new" })
            {
                menu.PageMode(stale);
                Assert.AreEqual(Ochrebound.Game.Menu.PlayMode.Wander, Session.Mode);
                Assert.AreEqual(read, Session.BeatsSeen);
                Assert.IsFalse(StoryService.OpenDeskOnArrival);
            }
            Assert.IsTrue(StoryService.Record(StoryBeats.SmoothAll));
            Assert.IsTrue(StoryService.Record(StoryBeats.OrphanRead));
            Assert.IsFalse(StoryService.Record(StoryBeats.HatchOpen));
            Assert.IsFalse(StoryService.JumpTo(StoryBeats.ChapterDone));
            StoryService.BeginChapterOne();
            Assert.IsNull(ListeningDesk.Descend());
            yield return Frames(120);
            Assert.IsTrue(StoryService.Has(StoryBeats.OrphanRead));
            Assert.IsFalse(StoryService.Has(StoryBeats.HatchOpen));
            Assert.IsFalse(StoryService.OpenDeskOnArrival || ListeningDesk.IsOpen);
            yield return Pause();
            var pause = (WordList)typeof(MenuRoot).GetField("pauseWords", flags).GetValue(menu);
            var cells = new HashSet<Rect>();
            foreach (var item in pause.Items)
            {
                Assert.IsNotNull(item.Mark, item.Label);
                Assert.IsTrue(cells.Add(item.Mark.uvRect), item.Label);
                Assert.IsFalse(item.Mark.raycastTarget);
            }
        }
#endif

        // ---------------------------------------------------------------- the Options in play leave the street as it was

        [UnityTest]
        public IEnumerator OptionsChangedInPlayLeaveTheStreetAsItWas()
        {
            yield return Playing();
            foreach (bool night in new[] { false, true })
            {
                if (night) { SettingsService.Set(s => { s.SunHour = GameSettings.SunNight; s.HourFromClock = false; }); yield return Frames(400); }
                yield return Pause();
                Assert.That(Time.timeScale, Is.EqualTo(0f), "the pause holds the clock");
                var ishia = Ishia(); Vector2 at = ishia.Position; float nightWeight = SceneLighting.Night; int hour = SettingsService.Current.SunHour;
                int to = MenuRoot.PauseIndexOf("Options");
                while (MenuRoot.PauseChoice < to) yield return Tap(kb.downArrowKey);
                yield return Tap(kb.enterKey);
                Assert.That(MenuRoot.PageName, Is.EqualTo("Options"));
                yield return Until(() => Options.Group.alpha > 0.99f, 3f, "the Options are up over the pause");
                for (int turn = 0; turn < 3 && Options.Tab != 0; turn++) { yield return Tap(kb.eKey); yield return Frames(10); }   // they open on the leaf they were left on
                for (int leaf = 0; leaf < 3; leaf++)
                {
                    if (leaf > 0) { yield return Tap(kb.eKey); yield return Frames(10); }
                    Assert.That(Options.Tab, Is.EqualTo(leaf));
                    yield return Tap(kb.downArrowKey);
                    for (int row = 0; row < 14 && Options.Zone == FocusZone.Rows; row++)
                    {
                        string label = Options.RowRect(Options.FocusedRow).name;
                        if (leaf < 2 && label != "Hour of day" && label != "Window")
                        {   // every setting stepped one way and back, quickly, the way a restless hand does
                            yield return Tap(kb.leftArrowKey); yield return Tap(kb.rightArrowKey);
                        }
                        Assert.That(Time.timeScale, Is.EqualTo(0f), $"{label}: the clock stays held");
                        Assert.That(ishia.Position, Is.EqualTo(at), $"{label}: Ishia stays where she stood");
                        Assert.That(SettingsService.Current.SunHour, Is.EqualTo(hour), $"{label}: the hour is untouched");
                        Assert.That(SceneLighting.Night, Is.EqualTo(nightWeight).Within(0.02f), $"{label}: the night's light is untouched");
                        yield return Tap(kb.downArrowKey);
                    }
                    yield return Tap(kb.upArrowKey);
                    while (Options.Zone == FocusZone.Rows) yield return Tap(kb.upArrowKey);
                }
                Assert.That(SettingsService.Dirty, Is.False, "every value is back where it was");
                yield return Tap(kb.escapeKey);
                Assert.That(MenuRoot.PageName, Is.EqualTo("Pause"), "Esc closes only the Options");
                Assert.That(MenuRoot.PauseChoice, Is.EqualTo(to), "the focus is back on Options");
                Assert.That(Time.timeScale, Is.EqualTo(0f));
                yield return Tap(kb.escapeKey);
                yield return Frames(5);
                Assert.That(MenuRoot.PageName, Is.EqualTo("None"), "the second Esc resumes");
                Assert.That(Time.timeScale, Is.EqualTo(1f), "and the clock runs");
                yield return Until(() => !PlayerInput2D.Blocked, 2f, "the keys walk again");
            }
        }

        // ---------------------------------------------------------------- the Viewfinder, the clock, the window

        [UnityTest]
        public IEnumerator TheViewfindersBackNeverAlsoPauses()
        {
            yield return Playing();
            yield return Tap(kb.vKey); yield return Frames(10);
            Assert.That(ViewfinderMode.Active, Is.True, "V frames a picture");
            yield return Tap(kb.spaceKey); yield return Frames(3);
            Assert.That(ViewfinderMode.Frozen, Is.True); Assert.That(Time.timeScale, Is.EqualTo(0f), "the Viewfinder holds the clock");
            yield return Tap(pad.startButton); yield return Frames(5);
            Assert.That(MenuRoot.PageName, Is.EqualTo("None"), "the pad's Start does not pause under the Viewfinder");
            Assert.That(ViewfinderMode.Active, Is.True);
            yield return Tap(kb.escapeKey); yield return Frames(5);
            Assert.That(ViewfinderMode.Active, Is.False, "Esc closes the Viewfinder");
            Assert.That(MenuRoot.PageName, Is.EqualTo("None"), "and only the Viewfinder: no pause on the same key-down");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "its hold on the clock is let go");
            Assert.That(WorldTime.Frozen, Is.False);
        }

        [UnityTest]
        public IEnumerator APageThatPausesOverTheViewfindersFreezeHandsTheClockBack()
        {
            yield return Playing();
            yield return Tap(kb.vKey); yield return Frames(10);
            yield return Tap(kb.spaceKey); yield return Frames(3);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            MenuRoot.Instance.PageHold("");                                   // a page comes over (the web page's hold)
            yield return Frames(5);
            Assert.That(ViewfinderMode.Active, Is.False, "the Viewfinder gives way to the page");
            Assert.That(Time.timeScale, Is.EqualTo(0f), "the page holds the clock");
            MenuRoot.Instance.PageMode("wander");
            yield return Frames(5);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "when the page lets go, nobody is left holding it");
            Assert.That(WorldTime.Frozen, Is.False);
        }

        [UnityTest]
        public IEnumerator TheBrowsersEscFromFullScreenPausesTheStreet()
        {
            yield return Playing();
            MenuRoot.Instance.PagePause("");
            yield return Until(() => MenuRoot.PageName == "Pause" && !MenuRoot.Busy, 3f, "the page's Esc pauses the street");
            MenuRoot.Instance.PagePause("");
            yield return Frames(5);
            Assert.That(MenuRoot.PageName, Is.EqualTo("Pause"), "a second one changes nothing");
            yield return Tap(kb.escapeKey); yield return Frames(5);
            Assert.That(MenuRoot.PageName, Is.EqualTo("None"));
        }

        [UnityTest]
        public IEnumerator ALostWindowLetsGoOfEveryHeldKey()
        {
            yield return Playing();
            Press(kb.dKey, queueEventOnly: true); yield return Frames(20);
            Assert.That(kb.dKey.isPressed, Is.True);
            InputGuard.TriggerFocusReset("test: the window lost the focus");
            yield return Frames(3);
            Assert.That(kb.dKey.isPressed, Is.False, "the held key is let go: she does not walk on by herself");
            yield return Frames(45);                                            // she slows to a stop, as a walk does
            float x = Ishia().Position.x; yield return Frames(60);
            Assert.That(Ishia().Position.x, Is.EqualTo(x).Within(0.05f), "and she has stopped");
        }

        [UnityTest]
        public IEnumerator ASecondRunTakesTheOptionsWithNothingLeftOver()
        {
            var thrown = new List<string>();
            Application.LogCallback watch = (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) thrown.Add(type + ": " + msg); };
            yield return Playing();
            Application.logMessageReceived += watch;
            SettingsService.Preview(s => { s.Quality = 1; s.Master = 0.6f; s.WindMood = GameSettings.WindBrisk; });
            yield return Frames(30);
            Object.DestroyImmediate(MenuRoot.Instance.gameObject);
            yield return Playing();                                             // the street again, as after an ending
            SettingsService.Preview(s => { s.Quality = 2; s.Master = 0.8f; s.WindMood = GameSettings.WindGentle; s.SunHour = GameSettings.SunDusk; });
            yield return Frames(60);
            SettingsService.Revert();
            yield return Frames(30);
            Application.logMessageReceived -= watch;
            // no listener of the first street left to throw (a MissingReferenceException, any error) once the settings change
            Assert.That(thrown, Is.Empty, string.Join("\n", thrown));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
    }
}
