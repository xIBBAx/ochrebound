using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>The two vista paintings padded to a power of two for the web's BC7 with mips (tools/art/pad_web_pot.py, 8 Dec
    /// 2026): the texture is a power of two on both sides, the sprite the scene draws is the painting's own rect at the
    /// bottom-left with a (0, 0) pivot and the painting's pixels per metre, so the quad never shows the padding, and the web
    /// import is BC7 with mips at full size.</summary>
    public class WebTexturePaddingTests
    {
        const string Vista = "Assets/Ochrebound/Art/HeroFrame/vista/";

        [System.Serializable] class VistaJ { public float px_per_m; public int[] px; }

        static bool Pot(int n) => n > 0 && (n & (n - 1)) == 0;

        static void AssertPadded(string file, string sprite, int w, int h, float ppu)
        {
            var ti = AssetImporter.GetAtPath(Vista + file) as TextureImporter;
            Assert.That(ti, Is.Not.Null, file);
            ti.GetSourceTextureWidthAndHeight(out int tw, out int th);
            Assert.That(Pot(tw) && Pot(th), Is.True, $"{file} is {tw}x{th}, not a power of two on both sides");
            Assert.That(tw >= w && th >= h, Is.True, $"{file} {tw}x{th} is smaller than the painting {w}x{h}");

            Sprite sp = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Vista + file)) if (o is Sprite s && s.name == sprite) sp = s;
            Assert.That(sp, Is.Not.Null, $"{file} has a sprite named {sprite}");
            Assert.That(sp.rect, Is.EqualTo(new Rect(0, 0, w, h)), $"{file}: the sprite is the painting's own rect, bottom-left");
            Assert.That(sp.pivot, Is.EqualTo(Vector2.zero), $"{file}: the pivot stays at the painting's bottom-left corner");
            Assert.That(sp.pixelsPerUnit, Is.EqualTo(ppu).Within(0.01f), $"{file}: pixels per metre unchanged");

            var web = ti.GetPlatformTextureSettings("WebGL");
            Assert.That(web.overridden, Is.True, $"{file} has a WebGL override");
            Assert.That(web.format, Is.EqualTo(TextureImporterFormat.BC7), $"{file} ships as BC7 on the web");
            Assert.That(web.maxTextureSize, Is.GreaterThanOrEqualTo(Mathf.Max(tw, th)), $"{file} is never downscaled on the web");
            Assert.That(ti.mipmapEnabled, Is.True, $"{file} keeps its mips");
        }

        [Test]
        public void ParapetIsPaddedAndDrawsOnlyThePainting()
        {
            var j = JsonUtility.FromJson<VistaJ>(File.ReadAllText(Path.Combine(Application.dataPath, "..", Vista + "parapet.json")));
            Assert.That(j.px, Is.Not.Null.And.Length.EqualTo(2), "parapet.json gives the painting's px");
            AssertPadded("parapet.png", "parapet", j.px[0], j.px[1], j.px_per_m);
        }

        /// <summary>The ridge is padded with transparent pixels (it is a cut-out: WorldLit discards alpha 0, so the larger quad
        /// adds nothing to the frame) and keeps its single full-texture sprite with the (0, 0) pivot, so the painting stays at
        /// the bottom-left corner where it always stood.</summary>
        [Test]
        public void AshkarRidgeIsPaddedWithClearPixelsAndStaysPut()
        {
            const string file = "mend_ashkar_ridge.png"; const int w = 3114, h = 898;
            var ti = AssetImporter.GetAtPath(Vista + file) as TextureImporter;
            Assert.That(ti, Is.Not.Null);
            ti.GetSourceTextureWidthAndHeight(out int tw, out int th);
            Assert.That(Pot(tw) && Pot(th) && tw >= w && th >= h, Is.True, $"{file} is {tw}x{th}");
            Assert.That(ti.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(ti.spritePivot, Is.EqualTo(Vector2.zero), "pivot at the bottom-left corner");
            var web = ti.GetPlatformTextureSettings("WebGL");
            Assert.That(web.overridden && web.format == TextureImporterFormat.BC7 && web.maxTextureSize >= tw, Is.True, "BC7 at full size on the web");

            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.That(t.LoadImage(File.ReadAllBytes(Path.Combine(Application.dataPath, "..", Vista + file))), Is.True);
            var px = t.GetPixels32(); Object.DestroyImmediate(t);
            Assert.AreEqual(tw * th, px.Length);
            Assert.AreEqual(-1, FirstLeak(px, tw, th, w, h), $"{file} has a visible pixel in its padding");
        }

        // Row zero is the bottom. The right and top padding include the first
        // pixel outside the painted rectangle, even at one unit of alpha.
        static int FirstLeak(Color32[] pixels, int width, int height, int paintedWidth, int paintedHeight)
        {
            for (int y = 0; y < height; y++)
                for (int x = y >= paintedHeight ? 0 : paintedWidth; x < width; x++)
                    if (pixels[y * width + x].a != 0) return y * width + x;
            return -1;
        }

        [TestCase(5, 0)]
        [TestCase(5, 2)]
        [TestCase(0, 3)]
        [TestCase(4, 3)]
        [TestCase(7, 3)]
        public void OneVisiblePaddingPixelIsDetected(int x, int y)
        {
            var pixels = new Color32[8 * 4];
            pixels[2 * 8 + 4].a = 255;
            Assert.AreEqual(-1, FirstLeak(pixels, 8, 4, 5, 3));
            int index = y * 8 + x;
            pixels[index].a = 1;
            Assert.AreEqual(index, FirstLeak(pixels, 8, 4, 5, 3));
        }
    }
}
