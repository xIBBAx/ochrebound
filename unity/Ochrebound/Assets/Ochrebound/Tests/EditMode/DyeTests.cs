using NUnit.Framework;
using Ochrebound.Game;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>The dye maths the shader runs (Sprite-Lit-Dye DyeTap), checked on the CPU with DyeApplier's own vector:
    /// cloth painted at its class colour becomes exactly the dye, painted values scale with it, and ink is never dyed.</summary>
    public class DyeTests
    {
        static Vector3 Lin(Color c) => new Vector3(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b));
        static float Y(Vector3 c) => 0.2126f * c.x + 0.7152f * c.y + 0.0722f * c.z;
        static readonly Vector3 Ink = Lin(new Color(0x2a / 255f, 0x1c / 255f, 0x17 / 255f));

        static Vector3 Tap(Vector3 c, float k, Vector3 w)        // the shader's DyeTap, term for term
        {
            var r = w * (Y(c) - Y(Ink) * k) + DyeApplier.PaintKeep * (c - Ink * k) + Ink * k;
            return Vector3.Max(r, Vector3.zero);
        }

        static (Color dye, Color cls) Pair(string item)
        {
            var d = Wardrobe.Find(item);
            var cls = d.Character == "kai" ? (d.Class == "coat" ? new Color(0.1f, 0.12f, 0.2f) : new Color(0.55f, 0.25f, 0.15f))
                                           : (d.Class == "scarf" ? new Color(0.5618f, 0.1608f, 0.1147f) : new Color(0.2069f, 0.2647f, 0.2216f));
            return (d.Srgb, cls);
        }

        [Test]
        public void ClothAtItsClassColourBecomesTheDye()
        {
            foreach (var d in Wardrobe.Dyes)
            {
                if (d.Original) continue;
                var (dye, cls) = Pair(d.Item);
                var got = Tap(Lin(cls), 0f, DyeApplier.TransferVector(dye, cls));
                Assert.That(Vector3.Distance(got, Lin(dye)), Is.LessThan(1e-4f), d.Item);
            }
        }

        [Test]
        public void PaintedShadowKeepsItsValue()
        {
            var (dye, cls) = Pair("scarf_indigo");
            var w = DyeApplier.TransferVector(dye, cls);
            var lit = Tap(Lin(cls), 0f, w); var shade = Tap(Lin(cls) * 0.4f, 0f, w);
            Assert.That(Y(shade) / Y(lit), Is.EqualTo(0.4f).Within(1e-4f), "a shadow at 40% stays at 40% of the dyed colour");
        }

        [Test]
        public void InkIsNeverDyed()
        {
            foreach (var d in Wardrobe.Dyes)
            {
                if (d.Original) continue;
                var (dye, cls) = Pair(d.Item);
                Assert.That(Vector3.Distance(Tap(Ink, 1f, DyeApplier.TransferVector(dye, cls)), Ink), Is.LessThan(1e-4f), d.Item);
            }
        }

        [Test]
        public void EveryDyeNamesARealSlotAndTheCatalogSellsIt()
        {
            var c = Ochrebound.Core.Progress.Catalog.Milestone1();
            foreach (var d in Wardrobe.Dyes)
            {
                Assert.That(c.Items.ContainsKey(d.Item), d.Item + " is in the catalog");
                Assert.That(c.Items[d.Item].Slot, Is.EqualTo(d.Slot), d.Item);
                Assert.That(Wardrobe.Slots(d.Character), Does.Contain(d.Slot), d.Item);
            }
        }
    }
}
