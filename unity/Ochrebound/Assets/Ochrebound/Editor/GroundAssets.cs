using System.Linq;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>The ground's living extras (28 Nov 2026): imports tools/art/grass_tufts.py's tufts and leaf as sprites (pivot
    /// at the root), makes the GrassTuft material and writes Resources/World/GroundStyle.asset.
    ///     Ochrebound.EditorTools.GroundAssets.Ensure()</summary>
    public static class GroundAssets
    {
        const string Grass = "Assets/Ochrebound/Art/World/grass", Leaf = "Assets/Ochrebound/Art/World/fx_leaf.png";
        const string MatPath = Grass + "/GrassTuft.mat", StylePath = "Assets/Ochrebound/Resources/World/GroundStyle.asset";

        static Sprite Import(string path, float ppu, Vector2 pivot, int maxSize)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return null;
            bool dirty = ti.textureType != TextureImporterType.Sprite || Mathf.Abs(ti.spritePixelsPerUnit - ppu) > 0.01f || ti.spritePivot != pivot || ti.maxTextureSize != maxSize || !ti.alphaIsTransparency;
            if (dirty)
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.spritePixelsPerUnit = ppu;
                var set = new TextureImporterSettings(); ti.ReadTextureSettings(set); set.spriteAlignment = (int)SpriteAlignment.Custom; set.spriteMeshType = SpriteMeshType.FullRect; ti.SetTextureSettings(set);
                ti.spritePivot = pivot; ti.maxTextureSize = maxSize; ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        public static string Ensure()
        {
            AssetDatabase.Refresh();
            var tufts = System.IO.Directory.GetFiles(Grass, "tuft_*.png").Select(f => f.Replace('\\', '/')).OrderBy(f => f)
                .Select(f => Import(f, 480f, new Vector2(0.5f, 0.02f), 256)).Where(s => s != null).ToArray();
            var leaf = Import(Leaf, 1280f, new Vector2(0.5f, 0.5f), 64);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            var sh = Shader.Find("Ochrebound/GrassTuft");
            if (sh == null) return "GrassTuft shader not found";
            if (mat == null) { mat = new Material(sh) { name = "GrassTuft" }; AssetDatabase.CreateAsset(mat, MatPath); }
            mat.shader = sh;
            mat.SetFloat("_Sway", 0.035f); mat.SetFloat("_Flutter", 0.35f); mat.SetFloat("_Speed", 1.6f); mat.SetFloat("_Bend", 1.5f); mat.SetFloat("_Anchor", 0f);
            mat.SetFloat("_Part", 0.09f); mat.SetFloat("_PartRadius", 0.32f);
            EditorUtility.SetDirty(mat);
            if (!AssetDatabase.IsValidFolder("Assets/Ochrebound/Resources/World")) AssetDatabase.CreateFolder("Assets/Ochrebound/Resources", "World");
            var st = AssetDatabase.LoadAssetAtPath<GroundStyle>(StylePath);
            if (st == null) { st = ScriptableObject.CreateInstance<GroundStyle>(); AssetDatabase.CreateAsset(st, StylePath); }
            st.Tufts = tufts; st.GrassMaterial = mat; st.Leaf = leaf;
            EditorUtility.SetDirty(st);
            AssetDatabase.SaveAssets();
            return $"GroundStyle: {tufts.Length} tufts, material {mat.shader.name}, leaf {leaf != null}";
        }
    }
}
