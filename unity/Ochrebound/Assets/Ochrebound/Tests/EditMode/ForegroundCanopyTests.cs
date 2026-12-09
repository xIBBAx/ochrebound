using System.IO;
using NUnit.Framework;
using Ochrebound.Core.Performance;
using Ochrebound.Game.World;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>The near canopy's rules (9 Dec 2026, ForegroundCanopy): every piece it hangs exists with real alpha; its
    /// paint reaches no lower than MaxDrop of the street frame (the walking lane, the doors and the stalls stay clear); its
    /// covered paint is lit, never the near-black of the retired framing leaves; the colour under its clear texels is bled
    /// from the leaves (so the defocus mips never pull a dark fringe); and the defocus is off on the two lower tiers and under
    /// one mip on the fuller ones.</summary>
    public class ForegroundCanopyTests
    {
        static Color32[] Read(string name, out int w, out int h)
        {
            var path = "Assets/Ochrebound/Resources/Foreground/" + name + ".png";
            Assert.That(File.Exists(path), Is.True, path + " exists");
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            Assert.That(t.LoadImage(File.ReadAllBytes(path)), Is.True);
            w = t.width; h = t.height;
            var px = t.GetPixels32();          // row 0 = the bottom
            Object.DestroyImmediate(t);
            return px;
        }

        [Test]
        public void PiecesHangHighLitAndBled()
        {
            foreach (var name in ForegroundCanopy.Textures)
            {
                var px = Read(name, out int w, out int h);
                int lowest = h, covered = 0, dark = 0, clear = 0, darkUnder = 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var c = px[y * w + x];
                        float lum = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                        if (c.a > 128) { covered++; if (y < lowest) lowest = y; if (lum < 0.12f) dark++; }
                        else { clear++; if (lum < 0.08f) darkUnder++; }
                    }
                Assert.That(covered, Is.GreaterThan(w * h / 20), name + " has paint");
                Assert.That(clear, Is.GreaterThan(w * h / 3), name + " is a cut-out with real alpha");
                float dropM = (h - lowest) / (float)w * ForegroundCanopy.WidestPiece;
                Assert.That(dropM / ForegroundCanopy.FrameHeight, Is.LessThanOrEqualTo(ForegroundCanopy.MaxDrop),
                    $"{name} hangs {dropM:0.00} m into a {ForegroundCanopy.FrameHeight:0.00} m frame");
                Assert.That(dark / (float)covered, Is.LessThan(0.03f), name + ": no near-black mass (the retired framing leaves)");
                Assert.That(darkUnder / (float)clear, Is.LessThan(0.01f), name + ": colour bled under the clear texels");
            }
        }

        [Test]
        public void DefocusOnlyOnTheFullerTiers()
        {
            Assert.That(ForegroundCanopy.DefocusFor(QualityTier.Eco), Is.EqualTo(0f));
            Assert.That(ForegroundCanopy.DefocusFor(QualityTier.LaptopCool), Is.EqualTo(0f));
            Assert.That(ForegroundCanopy.DefocusFor(QualityTier.Balanced), Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(ForegroundCanopy.DefocusFor(QualityTier.PainterlyHigh),
                Is.GreaterThan(ForegroundCanopy.DefocusFor(QualityTier.Balanced)).And.LessThan(1f));
        }
    }
}
