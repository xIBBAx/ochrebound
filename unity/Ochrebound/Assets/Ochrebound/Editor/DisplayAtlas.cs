using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Ochrebound.EditorTools
{
    /// <summary>Compile the same original outlines that supply the web folio. The
    /// live web camera needs no second title atlas in memory during the handoff.</summary>
    public static class DisplayAtlas
    {
        const string Folder = "Assets/Ochrebound/Fonts/";
        const string Roman = " ',./0123456789:?ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz·’\u00a7◆";
        const string Italic = " ,.ABEGILNOQSTabcdefghiklmnoprstuvwy";

        [MenuItem("Ochrebound/Menu/Bake Ochrebound Display")]
        public static void Bake()
        {
            AssetDatabase.Refresh();
            Compile("OchreboundDisplay", Roman, 108, 1024);
            Compile("OchreboundDisplay-Italic", Italic, 80, 512);
        }

        static void Compile(string family, string letters, int pointSize, int side)
        {
            string path = Folder + family + " SDF.asset";
            var font = AssetDatabase.LoadAssetAtPath<Font>(Folder + family + ".ttf");
            if (font == null) throw new FileNotFoundException("Run tools/fonts/build_ochrebound_display.py", family);
            var next = TMP_FontAsset.CreateFontAsset(font, pointSize, 10, GlyphRenderMode.SDFAA,
                side, side, AtlasPopulationMode.Dynamic, false);
            if (next == null || !next.TryAddCharacters(letters, out string missing, true))
                throw new InvalidDataException("Incomplete display atlas for " + family);
            next.name = family + " SDF";
            next.atlasPopulationMode = AtlasPopulationMode.Static;
            next.material.name = next.name + " Material";
            next.atlasTexture.name = family + " Atlas";
            var current = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (current == null)
            {
                AssetDatabase.CreateAsset(next, path);
                AssetDatabase.AddObjectToAsset(next.material, next);
                AssetDatabase.AddObjectToAsset(next.atlasTexture, next);
            }
            else
            {
                // Preserve the GUID and local object IDs of any existing typesetting.
                var material = current.material;
                var texture = current.atlasTexture;
                EditorUtility.CopySerialized(next.atlasTexture, texture);
                next.atlasTextures = new[] { texture };
                next.material.mainTexture = texture;
                EditorUtility.CopySerialized(next.material, material);
                next.material = material;
                EditorUtility.CopySerialized(next, current);
                EditorUtility.SetDirty(material);
                EditorUtility.SetDirty(texture);
                next = current;
            }
            EditorUtility.SetDirty(next);
            AssetDatabase.SaveAssets();
            Debug.Log($"Ochrebound Display: {family} {next.characterTable.Count} glyphs, {next.atlasPopulationMode}, {side}px");
        }
    }
}