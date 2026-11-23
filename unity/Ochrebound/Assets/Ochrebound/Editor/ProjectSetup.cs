using System.IO;
using System.Reflection;
using Ochrebound.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Makes the project from nothing, repeatably: URP with the 2D renderer, the new Input System, linear
    /// colour, layers, the shared movement tuning, imported character art, materials and the Gate scenes.
    /// Run through the Unity CLI: unity run PROJECT -- -executeMethod Ochrebound.EditorTools.ProjectSetup.Run
    /// </summary>
    public static class ProjectSetup
    {
        public const string Root = "Assets/Ochrebound";
        public const string Settings = Root + "/Settings";
        public const string Materials = Root + "/Materials";
        public const int WorldLayer = 8;

        public static void Run()
        {
            Directory.CreateDirectory(Settings);
            Directory.CreateDirectory(Materials);
            Directory.CreateDirectory(Root + "/Scenes");
            Pipeline();
            Player();
            Layers();
            Tuning();
            TextureImports();
            SelectSceneBuilder.ImportTmpEssentials();
            TypeBuilder.BuildAll();
            _ = PaperSprite;
            CharacterArtImporter.ImportAll();
            AudioBankBuilder.Build();
            MakeMaterials();
            AssetDatabase.SaveAssets();
            GateRoomBuilder.Build();
            SelectSceneBuilder.Build();
            WorldBuilder.Build();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SelectSceneBuilder.ScenePath, true),
                                                 new EditorBuildSettingsScene(WorldBuilder.ScenePath, true),
                                                 new EditorBuildSettingsScene(GateRoomBuilder.ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Ochrebound project set up");
        }

        static void Pipeline()
        {
            string rPath = Settings + "/Renderer2D.asset", pPath = Settings + "/URP-2D.asset";
            var r2d = AssetDatabase.LoadAssetAtPath<Renderer2DData>(rPath);
            if (r2d == null)
            {
                r2d = ScriptableObject.CreateInstance<Renderer2DData>();
                typeof(Renderer2DData).GetMethod("Reset", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(r2d, null);
                AssetDatabase.CreateAsset(r2d, rPath);
            }
            var so = new SerializedObject(r2d);
            var styles = so.FindProperty("m_LightBlendStyles");
            Debug.Log($"Ochrebound: 2D renderer light blend styles = {(styles != null ? styles.arraySize : -1)}");
            // Painterly revamp: style 2 is the sun (Multiply with Mask R: the painted world's sun term), style 3 the heroes'
            // rim (Multiply with Mask G: world masks are single-channel R, so only unmasked sprites, Ishia and Kai, take it)
            if (styles != null && styles.arraySize >= 4)
            {
                void Style(int i, string name, int mask, int mode)
                {
                    var e = styles.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("name").stringValue = name;
                    e.FindPropertyRelative("maskTextureChannel").intValue = mask;
                    e.FindPropertyRelative("blendMode").intValue = mode;
                }
                Style(2, "Sun (Multiply, mask R)", 1, 1);
                Style(3, "Rim (Multiply, mask G)", 2, 1);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(r2d);
            }
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(r2d);
                AssetDatabase.CreateAsset(urp, pPath);
            }
            urp.msaaSampleCount = 4;
            urp.renderScale = 1f;
            urp.supportsHDR = false;
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
        }

        static void Player()
        {
            PlayerSettings.enableFrameTimingStats = true;   // CPU/GPU frame times for the WS8 performance runs
            PlayerSettings.companyName = "Ibrahim Sultan";
            PlayerSettings.productName = "Ochrebound";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (ps.Length > 0)
            {
                var s = new SerializedObject(ps[0]);
                var p = s.FindProperty("activeInputHandler");
                if (p != null) { p.intValue = 1; s.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        static void Layers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            layers.GetArrayElementAtIndex(WorldLayer).stringValue = "World";
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        public const string TuningPath = Settings + "/ProtagonistMovement.asset";

        static void Tuning()
        {
            var t = AssetDatabase.LoadAssetAtPath<MovementTuningAsset>(TuningPath);
            if (t == null) { t = ScriptableObject.CreateInstance<MovementTuningAsset>(); AssetDatabase.CreateAsset(t, TuningPath); }
            EditorUtility.SetDirty(t);
        }

        static void TextureImports()
        {
            foreach (var (name, wrap) in new[] { ("scarf_tail", TextureWrapMode.Clamp), ("paper", TextureWrapMode.Repeat), ("stone", TextureWrapMode.Repeat) })
            {
                string p = $"{Root}/Art/Textures/{name}.png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = name == "stone" ? 256 : 256;
                ti.wrapMode = wrap;
                ti.mipmapEnabled = true;
                ti.filterMode = FilterMode.Trilinear;
                ti.alphaIsTransparency = name == "scarf_tail";
                var st = new TextureImporterSettings();
                ti.ReadTextureSettings(st);
                st.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(st);
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
        }

        public static Material SpriteLit => AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");
        /// <summary>The paper slip (Art/World/slip.png), imported once at 1 m wide with mips; every use sizes it with
        /// its own scale. Imported here, before any scene is built, so no builder sees a stale size.</summary>
        public static Sprite PaperSprite
        {
            get
            {
                const string path = Root + "/Art/World/slip.png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti != null && (ti.textureType != TextureImporterType.Sprite || !Mathf.Approximately(ti.spritePixelsPerUnit, 1200f) || !ti.mipmapEnabled))
                {
                    ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = 1200f; ti.mipmapEnabled = true; ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Trilinear;
                    var s = new TextureImporterSettings(); ti.ReadTextureSettings(s);
                    s.spriteAlignment = (int)SpriteAlignment.Center; s.spriteMeshType = SpriteMeshType.FullRect;
                    ti.SetTextureSettings(s); ti.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
        }

        public static Material SpriteUnlit => AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");

        /// <summary>The protagonists' material: URP 2D lit sprite plus runtime dyes per paint class (Wardrobe).</summary>
        public static Material CharacterDye => AssetDatabase.LoadAssetAtPath<Material>(Materials + "/CharacterDye.mat");

        static void MakeMaterials()
        {
            var dyeShader = Shader.Find("Ochrebound/Sprite-Lit-Dye");
            if (dyeShader != null)
            {
                string dp = Materials + "/CharacterDye.mat";
                var dm = AssetDatabase.LoadAssetAtPath<Material>(dp);
                if (dm == null) { dm = new Material(dyeShader); AssetDatabase.CreateAsset(dm, dp); }
                dm.shader = dyeShader;
                EditorUtility.SetDirty(dm);
            }
            string p = Materials + "/ScarfTail.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, p); }
            m.shader = shader;
            m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/scarf_tail.png");
            EditorUtility.SetDirty(m);
        }
    }
}
