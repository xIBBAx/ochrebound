using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>
    /// Zero system fonts (owner, 28 Nov 2026: "zero AI slop, fonts included"; Stage B, 29 Nov: 0 runtime font leaks).
    /// TextMeshPro's default is the brand serif and no LiberationSans sits anywhere in a fallback chain; every character a
    /// live runtime string can put on screen is in the brand atlases (a static atlas has no source font, so a missing glyph
    /// draws a box). Found by this audit: "Pictures › Ochrebound" (Postcard) had a glyph in no atlas.
    /// </summary>
    public class FontCoverageTests
    {
        const string Fonts = "Assets/Ochrebound/Fonts/";
        const string Street = "Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity";

        /// <summary>The dropped game's scripts (owner, 26 Nov 2026: never touch it). Each is checked below to be absent from
        /// the live street, so this list can never hide a live file.</summary>
        static readonly string[] DroppedGame =
        {
            "Atelier.cs", "CharacterSelect.cs", "InkHud.cs", "MotionOverlay.cs", "FoleyPlayer.cs", "ThresholdEnding.cs",
            "PauseMenu.cs", "DevWorldStage.cs",
        };

        static TMP_FontAsset Load(string name)
        {
            var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + name + ".asset");
            Assert.That(f, Is.Not.Null, name + " exists");
            return f;
        }

        static void Chain(TMP_FontAsset f, HashSet<TMP_FontAsset> seen)
        {
            if (f == null || !seen.Add(f)) return;
            if (f.fallbackFontAssetTable != null) foreach (var g in f.fallbackFontAssetTable) Chain(g, seen);
        }

        [Test]
        public void TheDefaultFontIsTheBrandSerifAndNoChainReachesLiberationSans()
        {
            var settings = Resources.Load<TMP_Settings>("TMP Settings");
            Assert.That(settings, Is.Not.Null, "TMP Settings asset");
            Assert.That(TMP_Settings.defaultFontAsset, Is.Not.Null);
            StringAssert.Contains("Cormorant", TMP_Settings.defaultFontAsset.name, "text made without a font lands on the brand serif");
            var all = new HashSet<TMP_FontAsset>();
            Chain(TMP_Settings.defaultFontAsset, all);
            if (TMP_Settings.fallbackFontAssets != null) foreach (var f in TMP_Settings.fallbackFontAssets) Chain(f, all);
            Chain(Load("CormorantGaramond-SemiBold SDF"), all);
            Chain(Load("CormorantGaramond-SemiBoldItalic SDF"), all);
            foreach (var f in all)
            {
                StringAssert.DoesNotContain("Liberation", f.name, "no LiberationSans in any fallback chain");
                StringAssert.DoesNotContain("Arial", f.name);
                StringAssert.DoesNotContain("Roboto", f.name);
            }
        }

        [Test]
        public void TheExcludedScriptsAreNotInTheLiveStreet()
        {
            string scene = File.ReadAllText(Street);
            foreach (var name in DroppedGame)
            {
                var guids = AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(name) + " t:MonoScript", new[] { "Assets/Ochrebound/Runtime" });
                foreach (var g in guids)
                {
                    if (Path.GetFileName(AssetDatabase.GUIDToAssetPath(g)) != name) continue;
                    Assert.That(scene.Contains(g), Is.False, name + " is not in the live street");
                }
            }
        }

        [Test]
        public void EveryCharacterALiveStringCanShowIsInTheBrandAtlases()
        {
            var semi = Load("CormorantGaramond-SemiBold SDF");
            var italic = Load("CormorantGaramond-SemiBoldItalic SDF");
            var literal = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
            var escape = new Regex("\\\\u([0-9a-fA-F]{4})");
            var missing = new List<string>();
            foreach (var path in Directory.GetFiles("Assets/Ochrebound/Runtime/Game", "*.cs", SearchOption.AllDirectories))
            {
                if (System.Array.IndexOf(DroppedGame, Path.GetFileName(path)) >= 0) continue;
                int n = 0;
                foreach (var line in File.ReadAllLines(path))
                {
                    n++;
                    string code = line.TrimStart();
                    if (code.StartsWith("//") || code.StartsWith("///")) continue;
                    int cut = line.IndexOf(" // ", System.StringComparison.Ordinal);
                    string body = cut >= 0 ? line.Substring(0, cut) : line;
                    foreach (Match m in literal.Matches(body))
                    {
                        string s = escape.Replace(m.Groups[1].Value, e => ((char)System.Convert.ToInt32(e.Groups[1].Value, 16)).ToString());
                        foreach (char c in s)
                        {
                            if (c < 32 || char.IsWhiteSpace(c) || c == '\\') continue;
                            if (!semi.HasCharacter(c, true, false) || !italic.HasCharacter(c, true, false))
                                missing.Add($"U+{(int)c:X4} '{c}' in {path}:{n}");
                        }
                    }
                }
            }
            Assert.That(missing, Is.Empty, "characters no brand atlas can draw (they would show as a box):\n" + string.Join("\n", missing));
        }
    }
}
