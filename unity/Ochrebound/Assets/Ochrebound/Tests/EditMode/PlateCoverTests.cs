using NUnit.Framework;
using Ochrebound.Game.Rendering;
using UnityEngine;

namespace Ochrebound.Tests
{
    public sealed class PlateCoverTests
    {
        [Test]
        public void AnyTranslucencyInsideTheOffsetBoxDisablesIt()
        {
            var box = new RectInt(2, 1, 3, 2);
            var pixels = new Color32[24];
            foreach (var cell in box.allPositionsWithin)
                pixels[cell.y * 6 + cell.x].a = 255;
            Assert.That(PlateCover.IsOpaque(pixels, 6, box), Is.True);
            foreach (var cell in box.allPositionsWithin)
            {
                int i = cell.y * 6 + cell.x;
                pixels[i].a = 254;
                Assert.That(PlateCover.IsOpaque(pixels, 6, box), Is.False);
                pixels[i].a = 255;
            }
            Assert.That(PlateCover.IsOpaque(pixels, 6, new RectInt(3, 1, 4, 2)), Is.False);
        }

        [Test]
        public void SortingTiesNeverHideAPlaneBehindItself()
        {
            Assert.That(PlateCover.InFrontOf(-94), Is.EqualTo(PlateCover.Plane.Ridge));
            Assert.That(PlateCover.InFrontOf(-93), Is.EqualTo(PlateCover.Plane.Town));
            Assert.That(PlateCover.InFrontOf(-83), Is.EqualTo(PlateCover.Plane.Press));
            Assert.That(PlateCover.InFrontOf(-33), Is.EqualTo(PlateCover.Plane.None));
            Assert.That(PlateCover.InFrontOf(0), Is.EqualTo(PlateCover.Plane.None));
        }

        [Test]
        public void WindowsHoldsAndReplacementArtRestoreTheBackgroundImmediately()
        {
            var go = new GameObject("Proof");
            var cameraObject = new GameObject("Proof view");
            var tex = new Texture2D(16, 16);
            var art = Sprite.Create(tex, new Rect(0, 0, 16, 16), Vector2.zero, 1f);
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 1f;
                camera.pixelRect = new Rect(0, 0, 128, 128);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = art;
                r.sortingOrder = -33;
                var cover = go.AddComponent<PlateCover>();
                cover.Bake(r, new Rect(2, 3, 4, 3), PlateCover.Plane.Press, new Rect(.1f, .1f, .4f, .4f));
                go.transform.position = new Vector3(7, 2, 0);
                var expected = new Vector4(9, 5, 13, 8);
                var block = new MaterialPropertyBlock();
                foreach (var cut in new[] { "_NightCut0", "_NightCut1", "_NightCut2", "_ReliefRect" })
                {
                    r.GetPropertyBlock(block);
                    block.SetVector(cut, new Vector4(.5f, .2f, .8f, .6f));
                    r.SetPropertyBlock(block);
                    Assert.That(cover.InteriorFor(camera), Is.EqualTo(expected));
                    block.SetVector(cut, new Vector4(.49f, .2f, .8f, .6f));
                    r.SetPropertyBlock(block);
                    Assert.That(cover.InteriorFor(camera), Is.EqualTo(Vector4.zero));
                    block.SetVector(cut, Vector4.zero);
                    r.SetPropertyBlock(block);
                }
                block.SetFloat("_Warp", .001f);
                r.SetPropertyBlock(block);
                Assert.That(cover.InteriorFor(camera), Is.EqualTo(Vector4.zero));
                block.SetFloat("_Warp", 0f);
                r.SetPropertyBlock(null);
                Assert.That(cover.InteriorFor(camera), Is.EqualTo(Vector4.zero));
                r.SetPropertyBlock(block);
                r.forceRenderingOff = true;
                Assert.That(cover.InteriorFor(camera), Is.EqualTo(Vector4.zero));
                r.forceRenderingOff = false;
                Assert.That(cover.InteriorFor(camera), Is.EqualTo(expected));
                r.sprite = null;
                Assert.That(cover.InteriorFor(camera), Is.EqualTo(Vector4.zero));
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(art);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
