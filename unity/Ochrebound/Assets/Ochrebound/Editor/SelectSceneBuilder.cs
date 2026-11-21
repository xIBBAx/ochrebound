using System.IO;
using Ochrebound.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

namespace Ochrebound.EditorTools
{
    /// <summary>Builds the roster, the type (TMP font assets from the OFL fonts in Fonts/) and the
    /// character-select scene: two people on a terrace in morning light, chosen by light and posture.</summary>
    public static class SelectSceneBuilder
    {
        public const string ScenePath = ProjectSetup.Root + "/Scenes/CharacterSelect.unity";
        const string RosterPath = ProjectSetup.Root + "/Settings/Roster.asset";
        const string Fonts = ProjectSetup.Root + "/Fonts";
        static readonly Color Ink = new Color(0.165f, 0.11f, 0.09f);

        public static void ImportTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            string pkg = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(pkg, false);
            AssetDatabase.Refresh();
            Debug.Log("Ochrebound: imported TMP Essential Resources");
        }

        public static CharacterRoster LoadOrCreateRoster()
        {
            var r = AssetDatabase.LoadAssetAtPath<CharacterRoster>(RosterPath);
            if (r == null) { r = ScriptableObject.CreateInstance<CharacterRoster>(); AssetDatabase.CreateAsset(r, RosterPath); }
            r.Entries = new[]
            {
                new CharacterRoster.Entry { Id = "ishia", DisplayName = "Ishia Sahar", Epithet = "the archivist’s daughter",
                    Line = "She touches before she reads the label.", ScarfTail = true,
                    Art = AssetDatabase.LoadAssetAtPath<CharacterArt>(CharacterArtImporter.Root + "/Ishia/IshiaArt.asset") },
                new CharacterRoster.Entry { Id = "kai", DisplayName = "Kai Sahar", Epithet = "the cartographer’s son",
                    Line = "He maps before he walks.", ScarfTail = false,
                    Art = AssetDatabase.LoadAssetAtPath<CharacterArt>(CharacterArtImporter.Root + "/Kai/KaiArt.asset") },
            };
            EditorUtility.SetDirty(r);
            return r;
        }

        static TMP_FontAsset FontAsset(string ttf)
        {
            string path = $"{Fonts}/{ttf} SDF.asset";
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa != null) return fa;
            var font = AssetDatabase.LoadAssetAtPath<Font>($"{Fonts}/{ttf}.ttf");
            if (font == null || Shader.Find("TextMeshPro/Distance Field") == null)
            {
                Debug.LogWarning($"Ochrebound: font {ttf} not ready (font or TMP shader missing); run setup again");
                return null;
            }
            fa = TMP_FontAsset.CreateFontAsset(font, 96, 10, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            fa.name = ttf + " SDF";
            AssetDatabase.CreateAsset(fa, path);
            fa.material.name = ttf + " SDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            foreach (var tex in fa.atlasTextures) { tex.name = ttf + " Atlas"; AssetDatabase.AddObjectToAsset(tex, fa); }
            fa.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;!?'’–—-/()");
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        static TextMeshPro Text(string name, string s, TMP_FontAsset f, float size, Vector2 pos, float alpha = 1f, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var t = go.AddComponent<TextMeshPro>();
            if (f != null) t.font = f;
            t.text = s;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(Ink.r, Ink.g, Ink.b, alpha);
            t.rectTransform.sizeDelta = new Vector2(6f, 1f);
            t.sortingOrder = 30;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        public static void Build()
        {
            var display = FontAsset("Fraunces-Display-SemiBold");
            var text = FontAsset("Literata-Text-Regular");
            var italic = FontAsset("Literata-Text-Italic");
            var roster = LoadOrCreateRoster();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var stone = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/Textures/stone.png");
            var paper = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/Textures/paper.png");

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 2.5f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.937f, 0.898f, 0.812f);
            camGo.transform.position = new Vector3(0, 0.95f, -10);
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.AddComponent<SceneFrameCapture>();

            var sun = new GameObject("Morning (global)").AddComponent<Light2D>();
            sun.lightType = Light2D.LightType.Global; sun.intensity = 0.62f; sun.color = new Color(1f, 0.95f, 0.88f);

            var bg = new GameObject("Paper").AddComponent<SpriteRenderer>();
            bg.sprite = paper; bg.drawMode = SpriteDrawMode.Tiled; bg.size = new Vector2(30, 14); bg.sortingOrder = -100;
            bg.transform.position = new Vector3(0, 2, 5);
            // the paper is not lit: lamps light people and stone, never a glow on the page
            bg.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
            var terrace = new GameObject("Terrace").AddComponent<SpriteRenderer>();
            terrace.sprite = stone; terrace.drawMode = SpriteDrawMode.Tiled; terrace.size = new Vector2(30, 0.32f);
            terrace.sharedMaterial = ProjectSetup.SpriteLit; terrace.sortingOrder = -10;
            terrace.transform.position = new Vector3(0, -0.16f, 0);   // a ledge; the names sit on paper below it

            var select = new GameObject("Character select").AddComponent<CharacterSelect>();
            var cands = new CharacterSelect.Candidate[roster.Entries.Length];
            for (int i = 0; i < roster.Entries.Length; i++)
            {
                var e = roster.Entries[i];
                float x = i == 0 ? -1.45f : 1.45f;
                var root = new GameObject(e.DisplayName).transform;
                root.position = new Vector3(x, 0, 0);
                var vis = new GameObject("Visual"); vis.transform.SetParent(root, false);
                if (i == 1) vis.transform.localScale = new Vector3(-1, 1, 1);   // they face each other
                var sr = vis.AddComponent<SpriteRenderer>(); sr.sharedMaterial = ProjectSetup.CharacterDye != null ? ProjectSetup.CharacterDye : ProjectSetup.SpriteLit; sr.sortingOrder = 10;
                var fa = vis.AddComponent<FrameAnimator>(); fa.Art = e.Art;
                var dye = vis.AddComponent<DyeApplier>(); dye.Animator = fa; dye.CharacterOverride = e.Id;
                var lamp = new GameObject("Lamp").AddComponent<Light2D>();
                lamp.transform.position = new Vector3(x * 0.85f, 2.3f, 0);
                lamp.lightType = Light2D.LightType.Point; lamp.pointLightOuterRadius = 2.6f; lamp.pointLightInnerRadius = 0.5f;
                lamp.color = new Color(1f, 0.86f, 0.66f); lamp.intensity = 0.4f;
                cands[i] = new CharacterSelect.Candidate
                {
                    Id = e.Id, Root = root, Anim = fa, Sprite = sr, Lamp = lamp, WalkDirection = i == 0 ? 1f : -1f, Dye = dye,
                    Name = Text("Name", e.DisplayName, display, 3.4f, new Vector2(x, -0.56f)),
                    Epithet = Text("Epithet", e.Epithet, italic, 2.1f, new Vector2(x, -0.88f)),
                    Line = Text("Line", e.Line, text, 1.7f, new Vector2(x, -1.13f)),
                };
            }
            select.Candidates = cands;
            var atelier = new GameObject("Atelier").AddComponent<Atelier>();
            atelier.Display = display; atelier.Text = text; atelier.Width = 3.6f;
            atelier.transform.position = new Vector3(0, 0.55f, -0.5f);
            var paperSp = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/World/slip.png");
            if (paperSp != null)
            {
                var pgo = new GameObject("Atelier paper"); pgo.transform.SetParent(atelier.transform, false);
                pgo.transform.localPosition = new Vector3(0, -0.15f, 0.05f);
                atelier.Paper = pgo.AddComponent<SpriteRenderer>(); atelier.Paper.sprite = paperSp; atelier.Paper.sortingOrder = 59;
                float sx = 3.9f / paperSp.bounds.size.x, sy = 3.75f / paperSp.bounds.size.y;
                pgo.transform.localScale = new Vector3(sx, sy, 1f);
            }
            atelier.gameObject.SetActive(false);
            select.Atelier = atelier;
            Text("Title", "Ochrebound", display, 5.2f, new Vector2(0, 3.05f));
            Text("Question", "Who walks the Margin this morning?", italic, 2.2f, new Vector2(0, 2.55f), 0.85f);
            Text("Prompt", "Left / Right  to choose      W / Y  the Atelier      Enter / A  to set off", text, 1.5f, new Vector2(0, -1.45f), 0.7f);
            var indep = Text("Independence", "An independent personal project. Not affiliated with or endorsed by Anthropic, OpenAI or Anomaly.", text, 1.05f, new Vector2(0, -1.66f), 0.45f);
            indep.rectTransform.sizeDelta = new Vector2(12f, 0.4f);
            var wash = new GameObject("Wash").AddComponent<SpriteRenderer>();
            wash.sprite = paper; wash.drawMode = SpriteDrawMode.Tiled; wash.size = new Vector2(30, 14); wash.sortingOrder = 100;
            wash.transform.position = new Vector3(0, 1, -1); wash.color = new Color(1, 1, 1, 0);
            select.Wash = wash;
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Ochrebound: character select built");
        }
    }
}
