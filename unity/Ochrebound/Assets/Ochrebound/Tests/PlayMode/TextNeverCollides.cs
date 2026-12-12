using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Ochrebound.Core.Story;
using Ochrebound.Game;
using Ochrebound.Game.Story;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ochrebound.Tests
{
    public class TextNeverCollides
    {
        static void Measure(string state)
        {
            Canvas.ForceUpdateCanvases();
            var letters = new List<(Rect rect, TMP_Text text)>();
            foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
                float alpha = t.color.a;
                foreach (var c in t.GetComponentsInParent<Canvas>()) if (!c.enabled) alpha = 0;
                foreach (var g in t.GetComponentsInParent<CanvasGroup>())
                {
                    if (!g.enabled) continue;
                    alpha *= g.alpha;
                    if (g.ignoreParentGroups) break;
                }
                if (alpha <= .02f) continue;
                t.ForceMeshUpdate();
                for (int i = 0; i < t.textInfo.characterCount; ++i)
                {
                    var ch = t.textInfo.characterInfo[i];
                    if (!ch.isVisible || ch.color.a == 0 || i >= t.maxVisibleCharacters) continue;
                    Vector2 a = t.transform.TransformPoint(ch.bottomLeft);
                    Vector2 b = t.transform.TransformPoint(ch.topRight);
                    var bounds = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
                    foreach (var other in letters)
                        if (other.text != t && other.rect.Overlaps(bounds))
                            Assert.Fail($"{state} {Screen.width}x{Screen.height}: {other.text.transform.parent.name}/{other.text.name} {other.rect} overlaps {t.transform.parent.name}/{t.name} {bounds}");
                    letters.Add((bounds, t));
                }
            }
            Assert.That(letters.Count, Is.GreaterThan(0), state);
        }

        [UnityTest]
        public IEnumerator Desk()
        {
            StoryService.Sandboxed(StoryBeats.HatchOpen);
            var desk = ListeningDesk.Descend();
            try
            {
                yield return new WaitForSecondsRealtime(.7f);
                for (int i = 0; i < 80 && ListeningDesk.Session.Now != DeskSession.Phase.Review; i++)
                {
                    desk.Confirm();
                    yield return null;
                }
                Assert.AreEqual(DeskSession.Phase.Review, ListeningDesk.Session.Now);
                yield return new WaitForSecondsRealtime(.6f);
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(Application.dataPath, "../Logs/desk-review.png"), shot.EncodeToPNG());
                Object.Destroy(shot);
                Measure("Chapter 1 Review");
            }
            finally
            {
                Object.DestroyImmediate(desk.gameObject);
                StoryService.Sandboxed();
            }
        }
    }
}
