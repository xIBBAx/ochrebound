using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Core.Settings;
using Ochrebound.Core.Story;
using Ochrebound.Game;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Story;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ochrebound.Tests
{
    /// <summary>
    /// Chapter 1, "The Desk wakes" (10 Dec 2026), played in the live street (HeroFrame_OldQuarter) with simulated keys at a
    /// fixed 1/60 s step: the hatch opening when the page in Noor's hand is read, the Listening Desk's whole lesson (a
    /// wrong reading, then a true one, then the Proof-Seal held down), Comma's going and coming back, the Last Hour's
    /// folios read backwards, and the title's STORY going straight down the hatch; then what the town asks next (11 Dec
    /// 2026): Hesper's sum on the bridge and the braces, Orrin's index at the press, Saba's week at the vats, and the
    /// smooth page traced line by line (Chapter 5). Every test runs on a sandboxed story
    /// (memory only, no Proof-Seal written): the player's progress save and story save are checked untouched at the end.
    /// Run: tests-run PlayMode, testClass Ochrebound.Tests.ChapterOneTests.
    /// </summary>
    public class ChapterOneTests : InputTestFixture
    {
        const string StreetPath = "Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity";
        Keyboard kb;
        string savedSettings; bool hadSettings; string settingsFile; bool hadSettingsFile;
        string progressPath, storyPath;
        bool hadProgress, hadStory;
        System.DateTime progressTime, storyTime;

        public override void Setup()
        {
            base.Setup();
            kb = InputSystem.AddDevice<Keyboard>();
            GameControls.Fresh();
            Time.captureDeltaTime = 1f / 60f;
            hadSettings = PlayerPrefs.HasKey("ochre.settings"); savedSettings = PlayerPrefs.GetString("ochre.settings", "");
            hadSettingsFile = File.Exists(SettingsService.FilePath);
            settingsFile = hadSettingsFile ? File.ReadAllText(SettingsService.FilePath) : null;
            SettingsService.Preview(s => { s.SunHour = GameSettings.SunAfternoon; s.HourFromClock = false; s.ReducedMotion = false; });
            progressPath = Path.Combine(Application.persistentDataPath, "progress.ochre");
            storyPath = Path.Combine(Application.persistentDataPath, "story.ochre");
            hadProgress = File.Exists(progressPath); progressTime = hadProgress ? File.GetLastWriteTimeUtc(progressPath) : default;
            hadStory = File.Exists(storyPath); storyTime = hadStory ? File.GetLastWriteTimeUtc(storyPath) : default;
            StoryService.Sandboxed();
        }

        public override void TearDown()
        {
            if (MenuRoot.Instance != null) Object.DestroyImmediate(MenuRoot.Instance.gameObject);
            if (ListeningDesk.Instance != null) Object.DestroyImmediate(ListeningDesk.Instance.gameObject);
            if (FolioReader.Instance != null) Object.DestroyImmediate(FolioReader.Instance.gameObject);
            StoryService.Sandboxed();
            CommaCat.Presence = 1f;
            foreach (var n in FieldLedger.Notes) n.Seen = false;
            Time.captureDeltaTime = 0f; Time.timeScale = 1f; AudioListener.pause = false;
            if (hadSettings) PlayerPrefs.SetString("ochre.settings", savedSettings); else PlayerPrefs.DeleteKey("ochre.settings");
            if (hadSettingsFile) File.WriteAllText(SettingsService.FilePath, settingsFile);
            else if (File.Exists(SettingsService.FilePath)) File.Delete(SettingsService.FilePath);
            PlayerPrefs.Save(); SettingsService.Load(); SettingsService.Apply();
            base.TearDown();
        }

        // ---------------------------------------------------------------- helpers

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        /// <summary>Real seconds (the Desk and the reader run on unscaled time), at most a few hundred frames.</summary>
        static IEnumerator Seconds(float s) { for (float k = 0f; k < s; k += Time.unscaledDeltaTime) yield return null; }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl key)
        {
            Press(key, queueEventOnly: true); yield return null; yield return null;
            Release(key, queueEventOnly: true); yield return null;
        }

        static IEnumerator Street(float ishiaX)
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(StreetPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(MenuRoot.StreetScene);
#endif
            yield return null; yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(MenuRoot.StreetScene), "the live street");
            var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(ishiaX, Ground(ishiaX, ishia)));
            kai.Teleport(new Vector2(ishiaX - 1.1f, Ground(ishiaX - 1.1f, kai)));
            yield return Frames(150);
        }

        static float Ground(float x, PlatformerController body)
        {
            var hit = Physics2D.Raycast(new Vector2(x, 9f), Vector2.down, 20f, body.WorldMask);
            Assert.That(hit.collider, Is.Not.Null, $"there is ground under x {x}");
            return hit.point.y;
        }

        static (PlatformerController ishia, PlatformerController kai) Kids()
        {
            PlatformerController i = null, k = null;
            foreach (var pc in Object.FindObjectsByType<PlatformerController>()) { if (pc.GetComponent<Companion>() == null) i = pc; else k = pc; }
            Assert.That(i, Is.Not.Null, "Ishia is in the street"); Assert.That(k, Is.Not.Null, "Kai is in the street");
            return (i, k);
        }

        static IEnumerator Stand(float x)
        {
            var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(x, Ground(x, ishia)));
            kai.Teleport(new Vector2(x - 1.1f, Ground(x - 1.1f, kai)));
            yield return Frames(60);
        }

        /// <summary>E until the Desk reaches a phase (each E finishes the line being written, or goes on to the next).</summary>
        IEnumerator DeskTo(DeskSession.Phase phase, int most = 90)
        {
            for (int i = 0; i < most && ListeningDesk.Session.Now != phase; i++) yield return Tap(kb.eKey);
            Assert.That(ListeningDesk.Session.Now, Is.EqualTo(phase), $"the Desk reaches {phase}");
        }

        void SavesUntouched()
        {
            Assert.That(File.Exists(progressPath), Is.EqualTo(hadProgress), "the player's progress save is neither made nor removed");
            if (hadProgress) Assert.That(File.GetLastWriteTimeUtc(progressPath), Is.EqualTo(progressTime), "the player's progress save is never written");
            Assert.That(File.Exists(storyPath), Is.EqualTo(hadStory), "no story save is made by the editor or a test");
            if (hadStory) Assert.That(File.GetLastWriteTimeUtc(storyPath), Is.EqualTo(storyTime), "the story save is never written");
        }

        // ---------------------------------------------------------------- tests

        /// <summary>The prologue's last page read, and far back along the street the press is empty: Comma has found the hatch.</summary>
        [UnityTest]
        public IEnumerator ReadingNoorsPageOpensTheHatchAndCommaGoesDown()
        {
            yield return Street(50f);
            var insp = StreetInspections.Instance;
            Assert.That(insp, Is.Not.Null, "StreetInspections boots on the live street");
            Assert.That(StreetInspections.HatchShown, Is.False, "no hatch before the story reaches it");
            Assert.That(CommaCat.Presence, Is.EqualTo(1f), "Comma is on her stack");
            Assert.That(insp.FolioSite("well").Hidden, Is.True, "no folio before the chapter is done");

            StoryService.JumpTo(StoryBeats.SmoothAll);                  // the three copies checked (the watcher's own beat)
            yield return Frames(10);
            Assert.That(StreetInspections.SmoothChecked, Is.EqualTo(StreetInspections.SmoothTotal), "the street shows the pages checked");
            Assert.That(StreetInspections.OrphanHere, Is.True, "and the page in Noor's hand lies by the arch");
            var orphan = insp.Sites.Find(x => x.Orphan);
            insp.Inspect(orphan);
            yield return Frames(5);
            Assert.That(StoryService.Has(StoryBeats.OrphanRead), Is.True, "reading it is a beat");
            Assert.That(StoryService.Has(StoryBeats.HatchOpen), Is.True, "and the hatch opens with it");
            yield return Frames(60);
            Assert.That(CommaCat.Presence, Is.LessThan(0.01f), "Comma is gone from the press");

            yield return Stand(44f);                                    // walked off: the slip closes, the news comes
            for (int i = 0; i < 240 && StreetInspections.Showing != "news"; i++) yield return null;
            Assert.That(StreetInspections.Showing, Is.EqualTo("news"), "one indignant yowl from the press, back along the street");

            yield return Stand(StreetInspections.HatchX - 0.5f);
            Assert.That(StreetInspections.HatchShown, Is.True, "beside the press, the hatch stands open");
            var press = insp.Sites.Find(x => x.Id == "press");
            insp.Inspect(press); yield return Frames(5);
            Assert.That(StreetInspections.Showing, Is.EqualTo("press"));
            SavesUntouched();
        }

        /// <summary>The whole lesson at the Desk with the keys: a reading that writes the guess down, a true one, the seal
        /// held down, the page in Noor's hand, and back up into the street where Comma is home again.</summary>
        [UnityTest]
        public IEnumerator TheDeskTeachesPressWhatYouCanCheckAndTheFirstSealGoesDown()
        {
            StoryService.Sandboxed(StoryBeats.HatchOpen);
            yield return Street(4.46f);
            Assert.That(StreetInspections.HatchShown, Is.True, "the street opens with the hatch where the story left it");
            Assert.That(CommaCat.Presence, Is.LessThan(0.01f), "Comma is already down there");
            yield return Stand(StreetInspections.HatchX);
            yield return Tap(kb.eKey); yield return Frames(10);
            Assert.That(StreetInspections.Showing, Is.EqualTo("hatch"), "E reads the hatch");
            yield return Tap(kb.eKey); yield return Frames(5);
            Assert.That(ListeningDesk.IsOpen, Is.True, "E again goes down to the Desk");
            Assert.That(MenuRoot.Blocking, Is.True, "the street holds still under the Desk");
            Assert.That(PlayerInput2D.Blocked, Is.True, "the children's controls are held");
            Assert.That(StoryService.Has(StoryBeats.DeskFound), Is.True, "finding the Desk is a beat");
            Assert.That(ListeningDesk.Session.Now, Is.EqualTo(DeskSession.Phase.Arrival));
            yield return Seconds(0.4f);

            yield return DeskTo(DeskSession.Phase.Review);
            var review = ListeningDesk.Session.Review;
            Assert.That(review.Count, Is.EqualTo(3), "Kai's tally: three proposed changes");

            // the first reading: everything asked about and everything pressed, the guess included
            for (int row = 0; row < 3; row++)
            {
                Assert.That(ListeningDesk.ChosenRow, Is.EqualTo(row), "the next change to decide is chosen");
                yield return Tap(kb.eKey);                              // ask where from
                Assert.That(review.Asked(row), Is.True, "asking says where it comes from");
                Assert.That(review.MarkOf(row), Is.EqualTo(Review.Mark.Unread), "and decides nothing");
                yield return Tap(kb.rightArrowKey);
                yield return Tap(kb.eKey);                              // press
                Assert.That(review.MarkOf(row), Is.EqualTo(Review.Mark.Pressed));
            }
            Assert.That(ListeningDesk.ChosenRow, Is.EqualTo(3), "with every change decided, SEND IT BACK is chosen");
            yield return Tap(kb.eKey);
            Assert.That(ListeningDesk.Session.Now, Is.EqualTo(DeskSession.Phase.Answer));
            Assert.That(ListeningDesk.Session.LastVerdict, Is.EqualTo(Review.Outcome.WroteSomethingFalse), "the guess about plank 17 went into the page");
            Assert.That(StoryService.Has(StoryBeats.LessonDone), Is.False, "no seal for a page with a guess in it");

            yield return DeskTo(DeskSession.Phase.Review);
            Assert.That(review.Readings, Is.EqualTo(2), "read again, nothing lost");
            Assert.That(review.AskedCount, Is.EqualTo(3), "what was asked is still answered");
            // the second reading: tidy pressed, the guess struck, the total pressed
            yield return Tap(kb.rightArrowKey); yield return Tap(kb.eKey);                                       // press tidy
            yield return Tap(kb.rightArrowKey); yield return Tap(kb.rightArrowKey); yield return Tap(kb.eKey);  // strike plank 17
            yield return Tap(kb.rightArrowKey); yield return Tap(kb.eKey);                                       // press the total
            Assert.That(review.MarkOf(1), Is.EqualTo(Review.Mark.Struck), "plank 17 struck");
            Assert.That(review.Verdict(), Is.EqualTo(Review.Outcome.True));
            yield return Tap(kb.eKey);                                                                           // send it back
            Assert.That(ListeningDesk.Session.LastVerdict, Is.EqualTo(Review.Outcome.True), "the page came back true");

            yield return DeskTo(DeskSession.Phase.Seal);
            yield return Frames(5);
            Press(kb.eKey);                                             // held down until the print goes in
            for (float k = 0f; k < 3f && !ListeningDesk.Session.SealPressed; k += Time.unscaledDeltaTime) yield return null;
            Release(kb.eKey);
            Assert.That(ListeningDesk.Session.SealPressed, Is.True, "holding E presses the Proof-Seal");
            Assert.That(StoryService.Has(StoryBeats.LessonDone), Is.True, "the lesson is a beat");
            yield return Seconds(1f);

            yield return DeskTo(DeskSession.Phase.End, 120);
            Assert.That(StoryService.Has(StoryBeats.ChapterDone), Is.True, "the page in Noor's hand asked about: the chapter is done");
            yield return Tap(kb.eKey);
            Assert.That(ListeningDesk.IsOpen, Is.False, "E climbs back up");
            yield return Frames(60);
            Assert.That(CommaCat.Presence, Is.GreaterThan(0.99f), "Comma is back on the press");
            for (int i = 0; i < 240 && StreetInspections.Showing != "news"; i++) yield return null;
            Assert.That(StreetInspections.Showing, Is.EqualTo("news"), "and the street says so");
            Assert.That(MenuRoot.Blocking, Is.False);
            SavesUntouched();
        }

        /// <summary>Esc climbs back up at any moment, never opens the pause with the same key, and the next visit picks up
        /// where the story stands.</summary>
        [UnityTest]
        public IEnumerator EscClimbsBackUpAndTheNextVisitPicksUpWhereItStands()
        {
            StoryService.Sandboxed(StoryBeats.HatchOpen);
            yield return Street(4.46f);
            typeof(MenuRoot).GetMethod("Boot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            yield return Frames(10);
            // straight past the title, as a -ochre-spawn start would be: the menu is there, its page is down
            if (MenuRoot.Blocking) MenuRoot.Instance.PageMode("wander");
            for (float k = 0f; k < 4f && MenuRoot.Blocking; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(MenuRoot.Blocking, Is.False, "the street is in play");
            yield return Stand(StreetInspections.HatchX);
            ListeningDesk.Descend();
            yield return Seconds(0.4f);
            yield return Tap(kb.eKey);
            yield return Tap(kb.escapeKey); yield return Frames(10);
            Assert.That(ListeningDesk.IsOpen, Is.False, "Esc climbs back up");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "and the same Esc never pauses the street");
            Assert.That(MenuRoot.Blocking, Is.False, "no page is up");
            Assert.That(StoryService.Has(StoryBeats.DeskFound), Is.True, "the Desk stays found");
            yield return Seconds(0.5f);
            ListeningDesk.Descend();
            Assert.That(ListeningDesk.Session.Now, Is.EqualTo(DeskSession.Phase.Handover), "back down, the tally is fed in again");
            ListeningDesk.Instance.Close();
            yield return Frames(30);
            SavesUntouched();
        }

        /// <summary>After the chapter, the folded pages of the Last Hour: the first one found is always 11.58, whichever it is,
        /// and each one after is earlier; the forge's shows only at night.</summary>
        [UnityTest]
        public IEnumerator TheLastHourIsReadBackwardsWhereverItIsFound()
        {
            StoryService.Sandboxed(StoryBeats.ChapterDone);
            yield return Street(LastHour.PlaceById("scar").X);
            var insp = StreetInspections.Instance;
            yield return Frames(30);
            Assert.That(CommaCat.Presence, Is.EqualTo(1f), "after the chapter Comma is home");
            var scar = insp.FolioSite("scar");
            Assert.That(scar.Hidden, Is.False, "a folded page lies where the street looks out at the Scar");
            Assert.That(insp.FolioSite("forge").Hidden, Is.True, "the smithy's shows only by lantern light");
            yield return Stand(scar.X);
            yield return Tap(kb.eKey); yield return Frames(10);
            Assert.That(StreetInspections.Showing, Is.EqualTo("folio_scar"), "E reads how it lies");
            yield return Tap(kb.eKey); yield return Frames(5);
            Assert.That(FolioReader.IsOpen, Is.True, "E again unfolds it");
            Assert.That(FolioReader.Showing.Time, Is.EqualTo("11.58"), "the first found is the last thing they wrote");
            Assert.That(scar.Hidden, Is.True, "picked up");
            yield return Seconds(0.4f);
            yield return Tap(kb.eKey); yield return Tap(kb.eKey); yield return Frames(30);
            Assert.That(FolioReader.IsOpen, Is.False, "E finishes the writing, then folds it away");

            var well = insp.FolioSite("well");
            Assert.That(insp.ReadFolio(well), Is.True);
            Assert.That(FolioReader.Showing.Time, Is.EqualTo("11.40"), "the next is earlier, wherever it was");
            FolioReader.Instance.Close();
            yield return Frames(30);
            CollectionAssert.AreEqual(new[] { "scar", "well" }, StoryService.Story.FoliosFound());

            SettingsService.Preview(s => s.SunHour = GameSettings.SunNight);
            for (int i = 0; i < 600 && SceneLighting.Night < 0.6f; i++) yield return null;
            yield return Stand(LastHour.PlaceById("forge").X);
            yield return Frames(30);
            Assert.That(insp.FolioSite("forge").Hidden, Is.False, "at night something pale shows in the smithy door");
            SavesUntouched();
        }

        /// <summary>The title's STORY: Chapter 1 begins at the hatch, the Listening Desk opening as the gold lifts.</summary>
        [UnityTest]
        public IEnumerator TheTitlesStoryGoesStraightDownTheHatch()
        {
            yield return Street(30f);
            typeof(MenuRoot).GetMethod("Boot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            Assert.That(MenuRoot.Instance, Is.Not.Null, "the menu boots over the street");
            yield return Frames(30);
            yield return Tap(kb.upArrowKey);                            // from WANDER up to STORY
            yield return Tap(kb.enterKey);                              // the Story leaf
            yield return Frames(20);
            yield return Tap(kb.enterKey);                              // Chapter 1: Begin
            for (float k = 0f; k < 14f && !ListeningDesk.IsOpen; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(ListeningDesk.IsOpen, Is.True, "the Desk opens once the children are in the street");
            Assert.That(StoryService.Has(StoryBeats.HatchOpen), Is.True, "the prologue is taken as read");
            Assert.That(StoryService.Has(StoryBeats.DeskFound), Is.True);
            Assert.That(Mathf.Abs(Kids().ishia.RenderPosition.x - StreetInspections.HatchX), Is.LessThan(1.5f), "they stand by the hatch");
            Assert.That(StreetInspections.SmoothChecked, Is.EqualTo(StreetInspections.SmoothTotal), "the street shows the prologue done");
            yield return Seconds(0.4f);
            yield return Tap(kb.escapeKey); yield return Frames(10);
            Assert.That(ListeningDesk.IsOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Esc out of the Desk is not a pause");
            SavesUntouched();
        }

        // ---------------------------------------------------------------- Chapters 2 and 3: the town asks next

        /// <summary>A true reading with the keys: every change pressed but the Desk's guess (the smooth one), which is
        /// struck; then SEND IT BACK, and the seal held down.</summary>
        IEnumerator ReadTrueAndSeal(int guessRow, string sealBeat)
        {
            yield return DeskTo(DeskSession.Phase.Review);
            var review = ListeningDesk.Session.Review;
            Assert.That(review.Count, Is.EqualTo(ListeningDesk.Session.Lesson.Proposal.Changes.Length), "every proposed change has its row");
            for (int row = 0; row < review.Count; row++)
            {
                yield return Tap(kb.rightArrowKey);
                if (row == guessRow) yield return Tap(kb.rightArrowKey);
                yield return Tap(kb.eKey);
            }
            Assert.That(review.MarkOf(guessRow), Is.EqualTo(Review.Mark.Struck), "the guess struck");
            Assert.That(review.Verdict(), Is.EqualTo(Review.Outcome.True));
            yield return Tap(kb.eKey);
            Assert.That(ListeningDesk.Session.LastVerdict, Is.EqualTo(Review.Outcome.True), "the page came back true");
            yield return DeskTo(DeskSession.Phase.Seal);
            yield return Frames(5);
            Press(kb.eKey);
            for (float k = 0f; k < 3f && !ListeningDesk.Session.SealPressed; k += Time.unscaledDeltaTime) yield return null;
            Release(kb.eKey);
            Assert.That(StoryService.Has(sealBeat), Is.True, "holding E presses the seal");
            yield return Seconds(1f);
            yield return DeskTo(DeskSession.Phase.End, 120);
            yield return Tap(kb.eKey);
            Assert.That(ListeningDesk.IsOpen, Is.False, "E climbs back up");
        }

        /// <summary>Chapter 2: after Chapter 1, Hesper's chalk on the bridge parapet and her page under a stone; E takes it,
        /// the Desk reads her sum, the street hears her answer, and the braces go in only once the children are away.</summary>
        [UnityTest]
        public IEnumerator HesperAsksOnTheBridgeAndTheBracesGoInWhileTheChildrenAreAway()
        {
            StoryService.Sandboxed(StoryBeats.ChapterDone);
            yield return Street(8.2f);
            var insp = StreetInspections.Instance;
            var bridge = insp.BridgeSite;
            Assert.That(bridge, Is.Not.Null, "the Shared Bridge is a place to read");
            Assert.That(StoryService.WaitingLesson, Is.Null, "the Desk has nothing to read until somebody asks");
            yield return Stand(bridge.X);
            yield return Tap(kb.eKey); yield return Frames(10);
            Assert.That(StreetInspections.Showing, Is.EqualTo("bridge"), "E reads Hesper's chalk");
            Assert.That(StoryService.Has(StoryBeats.Ch2Asked), Is.False, "reading it takes nothing");
            yield return Tap(kb.eKey); yield return Frames(5);
            Assert.That(StoryService.Has(StoryBeats.Ch2Asked), Is.True, "E again takes her page");
            Assert.That(StreetInspections.Showing, Is.EqualTo("bridge"), "and the slip turns over");
            Assert.That(StoryService.WaitingLesson, Is.EqualTo(DeskLessons.Two), "Hesper's sum is waiting for the Desk");
            Assert.That(StoryService.ChapterWord, Is.EqualTo("Continue"), "the title's STORY says so");

            yield return Stand(StreetInspections.HatchX);
            yield return Tap(kb.eKey); yield return Frames(10);
            Assert.That(StreetInspections.Showing, Is.EqualTo("hatch"));
            yield return Tap(kb.eKey); yield return Frames(5);
            Assert.That(ListeningDesk.IsOpen, Is.True, "down the hatch with her page");
            Assert.That(ListeningDesk.Session.Lesson, Is.EqualTo(DeskLessons.Two), "the Desk takes up Hesper's sum");
            Assert.That(StoryService.Has(StoryBeats.Ch2Desk), Is.True);
            yield return Seconds(0.4f);
            yield return ReadTrueAndSeal(1, StoryBeats.Ch2Lesson);
            Assert.That(StoryService.Has(StoryBeats.Ch2Done), Is.True, "the chapter is done");
            Assert.That(StoryService.Seals, Is.EqualTo(2), "two seals pressed");

            for (int i = 0; i < 240 && StreetInspections.Showing != "news"; i++) yield return null;
            Assert.That(StreetInspections.Showing, Is.EqualTo("news"), "from the bridge: Hesper reads it out to the porters");
            Assert.That(StreetInspections.Building, Is.EqualTo(StoryBeats.Ch2Built), "and her crew starts sawing");
            yield return Stand(30f);
            yield return Frames(120);
            Assert.That(StoryService.Has(StoryBeats.Ch2Built), Is.False, "braces take longer than two seconds");
            Assert.That(insp.FinishWorkNow(), Is.True);
            Assert.That(StoryService.Has(StoryBeats.Ch2Built), Is.True, "the braces are in");
            Assert.That(StreetInspections.Building, Is.Null, "nobody is working now");
            for (int i = 0; i < 240 && StreetInspections.Showing != "news"; i++) yield return null;
            Assert.That(StreetInspections.Showing, Is.EqualTo("news"), "the sawing stops, back along the street");
            SavesUntouched();
        }

        /// <summary>Chapter 3: a chapter closed on the last visit is built by the next; then Orrin asks at the press, the
        /// Desk reads his index (and the third seal hums in the stone), and the new index goes up.</summary>
        [UnityTest]
        public IEnumerator OrrinAsksAtThePressAndTheThirdSealIsHeardAtTheArch()
        {
            StoryService.Sandboxed(StoryBeats.Ch2Done);
            yield return Street(4.46f);
            Assert.That(StoryService.Has(StoryBeats.Ch2Built), Is.True, "the braces went in while nobody was playing");
            var insp = StreetInspections.Instance;
            var press = insp.Sites.Find(x => x.Id == "press");
            yield return Stand(press.X);
            yield return Tap(kb.eKey); yield return Frames(10);
            Assert.That(StreetInspections.Showing, Is.EqualTo("press"), "E at the press");
            Assert.That(StoryService.Has(StoryBeats.Ch3Asked), Is.False, "Orrin asking is not yet agreeing");
            yield return Tap(kb.eKey); yield return Frames(5);
            Assert.That(StoryService.Has(StoryBeats.Ch3Asked), Is.True, "E again copies out his index");
            Assert.That(StoryService.WaitingLesson, Is.EqualTo(DeskLessons.Three));

            yield return Stand(StreetInspections.HatchX);
            ListeningDesk.Descend();
            Assert.That(ListeningDesk.Session.Lesson, Is.EqualTo(DeskLessons.Three), "the Desk takes up Orrin's index");
            yield return Seconds(0.4f);
            yield return ReadTrueAndSeal(1, StoryBeats.Ch3Lesson);
            Assert.That(StoryService.Has(StoryBeats.Ch3Done), Is.True);
            Assert.That(StoryService.Seals, Is.EqualTo(3), "three seals: the First Pillar is tuned");
            Assert.That(StreetInspections.Building, Is.EqualTo(StoryBeats.Ch3Built), "Orrin goes to set it in type");
            Assert.That(insp.FinishWorkNow(), Is.True);
            Assert.That(StoryService.Has(StoryBeats.Ch3Built), Is.True, "the new index is pegged");

            ListeningDesk.Descend();
            Assert.That(ListeningDesk.Session.Now, Is.EqualTo(DeskSession.Phase.Revisit), "nothing left to read: the Desk only listens");
            ListeningDesk.Instance.Close();
            yield return Frames(30);
            int hums = StreetInspections.ArchResonances;
            insp.Inspect(insp.Sites.Find(x => x.Id == "arch")); yield return Frames(5);
            Assert.That(StreetInspections.Showing, Is.EqualTo("arch"));
            Assert.That(StreetInspections.ArchResonances, Is.EqualTo(hums + 1), "the arch answers");
            SavesUntouched();
        }

        /// <summary>Chapter 4: once Orrin's index is up, Saba's page goes up on the drying frame by the dye vats; E reads it,
        /// E again takes it, the Desk reads her week (four changes, the guess first), and the cans stand by the vats until
        /// the trips are carried, when her slate hangs where the page was.</summary>
        [UnityTest]
        public IEnumerator SabaAsksAtTheVatsAndHerSlateKeepsThursdayBlank()
        {
            StoryService.Sandboxed(StoryBeats.Ch3Built);
            yield return Street(39.0f);
            var insp = StreetInspections.Instance;
            var vats = insp.VatsSite;
            Assert.That(vats, Is.Not.Null, "the dye vats are a place to read");
            Assert.That(vats.X, Is.GreaterThan(insp.Sites.Find(x => x.Id == "potter").X + 1.15f), "clear of the potter's reach");
            var climb = Object.FindFirstObjectByType<DepthClimbPath>();
            if (climb != null) Assert.That(vats.X + vats.Reach, Is.LessThan(climb.FootX - climb.ReachHalf), "and of the stair's");
            yield return Stand(vats.X);
            yield return Frames(20);
            Assert.That(StreetInspections.SabasPageShown, Is.True, "her page is pinned to the post");
            yield return Tap(kb.eKey); yield return Frames(10);
            Assert.That(StreetInspections.Showing, Is.EqualTo("vats"), "E reads her page where it hangs");
            Assert.That(StoryService.Has(StoryBeats.Ch4Asked), Is.False, "reading it takes nothing");
            yield return Tap(kb.eKey); yield return Frames(5);
            Assert.That(StoryService.Has(StoryBeats.Ch4Asked), Is.True, "E again takes her page");
            Assert.That(StoryService.WaitingLesson, Is.EqualTo(DeskLessons.Four));
            yield return Frames(10);
            Assert.That(StreetInspections.SabasPageShown, Is.False, "the pin is left in the post");

            yield return Stand(StreetInspections.HatchX);
            ListeningDesk.Descend();
            Assert.That(ListeningDesk.Session.Lesson, Is.EqualTo(DeskLessons.Four), "the Desk takes up Saba's week");
            yield return Seconds(0.4f);
            yield return ReadTrueAndSeal(0, StoryBeats.Ch4Lesson);
            Assert.That(StoryService.Has(StoryBeats.Ch4Done), Is.True);
            Assert.That(StoryService.Seals, Is.EqualTo(4), "four seals pressed");
            Assert.That(StreetInspections.Building, Is.EqualTo(StoryBeats.Ch4Built), "the trips are carried next");

            yield return Stand(vats.X);
            yield return Frames(20);
            Assert.That(StreetInspections.CansStanding, Is.EqualTo(3), "three cans stand filled by the vats");
            Assert.That(StreetInspections.SabasSlateShown, Is.False, "nothing chalked yet");
            Assert.That(insp.FinishWorkNow(), Is.True);
            Assert.That(StoryService.Has(StoryBeats.Ch4Built), Is.True, "the beds are watered");
            yield return Frames(20);
            Assert.That(StreetInspections.CansStanding, Is.EqualTo(0), "the cans went up the stair");
            Assert.That(StreetInspections.SabasSlateShown, Is.True, "and her slate hangs where the page was");
            insp.Inspect(vats); yield return Frames(5);
            Assert.That(StreetInspections.Showing, Is.EqualTo("vats"));
            SavesUntouched();
        }

        /// <summary>Chapter 5: once Saba's slate is up, a sheet whiter than any in the quarter hangs over the front of
        /// Comma's stack; E on the press takes it; the Desk has it traced line by line with the arrows (one note written
        /// wrong first, sent back struck through, then written again); the fifth seal goes down, the street hears one
        /// shutter of the Spire bang open, and Orrin's wall has the traced page pinned beside his notice.</summary>
        [UnityTest]
        public IEnumerator TheSmoothPageIsTracedLineByLineAndTheSpiresShutterOpens()
        {
            StoryService.Sandboxed(StoryBeats.Ch4Built);
            yield return Street(3.0f);
            var insp = StreetInspections.Instance;
            var press = insp.Sites.Find(x => x.Id == "press");
            yield return Stand(press.X);
            yield return Frames(20);
            Assert.That(StreetInspections.SmoothSheetShown, Is.True, "the smooth sheet hangs over the front of Comma's stack");
            Assert.That(StreetInspections.TracedPagePinned, Is.False);
            yield return Tap(kb.eKey); yield return Frames(10);
            Assert.That(StreetInspections.Showing, Is.EqualTo("press"), "E reads the press, and the page under the cat");
            Assert.That(StoryService.Has(StoryBeats.Ch5Asked), Is.False, "reading it takes nothing");
            yield return Tap(kb.eKey); yield return Frames(5);
            Assert.That(StoryService.Has(StoryBeats.Ch5Asked), Is.True, "E again takes the page");
            Assert.That(StoryService.WaitingLesson, Is.EqualTo(DeskLessons.Five));
            yield return Frames(10);
            Assert.That(StreetInspections.SmoothSheetShown, Is.False, "Comma has only her own sheet now");

            yield return Stand(StreetInspections.HatchX);
            ListeningDesk.Descend();
            Assert.That(ListeningDesk.Session.Lesson, Is.EqualTo(DeskLessons.Five), "the Desk takes up the smooth page");
            yield return Seconds(0.4f);
            yield return DeskTo(DeskSession.Phase.Review);
            var trace = ListeningDesk.Session.Trace;
            Assert.That(trace, Is.Not.Null, "a page to trace, not a proposal");
            Assert.That(ListeningDesk.Session.Review, Is.Null);
            var p = DeskLessons.Five.Provenance;
            int board = System.Array.FindIndex(p.Lines, l => l.From == "orrin");
            // every line with the arrows: left and right turn the pages to compare, E writes the one shown beside the line;
            // the board's line is written down to the first page offered (Hesper's), which is wrong
            for (int row = 0; row < trace.Count; row++)
            {
                Assert.That(ListeningDesk.ChosenRow, Is.EqualTo(row), "the reading moves on to the next bare line");
                int want = row == board ? 0 : p.IndexOfSource(p.Lines[row].From);
                for (int k = 0; k < want; k++) yield return Tap(kb.rightArrowKey);
                Assert.That(ListeningDesk.ComparingWith, Is.EqualTo(want));
                yield return Tap(kb.eKey);
                Assert.That(trace.TracedTo(row), Is.EqualTo(p.Sources[want].Id));
            }
            Assert.That(ListeningDesk.ChosenRow, Is.EqualTo(trace.Count), "every line has its note: LAY IT OUT is chosen");
            yield return Tap(kb.eKey);
            Assert.That(ListeningDesk.Session.LastVerdict, Is.EqualTo(Review.Outcome.WroteSomethingFalse), "one note doesn't hold");
            yield return DeskTo(DeskSession.Phase.Review);
            Assert.That(trace.Readings, Is.EqualTo(2));
            Assert.That(ListeningDesk.HeldWrong, Is.EqualTo(board), "the wrong note comes back struck through");
            Assert.That(ListeningDesk.ChosenRow, Is.EqualTo(board), "with its line chosen");
            Assert.That(trace.TracedTo(0), Is.EqualTo(p.Lines[0].From), "the notes that held stay where they were written");
            yield return Tap(kb.rightArrowKey);
            Assert.That(ListeningDesk.ComparingWith, Is.EqualTo(p.IndexOfSource("orrin")), "the next page is Orrin's board");
            yield return Tap(kb.eKey);
            Assert.That(ListeningDesk.HeldWrong, Is.EqualTo(-1));
            Assert.That(ListeningDesk.ChosenRow, Is.EqualTo(trace.Count));
            yield return Tap(kb.eKey);
            Assert.That(ListeningDesk.Session.LastVerdict, Is.EqualTo(Review.Outcome.True), "every line traced");
            yield return DeskTo(DeskSession.Phase.Seal);
            yield return Frames(5);
            Press(kb.eKey);
            for (float k = 0f; k < 3f && !ListeningDesk.Session.SealPressed; k += Time.unscaledDeltaTime) yield return null;
            Release(kb.eKey);
            Assert.That(StoryService.Has(StoryBeats.Ch5Lesson), Is.True, "holding E presses the fifth seal");
            yield return Seconds(1f);
            yield return DeskTo(DeskSession.Phase.End, 120);
            yield return Tap(kb.eKey);
            Assert.That(ListeningDesk.IsOpen, Is.False, "E climbs back up");
            Assert.That(StoryService.Has(StoryBeats.Ch5Done), Is.True);
            Assert.That(StoryService.Seals, Is.EqualTo(5), "the whole First Pillar path");

            yield return Seconds(1.6f);
            Assert.That(StreetInspections.Showing, Is.EqualTo("news"), "the street hears the Spire's shutter");
            yield return Stand(press.X);
            yield return Frames(20);
            Assert.That(StreetInspections.TracedPagePinned, Is.True, "Orrin pins the traced page by his press");
            SavesUntouched();
        }
    }
}
