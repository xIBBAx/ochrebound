using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Ochrebound.Core.Cinema;
using Ochrebound.Game;
using Ochrebound.Game.Cinema;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ochrebound.Tests
{
    /// <summary>
    /// Plays "The Unchecked Page" in the real Sunlit Margin at a fixed 1/60 s step (no frames are recorded): input is
    /// locked throughout, the body never moves, the opening ends on exactly the gameplay camera's pose and lens, input
    /// returns, and a skip lands on the same end state. The camera path is written to Logs/opening_path.json for
    /// tools/qa/opening_check.py (painted edges along the path).
    /// </summary>
    public class OpeningTests
    {
        [SetUp] public void Fixed() { Time.captureDeltaTime = 1f / 60f; PlayerPrefs.SetInt("ochre.reduced_motion", 0); }
        [TearDown] public void Free() { Time.captureDeltaTime = 0f; PlayerPrefs.DeleteKey("ochre.opening"); }

        static IEnumerator Load(bool opening)
        {
            PlayerPrefs.SetInt("ochre.opening", opening ? 1 : 0);
            SceneManager.LoadScene("SunlitMargin");
            yield return null; yield return null;
        }

        static CinemachineCamera Gameplay() => Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(c => c.name == "CM_Gameplay_Wide");

        [UnityTest]
        public IEnumerator OpeningPlaysThenHandsBackOnTheGameplayFrame()
        {
            yield return Load(true);
            var dir = Object.FindAnyObjectByType<CinematicDirector>();
            Assert.That(dir, Is.Not.Null); Assert.That(dir.Playing, Is.True, "the flow asked for the opening");
            var body = Object.FindAnyObjectByType<PlatformerController>();
            var scene = Object.FindAnyObjectByType<UncheckedPageOpening>();
            var cam = Camera.main;
            Vector2 bodyStart = body.Position;
            var log = new StringBuilder("{\"frames\":[");
            int frames = 0; bool first = true;
            while (dir.Session.Phase != SessionPhase.Done && frames < 60 * 14)
            {
                Assert.That(PlayerInput2D.Blocked, Is.True, $"controls locked at {dir.Session.Time:0.00}");
                yield return null; frames++;
                log.Append(first ? "" : ",").Append(string.Format(CultureInfo.InvariantCulture, "[{0:0.0000},{1:0.00000},{2:0.00000},{3:0.00000}]",
                    dir.Session.Time, cam.transform.position.x, cam.transform.position.y, cam.orthographicSize));
                first = false;
            }
            yield return null; yield return null;
            Assert.That(dir.Session.Phase, Is.EqualTo(SessionPhase.Done));
            Assert.That(dir.Session.WasSkipped, Is.False);
            var g = Gameplay(); var gp = g.State.GetFinalPosition();
            Assert.That(Vector2.Distance(cam.transform.position, gp), Is.LessThan(0.02f), "the last frame is the gameplay frame");
            Assert.That(cam.orthographicSize, Is.EqualTo(g.Lens.OrthographicSize).Within(0.001f));
            Assert.That(Vector2.Distance(body.Position, bodyStart), Is.LessThan(0.01f), "nobody moved during the opening");
            float halfH = 2.8f / (float)UncheckedPage.StartZoom, halfW = halfH * cam.aspect;
            Assert.That(Mathf.Abs(scene.ReleaseOnScreen.x), Is.LessThan(halfW * 0.95f), "the page leaves a window the player can see");
            Assert.That(Mathf.Abs(scene.ReleaseOnScreen.y), Is.LessThan(halfH * 0.95f));
            for (int i = 0; i < 12; i++) yield return null;                  // past the quarantine
            Assert.That(PlayerInput2D.Blocked, Is.False, "controls returned");
            Assert.That(AudioListener.volume, Is.EqualTo(1f));
            log.Append(string.Format(CultureInfo.InvariantCulture, "],\"aspect\":{0:0.0000},\"release\":[{1:0.000},{2:0.000}]}}", cam.aspect, scene.ReleaseOnScreen.x, scene.ReleaseOnScreen.y));
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/opening_path.json")), log.ToString());
        }

        [UnityTest]
        public IEnumerator HoldingSkipLandsOnTheSameEndState()
        {
            yield return Load(true);
            var dir = Object.FindAnyObjectByType<CinematicDirector>();
            var cam = Camera.main;
            for (int i = 0; i < 90; i++) yield return null;                  // 1.5 s in
            dir.TestSkipHeld = true;
            int frames = 0;
            while (dir.Session.Phase != SessionPhase.Done && frames < 200) { yield return null; frames++; }
            dir.TestSkipHeld = false;
            yield return null; yield return null;
            Assert.That(dir.Session.WasSkipped, Is.True);
            Assert.That(frames / 60f, Is.LessThan((float)(SkipGesture.HoldSeconds + CinematicSession.HandbackSeconds) + 0.1f), "skip answers within the hold");
            var gp = Gameplay().State.GetFinalPosition();
            Assert.That(Vector2.Distance(cam.transform.position, gp), Is.LessThan(0.02f));
            for (int i = 0; i < 12; i++) yield return null;
            Assert.That(PlayerInput2D.Blocked, Is.False);
        }

        [UnityTest]
        public IEnumerator WithoutTheFlowThereIsNoOpening()
        {
            yield return Load(false);
            var dir = Object.FindAnyObjectByType<CinematicDirector>(FindObjectsInactive.Include);
            Assert.That(dir.enabled, Is.False);
            Assert.That(PlayerInput2D.Blocked, Is.False, "play starts at once");
        }
    }
}
