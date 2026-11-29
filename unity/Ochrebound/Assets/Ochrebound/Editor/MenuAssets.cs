using System.IO;
using System.Linq;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// The main menu's assets (28 Nov 2026): Resources/Menu/MenuStyle.asset (fonts, the painted layers from
    /// tools/art/menu_plate.py, the ink birds, the chronicle's table) and the desktop Boot scene the player starts in (a
    /// camera only: Game/Menu/MenuRoot draws the title over it and loads the street in the background). The painted layers
    /// serve the desktop title only (the web page draws its own from tools/web/menu), so on WebGL they import at 32 px.
    ///     Ochrebound.EditorTools.MenuAssets.Ensure()
    /// </summary>
    public static class MenuAssets
    {
        public const string Dir = "Assets/Ochrebound/Resources/Menu", StylePath = Dir + "/MenuStyle.asset";
        public const string BootScenePath = "Assets/Ochrebound/Scenes/Boot.unity";

        [MenuItem("Ochrebound/Menu/Ensure menu assets")]
        public static string Ensure()
        {
            AssetDatabase.Refresh();
            var log = new System.Text.StringBuilder();
            foreach (var f in Directory.GetFiles(Dir, "*.png"))
            {
                var p = f.Replace('\\', '/');
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                // the loading runner's drawings shrink on small screens: mip levels keep the silhouette clean (each drawing sits
                // in its own padded cell, so a mip never bleeds one drawing into the next)
                bool mips = p.EndsWith("/runner.png") || p.EndsWith("/runner_ready.png");
                if (ti.mipmapEnabled != mips) { ti.mipmapEnabled = mips; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                bool data = p.EndsWith("bleed.png");                          // the bleed order is data, not colour
                if (ti.sRGBTexture == data) { ti.sRGBTexture = !data; dirty = true; }
                // the two marks (the engraved wordmark, the postcard's corner mark) are ink on transparency: their colour is
                // bled under the clear texels so scaling never draws a dark fringe
                bool mark = p.EndsWith("wordmark.png") || p.EndsWith("postcard_mark.png") || p.EndsWith("/runner.png") || p.EndsWith("/runner_ready.png")
                            || p.EndsWith("place_ribbon.png") || p.EndsWith("place_sigils.png");
                if (ti.alphaIsTransparency != mark) { ti.alphaIsTransparency = mark; dirty = true; }
                if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                var st = ti.GetPlatformTextureSettings("Standalone");
                if (!st.overridden || st.format != TextureImporterFormat.BC7 || st.maxTextureSize != 4096)
                { st.overridden = true; st.format = TextureImporterFormat.BC7; st.maxTextureSize = 4096; st.compressionQuality = 100; ti.SetPlatformTextureSettings(st); dirty = true; }
                // on the web the page draws the title and the loader, so the menu's paintings and the runner ship as 32 px stubs;
                // what the game itself draws there keeps its size: the postcard's mark, the place cards' vellum and sigils
                int webMax = p.EndsWith("postcard_mark.png") || p.EndsWith("place_ribbon.png") || p.EndsWith("place_sigils.png") ? 1024 : 32;
                var wg = ti.GetPlatformTextureSettings("WebGL");
                if (!wg.overridden || wg.maxTextureSize != webMax)
                { wg.overridden = true; wg.maxTextureSize = webMax; wg.format = TextureImporterFormat.RGBA32; ti.SetPlatformTextureSettings(wg); dirty = true; }
                if (dirty) { ti.SaveAndReimport(); log.Append("imported ").Append(p).Append('\n'); }
            }
            var style = AssetDatabase.LoadAssetAtPath<MenuStyle>(StylePath);
            if (style == null) { style = ScriptableObject.CreateInstance<MenuStyle>(); AssetDatabase.CreateAsset(style, StylePath); log.Append("created MenuStyle\n"); }
            style.Serif = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Ochrebound/Fonts/CormorantGaramond-SemiBold SDF.asset");
            style.SerifItalic = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Ochrebound/Fonts/CormorantGaramond-SemiBoldItalic SDF.asset");
            // the Folio (tools/art/menu_folio.py): the ink drawing, its watercolour twin and the order pigment bleeds in
            style.PlateBase = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/folio.png");
            style.PlateColour = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/folio_colour.png");
            style.Bleed = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/bleed.png");
            style.Wordmark = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/wordmark.png");   // tools/web/brand.py + brand_raster.mjs
            style.PlateLand = null;
            style.Clouds = new Texture2D[0];
            style.BleedMaterial = EnsureMaterial(Dir + "/InkBleed.mat", "Ochrebound/UI/InkBleed");
            style.SketchMaterial = EnsureMaterial(Dir + "/SepiaSketch.mat", "Ochrebound/UI/SepiaSketch");
            style.Layers = AssetDatabase.LoadAssetAtPath<TextAsset>(Dir + "/layers.json");
            style.Chronicle = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Ochrebound/Resources/Story/chronicle_act1.json");
            style.Birds = Enumerable.Range(0, 64).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Ochrebound/Art/HeroFrame/B_bird_{i}.png"))
                .Where(s => s != null).ToArray();
            EditorUtility.SetDirty(style);
            AssetDatabase.SaveAssets();
            log.Append($"MenuStyle: serif {style.Serif != null}, italic {style.SerifItalic != null}, folio {style.PlateBase != null}, colour {style.PlateColour != null}, bleed {style.Bleed != null}, bleedMat {style.BleedMaterial != null}, sketchMat {style.SketchMaterial != null}, birds {style.Birds.Length}, chronicle {style.Chronicle != null}\n");
            log.Append(EnsureMusic());
            log.Append(EnsureBootScene());
            return log.ToString();
        }

        /// <summary>The OST (audio/ost/README.md, approved 28 Nov 2026): the street theme streams on the desktop and loads on
        /// demand everywhere (StreetMusic asks for it under the gold); the title's theme plays only on the desktop (the web
        /// page plays its own copy), so on WebGL it imports as a minimal mono placeholder.</summary>
        public static string EnsureMusic()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var (path, webUsed) in new[] { ("Assets/Ochrebound/Resources/Audio/street_theme.ogg", true), ("Assets/Ochrebound/Resources/Audio/menu_theme.ogg", false) })
            {
                if (!(AssetImporter.GetAtPath(path) is AudioImporter ai)) { sb.Append("missing ").Append(path).Append('\n'); continue; }
                ai.loadInBackground = true;
                var d = ai.defaultSampleSettings; d.loadType = AudioClipLoadType.Streaming; d.compressionFormat = AudioCompressionFormat.Vorbis; d.quality = 0.6f; d.preloadAudioData = false;
                ai.defaultSampleSettings = d;
                var w = ai.GetOverrideSampleSettings("WebGL");
                w.loadType = AudioClipLoadType.CompressedInMemory; w.compressionFormat = AudioCompressionFormat.AAC; w.preloadAudioData = false;
                w.quality = webUsed ? 0.6f : 0.01f;
                ai.forceToMono = false;
                ai.SetOverrideSampleSettings("WebGL", w);
                ai.SaveAndReimport();
                sb.Append($"music {path}: streaming (desktop), WebGL AAC q{w.quality:0.00}\n");
            }
            return sb.ToString();
        }

        static Material EnsureMaterial(string path, string shader)
        {
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError("MenuAssets: shader not found " + shader); return null; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The Boot scene: one camera clearing to the night ink (never saved over the open scene).</summary>
        public static string EnsureBootScene()
        {
            if (File.Exists(BootScenePath)) return "Boot scene present\n";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var cam = new GameObject("Boot camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color32(0x12, 0x0C, 0x09, 0xFF);
            cam.orthographic = true; cam.cullingMask = 0;
            SceneManager.MoveGameObjectToScene(cam.gameObject, scene);
            EditorSceneManager.SaveScene(scene, BootScenePath);
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.Refresh();
            return "Boot scene created\n";
        }
    }
}
