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

        // ---- "Before the choice": the illustrated prologue (Core.Cinema.Prologue), over the title, first run only ----------
        static Sprite PrologueSprite(string path, float ppu, Vector2 pivot)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp == null) return null;
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu; imp.mipmapEnabled = false; imp.alphaIsTransparency = true;
            imp.maxTextureSize = 4096; imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.filterMode = FilterMode.Bilinear;
            var st = new TextureImporterSettings(); imp.ReadTextureSettings(st); st.spriteAlignment = (int)SpriteAlignment.Custom; st.spritePivot = pivot; imp.SetTextureSettings(st);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Ochrebound.Game.Cinema.CinematicDirector BuildPrologue(GameObject camGo, Camera cam, TMP_FontAsset display, TMP_FontAsset text, TMP_FontAsset ui, Sprite paper)
        {
            string dir = ProjectSetup.Root + "/Art/Prologue";
            if (!File.Exists(dir + "/prologue.json")) { Debug.Log("Ochrebound: no prologue art yet"); return null; }
            float viewW = cam.orthographicSize * 2f * 16f / 9f, planeW = viewW * 1.32f, ppu = 2400f / planeW;
            var held = new GameObject("Prologue (camera)").AddComponent<ScreenAnchor>();
            held.transform.SetParent(camGo.transform, false);
            held.Viewport = new Vector2(0.5f, 0.5f); held.BaseOrtho = cam.orthographicSize; held.Depth = 4f;
            held.Place(cam.orthographicSize, 16f / 9f);
            var root = new GameObject("Prologue").transform; root.SetParent(held.transform, false);
            var scene = root.gameObject.AddComponent<Ochrebound.Game.Cinema.PrologueScene>();
            scene.Bank = AssetDatabase.LoadAssetAtPath<Ochrebound.Game.Audio.SoundBank>(AudioBankBuilder.BankPath);
            int order = 200;
            SpriteRenderer SR(string name, Sprite sp, Transform parent, Vector3 at, int sort)
            {
                var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = at;
                var r = go.AddComponent<SpriteRenderer>(); r.sprite = sp; r.sortingOrder = sort;
                r.sharedMaterial = ProjectSetup.SpriteUnlit; return r;
            }
            var backdrop = new[] { new Color(0.24f, 0.18f, 0.14f), new Color(0.80f, 0.84f, 0.87f), new Color(0.93f, 0.84f, 0.74f) };
            var beds = new[] { "lamp_hiss", "wind", "wind" };
            float[] par = { 0.35f, 0.7f, 1.25f };
            var tabs = new Ochrebound.Game.Cinema.PrologueScene.Tableau[3];
            for (int i = 0; i < 3; i++)
            {
                string t = $"t{i + 1}";
                var tr = new GameObject($"Tableau {t}").transform; tr.SetParent(root, false);
                var planes = new System.Collections.Generic.List<Ochrebound.Game.Cinema.PrologueScene.Plane>();
                var bd = SR("Backdrop", paper, tr, new Vector3(0, 0, 0.3f), order);
                bd.drawMode = SpriteDrawMode.Tiled; bd.size = new Vector2(planeW * 1.3f, planeW); bd.color = backdrop[i];
                planes.Add(new Ochrebound.Game.Cinema.PrologueScene.Plane { Sprite = bd, Parallax = 0.1f });
                string[] names = { "bg", "mid", "near" };
                for (int k = 0; k < 3; k++)
                {
                    var sp = PrologueSprite($"{dir}/{t}_{names[k]}.png", ppu, new Vector2(0.5f, 0.5f));
                    if (sp == null) continue;
                    var r = SR($"{t} {names[k]}", sp, tr, new Vector3(0, 0, 0.2f - 0.05f * k), order + 1 + k * 3);
                    planes.Add(new Ochrebound.Game.Cinema.PrologueScene.Plane { Sprite = r, Parallax = par[k] });
                }
                if (i == 2)   // the two, on the terrace (positions projected through tableau 3's camera: feet at y -1.69, height 1.75)
                {
                    foreach (var (file, x) in new[] { ("ishia_pro_read", -1.8f), ("kai_pro_watch", 1.54f) })
                    {
                        var sp = PrologueSprite($"{dir}/{file}.png", 256f, new Vector2(0.5f, 0.111f));   // the painted sole line (pivot_px 512 of 576)
                        if (sp == null) continue;
                        var r = SR(file, sp, tr, new Vector3(x, -1.69f, 0.08f), order + 5);
                        r.transform.localScale = Vector3.one * 1.29f;
                        planes.Add(new Ochrebound.Game.Cinema.PrologueScene.Plane { Sprite = r, Parallax = par[1] });
                        if (file.StartsWith("ishia"))
                        {
                            // the Unfinished Atlas open between her hands: a madder-red cover and its cream page edge
                            var cover = SR("Atlas (cover)", paper, tr, new Vector3(x + 0.21f, -1.69f + 1.19f, 0.07f), order + 6);
                            cover.drawMode = SpriteDrawMode.Sliced; cover.size = new Vector2(0.09f, 0.3f); cover.color = new Color(0.56f, 0.2f, 0.15f, 1f);
                            cover.transform.localRotation = Quaternion.Euler(0, 0, -24f);
                            var pages = SR("Atlas (pages)", paper, tr, new Vector3(x + 0.17f, -1.69f + 1.2f, 0.072f), order + 6);
                            pages.drawMode = SpriteDrawMode.Sliced; pages.size = new Vector2(0.05f, 0.27f); pages.color = new Color(0.95f, 0.91f, 0.82f, 1f);
                            pages.transform.localRotation = Quaternion.Euler(0, 0, -24f);
                            planes.Add(new Ochrebound.Game.Cinema.PrologueScene.Plane { Sprite = cover, Parallax = par[1] });
                            planes.Add(new Ochrebound.Game.Cinema.PrologueScene.Plane { Sprite = pages, Parallax = par[1] });
                        }
                    }
                }
                tabs[i] = new Ochrebound.Game.Cinema.PrologueScene.Tableau { Root = tr, Planes = planes.ToArray(), Bed = beds[i], BedVolume = i == 0 ? 0.35f : 0.45f };
            }
            scene.Tableaux = tabs;
            // the lamp's warm light over the plan, from the sheet's left edge to the print (projected through tableau 1's camera)
            var dust = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/World/dust.png");
            if (dust != null)
            {
                scene.Lamp = SR("Lamp light", dust, tabs[0].Root, new Vector3(-2.1f, 0.2f, 0.01f), order + 7);
                scene.Lamp.transform.localScale = Vector3.one * (1.6f / Mathf.Max(0.01f, dust.bounds.size.x));
                scene.Lamp.color = new Color(1f, 0.82f, 0.52f, 0f);
                scene.LampFrom = new Vector3(-2.1f, 0.2f, 0.01f); scene.LampTo = new Vector3(2.8f, -0.17f, 0.01f);
            }
            // the smooth copy's corner, lifting in the draught (tableau 2; its corner projected to (3.08, 0.16))
            {
                var corner = new GameObject("Smooth copy corner").transform; corner.SetParent(tabs[1].Root, false);
                corner.localPosition = new Vector3(3.08f, 0.16f, 0.02f);
                var flap = SR("Corner flap", paper, corner, new Vector3(-0.22f, -0.22f, 0f), order + 9);
                flap.drawMode = SpriteDrawMode.Sliced; flap.size = new Vector2(0.44f, 0.44f); flap.color = new Color(0.98f, 0.98f, 0.97f, 1f);
                scene.PageCorner = corner;
                var p = new Ochrebound.Game.Cinema.PrologueScene.Plane { Sprite = flap, Parallax = par[2] };
                var list = new System.Collections.Generic.List<Ochrebound.Game.Cinema.PrologueScene.Plane>(tabs[1].Planes) { p };
                tabs[1].Planes = list.ToArray();
            }
            // the words: one quiet slip, lower left, never more than one line at a time
            var lineSlip = SR("Prologue line slip", paper, held.transform, new Vector3(-0.9f, -1.86f, -0.1f), order + 20);
            lineSlip.drawMode = SpriteDrawMode.Sliced; lineSlip.size = new Vector2(6.7f, 0.98f); lineSlip.color = new Color(1, 1, 1, 0);
            var line = Text("Prologue line", "", text, 2.0f, Vector2.zero, 0f, held.transform);
            line.transform.localPosition = new Vector3(-0.9f, -1.86f, -0.15f); line.rectTransform.sizeDelta = new Vector2(6.3f, 0.9f);
            line.textWrappingMode = TextWrappingModes.Normal;                                        // at most two lines
            line.fontStyle = FontStyles.Italic; line.sortingOrder = order + 21; line.color = new Color(InkPalette.Ink.r, InkPalette.Ink.g, InkPalette.Ink.b, 0f);
            scene.Line = line; scene.LineSlip = lineSlip;
            var wash = SR("Prologue wash", paper, held.transform, new Vector3(0, 0, -0.2f), order + 30);
            wash.drawMode = SpriteDrawMode.Tiled; wash.size = new Vector2(planeW * 1.3f, planeW); wash.color = new Color(1, 1, 1, 0);
            scene.Wash = wash;
            // captions and the skip hint, as in the opening (plate #1E1410, text #F4ECDD; hint bottom right)
            var plate = SR("Prologue caption plate", paper, held.transform, new Vector3(0, -1.2f, -0.2f), order + 31);
            plate.drawMode = SpriteDrawMode.Sliced; plate.size = new Vector2(5.4f, 0.6f); plate.color = new Color(0.118f, 0.078f, 0.063f, 0f);
            var caption = Text("Prologue caption", "", text, 2.0f, Vector2.zero, 0f, held.transform);
            caption.transform.localPosition = new Vector3(0, -1.2f, -0.25f); caption.rectTransform.sizeDelta = new Vector2(5.2f, 0.6f);
            caption.color = new Color(0.957f, 0.925f, 0.867f, 0f); caption.sortingOrder = order + 32;
            var hint = Text("Prologue skip hint", "Hold Esc to skip   \u00B7   or press it twice", ui, 1.1f, Vector2.zero, 0f, held.transform);
            hint.gameObject.AddComponent<PromptText>().Template = "Hold {skip} to skip   \u00B7   or press it twice";
            hint.alignment = TextAlignmentOptions.Right; hint.textWrappingMode = TextWrappingModes.NoWrap; hint.sortingOrder = order + 32;
            hint.rectTransform.pivot = new Vector2(1f, 0.5f); hint.transform.localPosition = new Vector3(viewW / 2f - 0.25f, -cam.orthographicSize + 0.32f, -0.25f);
            hint.color = new Color(InkPalette.Ink.r, InkPalette.Ink.g, InkPalette.Ink.b, 0f);
            var dirGo = new GameObject("Prologue director");
            var director = dirGo.AddComponent<Ochrebound.Game.Cinema.CinematicDirector>();
            director.SceneBehaviour = scene; director.AutoStart = false; director.FlowKey = "ochre.prologue"; director.ForceArg = "ochre-prologue-autoplay";
            director.Caption = caption; director.CaptionPlate = plate; director.SkipHint = hint;
            root.gameObject.SetActive(false);
            Debug.Log("Ochrebound: prologue built");
            return director;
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
            var display = TypeBuilder.Get(TypeBuilder.Role.Display);
            var text = TypeBuilder.Get(TypeBuilder.Role.Text);
            var italic = TypeBuilder.Get(TypeBuilder.Role.TextItalic);
            var ui = TypeBuilder.Get(TypeBuilder.Role.UI);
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
            atelier.Display = display; atelier.Text = text; atelier.UI = ui; atelier.Width = 4.1f;
            atelier.transform.position = new Vector3(0, 0.55f, -0.5f);
            var paperSp = ProjectSetup.PaperSprite;
            atelier.SortingOrder = 90;
            if (paperSp != null)
            {
                var pgo = new GameObject("Atelier paper"); pgo.transform.SetParent(atelier.transform, false);
                pgo.transform.localPosition = new Vector3(0, 0.02f, 0.05f);   // room above the heading (OB-15)
                atelier.Paper = pgo.AddComponent<SpriteRenderer>(); atelier.Paper.sprite = paperSp; atelier.Paper.sortingOrder = 89;
                atelier.Paper.sharedMaterial = ProjectSetup.SpriteUnlit;
                float sx = 4.5f / paperSp.bounds.size.x, sy = 3.92f / paperSp.bounds.size.y;
                pgo.transform.localScale = new Vector3(sx, sy, 1f);
            }
            atelier.gameObject.SetActive(false);
            select.Atelier = atelier;
            select.TitleText = Text("Title", "Ochrebound", display, 5.2f, new Vector2(0, 3.05f));
            select.Question = Text("Question", "Who walks the Margin this morning?", italic, 2.2f, new Vector2(0, 2.55f));
            select.Question.color = InkPalette.Soft;
            select.PressKey = Text("Press any key", "Press any key", ui, 1.3f, new Vector2(0, 0.2f));
            select.PressKey.color = InkPalette.Soft;
            select.Prompt = Text("Prompt", "Left / Right  to choose      W  the Atelier      Enter  to set off", ui, 1.3f, new Vector2(0, -1.45f), 1f);
            select.Prompt.color = InkPalette.Soft;
            select.Prompt.gameObject.AddComponent<PromptText>().Template = "{choose}  to choose      {atelier}  the Atelier      {confirm}  to set off";
            select.AtelierTab = Text("Atelier tab", "The Atelier", ui, 1.3f, new Vector2(0, -0.25f), 0f);
            {
                var sp = ProjectSetup.PaperSprite;                          // a paper tab under it, so it reads on the stone
                var tabPaper = new GameObject("Atelier tab slip").AddComponent<SpriteRenderer>();
                tabPaper.sprite = sp; tabPaper.sharedMaterial = ProjectSetup.SpriteUnlit; tabPaper.sortingOrder = select.AtelierTab.sortingOrder - 1;
                tabPaper.transform.position = new Vector3(0, -0.24f, 0.05f);
                tabPaper.transform.localScale = new Vector3(1.75f / sp.bounds.size.x, 0.42f / sp.bounds.size.y, 1f);
                tabPaper.color = new Color(1, 1, 1, 0);
                tabPaper.gameObject.AddComponent<FollowAlpha>().Source = select.AtelierTab;
            }
            select.Cam = cam;
            var ver = Text("Version", "Milestone 1", ui, 0.95f, new Vector2(3.6f, -2.3f), 1f);
            ver.color = InkPalette.Soft; ver.alignment = TextAlignmentOptions.Right; ver.gameObject.AddComponent<VersionLabel>();
            MenuBuilder.Pause(camGo, cam, cam.orthographicSize, true);
            var indep = Text("Independence", "An independent personal project. Not affiliated with or endorsed by Anthropic, OpenAI or Anomaly.", ui, 1.0f, new Vector2(0, -1.68f), 1f);
            indep.color = InkPalette.Soft;
            indep.rectTransform.sizeDelta = new Vector2(12f, 0.4f);
            var wash = new GameObject("Wash").AddComponent<SpriteRenderer>();
            wash.sprite = paper; wash.drawMode = SpriteDrawMode.Tiled; wash.size = new Vector2(30, 14); wash.sortingOrder = 100;
            wash.transform.position = new Vector3(0, 1, -1); wash.color = new Color(1, 1, 1, 0);
            select.Wash = wash;
            select.Prologue = BuildPrologue(camGo, cam, display, text, ui, paper);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Ochrebound: character select built");
        }
    }
}
