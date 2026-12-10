using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The High Parapet's lit windows at night (10 Dec 2026): every light sits on a window of the painting, none in the
    /// sky through its cut-out skyline, and the table is read in the painting's own pixels.
    /// </summary>
    public class VistaWindowTests
    {
        const string Painting = "Assets/Ochrebound/Art/HeroFrame/vista/parapet.png";

        [Test]
        public void TheTableIsWholeAndInsideThePainting()
        {
            Assert.AreEqual(0, VistaWindows.Panes.Length % 4, "panes come in fours (x, y, w, h)");
            Assert.AreEqual(0, VistaWindows.Haze.Length % 4, "haze comes in fours (x, y, w, h)");
            Assert.GreaterOrEqual(VistaWindows.Count, 80, "the town is lit, not a handful of windows");
            var seen = new HashSet<long>();
            for (int i = 0; i < VistaWindows.Count; i++)
            {
                int x = VistaWindows.Panes[i * 4], y = VistaWindows.Panes[i * 4 + 1], w = VistaWindows.Panes[i * 4 + 2], h = VistaWindows.Panes[i * 4 + 3];
                Assert.That(x > 0 && x < VistaWindows.PaintW && y > 0 && y < VistaWindows.PaintH, $"window {i} ({x}, {y}) is inside the painting");
                Assert.That(w > 0 && h > 0 && w <= 200 && h <= 300, $"window {i} ({w} x {h}) has a window's size");
                Assert.IsTrue(seen.Add((long)x * 10000 + y), $"window {i} ({x}, {y}) is listed once");
            }
            for (int i = 0; i < VistaWindows.Haze.Length / 4; i++)
            {
                int x = VistaWindows.Haze[i * 4], y = VistaWindows.Haze[i * 4 + 1];
                Assert.That(x > 0 && x < VistaWindows.PaintW && y > 0 && y < VistaWindows.PaintH, $"haze {i} is over the painting");
            }
        }

        [Test]
        public void TheGridIsThePaintingsSprite()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Painting);
            if (sprite == null) Assert.Ignore("the vista painting is not imported here (LFS not pulled)");
            Assert.AreEqual(VistaWindows.PaintW, sprite.rect.width, 0.5f, "the sprite is the painting's full width");
            Assert.AreEqual(VistaWindows.PaintH, sprite.rect.height, 0.5f, "the sprite is the painting's full height");
            Assert.AreEqual(Vector2.zero, (Vector2)sprite.bounds.min, "pivot bottom-left, as NightOfTheBasin places the lights");
        }

        [Test]
        public void EveryWindowSitsOnPaint()
        {
            string file = Path.GetFullPath(Painting);
            var bytes = File.Exists(file) ? File.ReadAllBytes(file) : null;
            if (bytes == null || bytes.Length < 1024) Assert.Ignore("the vista painting is an LFS pointer here");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(tex.LoadImage(bytes), "the painting decodes");
                // the painting sits at the bottom-left of its padded texture; Texture2D rows count up from the bottom
                for (int i = 0; i < VistaWindows.Count; i++)
                {
                    int x = VistaWindows.Panes[i * 4], y = VistaWindows.Panes[i * 4 + 1];
                    float a = tex.GetPixel(x, VistaWindows.PaintH - 1 - y).a;
                    Assert.Greater(a, 0.5f, $"window {i} ({x}, {y}) is on the painting, not in the sky behind its cut-out skyline");
                }
            }
            finally { Object.DestroyImmediate(tex); }
        }
    }
}
