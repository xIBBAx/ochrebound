using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ochrebound.Game;
using Ochrebound.Game.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Builds the Sunlit Margin (Stage 0) from art/spec/world/margin_stage0.json and the painted tiles in
    /// Art/World (tools/art/world_export.py). Colliders come from the same layout file Blender modelled from.
    /// </summary>
    public static class WorldBuilder
    {
        public const string ScenePath = ProjectSetup.Root + "/Scenes/SunlitMargin.unity";
        const string Art = ProjectSetup.Root + "/Art/World";
        const string Brand = ProjectSetup.Root + "/Art/Brand";
        static readonly Color Ink = new Color(0.165f, 0.11f, 0.09f);

        [Serializable] class TileJ { public string file; public float x, y, size_m; }
        [Serializable] class LayerJ { public float parallax; public TileJ[] tiles; }
        [Serializable] class PropJ { public string name, file; public float x, y, size_m; }
        [Serializable] class SolidJ { public string id, kind; public float x0, x1, top, bottom; }
        [Serializable] class PillarJ { public string id, state, brand; public float x; }
        [Serializable] class DoorLeafJ { public float x0, x1, y0, y1; }
        [Serializable] class DoorJ { public DoorLeafJ[] leaves; public DoorLeafJ light; public float px_per_m; }
        [Serializable] class InspectJ { public string id; public float x, y, radius; }
        [Serializable] class BridgeJ { public float x0, x1, deck, sag_max; public float[] posts; }
        [Serializable] class BoundsJ { public float x0, x1, y0, y1; }
        [Serializable] class SpecJ
        {
            public BoundsJ bounds; public float[] spawn; public float kill_y; public SolidJ[] solids; public BridgeJ bridge;
            public PillarJ[] pillars; public InspectJ[] inspect;
        }

        const string Clues = ProjectSetup.Root + "/Art/Clues";

        static Sprite Import(string path, float ppu, Vector2 pivot, int maxSize = 2048, bool normals = true, bool mips = false)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return null;
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = ppu; ti.mipmapEnabled = mips; ti.alphaIsTransparency = true;   // scaled-down layers need mips
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.maxTextureSize = maxSize;
            ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
            var s = new TextureImporterSettings(); ti.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.Custom; s.spritePivot = pivot; s.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
            ti.SaveAndReimport();
            string npath = path.Replace(".png", "_n.png");
            if (normals && File.Exists(npath))
            {
                var ni = (TextureImporter)AssetImporter.GetAtPath(npath);
                ni.textureType = TextureImporterType.NormalMap; ni.mipmapEnabled = false;
                // lighting normals are smooth: half resolution changes the light direction by 0.72 deg on average
                // (p95 3.7 deg; measured in WS8), a fraction of a percent of diffuse light, for a quarter of the memory
                ni.textureCompression = TextureImporterCompression.CompressedHQ; ni.maxTextureSize = Mathf.Min(maxSize, 512);
                ni.SaveAndReimport();
                var f = new SpriteDataProviderFactories(); f.Init();
                var dp = f.GetSpriteEditorDataProviderFromObject(ti); dp.InitSpriteEditorDataProvider();
                var sec = dp.GetDataProvider<ISecondaryTextureDataProvider>();
                if (sec != null) sec.textures = new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = AssetDatabase.LoadAssetAtPath<Texture2D>(npath) } };
                dp.Apply(); ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static SpriteRenderer Sprite(string name, Sprite sp, Transform parent, Vector3 pos, int order, bool lit = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp; sr.sortingOrder = order;
            if (lit) sr.sharedMaterial = ProjectSetup.SpriteLit;
            return sr;
        }

        // one paper slip, imported once at 1 m wide; every use sizes it explicitly (it used to be re-imported with a
        // different pixels-per-unit per use, and the last import silently resized every earlier one)
        static Sprite paperSprite;
        static SpriteRenderer Paper(string name, Transform parent, Vector3 pos, float width, float height, int order, bool unlit = false)
        {
            if (paperSprite == null) paperSprite = ProjectSetup.PaperSprite;
            var sr = Sprite(name, paperSprite, parent, pos, order, false);
            if (unlit) sr.sharedMaterial = ProjectSetup.SpriteUnlit;
            sr.transform.localScale = new Vector3(width / paperSprite.bounds.size.x, height / paperSprite.bounds.size.y, 1f);
            return sr;
        }

        /// <summary>A small paper tab under a floating label ("look", "the dyer"), so it reads over any painting.</summary>
        static SpriteRenderer PromptTab(TextMeshPro label)
        {
            float w = label.GetPreferredValues(label.text).x + 0.3f;
            var tab = Paper(label.name + " tab", label.transform.parent, label.transform.localPosition + new Vector3(0, 0.01f, 0.05f), w, 0.3f, label.sortingOrder - 2);
            tab.color = new Color(1, 1, 1, 0);
            return tab;
        }

        static TextMeshPro Text(string name, string s, TMP_FontAsset f, float size, Vector3 pos, Transform parent, float alpha, float width = 8f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var t = go.AddComponent<TextMeshPro>();
            if (f != null) t.font = f;
            t.text = s; t.fontSize = size; t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(Ink.r, Ink.g, Ink.b, alpha);
            t.rectTransform.sizeDelta = new Vector2(width, 1.2f); t.sortingOrder = 60;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        [Serializable] class WorkerDrawingJ { public string prop; public float t; public float hold; public string sound; public float lever; public bool has_lever; }
        [Serializable] class WorkerJ { public string name; public float loop_s; public WorkerDrawingJ[] drawings; }
        [Serializable] class WorkersJ { public WorkerJ[] workers; }

        static void Solid(Transform parent, string name, float x0, float x1, float y0, float y1)
        {
            var go = new GameObject(name) { layer = ProjectSetup.WorldLayer };
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0);
            go.AddComponent<BoxCollider2D>().size = new Vector2(x1 - x0, y1 - y0);
        }

        public const float FarScale = 0.5f, FarTargetY = 3.4f, CamYRef = 3.2f;   // CamYRef: the wide shot's usual camera height over the street   // the far town: drawn scale and where the Copyhouse window sits

        public static void Build()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
            var spec = JsonUtility.FromJson<SpecJ>(File.ReadAllText(Path.Combine(root, "art/spec/world/margin_stage0.json")));
            string artJson = Art + "/world_art.json";
            if (!File.Exists(artJson)) { Debug.LogWarning("Ochrebound: world art not exported yet"); return; }
            var art = File.ReadAllText(artJson);
            var display = TypeBuilder.Get(TypeBuilder.Role.Display);
            var text = TypeBuilder.Get(TypeBuilder.Role.Text);
            var italic = TypeBuilder.Get(TypeBuilder.Role.TextItalic);
            var ui = TypeBuilder.Get(TypeBuilder.Role.UI);
            paperSprite = null;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = CameraRigBuilder.BaseOrtho;
            // Meadow Light (owner's reference, 22 Nov): the clear colour is the cobalt sky's horizon blue
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.66f, 0.78f, 0.96f);
            camGo.transform.position = new Vector3(spec.spawn[0], spec.spawn[1] + 1.25f, -10);
            camGo.AddComponent<UniversalAdditionalCameraData>();
            // high clear sun: near-white, a little brighter than the old warm morning (the paint already carries the light)
            var sun = new GameObject("High sun (global)").AddComponent<Light2D>();
            sun.lightType = Light2D.LightType.Global; sun.intensity = 0.95f; sun.color = new Color(1f, 0.99f, 0.97f);
            new GameObject("Wind").AddComponent<WindService>();

            // sky: painted, almost fixed to the camera
            var skySp = Import(Art + "/sky.png", 128, new Vector2(0.5f, 0.5f), 2048, false);
            var skyLayer = new GameObject("Layer sky").AddComponent<ParallaxLayer>(); skyLayer.Factor = 0.96f;
            // drawn 1.9x so it covers the opening's widest lens too (OB-14: at the wide shot its left edge stood 1.9 m inside
            // the frame and the flat clear colour showed as a blue strip); a soft painted sky takes the enlargement well
            Sprite("Sky", skySp, skyLayer.transform, new Vector3(spec.spawn[0], 2.2f, 30), -100, false).transform.localScale = new Vector3(2.9f, 2.9f, 1f);

            // painted depth layers
            var orders = new Dictionary<string, int> { { "far", -60 }, { "mid", -50 }, { "near", -40 }, { "play", -10 }, { "fore", 40 } };
            var layers = new Dictionary<string, Transform>();
            foreach (var name in new[] { "far", "mid", "near", "play", "fore" })
            {
                int i = art.IndexOf($"\"{name}\":", StringComparison.Ordinal);
                if (i < 0) continue;
                var lj = JsonUtility.FromJson<LayerJ>(ExtractObject(art, i + name.Length + 3));
                var lg = new GameObject($"Layer {name}").AddComponent<ParallaxLayer>();
                lg.Factor = name == "fore" ? -0.28f : lj.parallax;   // the foreground frame passes faster than the street (128 %)
                // distant layers drawn at their perspective scale (they were modelled at play-plane size); the
                // reference heights put the Copyhouse window and the upper town's ground where the frame shows them
                float hv = CameraRigBuilder.BaseOrtho * 2.0f;                  // half the widest view (wide shot, up to 2:1)
                float camX0 = spec.bounds.x0 + hv, camX1 = spec.bounds.x1 - hv;
                if (name == "far")
                {
                    var (sc, off) = ParallaxLayer.Fit(lj.parallax, -7f, 112f, camX0, camX1, hv, 17.0f, 4.0f, CamYRef);
                    // monumental: the far town drawn larger than its strict perspective scale, so it towers over the street
                    sc = Mathf.Max(sc, FarScale);
                    off = new Vector2((1f - lj.parallax) * camX0 - hv - sc * -7f, FarTargetY - lj.parallax * CamYRef - sc * 17.0f);
                    lg.Scale = sc; lg.Offset = off;
                }
                else if (name == "mid")
                {
                    var (sc, off) = ParallaxLayer.Fit(lj.parallax, -7f, 108f, camX0, camX1, hv, 3.4f, 1.9f, CamYRef);
                    lg.Scale = sc; lg.Offset = off;
                }
                layers[name] = lg.transform;
                foreach (var t in lj.tiles)
                {
                    // the far layer is drawn at 0.26 scale: 512 px still gives 1.9 texels per screen pixel at 1080p, 1:1 at 4K
                    var sp = Import($"{Art}/{t.file}", 192, Vector2.zero, name == "far" ? 512 : 1024, true, name == "far" || name == "mid");
                    var sr = Sprite(Path.GetFileNameWithoutExtension(t.file), sp, lg.transform, new Vector3(t.x, t.y, 0), orders[name]);
                }
            }
            // Meadow Light value stack: each depth lifted toward the sunlit sky haze, its shadows periwinkle, its base in mist
            Material Haze(string id, Color haze, float h, float shade, float sat, float bright, float mist, float top, float bottom, float ink = 0f)
            {
                string path = ProjectSetup.Materials + $"/Haze_{id}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(Shader.Find("Ochrebound/SpriteHaze")); AssetDatabase.CreateAsset(m, path); }
                m.shader = Shader.Find("Ochrebound/SpriteHaze");
                m.SetColor("_HazeColor", haze); m.SetFloat("_Haze", h); m.SetColor("_ShadeColor", new Color(0.48f, 0.61f, 0.91f));
                m.SetFloat("_Shade", shade); m.SetFloat("_Saturation", sat); m.SetFloat("_Brightness", bright);
                m.SetColor("_MistColor", new Color(0.95f, 0.95f, 0.97f)); m.SetFloat("_Mist", mist); m.SetFloat("_MistTop", top); m.SetFloat("_MistBottom", bottom);
                m.SetFloat("_InkSoften", ink);
                EditorUtility.SetDirty(m);
                return m;
            }
            var skyHaze = new Color(0.90f, 0.94f, 1f);
            var stack = new Dictionary<string, Material>
            {
                { "far", Haze("far", skyHaze, 0.24f, 0.55f, 0.45f, 0.98f, 0.6f, 3.2f, 1.0f, 0.85f) },
                { "mid", Haze("mid", skyHaze, 0.12f, 0.75f, 0.65f, 0.80f, 0.45f, 3.0f, 0.8f, 0.55f) },
                { "near", Haze("near", skyHaze, 0.05f, 0.55f, 0.82f, 0.88f, 0.25f, 1.6f, -0.4f, 0.25f) },
                { "fore", Haze("fore", new Color(0.09f, 0.11f, 0.2f), 0.55f, 0f, 0.7f, 0.85f, 0f, 0f, -1f, 0f) },
            };
            foreach (var kv in stack)
                if (layers.TryGetValue(kv.Key, out var lt))
                    foreach (var r in lt.GetComponentsInChildren<SpriteRenderer>(true)) r.sharedMaterial = kv.Value;
            // the sky: rich cobalt above, brightening to icy white at the horizon behind the town
            foreach (var r in skyLayer.GetComponentsInChildren<SpriteRenderer>(true))
                r.sharedMaterial = Haze("sky", skyHaze, 0f, 0f, 1.08f, 1.0f, 0.78f, 5.6f, 1.4f);

            var play = layers.ContainsKey("play") ? layers["play"] : new GameObject("Layer play").transform;

            // collision from the layout (the same numbers Blender modelled from)
            var solids = new GameObject("Collision").transform;
            foreach (var s in spec.solids) Solid(solids, s.id, s.x0, s.x1, s.bottom, s.top);
            Solid(solids, "bridge_deck", spec.bridge.x0, spec.bridge.x1, spec.bridge.deck - 0.3f, spec.bridge.deck);

            // live props (rendered alone in Blender; the world origin is each prop's pivot)
            var props = JsonUtility.FromJson<PropListJ>("{\"props\":" + ExtractArray(art, art.IndexOf("\"props\":", StringComparison.Ordinal) + 8) + "}").props;
            Sprite PropSprite(PropJ p) => Import($"{Art}/{p.file}", 192, new Vector2(-p.x / p.size_m, -p.y / p.size_m), 1024);
            var deckSegs = new List<Transform>();
            var propRoot = new GameObject("Props").transform;
            foreach (var p in props.Where(p => p.name.StartsWith("prop_deck_")).OrderBy(p => p.name))
            {
                var sr = Sprite(p.name, PropSprite(p), propRoot, Vector3.zero, -5);
                deckSegs.Add(sr.transform);
            }
            // the wind on the GPU (Shaders/SpriteLitWind, driven by WindService): every swaying prop the Blender world
            // renders as its own sprite (grass and wildflower tufts on the walkway edge, stall awnings, drying sheets)
            Material WindMat(string id, float sway, float flutter, float speed, float bend, float anchor)
            {
                string path = ProjectSetup.Materials + $"/Wind_{id}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(Shader.Find("Ochrebound/SpriteLitWind")); AssetDatabase.CreateAsset(m, path); }
                m.shader = Shader.Find("Ochrebound/SpriteLitWind");
                m.SetFloat("_Sway", sway); m.SetFloat("_Flutter", flutter); m.SetFloat("_Speed", speed); m.SetFloat("_Bend", bend); m.SetFloat("_Anchor", anchor);
                EditorUtility.SetDirty(m);
                return m;
            }
            var windGrass = WindMat("grass", 0.07f, 0.45f, 2.1f, 1.7f, 0f);      // thin and lively, fixed at the root
            var windCloth = WindMat("cloth", 0.035f, 0.22f, 1.1f, 2.3f, 1f);     // heavy awnings: slow breathing from the rail
            var windPaper = WindMat("paper", 0.08f, 0.7f, 2.6f, 1.3f, 1f);       // drying sheets: quick, light, from the peg
            var windBanner = WindMat("banner", 0.09f, 0.5f, 1.5f, 1.4f, 1f);
            var windRoot = new GameObject("Wind props").transform;
            foreach (var p in props.Where(p => p.name.StartsWith("prop_wind_")))
            {
                bool grass = p.name.StartsWith("prop_wind_grass_"), paper = p.name.StartsWith("prop_wind_paper_");
                var sr = Sprite(p.name, PropSprite(p), windRoot, Vector3.zero, grass ? -8 : paper ? -7 : -9);
                sr.sharedMaterial = grass ? windGrass : paper ? windPaper : windCloth;
            }
            var lantern = props.FirstOrDefault(p => p.name == "prop_lantern");
            var bannerR = props.FirstOrDefault(p => p.name == "prop_banner_red");
            var bannerT = props.FirstOrDefault(p => p.name == "prop_banner_teal");
            var wheel = props.FirstOrDefault(p => p.name == "prop_wheel");
            var lanternSp = lantern != null ? PropSprite(lantern) : null;
            foreach (var (x, y) in new[] { (4.0f, 0f), (22f, 0f), (48.5f, 1.6f), (70.5f, 3.2f), (81.5f, 3.2f), (92.5f, 3.2f), (103f, 3.2f) })
            {
                if (lanternSp == null) break;
                var sr = Sprite("Lantern", lanternSp, propRoot, new Vector3(x + 0.42f, y + 2.36f, 0), -4);
                var sw = sr.gameObject.AddComponent<WindSway>(); sw.Stiffness = 22f; sw.Damping = 1.6f; sw.Gain = 3.2f; sw.MaxAngle = 18f;
                var l = new GameObject("Lantern light").AddComponent<Light2D>(); l.transform.SetParent(sr.transform, false);
                l.transform.localPosition = new Vector3(0, -0.33f, 0); l.lightType = Light2D.LightType.Point;
                l.pointLightOuterRadius = 1.8f; l.pointLightInnerRadius = 0.1f; l.intensity = 0.35f; l.color = new Color(1f, 0.82f, 0.55f);
            }
            int bi = 0;
            foreach (var (x, y) in new[] { (26.0f, 1.6f), (72.0f, 3.2f), (100.0f, 3.2f) })
            {
                var bp = (bi++ % 2 == 0) ? bannerR : bannerT;
                if (bp == null) continue;
                var sr = Sprite("Banner", PropSprite(bp), propRoot, new Vector3(x + 0.05f, y + 4.1f, 0), -6);
                sr.sharedMaterial = windBanner;                               // the cloth ripples; WindSway swings the pole end
                var sw = sr.gameObject.AddComponent<WindSway>(); sw.Stiffness = 9f; sw.Damping = 1.2f; sw.Gain = 4.5f; sw.MaxAngle = 28f;
            }
            if (wheel != null)
            {
                var sr = Sprite("Saqiya (water wheel)", PropSprite(wheel), propRoot, new Vector3(38f, -5.2f, 0), -12);
                sr.gameObject.AddComponent<Rotator>().DegreesPerSecond = -16f;
            }

            // player (the same rig as the Gate room), camera, respawn
            var body = BuildPlayer(spec.spawn, camGo, out var anim, out var driver);
            var gameplayCam = CameraRigBuilder.Build(cam, body, new Rect(spec.bounds.x0, spec.bounds.y0, spec.bounds.x1 - spec.bounds.x0, spec.bounds.y1 - spec.bounds.y0), out var camFocus);
            var flex = new GameObject("Bridge flex").AddComponent<BridgeFlex>();
            flex.Segments = deckSegs.ToArray(); flex.Posts = spec.bridge.posts; flex.Deck = spec.bridge.deck; flex.SagMax = spec.bridge.sag_max; flex.Body = body;
            var guard = new GameObject("Respawn").AddComponent<RespawnGuard>();
            guard.Body = body; guard.KillY = spec.kill_y; guard.Focus = camFocus;
            guard.Checkpoints = ReadCheckpoints(Path.Combine(root, "art/spec/world/margin_stage0.json"));

            // the town at work, and what it sounds like (every sound is caused by something on screen)
            var bank = AssetDatabase.LoadAssetAtPath<Ochrebound.Game.Audio.SoundBank>(AudioBankBuilder.BankPath);
            AddFoley(body, anim, driver, bank);
            PropJ P(string n) => props.FirstOrDefault(p => p.name == n);
            // the town at work (tools/blender/workers.py): every worker drawn pose by pose, with the set pieces their work
            // needs, and the sound of each contact on the drawing that makes it (OB-19)
            var wjPath = Path.Combine(root, "art/spec/world/workers.json");
            var workers = File.Exists(wjPath) ? JsonUtility.FromJson<WorkersJ>(File.ReadAllText(wjPath)) : null;
            WorkerAnimation Worker(string name, Vector3 at, float scale, int order, float pauseMin, float pauseMax, float volume, int seed)
            {
                var wj = workers?.workers?.FirstOrDefault(w => w.name == name);
                if (wj == null || wj.drawings == null || wj.drawings.Length == 0 || P(wj.drawings[0].prop) == null) return null;
                var sr = Sprite($"Worker {name}", PropSprite(P(wj.drawings[0].prop)), propRoot, at, order);
                sr.transform.localScale = Vector3.one * scale;
                var wa = sr.gameObject.AddComponent<WorkerAnimation>();
                wa.Drawings = wj.drawings.Where(d => P(d.prop) != null).Select(d => new WorkerAnimation.Drawing
                    { Sprite = PropSprite(P(d.prop)), Hold = d.hold, Sound = d.sound, HasLever = d.has_lever, Lever = d.lever }).ToArray();
                wa.PauseMin = pauseMin; wa.PauseMax = pauseMax; wa.Bank = bank; wa.Volume = volume; wa.Listener = body.transform; wa.Seed = seed;
                return wa;
            }
            SpriteRenderer SetPiece(string prop, Vector3 at, float scale, int order)
            {
                if (P(prop) == null) return null;
                var sr = Sprite(prop, PropSprite(P(prop)), propRoot, at, order); sr.transform.localScale = Vector3.one * scale; return sr;
            }
            // the dyer, at the front of her stall (the Atelier is hers): basket, vat, line and the lengths already dyed
            {
                var at = new Vector3(5.35f, 0f, 0f);
                SetPiece("prop_w_dyer_line", at, 1f, -6);
                float[] pegs = { 5.95f, 6.55f, 7.1f, 4.75f };
                float[] stiff = { 7f, 11f, 6f, 13f }, damp = { 1.1f, 1.5f, 0.9f, 1.7f }, gain = { 5.2f, 3.6f, 6.0f, 3.0f };   // heavier cloths swing slower
                for (int k = 0; k < 4; k++)
                {
                    var cl = SetPiece($"prop_w_cloth_{k}", new Vector3(pegs[k], 2.0f, 0f), 1f, -5);
                    if (cl == null) continue;
                    cl.sharedMaterial = windCloth;
                    var sw = cl.gameObject.AddComponent<WindSway>(); sw.Stiffness = stiff[k]; sw.Damping = damp[k]; sw.Gain = gain[k]; sw.MaxAngle = 22f;
                }
                Worker("dyer", at, 0.92f, -4, 1.2f, 3.6f, 0.5f, 11);
                SetPiece("prop_w_dyer_vat", at, 0.92f, -3);
            }
            // Orrin in the press window: his two stacks, and the press arm that follows his hands
            {
                var at = new Vector3(13.65f, 1.12f, 0f);
                SetPiece("prop_w_orrin_stacks", at, 0.88f, -10);
                Transform leverT = null;
                if (P("prop_press_lever") != null)
                {
                    var lever = Sprite("Press lever", PropSprite(P("prop_press_lever")), propRoot, new Vector3(14.35f, 2.15f, 0), -8);
                    leverT = lever.transform; leverT.localRotation = Quaternion.Euler(0, 0, 18f);
                }
                var orrin = Worker("orrin", at, 0.88f, -9, 1.0f, 3.0f, 0.62f, 23);
                if (orrin != null) orrin.Lever = leverT;
                // the counter he works behind (Blender, rendered alone): drawn in front, so he stands on his floor
                if (P("prop_press_counter") != null) Sprite("Press counter", PropSprite(P("prop_press_counter")), propRoot, Vector3.zero, -7);
            }
            // Hesper on the trestle beam under her bridge: lift, strike, listen
            Worker("hesper", new Vector3(44.6f, 0.2f, 0f), 0.85f, -6, 0.3f, 1.6f, 0.62f, 37);
            // a joiner on Kārgāh Row, planing a board on trestles in front of the workshop
            SetPiece("prop_w_joiner_bench", new Vector3(47.95f, 1.6f, 0f), 0.95f, -5);
            Worker("joiner", new Vector3(47.6f, 1.6f, 0f), 0.95f, -4, 0.8f, 2.4f, 0.45f, 41);
            // the drafter in the Drafting Tower's window: the quietest work on the route, long pauses
            Worker("drafter", new Vector3(61.25f, 5.82f, 0f), 0.74f, -9, 3.0f, 7.0f, 0.3f, 53);
            // the ends of the route, built where the body stops (OB-07, OB-08): faces = collision planes
            SetPiece("prop_end_west", new Vector3(spec.solids.First(q => q.id == "west_cliff").x1, 0f, 0f), 1f, -3);
            SetPiece("prop_end_east", new Vector3(spec.solids.First(q => q.id == "east_cliff").x0, 3.2f, 0f), 1f, -3);
            if (P("prop_comma_tail") != null)
            {
                var tail = Sprite("Comma's tail", PropSprite(P("prop_comma_tail")), propRoot, new Vector3(62.45f, 5.28f, 0), -8);
                var rp = tail.gameObject.AddComponent<RhythmicProp>();
                rp.RestAngle = 0f; rp.HitAngle = 28f; rp.DownTime = 0.18f; rp.UpTime = 0.7f; rp.Automatic = false;
                var beamGo = new GameObject("Sunbeam on the drafting table");
                beamGo.transform.position = new Vector3(61.3f, 5.6f, 0);
                var beam = beamGo.AddComponent<Light2D>();
                beam.lightType = Light2D.LightType.Point; beam.pointLightOuterRadius = 0.7f; beam.pointLightInnerRadius = 0.15f;
                beam.intensity = 0.45f; beam.color = new Color(1f, 0.9f, 0.7f);
                var sw = beamGo.AddComponent<SunbeamSweep>(); sw.MinX = 61.2f; sw.MaxX = 63.2f; sw.Period = 18f; sw.CatX = 62.2f; sw.Tail = rp;
            }
            if (bank != null)
            {
                var amb = new GameObject("Ambience").AddComponent<Ochrebound.Game.Audio.AmbienceDirector>();
                amb.Bank = bank; amb.Listener = body.transform;
                amb.Places.Add(new Ochrebound.Game.Audio.AmbienceDirector.Place { Name = "Saqiya and stream", Category = "water", X = 38f, Radius = 14f, Volume = 0.55f, Loop = true });
                amb.Places.Add(new Ochrebound.Game.Audio.AmbienceDirector.Place { Name = "Bridge timbers", Category = "bridge", X = 38f, Radius = 9f, Volume = 0.4f, IntervalMin = 4f, IntervalMax = 9f });
                if (bank.Get("town") != null)   // the market's murmur under the meadow, fading out toward the bridge
                    amb.Places.Add(new Ochrebound.Game.Audio.AmbienceDirector.Place { Name = "Market murmur", Category = "town", X = 9f, Radius = 15f, Volume = 0.16f, Loop = true });
                amb.Places.Add(new Ochrebound.Game.Audio.AmbienceDirector.Place { Name = "Notices in the wind", Category = bank.Get("paper_air") != null ? "paper_air" : "paper", X = 9f, Radius = 8f, Volume = 0.4f, IntervalMin = 2.5f, IntervalMax = 6f, OnGust = true });
                // the Pillars, each by its material (and the town hushes as the stair climbs: AmbienceDirector.TownQuiet*)
                if (bank.Get("lamp_hiss") != null)
                    amb.Places.Add(new Ochrebound.Game.Audio.AmbienceDirector.Place { Name = "Claude's lamp", Category = "lamp_hiss", X = 76f, Radius = 4.5f, Volume = 0.35f, Loop = true });
                if (bank.Get("lattice_wind") != null)
                    amb.Places.Add(new Ochrebound.Game.Audio.AmbienceDirector.Place { Name = "Wind in OpenCode's lattice", Category = "lattice_wind", X = 98f, Radius = 6f, Volume = 0.4f, Loop = true });
                foreach (var lx in new[] { 22f, 48.5f, 70.5f, 81.5f, 92.5f })
                    amb.Places.Add(new Ochrebound.Game.Audio.AmbienceDirector.Place { Name = $"Lantern {lx}", Category = "lantern", X = lx, Radius = 6f, Volume = 0.35f, IntervalMin = 3f, IntervalMax = 8f, OnGust = true });
            }

            // the Pillars: official marks on their plaques, lamps, the Claude notice
            var pillars = new GameObject("Pillars").transform;
            // Claude Code's Pillar: an authored framing shot while she stands before its door (Stage 0 notice)
            var claudeSpec = spec.pillars.FirstOrDefault(p => p.brand == "claude");
            if (claudeSpec != null)
                CameraRigBuilder.AuthoredZone("CM_Pillar_Claude", body, new Vector2(claudeSpec.x - 0.2f, 3.2f + 1.7f), CameraRigBuilder.BaseOrtho,
                                              new Rect(claudeSpec.x - 3.2f, 2.6f, 6.4f, 4.5f));
            foreach (var p in spec.pillars)
            {
                var door = new GameObject($"Pillar {p.id}").AddComponent<PillarDoor>();
                door.transform.SetParent(pillars, false);
                door.transform.position = new Vector3(p.x, 3.2f + 1.0f, 0);
                door.PillarId = p.id; door.Open = p.state == "open_signaled"; door.Body = body;
                var lamp = new GameObject("Door lamp").AddComponent<Light2D>(); lamp.transform.SetParent(door.transform, false);
                lamp.transform.localPosition = new Vector3(0, 0.6f, 0); lamp.lightType = Light2D.LightType.Point;
                lamp.pointLightOuterRadius = door.Open ? 3.2f : 2.2f; lamp.pointLightInnerRadius = 0.3f;
                lamp.intensity = door.Open ? 0.9f : 0.35f;
                lamp.color = door.Open ? new Color(1f, 0.78f, 0.48f) : new Color(0.75f, 0.85f, 0.9f);
                door.Lamp = lamp;
                // locked Pillars: their shutters are props that shudder (never open) when someone comes near
                var shutterProp = props.FirstOrDefault(q => q.name == (p.brand == "openai" ? "prop_codex_shutter" : "prop_opencode_grille"));
                if (!door.Open && shutterProp != null)
                {
                    var sh = Sprite(p.brand == "openai" ? "Codex shutter" : "OpenCode grille", PropSprite(shutterProp), door.transform,
                                    new Vector3(0, (p.brand == "openai" ? 3.55f : 3.95f) - 4.2f, -0.05f), -8);
                    door.Shutter = sh.transform;
                    door.Bank = AssetDatabase.LoadAssetAtPath<Ochrebound.Game.Audio.SoundBank>(AudioBankBuilder.BankPath);
                    door.ShutterSound = p.brand == "openai" ? (door.Bank != null && door.Bank.Get("shutter_iron") != null ? "shutter_iron" : "lantern") : "bridge";
                }
                if (p.brand == "claude")
                {
                    // two ochre thumbprints on the warm door's frame, a large one and a small one (a parent's and a child's)
                    Sprite("Thumbprint (large)", Import(Clues + "/thumb_large.png", 256f / 0.15f, new Vector2(0.5f, 0.5f), 256, false),
                           door.transform, new Vector3(0.9f, 4.95f - 4.2f, -0.05f), -7, false).transform.localRotation = Quaternion.Euler(0, 0, -8f);
                    Sprite("Thumbprint (small)", Import(Clues + "/thumb_small.png", 192f / 0.105f, new Vector2(0.5f, 0.5f), 256, false),
                           door.transform, new Vector3(0.99f, 4.62f - 4.2f, -0.05f), -7, false).transform.localRotation = Quaternion.Euler(0, 0, 6f);
                    var lg = Import(Brand + "/claude_code_logo.png", 3638f / 1.5f, new Vector2(0.5f, 0.5f), 1024, false);
                    Sprite("Claude Code logo", lg, door.transform, new Vector3(0, 6.55f - 4.2f, 0), -8, false);
                    // the town's printed notice, pinned on the warm door
                    door.NoticePaper = Paper("Notice paper", door.transform, new Vector3(0, 1.02f, -0.1f), 1.42f, 0.76f, 54);   // above the traveller's head (OB-12)
                    door.NoticePaper.color = new Color(1, 1, 1, 0);
                    door.Notice = Text("Printed notice", "The path inside is not written in this build.", text, 1.25f, new Vector3(0, 1.02f, -0.2f), door.transform, 0f, 1.16f);
                    // the threshold, where the written story stops for now: the two leaves (cut from the painted tile,
                    // art/spec/world/claude_door.json) over the doorway's light; Interact opens them (ThresholdEnding)
                    var djPath = Path.Combine(root, "art/spec/world/claude_door.json");
                    if (File.Exists(djPath))
                    {
                        var dj = JsonUtility.FromJson<DoorJ>(File.ReadAllText(djPath));
                        var th = door.gameObject.AddComponent<ThresholdEnding>();
                        th.Body = body; th.Display = display; th.Text = text; th.DoorLight = lamp;
                        th.ResumeAt = new Vector2(p.x - 3.0f, 3.2f);
                        var lightSp = Import(Art + "/props/prop_claude_doorway_light.png", dj.px_per_m, new Vector2(0f, 0f), 512, false);
                        Vector3 Local(float x, float y) => new Vector3(x - p.x, y - door.transform.position.y, -0.06f);
                        for (int k = 0; k < 2 && k < dj.leaves.Length; k++)
                        {
                            var L = dj.leaves[k];
                            bool left = k == 0;
                            var leafSp = Import(Art + $"/props/prop_claude_door_{(left ? "l" : "r")}.png", dj.px_per_m, new Vector2(left ? 0f : 1f, 0f), 512, false);
                            var leaf = Sprite(left ? "Door leaf (left)" : "Door leaf (right)", leafSp, door.transform, Local(left ? L.x0 : L.x1, L.y0), -5);
                            var glow = Sprite(left ? "Doorway light (left)" : "Doorway light (right)", lightSp, door.transform, Local(L.x0, L.y0), -6, false);
                            float lw = dj.light.x1 - dj.light.x0, lh = dj.light.y1 - dj.light.y0;
                            glow.transform.localScale = new Vector3((L.x1 - L.x0) / lw, (L.y1 - L.y0) / lh, 1f);
                            if (left) { th.LeafL = leaf.transform; th.LightL = glow; } else { th.LeafR = leaf.transform; th.LightR = glow; }
                        }
                    }
                }
                else if (p.brand == "openai")
                {
                    var lg = Import(Brand + "/openai_blossom.png", 1280f / 0.95f, new Vector2(0.5f, 0.5f), 1024, false);
                    Sprite("OpenAI mark", lg, door.transform, new Vector3(0, 8.6f - 4.2f, 0), -8, false);
                    Text("Codex plaque", "Codex", display, 2.6f, new Vector3(0, 1.75f, 0), door.transform, 0.85f, 3f);
                }
                else
                {
                    var lg = Import(Brand + "/opencode_logo.png", 600f / 0.9f, new Vector2(0.5f, 0.5f), 1024, false);
                    Sprite("OpenCode mark", lg, door.transform, new Vector3(0, 7.0f - 4.2f, 0), -8, false);
                    Text("OpenCode plaque", "OpenCode", display, 2.6f, new Vector3(0, 2.0f, 0), door.transform, 0.85f, 3f);
                }
            }

            // the dyer's stall in the Paper Market: the Atelier, opened on the player in the town itself
            {
                var panel = new GameObject("Atelier").AddComponent<Atelier>();
                panel.Display = display; panel.Text = text; panel.UI = ui; panel.Width = 4.1f;
                panel.Paper = Paper("Atelier paper", panel.transform, new Vector3(0, 0.02f, 0.05f), 4.5f, 3.92f, 59);   // room above the heading (OB-15)
                panel.gameObject.SetActive(false);
                var st = new GameObject("Dyer's stall").AddComponent<AtelierStation>();
                st.transform.position = new Vector3(6.3f, 0.9f, 0);
                st.Panel = panel; st.Body = body; st.PlayerDye = anim.GetComponent<DyeApplier>();
                st.Prompt = Text("Dyer prompt", "the dyer", italic, 1.6f, new Vector3(0, 1.45f, 0), st.transform, 0f, 2f);
                st.PromptSlip = PromptTab(st.Prompt);
            }

            // canon clues: thumbprints on the bridge posts (a pair on the first: one is tiny), the stamped smooth page,
            // chalk outlines where the town means to build next
            var clueRoot = new GameObject("Clues").transform;
            var tl = Import(Clues + "/thumb_large.png", 256f / 0.15f, new Vector2(0.5f, 0.5f), 256, false);
            var ts = Import(Clues + "/thumb_small.png", 192f / 0.105f, new Vector2(0.5f, 0.5f), 256, false);
            float deck = spec.bridge.deck;
            Sprite("Post thumbprint (large)", tl, clueRoot, new Vector3(spec.bridge.posts[0] + 0.02f, deck + 0.68f, 0), -7, false);
            Sprite("Post thumbprint (small)", ts, clueRoot, new Vector3(spec.bridge.posts[0] + 0.05f, deck + 0.45f, 0), -7, false);
            for (int k = 1; k < spec.bridge.posts.Length; k++)
                Sprite($"Post thumbprint {k}", tl, clueRoot, new Vector3(spec.bridge.posts[k] + 0.02f, deck + 0.62f, 0), -7, false);
            var stamp = Text("UNCHECKED stamp", "UNCHECKED\n· NO PRINT ·", display, 0.55f, new Vector3(8.49f, 1.66f, -0.05f), clueRoot, 0.92f, 0.5f);
            stamp.color = new Color(0.72f, 0.2f, 0.14f, 0.92f);
            stamp.transform.localRotation = Quaternion.Euler(0, 0, 10f);
            var chalk = Import(Clues + "/chalk_slot.png", 768f / 3.0f, new Vector2(0.5f, 0f), 1024, false);
            Sprite("Chalk outline (Kargah Row)", chalk, clueRoot, new Vector3(53.6f, -0.55f, 0), -9, false);
            Sprite("Chalk outline (Pillar terrace)", chalk, clueRoot, new Vector3(103.6f, 0.45f, 0), -9, false);

            // things worth a look
            var looks = new GameObject("Inspect").transform;
            foreach (var ip in spec.inspect)
            {
                var go = new GameObject(ip.id); go.transform.SetParent(looks, false);
                go.transform.position = new Vector3(ip.x, ip.y + 0.9f, 0);
                var pt = go.AddComponent<InspectPoint>();
                pt.Id = ip.id; pt.Radius = ip.radius; pt.Body = body;
                pt.Prompt = Text("Look", "look", italic, 1.6f, new Vector3(0, 1.35f, 0), go.transform, 0f, 2f);
                pt.PromptSlip = PromptTab(pt.Prompt);
                // the line itself is read in the story lane on screen (StoryLane, built with the camera below)
            }

            // upgrade slots (docs/WORLD_DESIGN.md, "Stage 0 to Stage 4"): Milestone 1 ships Stage 0, which is part of the
            // painting; later variants get their own art in later milestones. Only the dev hook (DevWorldStage) swaps them.
            {
                var slotRoot = new GameObject("World slots").transform;
                var stage1 = new Dictionary<string, (string prop, Vector3[] at)>
                {
                    { "market.lamps", ("prop_lantern_line", new[] { new Vector3(6.0f, 3.9f, 0) }) },
                    { "market.board", ("prop_checked_board", new[] { new Vector3(9.0f, 0.92f, 0) }) },
                    { "bridge.rails", ("prop_braced_rails", new[] { new Vector3(30.1f, 1.6f, 0), new Vector3(34.1f, 1.6f, 0), new Vector3(38.1f, 1.6f, 0), new Vector3(42.1f, 1.6f, 0) }) },
                    { "bridge.lift", ("prop_rope_lift", new[] { new Vector3(46.7f, 1.6f, 0) }) },
                };
                var where = new Dictionary<string, Vector3>
                {
                    { "market.lamps", new Vector3(6.0f, 2.2f, 0) }, { "market.board", new Vector3(9.0f, 0.9f, 0) },
                    { "bridge.rails", new Vector3(38.0f, 2.2f, 0) }, { "bridge.lift", new Vector3(46.5f, 1.6f, 0) },
                };
                foreach (var district in Ochrebound.Core.World.StageManifest.Margin().Districts)
                    foreach (var sl in district.Value)
                    {
                        var go = new GameObject($"Slot {sl.Id}"); go.transform.SetParent(slotRoot, false);
                        go.transform.position = where.TryGetValue(sl.Id, out var at) ? at : Vector3.zero;
                        var ws = go.AddComponent<WorldSlot>(); ws.Id = sl.Id;
                        var shipped = new GameObject(sl.VariantByStage[0] + " (as painted)"); shipped.transform.SetParent(go.transform, false);
                        ws.Variants.Add(new WorldSlot.Variant { Name = sl.VariantByStage[0], Root = shipped });
                        // Stage 1 art (dev hook only in Milestone 1): new props rendered and painted like the rest of the town
                        if (stage1.TryGetValue(sl.Id, out var s1) && P(s1.prop) != null)
                        {
                            var v1 = new GameObject(sl.VariantByStage[1]); v1.transform.SetParent(go.transform, false);
                            foreach (var spot in s1.at)
                                Sprite($"{s1.prop} {spot.x:0.0}", PropSprite(P(s1.prop)), v1.transform, spot - go.transform.position, -7);
                            v1.SetActive(false);
                            ws.Variants.Add(new WorldSlot.Variant { Name = sl.VariantByStage[1], Root = v1 });
                        }
                    }
            }

            // Inkmark tokens: one-time practice sources, claimed into the ledger
            var tokSp = Import(Art + "/inkmark.png", 160f / 0.34f, new Vector2(0.5f, 0.5f), 256, false);
            var toks = new GameObject("Inkmarks").transform;
            var tokPos = ReadPairs(Path.Combine(root, "art/spec/world/margin_stage0.json"), "\"inkmarks\":");
            for (int i = 0; i < tokPos.Length; i++)
            {
                var sr = Sprite($"margin_token_{i}", tokSp, toks, new Vector3(tokPos[i].x, tokPos[i].y, 0), 20, false);
                var tk = sr.gameObject.AddComponent<InkmarkToken>(); tk.ClaimId = $"margin_token_{i}"; tk.Body = body;
            }

            // one smooth page now and then from the Copyhouse window (far layer)
            if (layers.TryGetValue("far", out var far))
            {
                var pageSp = Import(Art + "/smooth_page.png", 96f / 0.30f, new Vector2(0.5f, 0.5f), 256, false);
                var pg = Sprite("Smooth page", pageSp, far, Vector3.zero, -55, false);
                var drift = pg.gameObject.AddComponent<SmoothPageDrift>();
                drift.Window = new Vector2(21.56f, 17.0f);   // the new Copyhouse's open shutter (far-layer local)
                var farLayer = far.GetComponent<ParallaxLayer>();
                float fs = farLayer != null ? farLayer.Scale : 1f;
                pg.transform.localScale = Vector3.one * (0.7f / Mathf.Max(0.05f, fs));   // ~0.2 m on screen: a distant sheet
                drift.PathScale = 0.8f / Mathf.Max(0.05f, fs);
            }

            // loose paper on the market's paving, each scrap moved by the gusts by its own weight
            {
                var scrapSp = Import(Art + "/smooth_page.png", 96f / 0.30f, new Vector2(0.5f, 0.5f), 256, false);
                var scrapsGo = new GameObject("Paper scraps"); scrapsGo.transform.position = new Vector3(0, 0.012f, 0);
                var ps = scrapsGo.AddComponent<PaperScraps>();
                var list = new List<PaperScraps.Scrap>();
                foreach (var (x, w, size, rot) in new[] { (1.8f, 0.7f, 0.16f, 12f), (4.1f, 1.25f, 0.19f, -20f), (8.3f, 0.9f, 0.14f, 64f), (10.6f, 1.5f, 0.2f, -8f), (12.2f, 1.0f, 0.15f, 30f) })
                {
                    var sr = Sprite("Scrap", scrapSp, scrapsGo.transform, new Vector3(x, 0, 0), -2, false);
                    sr.transform.localScale = new Vector3(size / 0.3f, size * 0.55f / 0.3f, 1f);   // lying flat, seen edge-on from the street
                    sr.transform.localRotation = Quaternion.Euler(0, 0, rot * 0.2f);
                    sr.color = new Color(0.95f, 0.93f, 0.88f, 1f);
                    list.Add(new PaperScraps.Scrap { T = sr.transform, Weight = w });
                }
                ps.Scraps = list.ToArray();
            }

            // Inkmarks, set in the corner like a page number on its slip; held to the screen corner whatever the lens
            var corner = new GameObject("Inkmarks corner").AddComponent<ScreenAnchor>();
            corner.transform.SetParent(camGo.transform, false);
            corner.Viewport = new Vector2(0.965f, 0.93f); corner.BaseOrtho = CameraRigBuilder.BaseOrtho;
            corner.Place(CameraRigBuilder.BaseOrtho, 16f / 9f);
            Paper("Inkmarks slip", corner.transform, new Vector3(-0.66f, -0.02f, 0.05f), 1.5f, 0.36f, 58, unlit: true).color = new Color(1, 1, 1, 0.92f);
            var hud = Text("Inkmarks", "Inkmarks  0", ui, 1.6f, new Vector3(-0.66f, 0f, 0f), corner.transform, 1f, 1.4f);
            hud.alignment = TextAlignmentOptions.Center; hud.sortingOrder = 61;
            var inkHud = camGo.AddComponent<InkHud>(); inkHud.Text = hud;
            inkHud.Slip = corner.transform.Find("Inkmarks slip")?.GetComponent<SpriteRenderer>();
            // the story lane: one paper slip, top centre, held to the screen; every inspect line is read here (OB-05, OB-12)
            {
                var laneAnchor = new GameObject("Story lane").AddComponent<ScreenAnchor>();
                laneAnchor.transform.SetParent(camGo.transform, false);
                laneAnchor.Viewport = new Vector2(0.5f, 0.835f); laneAnchor.BaseOrtho = CameraRigBuilder.BaseOrtho;
                laneAnchor.Place(CameraRigBuilder.BaseOrtho, 16f / 9f);
                var lane = laneAnchor.gameObject.AddComponent<StoryLane>();
                lane.Width = 5.0f; lane.SlipHeight = 0.82f;
                lane.Slip = Paper("Lane slip", laneAnchor.transform, new Vector3(0, 0, 0.05f), 5.5f, 0.82f, 57, unlit: true);
                lane.Slip.color = new Color(1, 1, 1, 0);
                lane.Line = Text("Lane line", "", italic, 2.0f, new Vector3(0, 0, 0), laneAnchor.transform, 0f, 5.0f);
                lane.Line.sortingOrder = 61;
                lane.Footnote = Text("Lane footnote", InspectPoint.IndependenceNote, ui, 1.0f, new Vector3(0, -0.3f, 0), laneAnchor.transform, 0f, 5.1f);
                lane.Footnote.color = new Color(InkPalette.Soft.r, InkPalette.Soft.g, InkPalette.Soft.b, 0f); lane.Footnote.sortingOrder = 61;
            }
            // under it, only when there is something to say: "kept" once a change is in lasting storage, or why it is not
            var statusSlip = Paper("Save status slip", corner.transform, new Vector3(-0.66f, -0.40f, 0.05f), 1.5f, 0.28f, 58, unlit: true);
            statusSlip.color = new Color(1, 1, 1, 0.92f);
            var status = Text("Save status", "kept", ui, 1.2f, new Vector3(-0.66f, -0.39f, 0f), statusSlip.transform.parent, 1f, 1.4f);
            status.alignment = TextAlignmentOptions.Center; status.sortingOrder = 61;
            inkHud.Status = status; inkHud.StatusSlip = statusSlip;

            BuildPlaceCards(root, camGo, body, display, italic, ui);
            WorldFx.Add(cam);                                            // sun shafts, motes, wind ribbons, birds
            WorldGrade.Add(cam);                                         // tonemap, warm/cool split grade, bloom, vignette
            BuildOpening(camGo, gameplayCam, sun, layers.TryGetValue("far", out var openingFar) ? openingFar : null, display, text, ui);
            MenuBuilder.Pause(camGo, cam, CameraRigBuilder.BaseOrtho, false);
            MenuBuilder.Touch(camGo, cam, CameraRigBuilder.BaseOrtho);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Ochrebound: Sunlit Margin built");
        }

        // ---- "The Unchecked Page": the opening, run by the reusable CinematicDirector (docs/CINEMATIC_DIRECTION.md)
        const string Cinematics = ProjectSetup.Root + "/Cinematics";

        static void BuildOpening(GameObject camGo, Unity.Cinemachine.CinemachineCamera gameplay, Light2D sun, Transform far,
                                 TMP_FontAsset display, TMP_FontAsset text, TMP_FontAsset ui)
        {
            var root = new GameObject("Opening: The Unchecked Page").transform;
            var shot = new GameObject("CM_Opening").AddComponent<Unity.Cinemachine.CinemachineCamera>();
            shot.transform.SetParent(root, false);
            shot.transform.position = gameplay.transform.position;
            shot.Priority = 0;
            var lens = shot.Lens; lens.OrthographicSize = CameraRigBuilder.BaseOrtho; shot.Lens = lens;
            shot.gameObject.SetActive(false);

            Transform window = null;
            if (far != null)
            {
                window = new GameObject("Copyhouse window").transform;      // the open shutter the smooth pages leave from
                window.SetParent(far, false);
                window.localPosition = new Vector3(21.56f, 17.0f, 0f);
            }
            var pageSp = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/smooth_page.png");
            var page = Sprite("Unchecked page", pageSp, root, Vector3.zero, 45, true);
            page.enabled = false;

            // camera-held layers: the paper the scene inks in from, the title, the caption plate, the skip hint
            var held = new GameObject("Opening (camera)").AddComponent<ScreenAnchor>();
            held.transform.SetParent(camGo.transform, false);
            held.Viewport = new Vector2(0.5f, 0.5f); held.BaseOrtho = CameraRigBuilder.BaseOrtho;
            held.Place(CameraRigBuilder.BaseOrtho, 16f / 9f);
            var wash = Paper("Paper wash", held.transform, new Vector3(0, 0, 0.5f), 17f, 7.5f, 300, unlit: true);
            wash.color = new Color(1, 1, 1, 0);
            // the chapter title: quiet, in the lower left, gone before the page leaves the window (OB-13)
            var title = Text("Opening title", "The Unchecked Page", display, 3.0f, new Vector3(-2.75f, -1.86f, 0f), held.transform, 0f, 4.2f);
            title.sortingOrder = 302;
            var titleSlip = Paper("Opening title slip", held.transform, new Vector3(-2.75f, -1.87f, 0.05f), 4.3f, 0.72f, 301, unlit: true);
            titleSlip.color = new Color(1, 1, 1, 0);
            titleSlip.gameObject.AddComponent<FollowAlpha>().Source = title;
            var plate = Paper("Caption plate", held.transform, new Vector3(0, -2.05f, 0.05f), 6.2f, 0.72f, 302, unlit: true);
            plate.color = new Color(0.118f, 0.078f, 0.063f, 0f);                 // #1E1410 at 82 % when shown
            var caption = Text("Caption", "", text, 2.4f, new Vector3(0, -2.05f, 0f), held.transform, 0f, 6.0f);
            caption.color = new Color(0.957f, 0.925f, 0.867f, 0f);                // #F4ECDD
            caption.sortingOrder = 303;
            // the skip hint: its own bottom-right anchor, right-aligned, its slip and fill bar cut to the measured text
            var skipCorner = new GameObject("Opening skip (camera)").AddComponent<ScreenAnchor>();
            skipCorner.transform.SetParent(camGo.transform, false);
            skipCorner.Viewport = new Vector2(0.975f, 0.075f); skipCorner.BaseOrtho = CameraRigBuilder.BaseOrtho;
            skipCorner.Place(CameraRigBuilder.BaseOrtho, 16f / 9f);
            var hint = Text("Skip hint", "Hold Esc to skip   \u00B7   or press it twice", ui, 1.15f, Vector3.zero, skipCorner.transform, 0f, 4.4f);
            hint.gameObject.AddComponent<PromptText>().Template = "Hold {skip} to skip   \u00B7   or press it twice";
            hint.alignment = TextAlignmentOptions.Right; hint.textWrappingMode = TextWrappingModes.NoWrap; hint.sortingOrder = 303;
            hint.rectTransform.pivot = new Vector2(1f, 0.5f); hint.transform.localPosition = new Vector3(-0.15f, 0f, 0f);
            hint.color = new Color(InkPalette.Ink.r, InkPalette.Ink.g, InkPalette.Ink.b, 0f);
            float hw = hint.GetPreferredValues(hint.text).x + 0.06f;
            // the slip spans the text as drawn (right-aligned text ends on the anchor) with a margin each side
            var hintPaper = Paper("Skip hint slip", skipCorner.transform, new Vector3((0.17f - (hw + 0.3f)) / 2f, -0.02f, 0.05f), hw + 0.47f, 0.36f, 301, unlit: true);
            hintPaper.color = new Color(1, 1, 1, 0);
            var barPivot = new GameObject("Skip bar pivot").transform; barPivot.SetParent(skipCorner.transform, false);
            barPivot.localPosition = new Vector3(-hw - 0.15f, -0.15f, 0f);                 // the bar fills from its left end
            var bar = Paper("Skip bar", barPivot, Vector3.zero, hw, 0.03f, 304, unlit: true);
            bar.color = new Color(InkPalette.Ink.r, InkPalette.Ink.g, InkPalette.Ink.b, 0f);

            // depth for the descent: a defocused lantern line crossing the lens, and a band of morning mist
            SpriteRenderer lanterns = null, mist = null;
            var nearPath = Art + "/lantern_line_near.png";
            if (File.Exists(Path.Combine(Application.dataPath, "..", nearPath)))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(nearPath);
                var sp = Import(nearPath, 1f, new Vector2(0.5f, 0.5f), 2048, false, true);
                var ti = (TextureImporter)AssetImporter.GetAtPath(nearPath);
                ti.spritePixelsPerUnit = sp.texture.width / 11.0f; ti.SaveAndReimport();             // the line spans ~11 m: magnified, near the lens
                lanterns = Sprite("Lanterns near the lens", AssetDatabase.LoadAssetAtPath<Sprite>(nearPath), root, Vector3.zero, 47, true);
                lanterns.enabled = false;
            }
            var mistPath = Art + "/mist_band.png";
            if (File.Exists(Path.Combine(Application.dataPath, "..", mistPath)))
            {
                var msp = Import(mistPath, 2048f / 14f, new Vector2(0.5f, 0.5f), 2048, false, true);
                mist = Sprite("Morning mist", msp, root, Vector3.zero, 44, false);
                mist.sharedMaterial = ProjectSetup.SpriteUnlit; mist.color = new Color(1, 1, 1, 0);
            }

            var scene = root.gameObject.AddComponent<Ochrebound.Game.Cinema.UncheckedPageOpening>();
            scene.Lanterns = lanterns; scene.Mist = mist;
            scene.Shot = shot; scene.Gameplay = gameplay; scene.Brain = camGo.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            scene.Sun = sun; scene.Window = window; scene.Page = page; scene.Wash = wash; scene.Title = title;

            // Timeline: sequences what is on screen (title, page) on the same clock the director evaluates
            Directory.CreateDirectory(Cinematics);
            string tlPath = Cinematics + "/UncheckedPage.playable";
            AssetDatabase.DeleteAsset(tlPath);
            var tl = ScriptableObject.CreateInstance<UnityEngine.Timeline.TimelineAsset>();
            AssetDatabase.CreateAsset(tl, tlPath);
            var pd = root.gameObject.AddComponent<UnityEngine.Playables.PlayableDirector>();
            pd.playOnAwake = false; pd.timeUpdateMode = UnityEngine.Playables.DirectorUpdateMode.Manual; pd.playableAsset = tl;
            void Act(string name, GameObject target, double start, double end)
            {
                var track = tl.CreateTrack<UnityEngine.Timeline.ActivationTrack>(null, name);
                var clip = track.CreateDefaultClip(); clip.start = start; clip.duration = end - start; clip.displayName = name;
                track.postPlaybackState = UnityEngine.Timeline.ActivationTrack.PostPlaybackState.Inactive;
                pd.SetGenericBinding(track, target);
            }
            Act("Title", title.gameObject, 0.0, Ochrebound.Core.Cinema.UncheckedPage.TitleOut + 0.1);
            Act("Page", page.gameObject, Ochrebound.Core.Cinema.UncheckedPage.PageRelease, Ochrebound.Core.Cinema.UncheckedPage.Arrive);
            tl.durationMode = UnityEngine.Timeline.TimelineAsset.DurationMode.FixedLength;
            tl.fixedDuration = Ochrebound.Core.Cinema.UncheckedPage.Length;
            EditorUtility.SetDirty(tl); AssetDatabase.SaveAssets();

            var director = root.gameObject.AddComponent<Ochrebound.Game.Cinema.CinematicDirector>();
            director.SceneBehaviour = scene; director.Timeline = pd;
            director.Caption = caption; director.CaptionPlate = plate; director.SkipHint = hint; director.SkipBar = bar;
            hintPaper.gameObject.AddComponent<FollowAlpha>().Source = hint;
        }

        // ---- place cards: the town teaches its own names (art/spec/world/places.json; plates by tools/art/arabic_plates.py)
        [Serializable] class TownJ { public string name, meaning, native, lang; }
        [Serializable] class PlaceJ { public string id, name, native, lang, meaning; public float x; }
        [Serializable] class PlacesJ { public TownJ town; public PlaceJ[] places; }
        [Serializable] class PlateJ { public string id, png; public float em_px, pad_px, width_px, height_px, baseline_from_top_px; }
        [Serializable] class PlatesJ { public PlateJ[] plates; }
        const string PlacesArt = ProjectSetup.Root + "/Art/Places";

        static TextMeshPro CardText(string name, string s, TMP_FontAsset f, float size, Vector3 pos, Transform parent, float alpha)
        {
            var t = Text(name, s, f, size, pos, parent, alpha, 7f);
            t.alignment = TextAlignmentOptions.TopLeft; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.pivot = new Vector2(0f, 1f); t.rectTransform.sizeDelta = new Vector2(7f, 0.5f);
            t.sortingOrder = 64;
            return t;
        }

        static void BuildPlaceCards(string root, GameObject camGo, PlatformerController body, TMP_FontAsset display, TMP_FontAsset italic, TMP_FontAsset ui)
        {
            var specPath = Path.Combine(root, "art/spec/world/places.json");
            if (!File.Exists(specPath)) return;
            var spec = JsonUtility.FromJson<PlacesJ>(File.ReadAllText(specPath));
            var platesPath = PlacesArt + "/places_art.json";
            var plates = File.Exists(platesPath) ? JsonUtility.FromJson<PlatesJ>(File.ReadAllText(platesPath)).plates.ToDictionary(p => p.id)
                                                 : new Dictionary<string, PlateJ>();
            var anchor = new GameObject("Place cards").AddComponent<ScreenAnchor>();
            anchor.transform.SetParent(camGo.transform, false);
            anchor.Viewport = new Vector2(0.03f, 0.94f); anchor.BaseOrtho = CameraRigBuilder.BaseOrtho;
            anchor.Place(CameraRigBuilder.BaseOrtho, 16f / 9f);
            var cards = anchor.gameObject.AddComponent<PlaceCards>();
            cards.Body = body;
            const float pad = 0.15f, nativeEm = 0.21f;
            for (int i = 0; i < spec.places.Length; i++)
            {
                var pl = spec.places[i];
                var card = new GameObject($"Card {pl.id}").transform;
                card.SetParent(anchor.transform, false);
                var texts = new List<TextMeshPro>(); var sprites = new List<SpriteRenderer>();
                float y = -pad, w = 0f;
                if (i == 0 && spec.town != null)
                {
                    var town = CardText("Town", $"{spec.town.name.ToUpperInvariant()}  ·  {spec.town.meaning.ToUpperInvariant()}", ui, 1.0f, new Vector3(pad, y, 0), card, 1f);
                    town.characterSpacing = 6f; town.color = InkPalette.Soft;
                    texts.Add(town); y -= 0.2f;
                }
                var name = CardText("Name", pl.name, display, 2.9f, new Vector3(pad, y, 0), card, 1f);
                texts.Add(name); y -= 0.37f;
                if (!string.IsNullOrEmpty(pl.native) && plates.TryGetValue(pl.id, out var pm))
                {
                    float k = nativeEm / pm.em_px;                                  // metres per plate pixel
                    float ascent = (pm.baseline_from_top_px - pm.pad_px) * k, descent = (pm.height_px - pm.baseline_from_top_px - pm.pad_px) * k;
                    var sp = Import($"{PlacesArt}/{pm.png}", 1f / k, new Vector2(pm.pad_px / pm.width_px, 1f - pm.baseline_from_top_px / pm.height_px), 1024, false, true);
                    var plate = Sprite("Native script", sp, card, new Vector3(pad, y - ascent, 0), 64, false);
                    plate.sharedMaterial = ProjectSetup.SpriteUnlit; plate.color = InkPalette.Ink;
                    sprites.Add(plate);
                    w = Mathf.Max(w, (pm.width_px - 2 * pm.pad_px) * k);
                    y -= ascent + descent + 0.07f;
                }
                var meaning = CardText("Meaning", pl.meaning, italic, 1.6f, new Vector3(pad, y, 0), card, 1f);
                meaning.color = InkPalette.Soft;
                texts.Add(meaning);
                // the paper is cut to what is actually drawn (rendered bounds, italic overhang included)
                float bottom = 0f;
                foreach (var t in texts)
                {
                    var pv = t.GetPreferredValues(t.text);
                    w = Mathf.Max(w, t.transform.localPosition.x - pad + pv.x + 0.06f);          // + italic / accent overhang
                    bottom = Mathf.Min(bottom, t.transform.localPosition.y - pv.y);
                }
                foreach (var spr in sprites) bottom = Mathf.Min(bottom, card.InverseTransformPoint(spr.bounds.min).y);
                float pw = w + 2 * pad, ph = -bottom + pad * 0.8f;
                var paper = Paper("Card paper", card, new Vector3(pw / 2f, -ph / 2f, 0.05f), pw, ph, 62, unlit: true);
                paper.color = new Color(1, 1, 1, 0.94f);
                sprites.Insert(0, paper);
                cards.Cards.Add(new PlaceCards.Card { Id = pl.id, X = pl.x, Root = card, Texts = texts.ToArray(), Sprites = sprites.ToArray() });
            }
        }

        [Serializable] class PropListJ { public PropJ[] props; }

        public static PlatformerController BuildPlayer(float[] spawn, GameObject camGo, out FrameAnimator anim, out CharacterAnimationDriver driver)
        {
            var root = new GameObject("Player");
            root.transform.position = new Vector3(spawn[0], spawn[1], 0);
            var input = root.AddComponent<PlayerInput2D>();
            var body = root.AddComponent<PlatformerController>();
            body.Input = input;
            body.Tuning = AssetDatabase.LoadAssetAtPath<MovementTuningAsset>(ProjectSetup.TuningPath);
            body.WorldMask = 1 << ProjectSetup.WorldLayer;
            var visual = new GameObject("Visual"); visual.transform.SetParent(root.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>(); sr.sharedMaterial = ProjectSetup.CharacterDye != null ? ProjectSetup.CharacterDye : ProjectSetup.SpriteLit; sr.sortingOrder = 10;
            anim = visual.AddComponent<FrameAnimator>();
            visual.AddComponent<DyeApplier>().Animator = anim;
            anim.Art = AssetDatabase.LoadAssetAtPath<CharacterArt>(CharacterArtImporter.Root + "/Ishia/IshiaArt.asset");
            body.Visual = visual.transform;
            driver = root.AddComponent<CharacterAnimationDriver>();
            driver.Body = body; driver.Anim = anim; driver.Sprite = sr;
            var scarf = new GameObject("Scarf tails");
            var mr = scarf.AddComponent<MeshRenderer>(); scarf.AddComponent<MeshFilter>();
            mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/ScarfTail.mat"); mr.sortingOrder = 9;
            var ribbon = scarf.AddComponent<ScarfRibbon>(); ribbon.Driver = driver; ribbon.Body = body;
            var cap = root.AddComponent<CaptureDriver>(); cap.Body = body; cap.Driver = driver; cap.Anim = anim;
            var spawner = root.AddComponent<CharacterSpawner>();
            spawner.Roster = SelectSceneBuilder.LoadOrCreateRoster(); spawner.Animator = anim; spawner.ScarfTail = scarf;
            return body;
        }

        /// <summary>Footsteps and landings for the player body (shared by the Gate room).</summary>
        public static void AddFoley(PlatformerController body, FrameAnimator anim, CharacterAnimationDriver driver, Ochrebound.Game.Audio.SoundBank bank)
        {
            if (bank == null) return;
            var f = body.gameObject.AddComponent<Ochrebound.Game.Audio.FoleyPlayer>();
            f.Bank = bank; f.Body = body; f.Anim = anim; f.Driver = driver;
            var blot = Import(Art + "/dust.png", 128, new Vector2(0.5f, 0.15f), 128, false);
            if (blot != null) { var dust = new GameObject("Footstep dust").AddComponent<DustPuffs>(); dust.Blot = blot; f.Dust = dust; }
        }

        static string ExtractObject(string s, int from)
        {
            int i = s.IndexOf('{', from), depth = 0;
            for (int j = i; j < s.Length; j++)
            {
                if (s[j] == '{') depth++;
                else if (s[j] == '}' && --depth == 0) return s.Substring(i, j - i + 1);
            }
            return "{}";
        }

        static string ExtractArray(string s, int from)
        {
            int i = s.IndexOf('[', from), depth = 0;
            for (int j = i; j < s.Length; j++)
            {
                if (s[j] == '[') depth++;
                else if (s[j] == ']' && --depth == 0) return s.Substring(i, j - i + 1);
            }
            return "[]";
        }

        static Vector2[] ReadPairs(string path, string key)
        {
            string s = File.ReadAllText(path);
            string arr = ExtractArray(s, s.IndexOf(key, StringComparison.Ordinal) + key.Length);
            var nums = arr.Replace("[", " ").Replace("]", " ").Split(new[] { ',', ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                          .Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var o = new Vector2[nums.Length / 2];
            for (int i = 0; i < o.Length; i++) o[i] = new Vector2(nums[2 * i], nums[2 * i + 1]);
            return o;
        }

        static Vector2[] ReadCheckpoints(string path) => ReadPairs(path, "\"checkpoints\":");
    }
}
