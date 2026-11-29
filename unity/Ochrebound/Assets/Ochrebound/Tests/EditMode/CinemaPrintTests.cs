using NUnit.Framework;
using Ochrebound.Game.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Tests
{
    /// <summary>The film print (27 Nov 2026): the giant-laugh weight eases in and out and can never stick, the grain
    /// tile is zero-mean with the spread the shader decodes, and the print really is on the renderer every quality level
    /// (and so the web build) uses, with a script Unity can load and a shader that compiles.</summary>
    public class CinemaPrintTests
    {
        [SetUp] public void Clean() => CinemaPrint.ResetState();
        [TearDown] public void After() => CinemaPrint.ResetState();

        /// <summary>The dry warm air toward the Eastern Scar (29 Nov 2026): none by the Door, all of it from the Scar on,
        /// rising smoothly (never a step) in between.</summary>
        [Test]
        public void TheAirWarmsTowardTheEasternScarAndNowhereElse()
        {
            Assert.That(CinemaPrint.AirWarmth(13f), Is.EqualTo(0f), "the Door");
            Assert.That(CinemaPrint.AirWarmth(CinemaPrint.AirFrom), Is.EqualTo(0f));
            Assert.That(CinemaPrint.AirWarmth(50f), Is.GreaterThan(0.9f), "the Eastern Scar (47-53 m)");
            Assert.That(CinemaPrint.AirWarmth(59.95f), Is.EqualTo(1f), "the Walled-Up Arch beyond it");
            float last = 0f, maxStep = 0f;
            for (float x = 30f; x <= 60f; x += 0.1f) { float w = CinemaPrint.AirWarmth(x); Assert.That(w, Is.GreaterThanOrEqualTo(last)); maxStep = Mathf.Max(maxStep, w - last); last = w; }
            Assert.That(maxStep, Is.LessThan(0.02f), "no visible step over 10 cm of walking");
        }

        [Test]
        public void TheTitansLaughComesInAndLiftsAgain()
        {
            Assert.That(CinemaPrint.Dread, Is.EqualTo(0f));
            CinemaPrint.Laugh(titan: true);
            CinemaPrint.Step(CinemaPrint.DreadIn * 0.5f);
            Assert.That(CinemaPrint.Dread, Is.EqualTo(0.5f).Within(1e-4f), "half way in, eased");
            CinemaPrint.Step(CinemaPrint.DreadIn);
            Assert.That(CinemaPrint.Dread, Is.EqualTo(CinemaPrint.DreadTitan).Within(1e-4f));
            CinemaPrint.Settle();
            CinemaPrint.Step(CinemaPrint.DreadOut * 0.5f);
            Assert.That(CinemaPrint.Dread, Is.EqualTo(0.5f).Within(1e-4f), "lifts slower than it came");
            CinemaPrint.Step(CinemaPrint.DreadOut);
            Assert.That(CinemaPrint.Dread, Is.EqualTo(0f));
        }

        [Test]
        public void TheKingAndQueenWeighLessThanTheTitan()
        {
            CinemaPrint.Laugh(titan: false);
            CinemaPrint.Step(CinemaPrint.DreadIn);
            Assert.That(CinemaPrint.Dread, Is.EqualTo(CinemaPrint.DreadRoyal).Within(1e-4f));
            Assert.That(CinemaPrint.DreadRoyal, Is.LessThan(CinemaPrint.DreadTitan));
            CinemaPrint.Laugh(titan: true);                        // the Titan laughs over a royal laugh: the heavier one wins
            CinemaPrint.Step(0.1f);
            Assert.That(CinemaPrint.Dread, Is.EqualTo(CinemaPrint.DreadTitan).Within(1e-4f));
        }

        [Test]
        public void ALaughThatNeverEndsLiftsByItself()
        {
            CinemaPrint.Laugh(titan: true);
            for (float t = 0; t < CinemaPrint.DreadHoldCap + CinemaPrint.DreadOut + 1f; t += 1f / 30f) CinemaPrint.Step(1f / 30f);
            Assert.That(CinemaPrint.Dread, Is.EqualTo(0f), "a scene reset mid-laugh must not leave the frame dark");
        }

        [Test]
        public void GrainIsZeroMeanWithTheSpreadTheShaderDecodes()
        {
            var tex = CinemaPrint.MakeGrain(readable: true);
            try
            {
                Assert.That(tex.wrapMode, Is.EqualTo(TextureWrapMode.Repeat));
                var px = tex.GetPixels32();
                for (int c = 0; c < 4; c++)
                {
                    double m = 0, v = 0;
                    foreach (var p in px) m += p[c] / 255.0;
                    m /= px.Length;
                    foreach (var p in px) { double x = p[c] / 255.0 - m; v += x * x; }
                    double sd = System.Math.Sqrt(v / px.Length);
                    Assert.That(m, Is.EqualTo(0.5).Within(0.004), $"channel {c} mean");
                    Assert.That(sd, Is.EqualTo(0.156).Within(0.006), $"channel {c} spread");
                }
            }
            finally { Object.DestroyImmediate(tex); }
        }

        [Test]
        public void ThePrintIsOnTheRendererEveryQualityLevelUses()
        {
            var data = AssetDatabase.LoadAssetAtPath<Renderer2DData>("Assets/Ochrebound/Settings/Renderer2D.asset");
            Assert.That(data, Is.Not.Null);
            CinemaPrintFeature print = null;
            foreach (var f in data.rendererFeatures)
            {
                Assert.That(f, Is.Not.Null, "a renderer feature that does not load (missing script)");
                if (f is CinemaPrintFeature p) print = p;
            }
            Assert.That(print, Is.Not.Null, "the print is not on the 2D renderer");
            Assert.That(print.isActive, Is.True);
            Assert.That(MonoScript.FromScriptableObject(print), Is.Not.Null, "its script must resolve or a build drops it");
            Assert.That(print.PrintShader, Is.Not.Null);
            Assert.That(print.PrintShader.passCount, Is.EqualTo(4));
            Assert.That(ShaderUtil.ShaderHasError(print.PrintShader), Is.False);

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Ochrebound/Settings/URP-2D.asset");
            Assert.That(urp, Is.Not.Null);
            for (int q = 0; q < QualitySettings.count; q++)
                Assert.That(QualitySettings.GetRenderPipelineAssetAt(q), Is.SameAs(urp), $"quality level {q} uses another pipeline");
            var so = new SerializedObject(urp);
            var list = so.FindProperty("m_RendererDataList");
            Assert.That(list.arraySize, Is.GreaterThan(0));
            Assert.That(list.GetArrayElementAtIndex(so.FindProperty("m_DefaultRendererIndex").intValue).objectReferenceValue, Is.SameAs(data));
        }
    }
}
