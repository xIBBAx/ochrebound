using NUnit.Framework;
using Ochrebound.Game.Rendering;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>
    /// RenderHolds (12 Dec 2026): a hold keeps a renderer off the screen whatever its own switch does meanwhile (the High
    /// Parapet's view over the street's night stalls), owners compose (the view and a tier that drops a model), and letting
    /// go never switches anything on: the renderer is drawn exactly as its own owner left it.
    /// </summary>
    public class RenderHoldsTests
    {
        GameObject go;
        SpriteRenderer sr;
        readonly object view = new object(), tier = new object();

        [SetUp]
        public void Make()
        {
            RenderHolds.Clear();
            go = new GameObject("A street stall");
            sr = go.AddComponent<SpriteRenderer>();
        }

        [TearDown]
        public void Drop()
        {
            RenderHolds.Clear();
            if (go != null) Object.DestroyImmediate(go);
        }

        [Test]
        public void AHoldOutlastsTheRenderersOwnSwitch()
        {
            RenderHolds.Set(view, sr, true);
            Assert.That(RenderHolds.Drawn(sr), Is.False, "held: off the screen");
            sr.enabled = false; sr.enabled = true;                    // the night fades the stall in under the view
            Assert.That(sr.enabled, Is.True);
            Assert.That(RenderHolds.Drawn(sr), Is.False, "its owner switching it on does not draw it while it is held");
            RenderHolds.Set(view, sr, false);
            Assert.That(RenderHolds.Drawn(sr), Is.True, "let go: drawn by its own switch");
            Assert.That(RenderHolds.Count, Is.EqualTo(0));
        }

        [Test]
        public void LettingGoSwitchesNothingOn()
        {
            RenderHolds.Set(view, sr, true);
            sr.enabled = false;                                       // the hour turned the stall off meanwhile
            RenderHolds.Set(view, sr, false);
            Assert.That(sr.forceRenderingOff, Is.False, "nobody holds it");
            Assert.That(sr.enabled, Is.False, "still off, as its owner left it");
            Assert.That(RenderHolds.Drawn(sr), Is.False);
        }

        [Test]
        public void TheLastOwnerToLetGoDecides()
        {
            RenderHolds.Set(view, sr, true);
            RenderHolds.Set(tier, sr, true);
            RenderHolds.Set(view, sr, false);
            Assert.That(RenderHolds.Drawn(sr), Is.False, "the tier still holds it");
            Assert.That(RenderHolds.Holds(tier, sr), Is.True);
            Assert.That(RenderHolds.Holds(view, sr), Is.False);
            RenderHolds.Set(tier, sr, false);
            Assert.That(RenderHolds.Drawn(sr), Is.True, "nobody holds it now");
        }

        [Test]
        public void OneOwnerHoldingTwiceIsOneHold()
        {
            RenderHolds.Set(view, sr, true);
            RenderHolds.Set(view, sr, true);
            RenderHolds.Set(view, sr, false);
            Assert.That(RenderHolds.Held(sr), Is.False, "one let go undoes one owner's hold, however often it was asked for");
            Assert.That(RenderHolds.Drawn(sr), Is.True);
            RenderHolds.Set(view, sr, false);                         // letting go again changes nothing
            Assert.That(RenderHolds.Drawn(sr), Is.True);
        }

        [Test]
        public void ADestroyedRendererLeavesNoHoldBehind()
        {
            RenderHolds.Set(view, sr, true);
            Object.DestroyImmediate(go); go = null;                   // the street unloaded under the view
            Assert.That(RenderHolds.Count, Is.EqualTo(1));
            RenderHolds.Set(view, sr, false);                         // the view lets go of what it held as it goes
            Assert.That(RenderHolds.Count, Is.EqualTo(0), "the entry goes with the renderer");
        }

        [Test]
        public void OpaqueInteriorTracksThePlateAndVanishesWithItsCoverage()
        {
            var camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.pixelRect = new Rect(0, 0, 1024, 576);
            var texture = new Texture2D(32, 32);
            var art = Sprite.Create(texture, new Rect(0, 0, 32, 32), Vector2.zero, 1);
            try
            {
                sr.sprite = art;
                var cover = go.AddComponent<PlateCover>();
                cover.Bake(sr, new Rect(1, 2, 4, 5), PlateCover.Plane.Ridge, new Rect(0, 0, 1, 1));
                go.transform.position = new Vector3(1, -1);
                go.transform.localScale = new Vector3(2, 2, 1);
                var expected = new Vector4(3, 3, 11, 13);
                Assert.AreEqual(expected, cover.InteriorFor(camera));
                RenderHolds.Set(view, sr, true);
                Assert.AreEqual(Vector4.zero, cover.InteriorFor(camera));
                RenderHolds.Set(view, sr, false);
                Assert.AreEqual(expected, cover.InteriorFor(camera));
                sr.flipX = true;
                Assert.AreEqual(Vector4.zero, cover.InteriorFor(camera));
                sr.flipX = false;
                sr.color = new Color(1, 1, 1, .999f);
                Assert.AreEqual(Vector4.zero, cover.InteriorFor(camera));
                sr.color = Color.white;
                sr.sortingOrder++;
                Assert.AreEqual(Vector4.zero, cover.InteriorFor(camera));
                sr.sortingOrder--;
                camera.cullingMask = 0;
                Assert.AreEqual(Vector4.zero, cover.InteriorFor(camera));
                camera.cullingMask = -1;
                camera.orthographicSize = 100000f;
                Assert.AreEqual(Vector4.zero, cover.InteriorFor(camera));
                camera.orthographicSize = 5f;
                Assert.AreEqual(expected, cover.InteriorFor(camera));
                sr.sprite = null;
                Assert.AreEqual(Vector4.zero, cover.InteriorFor(camera));
            }
            finally
            {
                Object.DestroyImmediate(art);
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void NothingIsHeldForNobody()
        {
            RenderHolds.Set(null, sr, true);
            RenderHolds.Set(view, null, true);
            Assert.That(RenderHolds.Count, Is.EqualTo(0));
            Assert.That(RenderHolds.Drawn(sr), Is.True);
        }
    }
}
