using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Ochrebound's type, built as TextMeshPro SDF font assets from genuine OFL files in Fonts/ (licences beside them).
    /// Roles were chosen by measurement (tools/qa/type_eval.py at the sizes the game draws them, 720p and 1080p):
    ///   Display        Cormorant Garamond SemiBold   titles, names, places, plaques (hairline 0.016 em: display sizes only)
    ///   DisplayItalic  Cormorant Garamond SemiBold Italic
    ///   Text           Newsreader 16pt Regular       lines, notices, the Atelier (hairline 0.032 em: twice Cormorant's)
    ///   TextItalic     Newsreader 16pt Italic        prompts, epithets, things a character says
    ///   TextBold       Newsreader 16pt Medium        the bold weight of Text (no faux bold)
    ///   UI             IBM Plex Sans Medium          controls, counts, footnotes (holds 12 px body at 720p)
    ///   UIBold         IBM Plex Sans SemiBold
    /// Arabic and Persian names are typeset by HarfBuzz with Amiri (tools/art/arabic_plates.py), not by TMP, which has
    /// no complex-script shaper. Atlases are static and pre-filled with Charset (every character the game writes; the
    /// type gate checks that), so text never stalls on a glyph at runtime; Plex is the fallback for symbols.
    /// </summary>
    public static class TypeBuilder
    {
        public enum Role { Display, DisplayItalic, Text, TextItalic, TextBold, UI, UIBold, Arabic }

        const string Fonts = ProjectSetup.Root + "/Fonts";
        const int Version = 1;
        sealed class Spec { public string File; public int Sample, Pad, Atlas; public string Chars; }
        static readonly Dictionary<Role, Spec> Specs = new Dictionary<Role, Spec>
        {
            { Role.Display,       new Spec { File = "CormorantGaramond-SemiBold.otf",       Sample = 96, Pad = 10, Atlas = 2048 } },
            { Role.DisplayItalic, new Spec { File = "CormorantGaramond-SemiBoldItalic.otf", Sample = 96, Pad = 10, Atlas = 2048 } },
            { Role.Text,          new Spec { File = "Newsreader16pt-Regular.ttf",           Sample = 72, Pad = 8,  Atlas = 2048 } },
            { Role.TextItalic,    new Spec { File = "Newsreader16pt-Italic.ttf",            Sample = 72, Pad = 8,  Atlas = 2048 } },
            { Role.TextBold,      new Spec { File = "Newsreader16pt-Medium.ttf",            Sample = 72, Pad = 8,  Atlas = 2048 } },
            { Role.UI,            new Spec { File = "IBMPlexSans-Medium.ttf",               Sample = 64, Pad = 7,  Atlas = 2048 } },
            { Role.UIBold,        new Spec { File = "IBMPlexSans-SemiBold.ttf",             Sample = 64, Pad = 7,  Atlas = 2048 } },
            // runtime Arabic and Persian (Core.Text.ArabicShaper's presentation forms); fixed names use HarfBuzz plates
            { Role.Arabic,        new Spec { File = "Amiri-Regular.ttf",                    Sample = 64, Pad = 7,  Atlas = 2048, Chars = Ochrebound.Core.Text.ArabicShaper.AllForms + " 0123456789.,:;!?()-\u060C\u061B\u061F" } },
        };

        /// <summary>Printable ASCII, Latin-1, Latin Extended-A, the dotted consonants and ayn/hamza marks of the
        /// transliterations (ṭ ḥ ṣ ḍ ẓ ʿ ʾ), typographic punctuation and the arrows the prompts use.</summary>
        public static string Charset
        {
            get
            {
                var sb = new StringBuilder();
                for (int c = 0x20; c <= 0x7E; c++) sb.Append((char)c);
                for (int c = 0xA0; c <= 0xFF; c++) sb.Append((char)c);
                for (int c = 0x100; c <= 0x17F; c++) sb.Append((char)c);
                sb.Append("ḌḍḤḥṢṣṬṭẒẓʿʾ");
                sb.Append("‘’‚“”„–—…•′″€™←↑→↓");
                return sb.ToString();
            }
        }

        static string Key(Spec s) => $"{Version}|{s.File}|{s.Sample}|{s.Pad}|{s.Atlas}|{Fnv(s.Chars ?? Charset):x8}";
        static uint Fnv(string t) { uint h = 2166136261; foreach (char c in t) { h ^= c; h *= 16777619; } return h; }
        static string AssetPath(Spec s) => $"{Fonts}/{Path.GetFileNameWithoutExtension(s.File)} SDF.asset";
        static string StampPath => Path.Combine(Application.dataPath, "Ochrebound/Fonts/type_build.txt");

        public static TMP_FontAsset Get(Role r) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath(Specs[r]));

        /// <summary>Build (or keep, when nothing changed) every role, then wire weights and fallbacks.</summary>
        public static void BuildAll()
        {
            if (Shader.Find("TextMeshPro/Distance Field") == null) { Debug.LogWarning("Ochrebound: TMP shaders missing; run setup again"); return; }
            var stamps = File.Exists(StampPath) ? File.ReadAllLines(StampPath).Select(l => l.Split('\t')).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1])
                                                : new Dictionary<string, string>();
            foreach (var kv in Specs)
            {
                var path = AssetPath(kv.Value);
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path) != null && stamps.TryGetValue(kv.Key.ToString(), out var k) && k == Key(kv.Value)) continue;
                Build(kv.Key, kv.Value);
                stamps[kv.Key.ToString()] = Key(kv.Value);
            }
            File.WriteAllLines(StampPath, stamps.Select(p => p.Key + "\t" + p.Value));

            // real weights instead of faux bold / slanted italics; Plex catches any symbol a serif lacks
            // fallbacks: Plex for symbols, then Cormorant, which alone carries the ayn (ʿ) of the transliterations
            var ui = Get(Role.UI); var disp = Get(Role.Display);
            Pair(disp, italic: Get(Role.DisplayItalic), bold: null, ui);
            Pair(Get(Role.DisplayItalic), italic: null, bold: null, ui, disp);
            Pair(Get(Role.Text), italic: Get(Role.TextItalic), bold: Get(Role.TextBold), ui, disp);
            Pair(Get(Role.TextItalic), italic: null, bold: null, ui, disp);
            Pair(Get(Role.TextBold), italic: null, bold: null, ui, disp);
            Pair(ui, italic: null, bold: Get(Role.UIBold), disp);
            Pair(Get(Role.UIBold), italic: null, bold: null, disp);
            AssetDatabase.SaveAssets();
        }

        static void Pair(TMP_FontAsset fa, TMP_FontAsset italic, TMP_FontAsset bold, params TMP_FontAsset[] fallbacks)
        {
            if (fa == null) return;
            var table = fa.fontWeightTable;
            if (italic != null) table[4].italicTypeface = italic;
            if (bold != null) table[7].regularTypeface = bold;
            fa.fallbackFontAssetTable = fallbacks.Where(f => f != null && f != fa).ToList();
            EditorUtility.SetDirty(fa);
        }

        static void Build(Role role, Spec s)
        {
            string fontPath = $"{Fonts}/{s.File}";
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null) { Debug.LogError($"Ochrebound: missing font {fontPath}"); return; }
            string path = AssetPath(s);
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path) != null) AssetDatabase.DeleteAsset(path);
            var fa = TMP_FontAsset.CreateFontAsset(font, s.Sample, s.Pad, GlyphRenderMode.SDFAA, s.Atlas, s.Atlas, AtlasPopulationMode.Dynamic, true);
            string stem = Path.GetFileNameWithoutExtension(s.File);
            fa.name = stem + " SDF";
            AssetDatabase.CreateAsset(fa, path);
            fa.material.name = stem + " SDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.TryAddCharacters(s.Chars ?? Charset, out string missing);
            int n = 0;
            foreach (var tex in fa.atlasTextures)
            {
                if (tex == null || AssetDatabase.Contains(tex)) continue;
                tex.name = $"{stem} Atlas {n++}";
                AssetDatabase.AddObjectToAsset(tex, fa);
            }
            fa.atlasPopulationMode = AtlasPopulationMode.Static;   // pre-filled: no runtime glyph rendering, no hitches
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            int lacking = string.IsNullOrEmpty(missing) ? 0 : missing.Length;
            Debug.Log($"Ochrebound: type {role} = {stem}: {fa.characterTable.Count} characters in {fa.atlasTextures.Length} atlas(es), {lacking} not in the font (fallback)");
        }
    }
}
