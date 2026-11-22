using System.Collections;
using NUnit.Framework;
using Ochrebound.Core.Cinema;
using Ochrebound.Game;
using Ochrebound.Game.Cinema;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The written story stops at the Claude Code Pillar's door. In the real Sunlit Margin: Interact at the door opens it,
    /// the frame holds and the card comes up; nothing moves the traveller past the threshold; "keep walking" closes the
    /// door, stands the traveller a few steps back and returns the controls. The films' player: a skip ends the film and
    /// reports success; a film that cannot play reports failure at once (the caller then falls back).
    /// </summary>
    public class ThresholdEndingTests
    {
        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        [UnityTest]
        public IEnumerator TheDoorOpensTheCardComesUpAndNothingLiesBeyond()
        {
            PlayerPrefs.SetInt("ochre.opening", 0); PlayerPrefs.SetInt(ThresholdEnding.PrefKey, 0);
            Time.captureDeltaTime = 1f / 60f;
            SceneManager.LoadScene("SunlitMargin");
            yield return Frames(3);
            for (int i = 0; i < 120 && PlayerInput2D.Blocked; i++) yield return null;
            var th = Object.FindAnyObjectByType<ThresholdEnding>();
            Assert.IsNotNull(th, "the Claude door has no threshold");
            Assert.IsNotNull(th.LeafL); Assert.IsNotNull(th.LeafR);
            var body = Object.FindAnyObjectByType<PlatformerController>();
            body.Teleport(new Vector2(th.transform.position.x - 0.4f, 3.2f));
            yield return Frames(10);
            float leafBefore = th.LeafL.localScale.x;
            th.TestInteract = true;
            yield return Frames(2);
            Assert.IsTrue(th.Opening); Assert.IsTrue(PlayerInput2D.Blocked);
            Vector2 at = body.Position;
            int frames = Mathf.CeilToInt((ThresholdEnding.HoldUntil + ThresholdEnding.FadeFor + 0.5f) * 60f);
            yield return Frames(frames);
            Assert.IsTrue(th.CardShown, "the card did not come up");
            Assert.Less(th.LeafL.localScale.x, leafBefore * 0.2f, "the door did not open");
            Assert.Less(Vector2.Distance(at, body.Position), 0.05f, "the traveller moved during the threshold");
            Assert.AreEqual(1, PlayerPrefs.GetInt(ThresholdEnding.PrefKey, 0));
            Assert.AreEqual("SunlitMargin", SceneManager.GetActiveScene().name, "a scene beyond the door was loaded");
            th.Choose(2);
            yield return Frames(30);
            Assert.IsFalse(th.Opening); Assert.IsFalse(th.CardShown);
            Assert.AreEqual(leafBefore, th.LeafL.localScale.x, 1e-4f, "the door stayed open");
            Assert.Less(Vector2.Distance(body.Position, th.ResumeAt), 0.3f);
            Assert.IsFalse(PlayerInput2D.Blocked, "the controls were not returned");
            Time.captureDeltaTime = 0f;
            PlayerPrefs.DeleteKey("ochre.opening"); PlayerPrefs.DeleteKey(ThresholdEnding.PrefKey);
        }

        [UnityTest]
        public IEnumerator AFilmCanBeSkippedAndAMissingFilmFailsAtOnce()
        {
            bool? result = null;
            var p = FilmPlayer.Play(Films.Opening, ok => result = ok);
            yield return Frames(5);
            Assert.IsTrue(FilmPlayer.Playing); Assert.IsTrue(PlayerInput2D.Blocked);
            p.TestSkip = true;
            yield return Frames(3);
            p.TestSkip = true;
            for (int i = 0; i < 30 && result == null; i++) yield return null;
            Assert.AreEqual(true, result, "a skipped film should end as played");
            Assert.IsFalse(FilmPlayer.Playing);
            float t2 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t2 < 0.5f) yield return null;
            Assert.IsFalse(PlayerInput2D.Blocked, "the controls were not returned after the skip");

            result = null;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("VideoPlayer cannot play url"));
            FilmPlayer.Play(new Films.Film { Id = "nope", Title = "nope", File = "Cinematics/does_not_exist.mp4" }, ok => result = ok);
            float t0 = Time.realtimeSinceStartup;
            while (result == null && Time.realtimeSinceStartup - t0 < FilmPlayer.PrepareTimeout + 3f) yield return null;
            Assert.AreEqual(false, result, "a missing film must report failure so the caller can fall back");
            float t1 = Time.realtimeSinceStartup;                  // the controls come back after their short quarantine
            while (Time.realtimeSinceStartup - t1 < 0.5f) yield return null;
            Assert.IsFalse(PlayerInput2D.Blocked, "the controls were not returned after a failed film");
        }
    }
}
