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
        public void NothingIsHeldForNobody()
        {
            RenderHolds.Set(null, sr, true);
            RenderHolds.Set(view, null, true);
            Assert.That(RenderHolds.Count, Is.EqualTo(0));
            Assert.That(RenderHolds.Drawn(sr), Is.True);
        }
    }
}
