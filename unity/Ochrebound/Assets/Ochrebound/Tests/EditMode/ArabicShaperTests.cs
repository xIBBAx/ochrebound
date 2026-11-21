using NUnit.Framework;
using Ochrebound.Core.Text;
using TMPro;
using UnityEditor;

namespace Ochrebound.Tests
{
    /// <summary>Runtime Arabic and Persian shaping, checked letter for letter against arabic_reshaper (generated once,
    /// embedded here): the town's names, lam-alef, the Persian letters, and a line that mixes numbers in.</summary>
    public class ArabicShaperTests
    {
        static readonly (string input, string expected)[] Golden =
        {
            ("\u0647\u0627\u0645\u0634", "\uFEEB\uFE8E\uFEE3\uFEB6"),
            ("\u0633\u0648\u0642\u0020\u0627\u0644\u0648\u0631\u0642", "\uFEB3\uFEEE\uFED5\u0020\uFE8D\uFEDF\uFEEE\uFEAD\uFED5"),
            ("\u062F\u0627\u0631\u0020\u0627\u0644\u0637\u0628\u0627\u0639\u0629", "\uFEA9\uFE8D\uFEAD\u0020\uFE8D\uFEDF\uFEC4\uFE92\uFE8E\uFECB\uFE94"),
            ("\u062F\u0627\u0631\u0020\u0627\u0644\u0646\u0633\u062E", "\uFEA9\uFE8D\uFEAD\u0020\uFE8D\uFEDF\uFEE8\uFEB4\uFEA6"),
            ("\u0642\u0646\u0637\u0631\u0629", "\uFED7\uFEE8\uFEC4\uFEAE\uFE93"),
            ("\u06A9\u0627\u0631\u06AF\u0627\u0647", "\uFB90\uFE8E\uFEAD\uFB94\uFE8E\uFEE9"),
            ("\u0628\u0631\u062C\u0020\u0627\u0644\u0631\u0633\u0645", "\uFE91\uFEAE\uFE9D\u0020\uFE8D\uFEDF\uFEAE\uFEB3\uFEE2"),
            ("\u062F\u0631\u0628\u0020\u0627\u0644\u0623\u0639\u0645\u062F\u0629", "\uFEA9\uFEAD\uFE8F\u0020\uFE8D\uFEF7\uFECB\uFEE4\uFEAA\uFE93"),
            ("\u0622\u0633\u0628\u0627\u062F", "\uFE81\uFEB3\uFE92\uFE8E\uFEA9"),
            ("\u0628\u0627\u062F\u06AF\u06CC\u0631", "\uFE91\uFE8E\uFEA9\uFB94\uFBFF\uFEAE"),
            ("\u0645\u0634\u0631\u0628\u064A\u0629", "\uFEE3\uFEB8\uFEAE\uFE91\uFEF4\uFE94"),
            ("\u0644\u0627", "\uFEFB"),
            ("\u0633\u0644\u0627\u0645", "\uFEB3\uFEFC\uFEE1"),
            ("\u067E\u0686\u0698\u06AF\u06A9\u06CC", "\uFB58\uFB7D\uFB8B\uFB94\uFB91\uFBFD"),
            ("\u0633\u0627\u0642\u064A\u0629", "\uFEB3\uFE8E\uFED7\uFEF4\uFE94"),
        };

        [Test]
        public void ShapesLikeTheReferenceShaper()
        {
            foreach (var (input, expected) in Golden)
                Assert.That(ArabicShaper.Shape(input), Is.EqualTo(expected), input);
        }

        [Test]
        public void VisualOrderReadsRightToLeftAndKeepsNumbers()
        {
            // "\u0633\u0648\u0642 12" (market 12): the shaped word is reversed, the number keeps its own order, and comes first on the left
            string v = ArabicShaper.Visual("\u0633\u0648\u0642 12");
            Assert.That(v, Is.EqualTo("12 " + "\uFED5\uFEEE\uFEB3"));
            Assert.That(ArabicShaper.Visual("\u0644\u0627"), Is.EqualTo("\uFEFB"), "lam-alef is one glyph");
            Assert.That(ArabicShaper.Visual(""), Is.EqualTo(""));
            Assert.That(ArabicShaper.Shape("Ochrebound"), Is.EqualTo("Ochrebound"), "Latin passes through");
        }
    

        [Test]
        public void TheAmiriAtlasCanDrawEveryShapedForm()
        {
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Ochrebound/Fonts/Amiri-Regular SDF.asset");
            Assert.That(fa, Is.Not.Null, "TypeBuilder builds the Arabic role");
            foreach (var c in ArabicShaper.AllForms)                   // every presentation form the shaper can output
                if (c >= '\uFB50') Assert.That(fa.HasCharacter(c, false, false), Is.True, $"U+{(int)c:X4}");
            Assert.That(ArabicShaper.Shape("\u0633\u0648\u0642 \u0627\u0644\u0648\u0631\u0642"), Is.Not.Empty);
            foreach (var form in ArabicShaper.Shape("\u0633\u0648\u0642 \u0627\u0644\u0648\u0631\u0642 \u06A9\u0627\u0631\u06AF\u0627\u0647 \u0644\u0627"))
                if (form != ' ') Assert.That(fa.HasCharacter(form, false, false), Is.True, $"U+{(int)form:X4}");
        }
    }
}
