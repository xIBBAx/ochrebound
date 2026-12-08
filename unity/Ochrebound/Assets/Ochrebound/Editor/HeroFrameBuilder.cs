using System;
using System.IO;
using Ochrebound.Game;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Hero Frame 1, the Old Quarter (owner's painterly 2.5D direction, 23 Nov): the owner's painted plate split into six
    /// parallax planes (tools/art/hero_frame.py, graded by tools/art/hero_frame_grade.sh) and rebuilt as one living,
    /// playable camera frame. Ishia and Kai stand on the worn bridge where the painted children walked; behind them
    /// the workshop at its press, the Door in the ivy at the right, and the prosperous Upper City in its haze. Nothing
    /// here is procedural art: every pixel is the painting's; the engine adds light, air and motion.
    /// </summary>
    public static partial class HeroFrameBuilder
    {
        public const string ScenePath = ProjectSetup.Root + "/Scenes/HeroFrame_OldQuarter.unity";
        const string Dir = ProjectSetup.Root + "/Art/HeroFrame";

        [Serializable] class LayerJ { public string file, normal; public float scroll; }
        [Serializable] class SpriteJ { public string file, host; public int[] rect_px; }
        [Serializable] class SpanJ { public string file; public int[] rect_px; public float near_x_px, far_x_px; }
        [Serializable] class WalkJ { public float bridge_top_px, landing_top_px; public float[] landing_x_px, door_px, lantern_px, chimney_px; }
        [Serializable] class MetaJ { public int[] canvas_px, plate_px; public int pad_px; public float ppm; }
        [Serializable] class Panel2J { public int[] origin_px, plate_px; public float[] seam_px; }
        [Serializable] class MarksJ { public float[] kiln_a, kiln_b, road_top, forge_fire, oven_fire, anvil, chimney; }

        static string Obj(string txt, string key)
        {
            int i = txt.IndexOf($"\"{key}\":", StringComparison.Ordinal);
            if (i < 0) return null;
            int s = txt.IndexOf('{', i), depth = 0;
            for (int k = s; k < txt.Length; k++)
            {
                if (txt[k] == '{') depth++;
                else if (txt[k] == '}' && --depth == 0) return txt.Substring(s, k - s + 1);
            }
            return null;
        }

        /// <summary>The keys of a JSON object's top level, in order (JsonUtility cannot list a dictionary).</summary>
        static System.Collections.Generic.List<string> Keys(string obj)
        {
            var keys = new System.Collections.Generic.List<string>();
            if (obj == null) return keys;
            int depth = 0;
            for (int i = 0; i < obj.Length; i++)
            {
                char ch = obj[i];
                if (ch == '{' || ch == '[') depth++;
                else if (ch == '}' || ch == ']') depth--;
                else if (ch == '"')
                {
                    int e = obj.IndexOf('"', i + 1);
                    if (depth == 1)
                    {
                        int k = e + 1; while (k < obj.Length && char.IsWhiteSpace(obj[k])) k++;
                        if (k < obj.Length && obj[k] == ':') keys.Add(obj.Substring(i + 1, e - i - 1));
                    }
                    i = e;
                }
            }
            return keys;
        }

        static float ppm, pad, plateH, plateW;
        [Serializable] class Pad4J { public float scale = 1f; }
        /// <summary>The planes are resampled to GPU-compressible sizes (tools/art/pad4.py: x16/17, recorded in pad4.json):
        /// imported at ppm times that, they cover exactly the same metres.</summary>
        /// <summary>How many painted panels the street has (Panel 1 + every Art/HeroFrame/PanelN/panelN.json in a row).</summary>
        internal static int PanelCount()
        {
            int n = 1;
            while (File.Exists($"{Dir}/Panel{n + 1}/panel{n + 1}.json")) n++;
            return n;
        }

        static float PlaneScale()
        {
            var f = Dir + "/pad4.json";
            return File.Exists(f) ? Mathf.Max(0.01f, JsonUtility.FromJson<Pad4J>(File.ReadAllText(f)).scale) : 1f;
        }
        static Vector2 W(float px, float py) => new Vector2((px - pad) / ppm, (plateH - (py - pad)) / ppm);   // canvas px -> metres

        static Material Mat(string name, string shader)
        {
            string path = ProjectSetup.Materials + $"/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; EditorUtility.SetDirty(m); return m;
        }

        public static void Build()
        {
            var txt = File.ReadAllText(Dir + "/hero_frame.json");
            var meta = JsonUtility.FromJson<MetaJ>(txt);
            ppm = meta.ppm; pad = meta.pad_px; plateW = meta.plate_px[0]; plateH = meta.plate_px[1];
            float Wm = plateW / ppm, Hm = plateH / ppm;
            var walk = JsonUtility.FromJson<WalkJ>(Obj(txt, "walk"));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var maskR = Dir + "/mask_r.png";                               // R = 1 (in the sun), G = 0 (the heroes' rim passes over)
            Vector2 refCam = new Vector2(Wm / 2f, Hm / 2f);                 // where every plane lines up exactly as painted

            // camera, wind, the planes
            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = Hm / 2f; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.78f, 0.84f, 0.9f);
            camGo.transform.position = new Vector3(refCam.x, refCam.y, -10f);
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();                           // the scene's ears (the lo-fi track is heard through them)
            new GameObject("Wind").AddComponent<WindService>();
            var lit = Mat("HeroFrame_Plate", "Ochrebound/WorldLit");
            var skyMat = Mat("HeroFrame_Sky", "Ochrebound/WorldLit");            // the sky never takes a cloud's shadow
            // every cut-out that moves is edge-bled and premultiplied in linear light (tools/art/hero_frame_grade.py), so
            // mips, filtering and rotation average coverage-weighted colour: no halo, no shimmer on thin ink
            Material Premul(Material m) { m.SetFloat("_Premul", 1f); m.SetFloat("_SrcBlend", (float)BlendMode.One); return m; }
            var litS = Premul(Mat("HeroFrame_Sprite", "Ochrebound/WorldLit"));
            var planeOrder = new System.Collections.Generic.Dictionary<string, int> { { "L0", -100 }, { "L1", -90 }, { "L2", -80 }, { "L3", -60 }, { "L4", -30 }, { "L5", 40 } };
            var planes = new System.Collections.Generic.Dictionary<string, Transform>();
            // sorting contract (25 Nov 2026, four panels): the last panel of a plane takes planeOrder and each earlier one a
            // step behind it (with 4: panel 1 = planeOrder - 3 ... panel 4 = planeOrder), so a later panel is drawn over the
            // earlier one across the seam's feather and anything placed at planeOrder + k (clouds, the Titan, the giants,
            // birds, flags, smoke) is in front of every panel of its plane. Before, panel N took planeOrder + N - 3: a 4th
            // panel tied with that content (its L4 with the kiln smoke at -29, its L1 with the Titan, its L2 with the giants)
            int nPanels = PanelCount();
            if (nPanels > 7) Debug.LogError($"Ochrebound: {nPanels} panels would push a plane's first panel under the plane behind's content");
            foreach (var k in new[] { "L0", "L1", "L2", "L3", "L4", "L5" })
            {
                var lj = JsonUtility.FromJson<LayerJ>(Obj(txt, k));
                var root = new GameObject($"Plane {k}").AddComponent<ParallaxLayer>();
                root.Factor = 1f - lj.scroll; root.VerticalFactor = root.Factor;
                root.Offset = -refCam * root.Factor; root.Scale = 1f;
                planes[k] = root.transform;
                if (k == "L5") continue;                                   // the framing leaves are sprites of their own
                var sp = WorldPainterly.Import($"{Dir}/{lj.file}", ppm * PlaneScale(), Vector2.zero, 4096, true, maskR, 2048);
                var go = new GameObject(k); go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(-pad / ppm, -pad / ppm, 0f);
                // sorting contract (above): panel 1 is the furthest back of its plane's panels
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = k == "L0" ? skyMat : lit; sr.sortingOrder = planeOrder[k] - (nPanels - 1);
                planes[k] = root.transform;
            }

            // Studio 2.5D compositing: isolated chroma-keyed King & Queen stand STRICTLY BEHIND L2's real stone aqueduct
            // (-83..-80) and IN FRONT OF Arch View (-85), so real 4K stone piers occlude their full two-tier robes natively!
            AddGiants(planes["L2"], planeOrder["L2"] - nPanels, litS, planeOrder, refCam);
            Debug.Log("Ochrebound: " + ArchViewParts(planes["L2"], planeOrder, refCam));

            // what moves in the painting: the people at work (skinned cut-outs), the press screw riding the pull, the
            // sky-ships, the cloth and leaves on the wind, the lantern on its hook, the chimney's smoke
            var wind = Premul(Mat("HeroFrame_Wind", "Ochrebound/SpriteLitWind"));
            wind.SetFloat("_Sway", 0.035f); wind.SetFloat("_Flutter", 0.35f); wind.SetFloat("_Speed", 1.2f); wind.SetFloat("_Bend", 1.8f); wind.SetFloat("_Anchor", 1f);
            var leafWind = Premul(Mat("HeroFrame_LeafWind", "Ochrebound/SpriteLitWind"));
            leafWind.SetFloat("_Sway", 0.05f); leafWind.SetFloat("_Flutter", 0.5f); leafWind.SetFloat("_Speed", 0.9f); leafWind.SetFloat("_Bend", 1.4f); leafWind.SetFloat("_Anchor", 0f);
            Material Ripple(string n, float amp, float freq, float speed, float from, float to, float rise)
            {
                var r = Premul(Mat("HeroFrame_Ripple_" + n, "Ochrebound/SpriteLitRipple"));
                r.SetFloat("_Amp", amp); r.SetFloat("_Freq", freq); r.SetFloat("_Speed", speed); r.SetFloat("_BandFrom", from); r.SetFloat("_BandTo", to); r.SetFloat("_Rise", rise);
                r.SetTexture("_MaskTex", AssetDatabase.LoadAssetAtPath<Texture2D>(maskR)); return r;
            }
            var cutoutMat = Premul(Mat("HeroFrame_Cutout", "Ochrebound/CutoutLit"));
            cutoutMat.SetTexture("_MaskTex", AssetDatabase.LoadAssetAtPath<Texture2D>(maskR));
            Transform pressScrew = null; CutoutMotion pressman = null;
            // the print shop as one painted flipbook when it has been made (a Flow loop of its own corner of the painting:
            // the printer hauls the press bar, the platen comes down, the woman reads the fresh sheet); else the rigs
            bool pressFlip = false;
            if (Obj(txt, "pressman") is string pjo)
            {
                var psj = JsonUtility.FromJson<SpriteJ>(pjo);
                pressFlip = Flip("press", psj, planes[psj.host], planeOrder[psj.host] + 5, litS) != null;
            }
            foreach (var name in new[] { "platen", "pressman", "woman", "balcony", "market", "ship_big", "ship_small", "banner", "awning", "vines", "lantern", "smoke", "laundry_a", "laundry_b", "leaves_bl", "leaves_br", "leaves_bc" })
            {
                var o = Obj(txt, name);
                if (o == null) continue;
                if (pressFlip && (name == "platen" || name == "pressman" || name == "woman")) continue;
                var sj = JsonUtility.FromJson<SpriteJ>(o);
                if (RetiredFramingLeaf(name, sj.host)) continue;
                // the chimney smoke rises from the mid-town house's chimney (L3); the painting's split had left a ghost of
                // that chimney on the far city (L2) for the smoke to sit on (25 Nov 2026: removed, the smoke moves with
                // its real chimney)
                string hostKey = name == "smoke" && planes.ContainsKey("L3") ? "L3" : sj.host;
                var host = planes[hostKey];
                int order = planeOrder[hostKey] + (name == "platen" ? 4 : 5);
                // the couple on the balcony and the scribe's market stall in real motion (25 Nov 2026, owner: "the
                // background characters should be in motion using video"): Flow loops keyed on magenta
                // (tools/art/chroma_book.py), whole figures every frame, where the painted cut-outs stood
                if ((name == "balcony" || name == "market") && Flip(name, sj, host, order, litS) != null) continue;
                if (Rigs.TryGetValue(name, out var rig))
                {
                    var at = W((sj.rect_px[0] + sj.rect_px[2]) / 2f, sj.rect_px[3]);
                    var sc = Skinned(name, $"{Dir}/{sj.file}", host, new Vector3(at.x, at.y, 0f), rig.bones, cutoutMat, order);
                    var mo = sc.gameObject.AddComponent<CutoutMotion>(); mo.Cutout = sc; mo.Channels = rig.channels; mo.Seed = name.Length * 7 + 3;
                    if (name == "pressman") pressman = mo;
                    continue;
                }
                if (name == "banner" || name.StartsWith("laundry"))
                {   // cloth on its line or bracket: a Verlet sheet that bellies in the gusts and parts round a passing child
                    var tc = W((sj.rect_px[0] + sj.rect_px[2]) / 2f, sj.rect_px[1]);
                    Cloth(name, $"{Dir}/{sj.file}", host, new Vector3(tc.x, tc.y, 0f), cutoutMat, order, name == "banner" ? 80f : 55f);
                    continue;
                }
                bool ship = name.StartsWith("ship"), leaf = name.StartsWith("leaves"), hang = name == "banner" || name.StartsWith("laundry") || name == "lantern" || name == "vines" || name == "awning";
                var pivot = ship || name == "platen" || name == "smoke" ? new Vector2(0.5f, 0.5f) : leaf ? new Vector2(0.5f, 0f) : hang ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
                var sp = WorldPainterly.Import($"{Dir}/{sj.file}", ppm, pivot, 2048, true, maskR, 512, true);
                float px = Mathf.Lerp(sj.rect_px[0], sj.rect_px[2], pivot.x), py = Mathf.Lerp(sj.rect_px[3], sj.rect_px[1], pivot.y);
                var pos = W(px, py);
                var go = new GameObject($"Plate {name}"); go.transform.SetParent(host, false);
                go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order; sr.sharedMaterial = litS;
                if (name == "platen") pressScrew = go.transform;
                else if (ship)
                {
                    sr.sharedMaterial = Ripple("sails", 0.006f, 2.2f, 0.7f, 0.32f, 0.75f, 0f);
                    var life = go.AddComponent<PlateLife>(); life.Kind = PlateLife.Mode.Drift; life.Seed = name.Length;
                    life.Period = name == "ship_big" ? 26f : 19f; life.Amount = name == "ship_big" ? 1f : 0.7f;
                }
                else if (leaf) sr.sharedMaterial = leafWind;
                else if (name == "banner" || name.StartsWith("laundry")) sr.sharedMaterial = wind;
                else if (name == "awning") sr.sharedMaterial = Ripple("awning", 0.004f, 3.5f, 1.1f, 0.4f, 0.0f, 0f);
                else if (name == "vines") sr.sharedMaterial = Ripple("vines", 0.005f, 2.6f, 0.8f, 0.85f, 0.15f, 0f);
                else if (name == "smoke") { sr.sharedMaterial = Ripple("smoke", 0.035f, 1.6f, 0.35f, 0.05f, 0.85f, 1f); var life = go.AddComponent<PlateLife>(); life.Kind = PlateLife.Mode.Breathe; life.Period = 6.5f; life.Amount = 2f; }
                else if (name == "lantern")
                {
                    Chain(go, 0.42f, 0.55f);                                    // a real pendulum on its hook
                    var l = new GameObject("Lantern flame").AddComponent<Light2D>(); l.transform.SetParent(go.transform, false);
                    l.transform.localPosition = new Vector3(0f, -sp.bounds.size.y * 0.55f, 0f);
                    l.lightType = Light2D.LightType.Point; l.color = new Color(1f, 0.7f, 0.38f); l.pointLightOuterRadius = 2.4f; l.pointLightInnerRadius = 0.25f; l.intensity = 0.55f;
                    var so = new SerializedObject(l); so.FindProperty("m_NormalMapQuality").intValue = (int)Light2D.NormalMapQuality.Accurate;
                    so.FindProperty("m_NormalMapDistance").floatValue = 0.8f; so.ApplyModifiedPropertiesWithoutUndo();
                    l.gameObject.AddComponent<LightFlicker>().Base = 0.55f;
                }
            }
            if (pressman != null && pressScrew != null) { pressman.Follower = pressScrew; pressman.FollowerMove = new Vector2(0f, -0.012f); }

            // the market's red awning spans depth: tied to the pergola (near plane) and to the post on the white house's
            // roof (mid-town); a DepthSpan mesh whose columns follow the camera from the one plane's share to the other's
            // (tools/art/living_extras.py awning_span() cut it from the planes), so it never tears off either end
            if (File.Exists($"{Dir}/awning_span.json"))
            {
                var aj = JsonUtility.FromJson<SpanJ>(File.ReadAllText($"{Dir}/awning_span.json"));
                string ap = $"{Dir}/{aj.file}";
                if (AssetImporter.GetAtPath(ap) is TextureImporter ati)
                {
                    ati.textureType = TextureImporterType.Default; ati.alphaIsTransparency = false; ati.mipmapEnabled = true;
                    ati.wrapMode = TextureWrapMode.Clamp; ati.npotScale = TextureImporterNPOTScale.None;
                    ati.textureCompression = TextureImporterCompression.CompressedHQ; ati.SaveAndReimport();   // premultiplied
                }
                var host = planes["L4"];
                float fNear = host.GetComponent<ParallaxLayer>().Factor, fFar = planes["L3"].GetComponent<ParallaxLayer>().Factor;
                var go = new GameObject("Awning (depth span)"); go.transform.SetParent(host, false);
                go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = cutoutMat; mr.sortingOrder = planeOrder["L4"] + 2;
                var ds = go.AddComponent<DepthSpan>();
                ds.Texture = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
                ds.Min = W(aj.rect_px[0], aj.rect_px[3]); ds.Max = W(aj.rect_px[2], aj.rect_px[1]); ds.RefCamX = refCam.x;
                int cols = 24; ds.ColumnFactor = new float[cols + 1];
                for (int c = 0; c <= cols; c++)
                {
                    float xp = Mathf.Lerp(aj.rect_px[0], aj.rect_px[2], c / (float)cols);
                    ds.ColumnFactor[c] = Mathf.Clamp01((xp - aj.near_x_px) / Mathf.Max(1f, aj.far_x_px - aj.near_x_px)) * (fFar - fNear);
                }
                ds.Rows = 6; ds.enabled = false; ds.enabled = true;
            }

            // Panels 2, 3, ... (tools/art/panel_stitch.py, panel_frame.py, panel_grade.py): the same planes run on to the
            // right, each cut from the owner's next painting where it joins the last; Panel 2's smith at his anvil, the
            // carpenter, a porter hitching his sack, the baker at her oven; Panel 3's scribe, potter, the dyer's cloth, the
            // well's bucket and the pigeons on the cornices; their cloth on the wind
            float WmAll = Wm, roadY = 0f, roadX0 = Wm; CutoutMotion smith = null; FlipbookActor smithFlip = null;
            var allMarks = new System.Collections.Generic.List<MarksJ>();
            var roads = new System.Collections.Generic.List<(float x0, float y)>();      // each panel's road, from its seam
            float halfW = Hm / 2f * 16f / 9f;
            for (int pn = 2; File.Exists($"{Dir}/Panel{pn}/panel{pn}.json"); pn++)
            {
                string pdir = $"{Dir}/Panel{pn}";
                var t2 = File.ReadAllText($"{pdir}/panel{pn}.json");
                var m2 = JsonUtility.FromJson<Panel2J>(t2);
                var marks = JsonUtility.FromJson<MarksJ>(Obj(t2, "marks_px")); allMarks.Add(marks);
                WmAll = Mathf.Max(WmAll, m2.plate_px[0] / ppm);
                // the children's lane (25 Nov 2026, the live audit D-04/D-05/D-06): the street's top band runs from the shop
                // props' feet (canvas y ~1505-1515: the well, its pots, the anvil's stump, the baskets) to the deck's coping
                // (~1525-1545). On the props' own line (panel 2's mark) or above it (panel 3's mark sat 30 px up) the
                // children stood on them; a lane just in front of their feet passes them in front, and the porter's lane
                // (canvas 1536) stays in front of the children
                // Panel 4 (Old Kiln Square, 25 Nov 2026): its props stand further forward (the binder's trestles and the
                // reader's shoes at ~1535, the walkway's front edge at ~1548), so its lane runs at the front edge, in front
                // of all of them (a 7.7 cm step down from Panel 3's lane, walked like a riser)
                // Panels 2 and 3 share one lane line (25 Nov 2026): at 1522 vs 1525 their roads met in a 1.3 cm lip, and the
                // controller only climbs risers of 5 cm or more (smaller is "not a step"), so walking west Kai stopped dead
                // at the Panel 2|3 join (x 29.2 m) and Ishia waited behind him; a join is level or a real step (Panel 4: 7.7 cm)
                float laneCanvasY = pn == 4 ? 1543f : 1525f;
                float y = (plateH - (laneCanvasY - pad)) / ppm;
                roads.Add((pn == 2 ? RoadFromPx / ppm : (m2.seam_px[0] + m2.seam_px[1]) / 2f / ppm, y));
                foreach (var k in new[] { "L0", "L1", "L2", "L3", "L4" })
                {
                    var o = Obj(t2, k); if (o == null) continue;
                    var lj = JsonUtility.FromJson<LayerJ>(o);
                    var sp = WorldPainterly.Import($"{pdir}/{lj.file}", ppm * PlaneScale(), Vector2.zero, 8192, true, maskR, 4096);
                    var go = new GameObject($"{k} (panel {pn})"); go.transform.SetParent(planes[k], false);
                    go.transform.localPosition = new Vector3((m2.origin_px[0] - pad) / ppm, -pad / ppm, 0f);
                    var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = k == "L0" ? skyMat : lit; sr.sortingOrder = planeOrder[k] - (nPanels - pn);   // over the last panel across the seam's feather; never above planeOrder (see the contract above)
                }
                foreach (var name in Keys(Obj(t2, "sprites")))
                {
                    var sj = JsonUtility.FromJson<SpriteJ>(Obj(Obj(t2, "sprites"), name));
                    // a framing leaf that does not reach the frame's bottom edge (Panel 3's corner bush, cut by its painting's
                    // border 82 px above it) hangs in mid-air once a later panel continues the street past it: a dark blurred
                    // blob drifting over the bridge (25 Nov 2026, "Panel 3 bottom-corner dark blobs"); only bottom-anchored
                    // leaves frame the view
                    if (sj.host == "L5" && pn < nPanels && sj.rect_px != null && sj.rect_px.Length == 4 && sj.rect_px[3] < plateH + pad - 8) continue;
                    if (RetiredFramingLeaf(name, sj.host)) continue;
                    var host = planes[sj.host]; int order = planeOrder[sj.host] + 5;
                    string path = $"{pdir}/{sj.file}";
                    // the stiff rigs (owner's triage, 23 Nov) play as painted flipbooks when tools/art/flipbook.py has made them
                    if (name == "porter" && PorterJob(sj, host, order, litS)) continue;     // his job: sacks from the pile to the bakery
                    // the in-place workers (Flow loops of their own corner of the painting) draw one step behind the street,
                    // so the porter, who walks the street in front of their shops, always passes in front of them
                    string fkey = name == "blacksmith" ? "smith" : name;
                    if ((name == "blacksmith" || name == "porter" || name == "baker" || name == "carpenter" || name == "scribe" || name == "potter"
                         || name == "binder" || name == "reader")                       // Panel 4, Old Kiln Square (25 Nov 2026)
                        && Flip(fkey, sj, host, name == "porter" ? order : order - 1, litS) is FlipbookActor fa)
                    {
                        if (name == "blacksmith") smithFlip = fa;
                        continue;
                    }
                    if (Rigs2.TryGetValue(name, out var rig))
                    {
                        var at = W((sj.rect_px[0] + sj.rect_px[2]) / 2f, sj.rect_px[3]);
                        var sc = Skinned(name, path, host, new Vector3(at.x, at.y, 0f), rig.bones, cutoutMat, order);
                        if (name == "porter")
                        {   // he walks the street with his sack, back and forth between the forge and the bakery
                            var wk = sc.gameObject.AddComponent<CutoutWalker>(); wk.Cutout = sc; wk.XA = 20.8f; wk.XB = 26.4f;
                            continue;
                        }
                        var mo = sc.gameObject.AddComponent<CutoutMotion>(); mo.Cutout = sc; mo.Channels = rig.channels; mo.Seed = name.Length * 7 + 3 + pn;
                        if (name == "blacksmith") smith = mo;
                        continue;
                    }
                    // real pigeons (owner, 24 Nov: "none of them should have stupid motions"): their Flow book draws them
                    // (idle loop, take-off, their own wingbeats away); the painting's cut-out is no longer drawn
                    if (PigeonGroup(name) is string pg && HasPigeonBook(pg))
                    {
                        if (name != "pigeon_b") PigeonBook(pg, host, order, litS);
                        continue;
                    }
                    bool leaf = name.StartsWith("leaves"), cloth = name.StartsWith("laundry") || name.StartsWith("cloth"), bird = name.StartsWith("pigeon");
                    if (cloth)
                    {
                        var tc = W((sj.rect_px[0] + sj.rect_px[2]) / 2f, sj.rect_px[1]);
                        float Fc = host.GetComponent<ParallaxLayer>().Factor, cc = Mathf.Clamp(tc.x, refCam.x, WmAll - halfW);
                        Cloth($"{name} (panel {pn})", path, host, new Vector3(tc.x - (cc - refCam.x) * Fc, tc.y, 0f), cutoutMat, order, name.StartsWith("cloth") ? 45f : 55f);
                        continue;
                    }
                    bool hang = cloth || name.StartsWith("awning") || name == "lantern" || name == "vines" || name == "bucket";
                    var pivot = name == "smoke" ? new Vector2(0.5f, 0.5f) : leaf || bird ? new Vector2(0.5f, 0f) : hang ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
                        var sp = WorldPainterly.Import(path, ppm, pivot, 2048, true, maskR, 512, true);
                    var pos = W(Mathf.Lerp(sj.rect_px[0], sj.rect_px[2], pivot.x), Mathf.Lerp(sj.rect_px[3], sj.rect_px[1], pivot.y));
                    // a plane that does not scroll with the walkway shows this sprite as painted when the camera reaches it
                    float F = host.GetComponent<ParallaxLayer>().Factor, ca = Mathf.Clamp(pos.x, refCam.x, WmAll - halfW);
                    var go = new GameObject($"Plate {name} (panel {pn})"); go.transform.SetParent(host, false);
                    go.transform.localPosition = new Vector3(pos.x - (ca - refCam.x) * F, pos.y, 0f);
                    var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order; sr.sharedMaterial = litS;
                    if (leaf) sr.sharedMaterial = leafWind;
                    else if (cloth) sr.sharedMaterial = wind;
                    else if (name.StartsWith("awning")) sr.sharedMaterial = Ripple("awning", 0.004f, 3.5f, 1.1f, 0.4f, 0.0f, 0f);
                    else if (name == "vines") sr.sharedMaterial = Ripple("vines", 0.005f, 2.6f, 0.8f, 0.85f, 0.15f, 0f);
                    else if (name == "smoke") { sr.sharedMaterial = Ripple("smoke", 0.035f, 1.6f, 0.35f, 0.05f, 0.85f, 1f); var life = go.AddComponent<PlateLife>(); life.Kind = PlateLife.Mode.Breathe; life.Period = 7.1f; life.Amount = 2f; life.Seed = 5; }
                    else if (bird)
                    {   // a pigeon pecks, bobs, ruffles and hops, and takes off if a child sprints by (PerchedBird)
                        var pb = go.AddComponent<PerchedBird>(); pb.Seed = name.Length + name[name.Length - 1];
                    }
                    else if (name == "bucket") Chain(go, 0.55f, 1.4f);                 // the well's bucket on its rope
                    else if (name == "lantern")
                    {
                        Chain(go, 0.42f, 0.55f);
                        var l = new GameObject("Lantern flame").AddComponent<Light2D>(); l.transform.SetParent(go.transform, false);
                        l.transform.localPosition = new Vector3(0f, -sp.bounds.size.y * 0.55f, 0f);
                        l.lightType = Light2D.LightType.Point; l.color = new Color(1f, 0.7f, 0.38f); l.pointLightOuterRadius = 2.2f; l.pointLightInnerRadius = 0.22f; l.intensity = 0.5f;
                        l.gameObject.AddComponent<LightFlicker>().Base = 0.5f;
                    }
                }
            }
            if (roads.Count > 0) { roadY = roads[0].y; roadX0 = roads[0].x0; }

            // the painting's own ink birds, flapping through the aqueduct's arches (frames sorted wings-up to wings-level)
            AddBirds(txt, planes["L2"]);

            // where the feet go: the bridge walkway, the stair to the Door, its landing; walls at the frame's ends
            var solids = new GameObject("Collision").transform;
            void Solid(string n, float x0, float x1, float y0, float y1)
            {
                var go = new GameObject(n) { layer = ProjectSetup.WorldLayer }; go.transform.SetParent(solids, false);
                go.transform.position = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0);
                go.AddComponent<BoxCollider2D>().size = new Vector2(x1 - x0, y1 - y0);
            }
            float bridge = (plateH - walk.bridge_top_px) / ppm, landing = (plateH - walk.landing_top_px) / ppm;
            // the stair to the Door: one collider per PAINTED tread, its top on the tread's front edge (25 Nov 2026, the
            // live audit D-14: four even boxes sat up to a full step off the six painted treads, so a boot hovered over
            // the stone). Plate px, read off L4: each tread's nosing x and top y; the landing follows the last one
            var treads = new[] { (2577f, 1403f), (2638f, 1363f), (2720f, 1308f), (2805f, 1249f), (2896f, 1205f), (2973f, 1167f) };
            float stairX0 = treads[0].Item1 / ppm, stairX1 = 3031f / ppm;
            Solid("bridge walkway", -1f, stairX0, bridge - 2f, bridge);
            for (int i = 0; i < treads.Length; i++)
            {
                float x0 = treads[i].Item1 / ppm, x1 = (i + 1 < treads.Length ? treads[i + 1].Item1 : 3031f) / ppm;
                Solid($"stair {i + 1}", x0, x1 + 0.01f, bridge - 2f, (plateH - treads[i].Item2) / ppm);
            }
            float landX1 = WmAll > Wm ? SlopeFromPx / ppm : Wm + 1f;
            Solid("door landing", stairX1, landX1, landing - 2f, landing);
            if (WmAll > Wm)
            {
                // past the Door the grass slopes down to the workshops' road: four low steps (each well under StepUp)
                for (int i = 0; i < 4; i++)
                {
                    float x0 = Mathf.Lerp(landX1, roadX0, i / 4f), x1 = Mathf.Lerp(landX1, roadX0, (i + 1) / 4f);
                    Solid($"slope step {i + 1}", x0, x1 + 0.01f, roadY - 2f, Mathf.Lerp(landing, roadY, (i + 1) / 4f));
                }
                for (int r = 0; r < roads.Count; r++)
                {
                    float x1 = r + 1 < roads.Count ? roads[r + 1].x0 : WmAll + 1f;
                    Solid($"road (panel {r + 2})", roads[r].x0, x1, roads[r].y - 2f, roads[r].y);       // a joint of 5 cm or more is a step
                    // a lip between the controller's skin (1 cm) and its smallest step (5 cm) is a wall to it: never build one
                    if (r > 0 && Mathf.Abs(roads[r].y - roads[r - 1].y) is float lip && lip > 0.01f && lip < 0.05f)
                        Debug.LogError($"Ochrebound: road (panel {r + 2}) meets road (panel {r + 1}) in a {lip * 100f:0.0} cm lip the kids cannot climb");
                }
            }
            // the street's ends stop the kids a little inside the painting (the camera stops at the painting's edge, so a
            // wall right at the edge let a child walk half out of the picture)
            const float EndMargin = 0.7f;
            // the west end (owner, 29 Nov 2026: "they cannot go to the absolute left") is the painting's own edge, past the
            // print shop's front (the 25 Nov audit D-06 had stopped them at 5.3 m, the shop's counter); WestEnd() does the
            // same to an open scene
            Solid("wall west", -2f, EndMargin, -2f, Hm + 2f);
            Solid("wall east", WmAll - EndMargin, WmAll + 2f, -2f, Hm + 2f);

            // Ishia, playable, where the painted girl walked; Kai standing a step behind her, as the painting set them
            var body = WorldBuilder.BuildPlayer(new[] { 7.42f, bridge }, camGo, out var anim, out var driver);
            var ishiaArt = anim.Art;
            if (ishiaArt != null && ishiaArt.Get("idle") != null) body.Visual.GetComponent<SpriteRenderer>().sprite = ishiaArt.Get("idle").Drawings[0].Sprite;
            var kaiArt = AssetDatabase.LoadAssetAtPath<CharacterArt>(CharacterArtImporter.Root + "/Kai/KaiArt.asset");
            // Kai walks with her (Companion): his own body on the same ground, his own drawings, a step behind her
            var kai = new GameObject("Kai"); kai.transform.position = new Vector3(6.21f, bridge, 0f);
            var kInput = kai.AddComponent<PlayerInput2D>();
            var kBody = kai.AddComponent<PlatformerController>(); kBody.Input = kInput; kBody.Tuning = body.Tuning; kBody.WorldMask = body.WorldMask;
            var kVis = new GameObject("Visual"); kVis.transform.SetParent(kai.transform, false);
            var ksr = kVis.AddComponent<SpriteRenderer>(); ksr.sharedMaterial = ProjectSetup.CharacterDye != null ? ProjectSetup.CharacterDye : ProjectSetup.SpriteLit; ksr.sortingOrder = 9;
            var kanim = kVis.AddComponent<FrameAnimator>(); kanim.Art = kaiArt;
            kVis.AddComponent<DyeApplier>().Animator = kanim;
            kBody.Visual = kVis.transform;
            var kDriver = kai.AddComponent<CharacterAnimationDriver>(); kDriver.Body = kBody; kDriver.Anim = kanim; kDriver.Sprite = ksr;
            var comp = kai.AddComponent<Companion>(); comp.Leader = body; comp.Body = kBody;
            if (kaiArt != null && kaiArt.Get("idle") != null) ksr.sprite = kaiArt.Get("idle").Drawings[0].Sprite;
            // their own, firmer ellipse (tools/art/figure_painter.py kid_shadow): at a jump's apex it is still a clear mark
            var shadowSp = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/World/actors/kid_shadow.png")
                           ?? AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/World/actors/contact_shadow.png");
            // 0.68 / 0.72 m x 0.22 m (25 Nov 2026: at 0.62 x 0.14 m it hid under the boots and, shrunk at a jump's apex, read as
            // ~8 px of faint smudge; now the apex mark is ~0.5 x 0.15 m at half opacity, clear on the stones)
            foreach (var (t, w) in new[] { (body.transform, 0.68f), (kai.transform, 0.72f) })
            {
                if (shadowSp == null) break;
                var sh = new GameObject("Contact shadow"); sh.transform.SetParent(t, false);
                sh.transform.localPosition = new Vector3(0.02f, 0.015f, 0f); sh.transform.localScale = new Vector3(w, 0.88f, 1f);
                var s = sh.AddComponent<SpriteRenderer>(); s.sprite = shadowSp; s.sharedMaterial = ProjectSetup.SpriteUnlit; s.sortingOrder = 7;
                // 25 Nov 2026 (owner: the shadow jumped into the air with them): it lies on the street or the stair tread
                // straight below, shrinking and fading a little with the height of the jump
                var gs = sh.AddComponent<GroundShadow>(); gs.Body = t.GetComponent<PlatformerController>(); gs.Offset = new Vector2(0.02f, 0.015f);
            }
            // a breath of the ground under their feet (owner, 24 Nov 2026: surface-matched footstep dust): limestone off the
            // deck, the stairs and the cobbles, pollen off the grass by the Door; read from the drawings' planted feet
            FootstepDust(body, driver, kBody, kDriver);
            var gameplay = CameraRigBuilder.Build(cam, body, new Rect(0f, 0f, WmAll, Hm), out var focus);
            var lens = gameplay.Lens; lens.OrthographicSize = Hm / 2f; gameplay.Lens = lens;
            // the street slides sideways only: one painting tall, clamped to its ends (a 2D confiner box exactly as tall as
            // the view has no room and pins the camera to the street's middle)
            var confiner = gameplay.GetComponent<Unity.Cinemachine.CinemachineConfiner2D>();
            if (confiner != null) UnityEngine.Object.DestroyImmediate(confiner);
            var framing = gameplay.gameObject.AddComponent<StreetFraming>(); framing.Left = 0f; framing.Right = WmAll; framing.Y = Hm / 2f;

            // one golden afternoon: ambient and sun nearly neutral (the plate is already painted in that light), a faint
            // normal-mapped key from the upper left for the stone, the workshop lantern, the Door's warmth, the heroes' rims
            var sl = WorldPainterly.Lights(body.transform);
            sl.AmbientColor = new Color(0.86f, 0.87f, 0.9f); sl.SunColor = new Color(0.16f, 0.13f, 0.09f); sl.RimStrength = 0.6f; sl.Apply();
            Light2D Point(string n, Vector2 at, Color c, float r, float i, float nd = -1f, int style = 0)
            {
                var l = new GameObject(n).AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point; l.blendStyleIndex = style;
                l.transform.position = new Vector3(at.x, at.y, 0f); l.color = c; l.pointLightOuterRadius = r; l.pointLightInnerRadius = r * 0.15f; l.intensity = i;
                if (nd > 0f)
                {
                    var so = new SerializedObject(l);
                    so.FindProperty("m_NormalMapQuality").intValue = (int)Light2D.NormalMapQuality.Accurate;
                    so.FindProperty("m_NormalMapDistance").floatValue = nd; so.ApplyModifiedPropertiesWithoutUndo();
                }
                return l;
            }
            Point("Key (afternoon sun, upper left)", new Vector2(-4f, Hm + 5f), new Color(1f, 0.86f, 0.62f), 28f, 0.16f, 4f);
            var doorC = W((walk.door_px[0] + walk.door_px[2]) / 2f + pad, (walk.door_px[1] + walk.door_px[3]) / 2f + pad);
            Point("The Door's warmth", doorC + new Vector2(-0.4f, 0.2f), new Color(1f, 0.8f, 0.5f), 3.2f, 0.11f, 1.2f);
            var kaiRim = Point("Kai rim (sun side)", new Vector2(6.21f - 0.95f, bridge + 1.8f), new Color(1f, 0.8f, 0.52f), 2.4f, 0.6f, 0.45f, 3);

            // air: sunlit motes at the Door, a chimney's smoke
            var add = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/FxAdditive.mat");
            ParticleSystem Ps(string n, Vector2 at, Transform parent, int order)
            {
                var go = new GameObject(n); go.transform.SetParent(parent, false); go.transform.position = new Vector3(at.x, at.y, 0f);
                var ps = go.AddComponent<ParticleSystem>(); var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = add; r.sortingOrder = order;
                var mm = ps.main; mm.loop = true; mm.prewarm = true; mm.simulationSpace = ParticleSystemSimulationSpace.World; return ps;
            }
            var motes = Ps("Sunlit motes at the Door", doorC + new Vector2(-0.6f, -0.3f), null, -20);
            { var mm = motes.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f); mm.startColor = new Color(1f, 0.86f, 0.55f, 0.75f); mm.maxParticles = 60; }
            { var e = motes.emission; e.rateOverTime = 5f; var s = motes.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(2.4f, 2.2f, 0.1f); }
            { var n = motes.noise; n.enabled = true; n.strength = 0.12f; n.frequency = 0.3f; var v = motes.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0.02f, 0.08f); v.y = new ParticleSystem.MinMaxCurve(0.01f, 0.05f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); }
            { var c = motes.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) }); c.color = g; }
            var smoke = Ps("Chimney smoke", W(walk.chimney_px[0] + pad, walk.chimney_px[1] + pad), planes["L3"], -59);
            { var mm = smoke.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f); mm.startColor = new Color(1f, 0.97f, 0.92f, 0.10f); mm.maxParticles = 40; }
            { var e = smoke.emission; e.rateOverTime = 2.2f; var v = smoke.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0.06f, 0.14f); v.y = new ParticleSystem.MinMaxCurve(0.18f, 0.3f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); }
            { var sz = smoke.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.6f)); var n = smoke.noise; n.enabled = true; n.strength = 0.1f; n.frequency = 0.25f; }
            { var c = smoke.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(0, 1) }); c.color = g; }
            // (the plate already paints its birds around the aqueduct: no particle birds over them)

            var glowSp = WorldPainterly.Import(Dir + "/glow.png", 128f, new Vector2(0.5f, 0.5f), 256, false, null);
            if (glowSp != null)
            {
                var gl = new GameObject("The Door's breath of light"); gl.transform.position = new Vector3(doorC.x - 0.15f, doorC.y - 0.1f, 0f);
                gl.transform.localScale = Vector3.one * 1.9f;
                var gsr = gl.AddComponent<SpriteRenderer>(); gsr.sprite = glowSp; gsr.sortingOrder = -21; gsr.color = new Color(1f, 1f, 1f, 0.09f);   // a subtle aura (owner): the painted wood stays legible
                gsr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/FxAdditive.mat");
                var life = gl.AddComponent<PlateLife>(); life.Kind = PlateLife.Mode.Breathe; life.Period = 5.5f; life.Amount = 6f;
            }
            foreach (var marks in allMarks)
            {
                // Panel 4's bakery kilns (25 Nov 2026): two brick chimneys breathing thin smoke, live (the painted plumes
                // were erased from the plate: painted smoke hangs frozen)
                foreach (var (kn, kp) in new[] { ("Kiln chimney smoke (left)", marks.kiln_a), ("Kiln chimney smoke (right)", marks.kiln_b) })
                {
                    if (kp == null || kp.Length < 2) continue;
                    var ks = Ps(kn, W(kp[0] + pad, kp[1] + pad), null, -29);
                    { var mm = ks.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.4f); mm.startColor = new Color(0.94f, 0.92f, 0.9f, 0.10f); mm.maxParticles = 40; }
                    { var e = ks.emission; e.rateOverTime = kn.Contains("left") ? 2.3f : 1.9f; var v = ks.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(-0.12f, -0.04f); v.y = new ParticleSystem.MinMaxCurve(0.18f, 0.3f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); }
                    { var sz = ks.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.6f)); var n = ks.noise; n.enabled = true; n.strength = 0.1f; n.frequency = 0.25f; }
                    { var c = ks.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(0, 1) }); c.color = g; }
                }
                if (marks.forge_fire == null || marks.forge_fire.Length < 2) continue;      // only the panel with the smithy
                // the forge and the oven: fire light that breathes, a glow on the wall; sparks off the anvil on each blow
                Vector2 M(float[] px) => W(px[0] + pad, px[1] + pad);
                var forge = Point("Forge fire", M(marks.forge_fire) + new Vector2(0f, 0.05f), new Color(1f, 0.55f, 0.26f), 2.6f, 0.62f, 0.9f);
                var ff = forge.gameObject.AddComponent<LightFlicker>(); ff.Base = 0.62f; ff.Depth = 0.2f; ff.Speed = 2.4f;
                var oven = Point("Oven fire", M(marks.oven_fire), new Color(1f, 0.6f, 0.3f), 2.0f, 0.5f, 0.9f);
                var of = oven.gameObject.AddComponent<LightFlicker>(); of.Base = 0.5f; of.Depth = 0.16f; of.Speed = 1.7f;
                if (glowSp != null)
                    foreach (var (n, at, sz, per) in new[] { ("Forge glow", M(marks.forge_fire), 1.2f, 3.1f), ("Oven glow", M(marks.oven_fire), 1.0f, 4.3f) })
                    {
                        var g = new GameObject(n); g.transform.position = new Vector3(at.x, at.y, 0f); g.transform.localScale = Vector3.one * sz;
                        var gsr = g.AddComponent<SpriteRenderer>(); gsr.sprite = glowSp; gsr.sortingOrder = -24; gsr.color = new Color(1f, 0.75f, 0.5f, 0.28f);
                        gsr.sharedMaterial = add;
                        var life = g.AddComponent<PlateLife>(); life.Kind = PlateLife.Mode.Breathe; life.Period = per; life.Amount = 5f;
                    }
                var sparks = Ps("Sparks off the anvil", M(marks.anvil), null, -22);
                { var mm = sparks.main; mm.loop = true; mm.prewarm = false; mm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f); mm.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.6f); mm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.026f); mm.startColor = new Color(1f, 0.72f, 0.32f, 1f); mm.gravityModifier = 0.9f; mm.maxParticles = 80; }
                { var e = sparks.emission; e.rateOverTime = 0f; var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 55f; sh.radius = 0.02f; sh.rotation = new Vector3(-90f, 0f, 0f); }
                { var c = sparks.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.5f), 0), new GradientColorKey(new Color(1f, 0.4f, 0.15f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); c.color = g; }
                if (smith != null)
                {
                    var ss = sparks.gameObject.AddComponent<StrikeSparks>(); ss.Motion = smith; ss.Channel = 0; ss.Sparks = sparks; ss.Flash = forge;
                }
                else if (smithFlip != null) { smithFlip.Burst = null; smithFlip.Flash = forge; }      // the flipbook draws its own sparks; the forge flashes on each blow
                var smoke2 = Ps("Forge chimney smoke", M(marks.chimney), null, -29);
                { var mm = smoke2.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f); mm.startColor = new Color(0.92f, 0.9f, 0.88f, 0.10f); mm.maxParticles = 40; }
                { var e = smoke2.emission; e.rateOverTime = 2.4f; var v = smoke2.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0.06f, 0.14f); v.y = new ParticleSystem.MinMaxCurve(0.2f, 0.32f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); }
                { var sz = smoke2.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.6f)); var n = smoke2.noise; n.enabled = true; n.strength = 0.1f; n.frequency = 0.25f; }
                { var c = smoke2.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(0, 1) }); c.color = g; }
            }
            var bridgeMotes = Ps("Sunlit dust over the bridge", new Vector2(WmAll * 0.5f, bridge + 1.4f), null, 30);
            { var mm = bridgeMotes.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(8f, 13f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f); mm.startColor = new Color(1f, 0.88f, 0.6f, 0.55f); mm.maxParticles = Mathf.RoundToInt(90 * WmAll / Wm); }
            { var e = bridgeMotes.emission; e.rateOverTime = 7f * WmAll / Wm; var sh = bridgeMotes.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(WmAll, 2.6f, 0.1f); }
            { var v = bridgeMotes.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0.05f, 0.16f); v.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.04f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); var n = bridgeMotes.noise; n.enabled = true; n.strength = 0.1f; n.frequency = 0.3f; }
            { var c = bridgeMotes.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) }); c.color = g; }

            // the living painting: one air, cloud shadows, god rays, Verlet cloth, gliding ships, birds, pennants, walkers, petals,
            // pollen, the potter's wheel; the forge's and the oven's heat; the lo-fi music
            AddLiving(planes, planeOrder, refCam, Wm, WmAll, Hm, body.transform, kai.transform, lit, litS, skyMat, doorC, maskR);
            if (WmAll > Wm)
            {
                Haze("Heat over the forge", $"{Dir}/Panel2", $"{Dir}/Panel2/panel2.json", 4630f, 905f, 4825f, 1085f, planes["L4"], planeOrder["L4"] + 2, maskR);
                if (File.Exists($"{Dir}/Panel3/panel3.json"))
                    Haze("Heat over the oven", $"{Dir}/Panel3", $"{Dir}/Panel3/panel3.json", 6690f, 865f, 6840f, 1040f, planes["L4"], planeOrder["L4"] + 3, maskR);
                var dustMat = TexMat("HeroFrame_Dust", "Universal Render Pipeline/2D/Sprite-Unlit-Default", ProjectSetup.Root + "/Art/World/fx/mote.png");
                var saw = Particles("Sawdust at the carpenter's bench", W(5371f + pad, 1129f + pad), null, -24, dustMat);
                var sm = saw.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f); sm.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
                sm.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f); sm.startColor = new Color(0.62f, 0.47f, 0.3f, 0.85f); sm.gravityModifier = 0.22f; sm.maxParticles = 40;
                var se = saw.emission; se.rateOverTime = 5f; var ssh = saw.shape; ssh.shapeType = ParticleSystemShapeType.Box; ssh.scale = new Vector3(0.35f, 0.04f, 0.1f);
            }

            // one sheet of cold-press paper over everything, and the film finish (LUT, a little bloom, a soft vignette)
            var paperTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/paper_grain.png");
            var grain = Mat("HeroFrame_PaperGrain", "Ochrebound/PaperGrain"); grain.SetTexture("_Grain", paperTex); grain.SetFloat("_Strength", 0.05f);
            var white = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "/white.png");
            if (white != null)
            {
                var pg = new GameObject("Paper grain"); pg.transform.SetParent(camGo.transform, false); pg.transform.localPosition = new Vector3(0, 0, 5f);
                var psr = pg.AddComponent<SpriteRenderer>(); psr.sprite = white; psr.sharedMaterial = grain; psr.sortingOrder = 500;
                pg.transform.localScale = new Vector3(Hm * 2.4f / white.bounds.size.x, Hm * 1.05f / white.bounds.size.y, 1f);
            }
            Grade(cam);
            camGo.AddComponent<CameraNudge>();
            AddGiantDirector();
            AddSiblings();
            AddLoreLife();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Ochrebound: Hero Frame built");
        }

        // bones as fractions of each cut-out (pivot, tip, parent), measured on the painted figures; then their motion
        static CutoutMotion.Channel Ch(int bone, CutoutMotion.Kind k, float amp, float period, float phase = 0f, float hold = 0.8f)
            => new CutoutMotion.Channel { Bone = bone, Mode = k, Amp = amp, Period = period, Phase = phase, Hold = hold };
        static readonly System.Collections.Generic.Dictionary<string, ((Vector2, Vector2, int)[] bones, CutoutMotion.Channel[] channels)> Rigs = new()
        {
            { "pressman", (new[] { (new Vector2(0.345f, 0.99f), new Vector2(0.33f, 0.575f), -1), (new Vector2(0.324f, 0.569f), new Vector2(0.411f, 0.178f), 0),
                                   (new Vector2(0.419f, 0.172f), new Vector2(0.438f, 0.034f), 1), (new Vector2(0.446f, 0.253f), new Vector2(0.53f, 0.28f), 1),
                                   (new Vector2(0.971f, 0.201f), new Vector2(0.645f, 0.316f), -1) },
                           new[] { Ch(1, CutoutMotion.Kind.Stroke, 3.2f, 4.6f), Ch(1, CutoutMotion.Kind.Sine, 0.5f, 3.9f), Ch(2, CutoutMotion.Kind.Stroke, -2f, 4.6f),
                                   Ch(3, CutoutMotion.Kind.Stroke, 2.5f, 4.6f), Ch(4, CutoutMotion.Kind.Stroke, -3.4f, 4.6f) }) },
            { "woman", (new[] { (new Vector2(0.5f, 0.994f), new Vector2(0.463f, 0.58f), -1), (new Vector2(0.463f, 0.574f), new Vector2(0.447f, 0.209f), 0),
                                (new Vector2(0.442f, 0.197f), new Vector2(0.463f, 0.035f), 1), (new Vector2(0.516f, 0.275f), new Vector2(0.21f, 0.391f), 1) },
                        new[] { Ch(1, CutoutMotion.Kind.Sine, 0.7f, 4.1f), Ch(2, CutoutMotion.Kind.Gesture, -5f, 5f, 0, 1.4f), Ch(3, CutoutMotion.Kind.Gesture, 4f, 6f, 0, 1.6f) }) },
            { "balcony", (new[] { (new Vector2(0.5f, 0.99f), new Vector2(0.5f, 0.83f), -1),
                                  (new Vector2(0.2f, 0.83f), new Vector2(0.21f, 0.24f), 0), (new Vector2(0.21f, 0.22f), new Vector2(0.21f, 0.035f), 1), (new Vector2(0.29f, 0.36f), new Vector2(0.45f, 0.54f), 1),
                                  (new Vector2(0.677f, 0.83f), new Vector2(0.677f, 0.24f), 0), (new Vector2(0.677f, 0.21f), new Vector2(0.688f, 0.035f), 4), (new Vector2(0.593f, 0.38f), new Vector2(0.503f, 0.54f), 4) },
                          new[] { Ch(1, CutoutMotion.Kind.Sine, 0.6f, 3.7f), Ch(2, CutoutMotion.Kind.Gesture, 6f, 4f, 0, 1f), Ch(3, CutoutMotion.Kind.Gesture, 8f, 3.5f, 0, 0.8f),
                                  Ch(4, CutoutMotion.Kind.Sine, 0.6f, 4.2f, 0.3f), Ch(5, CutoutMotion.Kind.Gesture, -5f, 4.5f, 0, 1.2f), Ch(6, CutoutMotion.Kind.Gesture, -6f, 5f, 0, 0.9f) }) },
            { "market", (new[] { (new Vector2(0.5f, 0.99f), new Vector2(0.5f, 0.82f), -1),
                                 (new Vector2(0.319f, 0.78f), new Vector2(0.319f, 0.33f), 0), (new Vector2(0.319f, 0.33f), new Vector2(0.319f, 0.12f), 1),
                                 (new Vector2(0.772f, 0.97f), new Vector2(0.772f, 0.25f), 0), (new Vector2(0.772f, 0.23f), new Vector2(0.779f, 0.04f), 3) },
                         new[] { Ch(1, CutoutMotion.Kind.Sine, 0.6f, 4.4f), Ch(2, CutoutMotion.Kind.Gesture, 5f, 5f, 0, 1.2f), Ch(3, CutoutMotion.Kind.Sine, 0.5f, 3.8f, 0.4f), Ch(4, CutoutMotion.Kind.Gesture, -6f, 4.2f, 0, 1f) }) },
        };

        // Panel 2's people (bones as fractions of each cut-out, y from the top, as above)
        static readonly System.Collections.Generic.Dictionary<string, ((Vector2, Vector2, int)[] bones, CutoutMotion.Channel[] channels)> Rigs2 = new()
        {
            { "blacksmith", (new[] { (new Vector2(0.3f, 0.99f), new Vector2(0.3f, 0.55f), -1), (new Vector2(0.33f, 0.55f), new Vector2(0.62f, 0.16f), 0),
                                     (new Vector2(0.64f, 0.15f), new Vector2(0.76f, 0.04f), 1), (new Vector2(0.72f, 0.27f), new Vector2(0.88f, 0.47f), 1),
                                     (new Vector2(0.42f, 0.26f), new Vector2(0.38f, 0.42f), 1) },
                             new[] { Ch(3, CutoutMotion.Kind.Strike, 24f, 1.3f), Ch(1, CutoutMotion.Kind.Strike, 2.2f, 1.3f), Ch(2, CutoutMotion.Kind.Strike, 2.5f, 1.3f),
                                     Ch(4, CutoutMotion.Kind.Sine, 1.2f, 2.6f, 0.25f) }) },
            { "carpenter", (new[] { (new Vector2(0.22f, 0.99f), new Vector2(0.3f, 0.62f), -1), (new Vector2(0.28f, 0.62f), new Vector2(0.56f, 0.2f), 0),
                                    (new Vector2(0.6f, 0.18f), new Vector2(0.72f, 0.05f), 1), (new Vector2(0.33f, 0.38f), new Vector2(0.45f, 0.82f), 1),
                                    (new Vector2(0.62f, 0.36f), new Vector2(0.78f, 0.82f), 1), (new Vector2(0.93f, 0.86f), new Vector2(0.93f, 0.74f), -1) },
                            new[] { Ch(1, CutoutMotion.Kind.Stroke, -3.5f, 2.2f), Ch(3, CutoutMotion.Kind.Stroke, 3f, 2.2f), Ch(4, CutoutMotion.Kind.Stroke, 3f, 2.2f),
                                    Ch(2, CutoutMotion.Kind.Sine, 1f, 2.2f, 0.2f) }) },
            // the porter walks (CutoutWalker): pelvis, trunk, sack and arms, head; two bones per leg, measured on his stride
            { "porter", (new[] { (new Vector2(0.47f, 0.6f), new Vector2(0.47f, 0.52f), -1), (new Vector2(0.48f, 0.58f), new Vector2(0.7f, 0.22f), 0),
                                 (new Vector2(0.62f, 0.25f), new Vector2(0.18f, 0.12f), 1), (new Vector2(0.8f, 0.18f), new Vector2(0.88f, 0.05f), 1),
                                 (new Vector2(0.53f, 0.62f), new Vector2(0.63f, 0.77f), 0), (new Vector2(0.63f, 0.77f), new Vector2(0.84f, 0.94f), 4),
                                 (new Vector2(0.44f, 0.62f), new Vector2(0.32f, 0.77f), 0), (new Vector2(0.32f, 0.77f), new Vector2(0.13f, 0.92f), 6) },
                         new CutoutMotion.Channel[0]) },
            // Panel 3: the old scribe writing (a scratch of the pen, now and then a dip of the quill, a glance at the page)
            { "scribe", (new[] { (new Vector2(0.38f, 0.99f), new Vector2(0.38f, 0.72f), -1), (new Vector2(0.38f, 0.72f), new Vector2(0.47f, 0.3f), 0),
                                 (new Vector2(0.5f, 0.3f), new Vector2(0.56f, 0.06f), 1), (new Vector2(0.55f, 0.33f), new Vector2(0.88f, 0.42f), 1),
                                 (new Vector2(0.42f, 0.36f), new Vector2(0.62f, 0.48f), 1) },
                         new[] { Ch(1, CutoutMotion.Kind.Sine, 0.6f, 4.4f), Ch(2, CutoutMotion.Kind.Gesture, -4f, 5.5f, 0, 1.2f), Ch(3, CutoutMotion.Kind.Sine, 1.1f, 0.85f),
                                 Ch(3, CutoutMotion.Kind.Gesture, 7f, 6.5f, 0, 0.7f), Ch(4, CutoutMotion.Kind.Sine, 0.5f, 3.1f, 0.3f) }) },
            // the potter shaping clay at the wheel: a steady rhythm of the hands, the trunk following, a look at the pot
            { "potter", (new[] { (new Vector2(0.42f, 0.99f), new Vector2(0.42f, 0.75f), -1), (new Vector2(0.42f, 0.75f), new Vector2(0.52f, 0.3f), 0),
                                 (new Vector2(0.58f, 0.26f), new Vector2(0.66f, 0.05f), 1), (new Vector2(0.56f, 0.33f), new Vector2(0.88f, 0.42f), 1) },
                         new[] { Ch(1, CutoutMotion.Kind.Sine, 0.8f, 3.2f), Ch(3, CutoutMotion.Kind.Sine, 1.6f, 0.95f), Ch(3, CutoutMotion.Kind.Sine, 0.6f, 2.3f, 0.4f),
                                 Ch(2, CutoutMotion.Kind.Gesture, -3f, 6f, 0, 1.4f) }) },
            { "baker", (new[] { (new Vector2(0.45f, 0.99f), new Vector2(0.45f, 0.56f), -1), (new Vector2(0.45f, 0.56f), new Vector2(0.5f, 0.16f), 0),
                                (new Vector2(0.52f, 0.15f), new Vector2(0.62f, 0.03f), 1), (new Vector2(0.6f, 0.26f), new Vector2(0.97f, 0.4f), 1) },
                        new[] { Ch(1, CutoutMotion.Kind.Sine, 0.6f, 4.3f), Ch(3, CutoutMotion.Kind.Gesture, 7f, 4.5f, 0, 1.3f), Ch(2, CutoutMotion.Kind.Gesture, -4f, 6f, 0, 1.5f) }) },
        };

        const float SlopeFromPx = 3450f, RoadFromPx = 3650f;   // plate px: the Door's landing ends; the grass slope reaches the road

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>A painted cut-out on a skinned grid mesh: cells only where the painting is, each vertex weighted to its two
        /// nearest bones (Gaussian falloff from each bone's segment), all in the cut-out's local metres (origin: its feet).</summary>
        static SkinnedCutout Skinned(string name, string path, Transform host, Vector3 at, (Vector2 p, Vector2 t, int parent)[] bonesFrac, Material mat, int order)
        {
            var read = new Texture2D(2, 2); read.LoadImage(File.ReadAllBytes(path));
            int TW = read.width, TH = read.height; var px = read.GetPixels32();
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default; ti.alphaIsTransparency = false; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;   // premultiplied
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
            float ox = TW / 2f, oy = TH;
            Vector3 L(float x, float y) => new Vector3((x - ox) / ppm, (oy - y) / ppm, 0f);
            int cols = Mathf.Max(8, Mathf.RoundToInt(TW / 14f)), rows = Mathf.Max(8, Mathf.RoundToInt(TH / 14f));
            var rest = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= cols; i++)
                {
                    float x = TW * i / (float)cols, y = TH * j / (float)rows;
                    rest.Add(L(x, y)); uv.Add(new Vector2(x / TW, 1f - y / TH));
                }
            float CellAlpha(int i, int j)
            {
                int x0 = TW * i / cols, x1 = Mathf.Min(TW, TW * (i + 1) / cols + 1), y0 = TH * j / rows, y1 = Mathf.Min(TH, TH * (j + 1) / rows + 1);
                byte best = 0;
                for (int y = y0; y < y1; y += 2) for (int x = x0; x < x1; x += 2) { var c = px[(TH - 1 - y) * TW + x]; if (c.a > best) best = c.a; }
                return best / 255f;
            }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    if (CellAlpha(i, j) < 0.02f) continue;
                    int a = j * (cols + 1) + i, b = a + 1, c = a + cols + 1, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            var bones = new SkinnedCutout.Bone[bonesFrac.Length];
            for (int k = 0; k < bones.Length; k++)
                bones[k] = new SkinnedCutout.Bone { Name = $"bone {k}", Pivot = L(bonesFrac[k].p.x * TW, bonesFrac[k].p.y * TH), Tip = L(bonesFrac[k].t.x * TW, bonesFrac[k].t.y * TH), Parent = bonesFrac[k].parent };
            float sigma = 0.075f * Mathf.Max(TW, TH) / ppm;
            var boneOf = new Vector2Int[rest.Count]; var wA = new float[rest.Count];
            for (int v = 0; v < rest.Count; v++)
            {
                int b1 = 0, b2 = 0; float w1 = -1, w2 = -1;
                for (int k = 0; k < bones.Length; k++)
                {
                    float dd = SegDist(rest[v], bones[k].Pivot, bones[k].Tip), w = Mathf.Exp(-(dd / sigma) * (dd / sigma));
                    if (w > w1) { w2 = w1; b2 = b1; w1 = w; b1 = k; } else if (w > w2) { w2 = w; b2 = k; }
                }
                boneOf[v] = new Vector2Int(b1, b2); wA[v] = w1 / Mathf.Max(1e-6f, w1 + Mathf.Max(0f, w2));
            }
            var go = new GameObject($"Plate {name} (skinned)"); go.transform.SetParent(host, false); go.transform.localPosition = at;
            go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.sortingOrder = order;
            var sc = go.AddComponent<SkinnedCutout>();
            sc.Bones = bones; sc.Angles = new float[bones.Length]; sc.Rest = rest.ToArray(); sc.Uv = uv.ToArray(); sc.Triangles = tris.ToArray();
            sc.BoneOf = boneOf; sc.WeightA = wA; sc.Texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            sc.enabled = false; sc.enabled = true;
            return sc;
        }

        [Serializable] class FlipJ { public int fps, frames; public string[] files; public int[] plate_box_px, size_px, bursts; public string kind; public float feet_px, speed; }

        /// <summary>A painted flipbook in place of a stiff rig: the smith over his own corner of the painting (in place), the
        /// porter's stride carried along the street. Null when the flipbook has not been made.</summary>
        [Serializable] class FL2 { public string key; public string[] files, flows; public float[] offsets; public int[] sizes; }
        [Serializable] class FJ2 { public int version; public float fps, scale, flow_max_px; public int[] plate_box_px; public int[] size_px; public string base_file; public FL2[] loops; public int[] bursts; }

        /// <summary>The material of a worker book with optical flow (tools/art/flowbook.py): GiantLit (WorldLit's light and
        /// grade plus the flow blend), premultiplied like the other cut-outs.</summary>
        static Material FlowMat()
        {
            var m = Mat("HeroFrame_WorkerFlow", "Ochrebound/GiantLit");
            m.SetFloat("_Premul", 1f); m.SetFloat("_SrcBlend", (float)BlendMode.One);
            return m;
        }

        /// <summary>A v2 book (tools/art/flipbook.py v2): the actor's still surroundings as one sprite, and every loop's
        /// frames, each only the pixels that move, tightly cropped (its pivot puts it back exactly in the box).</summary>
        static FlipbookActor Flip2(string key, string dir, string jp, Transform host, int order, Material mat)
        {
            var fj = JsonUtility.FromJson<FJ2>(File.ReadAllText(jp));
            if (fj.version != 2 || fj.loops == null || fj.loops.Length == 0) return null;
            float sc = fj.scale > 0f ? fj.scale : 1f, ppu = ppm * sc;
            float boxH = Mathf.Round(fj.size_px[1] * sc);
            var go = new GameObject($"Plate {key} (flipbook)"); go.transform.SetParent(host, false);
            Vector2 at = W(fj.plate_box_px[0] + pad, fj.plate_box_px[3] + pad);
            go.transform.localPosition = new Vector3(at.x, at.y, 0f);
            // the still surroundings, under the frames
            var still = new GameObject("Still"); still.transform.SetParent(go.transform, false);
            var ssr = still.AddComponent<SpriteRenderer>(); ssr.sharedMaterial = mat; ssr.sortingOrder = order - 1;
            ssr.sprite = WorldPainterly.Import($"{dir}/{fj.base_file}", ppu, Vector2.zero, 2048, false, null, 512, true);
            var frames = new System.Collections.Generic.List<Sprite>();
            var flows = new System.Collections.Generic.List<Texture2D>();
            bool hasFlow = fj.flow_max_px > 0f;
            foreach (var lp in fj.loops) if (lp.flows == null || lp.flows.Length != lp.files.Length) hasFlow = false;
            var fscale = new Vector2[fj.loops.Length];
            var starts = new int[fj.loops.Length]; var lens = new int[fj.loops.Length];
            for (int l = 0; l < fj.loops.Length; l++)
            {
                var lp = fj.loops[l]; starts[l] = frames.Count; lens[l] = lp.files.Length;
                for (int i = 0; i < lp.files.Length; i++)
                {
                    float ox = lp.offsets[2 * i] * sc, oy = lp.offsets[2 * i + 1] * sc;
                    int wp = lp.sizes[4 * i], hp = lp.sizes[4 * i + 1], h = lp.sizes[4 * i + 3];
                    // content sits at the padded image's bottom-left; its bottom-left belongs at (ox, boxH - oy - h) in the box
                    var pivot = new Vector2(-Mathf.Round(ox) / wp, -(boxH - Mathf.Round(oy) - h) / hp);
                    frames.Add(WorldPainterly.Import($"{dir}/{lp.files[i]}", ppu, pivot, 2048, false, null, 512, true));
                    if (hasFlow) flows.Add(ImportFlow($"{dir}/{lp.flows[i]}"));
                }
                if (hasFlow) fscale[l] = new Vector2(fj.flow_max_px / lp.sizes[0], fj.flow_max_px / lp.sizes[1]);
            }
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = frames[0]; sr.sharedMaterial = hasFlow ? FlowMat() : mat; sr.sortingOrder = order;
            var fa = go.AddComponent<FlipbookActor>(); fa.Frames = frames.ToArray(); fa.Fps = fj.fps > 0 ? fj.fps : 24f;
            if (hasFlow) { fa.Flows = flows.ToArray(); fa.LoopFlowScale = fscale; }
            fa.LoopStarts = starts; fa.LoopLengths = lens; fa.Seed = key.Length * 31 + key[0]; fa.BurstFrames = fj.bursts;
            return fa;
        }

        [Serializable] class GL3 { public string key, relief; public bool laugh; public string[] files, flows; public int[] box, tex; public float[] local_m; }
        [Serializable] class GL4 { public string key, file; public bool laugh; public int frames; }
        // box as floats: the revived second Titan's box starts a fractional view row above the old one (tools/art/titan_east.py)
        [Serializable] class GJ4 { public int version; public float fps, scale, deck_y_px, layer_factor, ppm_tex, look_radius, look_scale; public float[] mist_waist, box; public int[] size_px, tex;
                                   public int canvas_x0, canvas_y0; public float[] neck_px, local_m; public string plane, name, kind, relief, cull; public GL4[] loops; }
        [Serializable] class GJ3 { public int version; public float fps, scale, flow_max_px, deck_y_px, layer_factor, ppm_tex; public int[] size_px;
                                   public int canvas_x0, canvas_y0; public float[] neck_px; public string plane, name; public GL3[] loops; }

        static Texture2D ImportRelief(string path)
        {   // a depth map: linear, single channel, smooth
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return null;
            ti.textureType = TextureImporterType.SingleChannel; ti.sRGBTexture = false; ti.mipmapEnabled = false;
            var st = new TextureImporterSettings(); ti.ReadTextureSettings(st); st.singleChannelComponent = TextureImporterSingleChannelComponent.Red; ti.SetTextureSettings(st);
            ti.alphaSource = TextureImporterAlphaSource.None; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.npotScale = TextureImporterNPOTScale.None;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D ImportFlow(string path)
        {   // motion vectors: linear RG, no mips, no compression (a block-compressed flow field would wobble the paint)
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return null;
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; ti.mipmapEnabled = false;
            ti.alphaSource = TextureImporterAlphaSource.None; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.npotScale = TextureImporterNPOTScale.None;
            foreach (var plat in new[] { "Standalone", "WebGL" })
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = plat, overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.RG16 });
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>The King and the Queen on the city's plane where they were painted in, and the Titan on a deep layer of
        /// its own behind the far hills (tools/art/giants.py flip3): helping loops and laughs as 12 fps keys with optical
        /// flow, played by GiantActor through the GiantLit shader; GiantDirector (added at the end of the build) paces them.</summary>
        static void AddGiants(Transform l2, int order, Material unusedMat, System.Collections.Generic.Dictionary<string, int> planeOrder, Vector2 refCam)
        {
            var root = $"{Dir}/flipbooks";
            if (!Directory.Exists(root)) return;
            var mat = Mat("HeroFrame_Giant", "Ochrebound/GiantLit");
            mat.SetFloat("_Premul", 1f); mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetColor("_VeilColor", new Color(0.83f, 0.87f, 0.93f, 1f));
            foreach (var d in Directory.GetDirectories(root, "giant_*"))
            {
                string key = Path.GetFileName(d), jp = $"{root}/{key}/{key}.json";
                if (File.Exists($"{root}/{key}/{key}_video.json")) { AddGiantVideo(root, key, l2, order, planeOrder, refCam, mat, unusedMat); continue; }
                if (!File.Exists(jp)) continue;
                var gj = JsonUtility.FromJson<GJ3>(File.ReadAllText(jp));
                if (gj.version < 3 || gj.loops == null || gj.loops.Length == 0) continue;
                bool titan = gj.plane == "titan";
                Transform host = l2; int ord = order;
                if (titan)
                {   // the Titan's face IS the far range (ChatGPT painted it rising out of the mountain massif above the old
                    // quarter): it moves at the mountains' own depth (layer_factor = L1's 0.88) and is drawn just in front of
                    // every L1 panel, so no ridge, cloud or panel seam can ever slide through it; everything nearer (the far
                    // city, the ships, the old quarter's roofs) passes in front of it
                    var lay = new GameObject("Plane Titan").AddComponent<ParallaxLayer>();
                    lay.Factor = gj.layer_factor; lay.VerticalFactor = gj.layer_factor; lay.Offset = -refCam * lay.Factor; lay.Scale = 1f;
                    host = lay.transform; ord = planeOrder["L1"] + 1;
                }
                float sc = gj.scale > 0f ? gj.scale : 1f, ppu = titan ? gj.ppm_tex : ppm * sc;
                var go = new GameObject(titan ? "The Titan" : $"Giant ({gj.name ?? key})"); go.transform.SetParent(host, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = mat; sr.sortingOrder = ord;
                var ga = go.AddComponent<GiantActor>(); ga.Titan = titan; ga.KeyFps = gj.fps > 0 ? gj.fps : 12f; ga.DisplayName = gj.name ?? key;
                var loops = new System.Collections.Generic.List<GiantActor.Loop>();
                foreach (var lp in gj.loops)
                {
                    int wp = lp.tex[0], hp = lp.tex[1], w_ = lp.tex[2], h_ = lp.tex[3];
                    var pivot = new Vector2(0f, h_ / (float)hp);                 // the box's top-left: the loop's origin
                    var keys = new Sprite[lp.files.Length];
                    for (int i = 0; i < keys.Length; i++)
                    {
                        string kp = $"{root}/{key}/{lp.files[i]}";
                        keys[i] = WorldPainterly.Import(kp, ppu, pivot, 2048, false, null, 512, true);
                        var kti = (TextureImporter)AssetImporter.GetAtPath(kp);      // the web download: crunched DXT5 (hazy, far paint)
                        var kw = kti.GetPlatformTextureSettings("WebGL");
                        if (!(kw.overridden && kw.format == TextureImporterFormat.DXT5Crunched))
                        {
                            kw.overridden = true; kw.format = TextureImporterFormat.DXT5Crunched; kw.compressionQuality = 75; kw.maxTextureSize = 2048;
                            kti.SetPlatformTextureSettings(kw); kti.SaveAndReimport();
                        }
                    }
                    var flows = new Texture2D[lp.flows.Length];
                    for (int i = 0; i < flows.Length; i++) flows[i] = ImportFlow($"{root}/{key}/{lp.flows[i]}");
                    Vector3 lpos;
                    if (titan) lpos = new Vector3(lp.local_m[0], lp.local_m[1], 0f);
                    else { var w = W(gj.canvas_x0 + lp.box[0], gj.canvas_y0 + lp.box[1]); lpos = new Vector3(w.x, w.y, 0f); }
                    float bx = lp.box[0], by = lp.box[1];
                    loops.Add(new GiantActor.Loop
                    {
                        Key = lp.key, Laugh = lp.laugh, Keys = keys, Flows = flows,
                        FlowScale = new Vector2(gj.flow_max_px / wp, gj.flow_max_px / hp), LocalPos = lpos,
                        NeckUV = new Vector2((gj.neck_px[0] - bx) * sc / wp, (h_ - (gj.neck_px[1] - by) * sc) / hp),
                        DeckV = titan ? -1f : (h_ - (gj.deck_y_px - by) * sc) / hp,
                        Aspect = wp / (float)hp,
                        Relief = string.IsNullOrEmpty(lp.relief) ? null : ImportRelief($"{root}/{key}/{lp.relief}"),
                    });
                }
                ga.Loops = loops.ToArray();
                go.transform.localPosition = ga.Loops[0].LocalPos;
                sr.sprite = ga.Loops[0].Keys[0];
                if (titan) AddTitanEcho(ga, host, planeOrder, unusedMat);
            }
        }

        [MenuItem("Ochrebound/Rebuild Kings & Queens (Video Giants)")]
        public static void RebuildKingsAndQueensMenu() => Debug.Log("Ochrebound: " + RebuildKingsAndQueens());

        /// <summary>Rebuilds ONLY the King (giant_G1) and Queen (giant_G2) from their giant_*_video.json and rest.png
        /// without touching any other scene objects, updates GiantDirector.Giants, and re-runs NightBuilder.</summary>
        public static string RebuildKingsAndQueens()
        {
            var txt = File.ReadAllText(Dir + "/hero_frame.json");
            var meta = JsonUtility.FromJson<MetaJ>(txt);
            ppm = meta.ppm; pad = meta.pad_px; plateW = meta.plate_px[0]; plateH = meta.plate_px[1];
            Vector2 refCam = new Vector2(plateW / ppm * 0.5f, plateH / ppm * 0.5f);

            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
            var l2Go = GameObject.Find("Plane L2");
            if (l2Go == null) return "RebuildKingsAndQueens: no Plane L2";
            var root = $"{Dir}/flipbooks";
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{ProjectSetup.Materials}/HeroFrame_Giant.mat")
                      ?? Mat("HeroFrame_Giant", "Ochrebound/GiantLit");
            mat.SetFloat("_Premul", 1f); mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetColor("_VeilColor", new Color(0.83f, 0.87f, 0.93f, 1f));
            EditorUtility.SetDirty(mat);

            foreach (var oldName in new[] { "Giant (the King)", "Giant (the Queen)" })
            {
                var oldGo = GameObject.Find(oldName);
                if (oldGo != null) UnityEngine.Object.DestroyImmediate(oldGo);
            }

            var planeOrder = new System.Collections.Generic.Dictionary<string, int> { { "L0", -100 }, { "L1", -90 }, { "L2", -80 }, { "L3", -60 }, { "L4", -30 }, { "L5", 40 } };
            int nPanels = PanelCount();
            // Rebuild Arch View from updated far_archview_mask.png (King arches punched!) at order -85 (strictly behind King/Queen -84!)
            for (int i = l2Go.transform.childCount - 1; i >= 0; i--)
                if (l2Go.transform.GetChild(i).name.StartsWith("Arch View"))
                    UnityEngine.Object.DestroyImmediate(l2Go.transform.GetChild(i).gameObject);
            string archNote = ArchViewParts(l2Go.transform, planeOrder, refCam);

            int giantOrder = planeOrder["L2"] - nPanels; // -84: strictly behind L2 (-83..-80) & Mend (king_deck) (-78)!
            var birdMat = AssetDatabase.LoadAssetAtPath<Material>($"{ProjectSetup.Materials}/HeroFrame_Sprite.mat")
                          ?? Mat("HeroFrame_Sprite", "Ochrebound/WorldLit");
            AddGiantVideo(root, "giant_G1", l2Go.transform, giantOrder, planeOrder, refCam, mat, birdMat);
            AddGiantVideo(root, "giant_G2", l2Go.transform, giantOrder, planeOrder, refCam, mat, birdMat);
            // Rebuild Ashkar-Dun (giant_TA) cleanly from his new chroma-keyed pack while preserving Mend (ashkar_ridge) & Mend (ashkar_behind)!
            var savedMends = new System.Collections.Generic.List<(Transform t, Vector3 lp, Quaternion lr, Vector3 ls)>();
            var oldTaPlane = GameObject.Find("Plane Titan (Ashkar-Dun)");
            if (oldTaPlane != null)
            {
                for (int i = oldTaPlane.transform.childCount - 1; i >= 0; i--)
                {
                    var ch = oldTaPlane.transform.GetChild(i);
                    if (ch.name.StartsWith("Mend ("))
                    {
                        savedMends.Add((ch, ch.localPosition, ch.localRotation, ch.localScale));
                        ch.SetParent(null, false);
                    }
                }
                UnityEngine.Object.DestroyImmediate(oldTaPlane);
            }
            var oldTa = GameObject.Find("The Titan (Ashkar-Dun)");
            if (oldTa != null) UnityEngine.Object.DestroyImmediate(oldTa);
            AddGiantVideo(root, "giant_TA", l2Go.transform, giantOrder, planeOrder, refCam, mat, birdMat);
            var newTaPlane = GameObject.Find("Plane Titan (Ashkar-Dun)");
            if (newTaPlane != null)
            {
                foreach (var m in savedMends)
                {
                    m.t.SetParent(newTaPlane.transform, false);
                    m.t.localPosition = m.lp;
                    m.t.localRotation = m.lr;
                    m.t.localScale = m.ls;
                }
            }

            var dir = UnityEngine.Object.FindAnyObjectByType<GiantDirector>();
            if (dir != null)
            {
                var giants = UnityEngine.Object.FindObjectsByType<GiantActor>(FindObjectsSortMode.None);
                System.Array.Sort(giants, (a, b) => string.CompareOrdinal(a.name, b.name));
                dir.Giants = giants;
                dir.Echoes = UnityEngine.Object.FindObjectsByType<TitanEcho>(FindObjectsSortMode.None);
                EditorUtility.SetDirty(dir);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            string nightNote = NightBuilder.Run();
            return $"Rebuilt Giant (the King), Giant (the Queen) & Ashkar-Dun cleanly (preserved {savedMends.Count} Ashkar mends); {archNote}; {nightNote}";
        }

        /// <summary>A giant whose loops are the clips' own 24 fps frames (tools/art/giants.py video, 25 Nov 2026): the rest
        /// drawing as the sprite, every loop a packed video in StreamingAssets/giants that GiantActor plays over it.</summary>
        static void AddGiantVideo(string root, string key, Transform l2, int order, System.Collections.Generic.Dictionary<string, int> planeOrder, Vector2 refCam, Material mat, Material unusedMat)
        {
            var gj = JsonUtility.FromJson<GJ4>(File.ReadAllText($"{root}/{key}/{key}_video.json"));
            if (gj.version < 4 || gj.loops == null || gj.loops.Length == 0) return;
            bool titan = gj.plane == "titan";
            Transform host = l2; int ord = order;
            if (titan)
            {
                var lay = new GameObject("Plane Titan").AddComponent<ParallaxLayer>();
                lay.Factor = gj.layer_factor; lay.VerticalFactor = gj.layer_factor; lay.Offset = -refCam * lay.Factor; lay.Scale = 1f;
                host = lay.transform; ord = planeOrder["L1"] + 1;
            }
            float sc = gj.scale > 0f ? gj.scale : 1f, ppu = titan ? gj.ppm_tex : ppm * sc;
            int wp = gj.tex[0], hp = gj.tex[1], w_ = gj.tex[2], h_ = gj.tex[3];
            string rp = $"{root}/{key}/rest.png";
            var rest = WorldPainterly.Import(rp, ppu, new Vector2(0f, h_ / (float)hp), 2048, false, null, 512, true);
            var ti = (TextureImporter)AssetImporter.GetAtPath(rp);
            var tw = ti.GetPlatformTextureSettings("WebGL");
            if (tw.overridden) { tw.overridden = false; ti.SetPlatformTextureSettings(tw); ti.SaveAndReimport(); }   // never crunched: he is this drawing whenever he is still
            // Orom-Bael keeps the name every tool knows; the revived Titan of the east is named by its own (28 Nov 2026)
            string goName = !titan ? $"Giant ({gj.name ?? key})" : key == "giant_T" ? "The Titan" : $"The Titan ({gj.name ?? key})";
            if (titan && key != "giant_T") host.name = $"Plane Titan ({gj.name ?? key})";
            var go = new GameObject(goName); go.transform.SetParent(host, false);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = mat; sr.sortingOrder = ord; sr.sprite = rest;
            var ga = go.AddComponent<GiantActor>(); ga.Titan = titan; ga.DisplayName = gj.name ?? key; ga.KeyFps = 24f;
            ga.StrictCull = gj.cull == "strict";         // decodes nothing while he is out of the view (GiantActor)
            ga.Rest = rest; ga.VideoSize = new Vector2Int(wp, 2 * hp);
            Vector3 lpos;
            if (titan) lpos = new Vector3(gj.local_m[0], gj.local_m[1], 0f);
            else { var w = W(gj.canvas_x0 + gj.box[0], gj.canvas_y0 + gj.box[1]); lpos = new Vector3(w.x, w.y, 0f); }
            float bx = gj.box[0], by = gj.box[1];
            var relief = titan && !string.IsNullOrEmpty(gj.relief) ? ImportRelief($"{root}/{key}/{gj.relief}") : null;
            var loops = new System.Collections.Generic.List<GiantActor.Loop>();
            foreach (var lp in gj.loops)
                loops.Add(new GiantActor.Loop
                {
                    Key = lp.key, Laugh = lp.laugh, File = lp.file, Frames = lp.frames, Keys = new Sprite[0], Flows = new Texture2D[0], LocalPos = lpos,
                    NeckUV = new Vector2((gj.neck_px[0] - bx) * sc / wp, (h_ - (gj.neck_px[1] - by) * sc) / hp),
                    DeckV = titan ? -1f : (h_ - (gj.deck_y_px - by) * sc) / hp,
                    Aspect = wp / (float)hp, Relief = relief,
                });
            ga.Loops = loops.ToArray();
            go.transform.localPosition = lpos;
            if (titan)
            {
                if (gj.look_radius > 0f) ga.LookRadius = gj.look_radius;
                if (gj.look_scale > 0f) ga.LookScale = gj.look_scale;
                if (gj.mist_waist != null && gj.mist_waist.Length == 2) ga.MistWaist = new Vector2(gj.mist_waist[0], gj.mist_waist[1]);
                AddPalaceFront(root, key, host, ord + 1);
                AddRidge(root, key, go.transform, ord + 1);
                AddTitanEcho(ga, host, planeOrder, unusedMat);
            }
        }

        [Serializable] class ArchViewJ { public string plane; public float factor_plane, factor_view, view_fade; public int[] mask_px, view_px; }

        /// <summary>The valley behind the far aqueduct's upper arcade (2 Dec 2026, owner: "a mixture of an actual 2d and 3d
        /// blend so that it realistically looks like 2.5D ... the bridge especially should look all over the same";
        /// tools/art/arch_view.py). A window mask on the aqueduct's own plane (Plane L2: its arches never slide against
        /// their stone) through which Ochrebound/ArchView shows one valley painting at the far hills' depth (L1's 0.88),
        /// so walking slides the land behind the piers like a real view through a real arcade. Drawn just behind panel 1
        /// of L2 (the sorting contract in Build) and in front of everything at L1 + k (the Titan, the birds), which the
        /// painted arches always hid.</summary>
        static string ArchViewParts(Transform l2, System.Collections.Generic.Dictionary<string, int> planeOrder, Vector2 refCam)
        {
            string jp = $"{Dir}/far_archview.json", mp = $"{Dir}/far_archview_mask.png", vp = $"{Dir}/far_archview_view.png";
            if (l2 == null) return "arch view NOT added: no Plane L2";
            if (!File.Exists(jp) || !File.Exists(mp) || !File.Exists(vp)) return "arch view NOT added: run tools/art/arch_view.py first";
            var j = JsonUtility.FromJson<ArchViewJ>(File.ReadAllText(jp));
            var mask = WorldPainterly.Import(mp, ppm, new Vector2(0f, 1f), 4096, true, null, 512, false);
            var vi = (TextureImporter)AssetImporter.GetAtPath(vp);
            vi.textureType = TextureImporterType.Default; vi.sRGBTexture = true; vi.mipmapEnabled = true;
            vi.alphaSource = TextureImporterAlphaSource.None; vi.npotScale = TextureImporterNPOTScale.None;
            vi.wrapMode = TextureWrapMode.Clamp; vi.filterMode = FilterMode.Trilinear; vi.mipMapBias = -0.5f;
            vi.maxTextureSize = 4096; vi.textureCompression = TextureImporterCompression.CompressedHQ;
            var vw = vi.GetPlatformTextureSettings("WebGL");               // the planes' own web format (WorldPainterly.WebFormat)
            vw.overridden = true; vw.format = TextureImporterFormat.BC7; vw.maxTextureSize = 4096; vw.compressionQuality = 100;
            vi.SetPlatformTextureSettings(vw);
            vi.SaveAndReimport();
            var view = AssetDatabase.LoadAssetAtPath<Texture2D>(vp);
            if (mask == null || view == null) return "arch view NOT added: textures failed to import";
            float dF = j.factor_view - j.factor_plane;
            Vector2 a0 = W(j.mask_px[0], j.mask_px[1] + j.mask_px[3]), v0 = W(j.view_px[0], j.view_px[1] + j.view_px[3]);   // bottom-left corners
            var mat = Mat("HeroFrame_ArchView", "Ochrebound/ArchView");
            mat.SetTexture("_ViewTex", view);
            mat.SetVector("_ArchRect", new Vector4(a0.x, a0.y, j.mask_px[2] / ppm, j.mask_px[3] / ppm));
            mat.SetVector("_ViewRect", new Vector4(v0.x, v0.y, j.view_px[2] / ppm, j.view_px[3] / ppm));
            mat.SetVector("_ViewParallax", new Vector4(dF, dF, refCam.x, refCam.y));
            mat.SetFloat("_ViewFade", j.view_fade); mat.SetFloat("_CloudShadow", 0.075f);
            EditorUtility.SetDirty(mat);
            var go = new GameObject("Arch View (the valley behind the far arcade)"); go.transform.SetParent(l2, false);
            var tl = W(j.mask_px[0], j.mask_px[1]);
            go.transform.localPosition = new Vector3(tl.x, tl.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = mask; sr.sharedMaterial = mat;
            sr.sortingOrder = planeOrder["L2"] - PanelCount() - 1;
            return $"arch view added: {j.mask_px[2]}x{j.mask_px[3]} px of windows on L2, the valley {j.view_px[2]}x{j.view_px[3]} px at factor {j.factor_view} (order {sr.sortingOrder})";
        }

        /// <summary>Adds (or rebuilds) the valley behind the far aqueduct's upper arcade in the OPEN Hero Frame scene and
        /// saves it; a full Build() makes it too.     Ochrebound.EditorTools.HeroFrameBuilder.AddArchView()</summary>
        /// <summary>The painting's framing leaves on the foreground plane (L5) are no longer drawn (2 Dec 2026). Owner: "nothing
        /// should feel unnecessary added or not natural at all ... the bridge especially should look all over the same".
        /// They were near-black, lens-blurred cut-outs (mean RGB about 35, one with a hard straight right edge) that the
        /// street camera carried across the bridge arcade at the bottom of the frame: dark smudges over the arches, not
        /// leaves (DEFECT_AUDIT ENV-08, "heavy muddy dark L5 blobs obscuring the lower bridge arch interiors"). The
        /// files stay in Art/HeroFrame; the lens pollen on the same plane stays.</summary>
        static bool RetiredFramingLeaf(string name, string host) => host == "L5" && name.StartsWith("leaves");

        /// <summary>Incremental: takes the retired framing leaves out of the saved scene without a rebuild.</summary>
        public static string RemoveFramingLeaves()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "REFUSED: open " + ScenePath + " first (active: " + scene.path + ")";
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "REFUSED: leave Play mode first";
            Transform l5 = null;
            foreach (var pl in UnityEngine.Object.FindObjectsByType<ParallaxLayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (pl.name == "Plane L5") { l5 = pl.transform; break; }
            if (l5 == null) return "no Plane L5 in the scene";
            var gone = new System.Collections.Generic.List<string>();
            for (int i = l5.childCount - 1; i >= 0; i--)
                if (l5.GetChild(i).name.StartsWith("Plate leaves")) { gone.Add(l5.GetChild(i).name); UnityEngine.Object.DestroyImmediate(l5.GetChild(i).gameObject); }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"framing leaves removed: {gone.Count} ({string.Join(", ", gone)}); left on Plane L5: {l5.childCount}";
        }

        /// <summary>Configures the painterly mountain-cloud and valley-mist textures in Resources/Atmosphere for exact
        /// source aspect ratio (npotScale = None, Clamp, BC7 WebGL) so zero stretching or wrap artifacts occur.</summary>
        public static string ConfigureMountainClouds()
        {
            const string dir = ProjectSetup.Root + "/Resources/Atmosphere";
            if (!Directory.Exists(dir)) return "no Resources/Atmosphere dir";
            int n = 0;
            foreach (var p in Directory.GetFiles(dir, "mtn_*.png"))
            {
                string ap = p.Replace('\\', '/');
                if (!(AssetImporter.GetAtPath(ap) is TextureImporter ti)) continue;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = true;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                var w = ti.GetPlatformTextureSettings("WebGL");
                w.overridden = true; w.format = TextureImporterFormat.BC7; w.maxTextureSize = 1024; w.compressionQuality = 100;
                ti.SetPlatformTextureSettings(w);
                ti.SaveAndReimport();
                n++;
            }
            return $"mountain clouds configured: {n} texture(s)";
        }

        public static string AddArchView()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "REFUSED: open " + ScenePath + " first (active: " + scene.path + ")";
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "REFUSED: leave Play mode first";
            var meta = JsonUtility.FromJson<MetaJ>(File.ReadAllText(Dir + "/hero_frame.json"));
            ppm = meta.ppm; pad = meta.pad_px; plateW = meta.plate_px[0]; plateH = meta.plate_px[1];
            Vector2 refCam = new Vector2(plateW / ppm / 2f, plateH / ppm / 2f);
            var planeOrder = new System.Collections.Generic.Dictionary<string, int> { { "L0", -100 }, { "L1", -90 }, { "L2", -80 }, { "L3", -60 }, { "L4", -30 }, { "L5", 40 } };
            Transform l2 = null;
            foreach (var pl in UnityEngine.Object.FindObjectsByType<ParallaxLayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (pl.name == "Plane L2") { l2 = pl.transform; break; }
            int removed = 0;
            if (l2 != null)
                for (int i = l2.childCount - 1; i >= 0; i--)
                    if (l2.GetChild(i).name.StartsWith("Arch View")) { UnityEngine.Object.DestroyImmediate(l2.GetChild(i).gameObject); removed++; }
            string r = ArchViewParts(l2, planeOrder, refCam);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return r + $"; {removed} old one(s) replaced";
        }

        /// <summary>Comma, the cat (1 Dec 2026; docs/STORY.md), asleep on the press's stack of fresh sheets beside the woman
        /// reading them, in the opening view: her painted book (tools/art/comma.py, two Google Flow loops, flipbook.py v2
        /// comma) played by CommaCat, which wakes her when a child stops beside her. Adds (or rebuilds) her in the OPEN Hero
        /// Frame scene, adds her to the children's places worth a glance, and saves the scene; a full Build() makes her too.
        ///     Ochrebound.EditorTools.HeroFrameBuilder.AddComma()</summary>
        public static string AddComma()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "REFUSED: open " + ScenePath + " first (active: " + scene.path + ")";
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "REFUSED: leave Play mode first";
            var meta = JsonUtility.FromJson<MetaJ>(File.ReadAllText(Dir + "/hero_frame.json"));
            ppm = meta.ppm; pad = meta.pad_px; plateW = meta.plate_px[0]; plateH = meta.plate_px[1];
            string r = CommaParts();
            var cat = CommaCat.Day;                               // the press's Comma (never the night's copy by the kiln door)
            int eyes = 0;
            if (cat != null)
                foreach (var e in UnityEngine.Object.FindObjectsByType<CharacterAwareness>(FindObjectsSortMode.None))
                {
                    var pts = new System.Collections.Generic.List<Transform>(); var kinds = new System.Collections.Generic.List<int>();
                    for (int i = 0; e.Points != null && i < e.Points.Length; i++)
                        if (e.Points[i] != null) { pts.Add(e.Points[i]); kinds.Add(e.Kinds != null && i < e.Kinds.Length ? e.Kinds[i] : 0); }
                    if (!pts.Contains(cat.transform)) { pts.Add(cat.transform); kinds.Add(0); }
                    e.Points = pts.ToArray(); e.Kinds = kinds.ToArray(); EditorUtility.SetDirty(e); eyes++;
                }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return r + $"; in {eyes} child(ren)'s places worth a glance";
        }

        [Serializable] class CommaFrameJ { public int[] box_plate_px; public float[] cat_box_plate_px; }

        static string CommaParts()
        {
            const string key = "comma";
            string dir = $"{Dir}/flipbooks/{key}", jp = $"{dir}/{key}.json";
            int removed = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && t.name == $"Plate {key} (flipbook)") { UnityEngine.Object.DestroyImmediate(t.gameObject); removed++; }
            if (!File.Exists(jp)) { Debug.LogWarning("Ochrebound: comma: no book at " + jp + " (tools/art/comma.py, then flipbook.py v2 comma)"); return "comma: no book"; }
            var host = GameObject.Find("Plane L4");
            if (host == null) { Debug.LogError("Ochrebound: comma: no 'Plane L4'"); return "comma: no street plane"; }
            // over the print shop's own book (its frames at L4 + 5): she lies on the stack in front of the woman's corner;
            // under the children (9, 10), who walk the street in front of the shop
            var litS = Mat("HeroFrame_Sprite", "Ochrebound/WorldLit");     // the cut-outs' material, premultiplied as Build() sets it
            litS.SetFloat("_Premul", 1f); litS.SetFloat("_SrcBlend", (float)BlendMode.One);
            var fa = Flip2(key, dir, jp, host.transform, -30 + 8, litS);
            if (fa == null) { Debug.LogError("Ochrebound: comma: the book at " + jp + " is not a v2 book"); return "comma: unreadable book"; }
            var go = fa.gameObject;
            var cc = go.AddComponent<CommaCat>();
            cc.Frames = fa.Frames; cc.LoopStarts = fa.LoopStarts; cc.LoopLengths = fa.LoopLengths; cc.Fps = fa.Fps;
            UnityEngine.Object.DestroyImmediate(fa);              // her own player decides when she wakes
            // her resting drawings in the sleep loop: the ones the book stores no change for (her pose exactly)
            var fj = JsonUtility.FromJson<FJ2>(File.ReadAllText(jp));
            var rest = new System.Collections.Generic.List<int>();
            var sz = fj.loops[0].sizes;
            for (int i = 0; i < fj.loops[0].files.Length; i++) if (sz[4 * i + 2] * sz[4 * i + 3] <= 16) rest.Add(i);
            cc.SleepRestFrames = rest.ToArray();
            // her middle along the street: tools/art/comma.py records her own box beside the frame's (plate px)
            const string framePath = "../../cinematic/actors/comma_frame.json";
            var cf = File.Exists(framePath) ? JsonUtility.FromJson<CommaFrameJ>(File.ReadAllText(framePath)) : null;
            if (cf != null && cf.cat_box_plate_px != null && cf.cat_box_plate_px.Length == 4)
                cc.CentreOffset = ((cf.cat_box_plate_px[0] + cf.cat_box_plate_px[2]) / 2f - fj.plate_box_px[0]) / ppm;
            else
            {
                cc.CentreOffset = (fj.plate_box_px[2] - fj.plate_box_px[0]) / 2f / ppm;
                Debug.LogWarning("Ochrebound: comma: no cat box in " + framePath + "; the children are measured from the frame's middle");
            }
            cc.LiveReset();
            return $"comma: asleep on the press's fresh sheets at x {cc.CentreX:0.00} m, {cc.Frames.Length} drawings in {cc.LoopStarts.Length} loops, "
                 + $"{rest.Count} resting drawings to wake from ({removed} old replaced)";
        }

        /// <summary>Adds (or rebuilds) one video giant in the OPEN Hero Frame scene without rebuilding the street (28 Nov
        /// 2026: the revived second Titan, flipbooks/giant_TA), then points the giant director at every giant and Titan echo
        /// and saves the scene. A full Build() makes the same objects (it walks every flipbooks/giant_* folder).
        ///     Ochrebound.EditorTools.HeroFrameBuilder.AddVideoGiant("giant_TA")</summary>
        public static string AddVideoGiant(string key)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "REFUSED: open " + ScenePath + " first (active: " + scene.path + ")";
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "REFUSED: leave Play mode first";
            var meta = JsonUtility.FromJson<MetaJ>(File.ReadAllText(Dir + "/hero_frame.json"));
            ppm = meta.ppm; pad = meta.pad_px; plateW = meta.plate_px[0]; plateH = meta.plate_px[1];
            Vector2 refCam = new Vector2(plateW / ppm / 2f, plateH / ppm / 2f);
            var planeOrder = new System.Collections.Generic.Dictionary<string, int> { { "L0", -100 }, { "L1", -90 }, { "L2", -80 }, { "L3", -60 }, { "L4", -30 }, { "L5", 40 } };
            var gj = JsonUtility.FromJson<GJ4>(File.ReadAllText($"{Dir}/flipbooks/{key}/{key}_video.json"));
            string name = gj.name ?? key;
            int removed = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && t.parent == null && (t.name == $"Plane Titan ({name})")) { UnityEngine.Object.DestroyImmediate(t.gameObject); removed++; }
            foreach (var ga in UnityEngine.Object.FindObjectsByType<GiantActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (ga != null && ga.DisplayName == name) { UnityEngine.Object.DestroyImmediate(ga.gameObject); removed++; }
            var mat = Mat("HeroFrame_Giant", "Ochrebound/GiantLit");
            Transform l2 = null;
            foreach (var pl in UnityEngine.Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None)) if (pl.name.Contains("L2")) { l2 = pl.transform; break; }
            AddGiantVideo($"{Dir}/flipbooks", key, l2, planeOrder["L2"] + 1, planeOrder, refCam, mat, ProjectSetup.SpriteUnlit);
            var dir = UnityEngine.Object.FindAnyObjectByType<GiantDirector>();
            var giants = UnityEngine.Object.FindObjectsByType<GiantActor>(FindObjectsSortMode.None);
            System.Array.Sort(giants, (a, b) => string.CompareOrdinal(a.name, b.name));
            if (dir != null) { dir.Giants = giants; dir.Echoes = UnityEngine.Object.FindObjectsByType<TitanEcho>(FindObjectsSortMode.None); EditorUtility.SetDirty(dir); }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var names = new System.Text.StringBuilder(); foreach (var g in giants) names.Append(g.name).Append(" | ");
            return $"{key} ({name}) added; {removed} old object(s) replaced; director: {(dir != null ? dir.Giants.Length + " giants, " + dir.Echoes.Length + " echoes" : "MISSING")}; {names}";
        }

        [Serializable] class PalaceJ { public int[] canvas_px, size; }

        /// <summary>Orom-Bael lies along the range behind the far palace (25 Nov 2026, tools/art/orom_titan.py): the
        /// palace is part of the range's own plane (L1), which he is drawn over, so its front is cut out of L1 and drawn
        /// again above him, on his layer (the same depth), with L1's own material.</summary>
        static void AddPalaceFront(string root, string key, Transform layer, int order)
        {
            string png = $"{root}/{key}/palace_front.png", jp = $"{root}/{key}/palace_front.json";
            if (!File.Exists(png) || !File.Exists(jp)) return;
            var pj = JsonUtility.FromJson<PalaceJ>(File.ReadAllText(jp));
            var sp = WorldPainterly.Import(png, ppm, new Vector2(0f, 1f), 2048, false, null, 512, true);
            Material m = null;
            foreach (var pl in UnityEngine.Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None))
                if (pl.name.Contains("L1")) { var r = pl.GetComponentInChildren<SpriteRenderer>(); if (r != null) { m = r.sharedMaterial; break; } }
            var go = new GameObject("Palace in front of the Titan (L1's own)"); go.transform.SetParent(layer, false);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order;
            sr.sharedMaterial = m != null ? m : Mat("HeroFrame_Sprite", "Ochrebound/WorldLit");
            var w = W(pj.canvas_px[0], pj.canvas_px[1]); go.transform.localPosition = new Vector3(w.x, w.y, 0f);
        }

        [Serializable] class RidgeJ { public string file; public float ppm; public float[] local_top_left_m; }

        /// <summary>The stone a Titan rises from (28 Nov 2026, Ashkar-Dun's eastern ridge, tools/art/east_ridge.py): painted
        /// from the far range's own brushwork, parented to the Titan (his plane, his parallax), drawn in front of his base
        /// with the L1 plane's material, a hair behind his echo's dust and birds on the same order.</summary>
        static void AddRidge(string root, string key, Transform titan, int order)
        {
            string jp = $"{root}/{key}/ridge.json";
            if (!File.Exists(jp)) return;
            var rj = JsonUtility.FromJson<RidgeJ>(File.ReadAllText(jp));
            string png = $"{root}/{key}/{rj.file}";
            if (!File.Exists(png)) { Debug.LogWarning($"[builder] {key}: {png} is missing: the Titan has no ridge"); return; }
            var sp = WorldPainterly.Import(png, rj.ppm, new Vector2(0f, 1f), 2048, false, null, 512, true);
            Material m = null;
            foreach (var pl in UnityEngine.Object.FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None))
                if (pl.name == "Plane L1") { var r = pl.GetComponentInChildren<SpriteRenderer>(); if (r != null) { m = r.sharedMaterial; break; } }
            var go = new GameObject("Eastern ridge (the Scar)"); go.transform.SetParent(titan, false);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order;
            sr.sharedMaterial = m != null ? m : Mat("HeroFrame_Sprite", "Ochrebound/WorldLit");
            go.transform.localPosition = new Vector3(rj.local_top_left_m[0], rj.local_top_left_m[1], 0.01f);
        }

        /// <summary>The Titan's laugh felt at its size: the painting's ink birds burst off the range around its face and
        /// scatter, and dust rolls up off the rock (TitanEcho, stepped by the GiantDirector). On the Titan's own layer, in
        /// front of it (dust at L1 + 2, birds at L1 + 3), behind the sky-ships and everything nearer.</summary>
        static void AddTitanEcho(GiantActor titan, Transform layer, System.Collections.Generic.Dictionary<string, int> planeOrder, Material birdMat)
        {
            var root = new GameObject("Titan echo (birds, dust)"); root.transform.SetParent(layer, false);
            var echo = root.AddComponent<TitanEcho>(); echo.Titan = titan;
            var frames = new System.Collections.Generic.List<Sprite>();
            for (int b = 0; b < 8; b++) { var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{Dir}/B_bird_{b}.png"); if (s != null) frames.Add(s); }
            if (frames.Count > 1)
            {   // wings up -> down -> back up, as the far flocks fly
                frames.Sort((a, b) => BirdLift(b).CompareTo(BirdLift(a)));
                var cyc = new System.Collections.Generic.List<Sprite>(frames); for (int b = frames.Count - 2; b > 0; b--) cyc.Add(frames[b]);
                echo.BirdFrames = cyc.ToArray();
                var birds = new SpriteRenderer[13];
                for (int k = 0; k < birds.Length; k++)
                {
                    var go = new GameObject($"Startled bird {k}"); go.transform.SetParent(root.transform, false);
                    var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = cyc[0]; sr.sharedMaterial = birdMat; sr.sortingOrder = planeOrder["L1"] + 3; sr.enabled = false;
                    birds[k] = sr;
                }
                echo.Birds = birds;
            }
            var dust = new System.Collections.Generic.List<SpriteRenderer>();
            foreach (var file in new[] { "cloud_02", "cloud_07", "cloud_05", "cloud_02", "cloud_07" })   // the wisps' paintings (already 200 ppu); mirrored at random
            {
                var s = LoadSprite(ProjectSetup.Root + $"/Art/World/fx/clouds/{file}.png", new Vector2(0.5f, 0.5f), 200f);
                if (s == null) continue;
                var go = new GameObject($"Rock dust ({file})"); go.transform.SetParent(root.transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sharedMaterial = ProjectSetup.SpriteUnlit; sr.sortingOrder = planeOrder["L1"] + 2; sr.enabled = false;
                dust.Add(sr);
            }
            echo.Dust = dust.ToArray();
        }

        /// <summary>The lore's small life (Master Narrative 3.4), uncluttered: Kiln-Swifts out of Old Kiln Square's flues now
        /// and then, Chalk-Moths in the Door's warm air (26 Nov 2026). Both play only, after the opening frame.</summary>
        static void AddLoreLife()
        {
            string A = ProjectSetup.Root + "/Art/World/";
            var flues = new System.Collections.Generic.List<Vector2>();
            Transform door = null;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name.StartsWith("Kiln chimney smoke")) flues.Add(t.position);
                else if (t.name == "The Door's warmth") door = t;
            }
            if (flues.Count > 0)
            {
                var sw = new Sprite[3];
                for (int i = 0; i < 3; i++) sw[i] = WorldPainterly.Import($"{A}fx_swift_{i}.png", 96f / 0.26f, new Vector2(0.5f, 0.5f), 128, false);
                var ks = new GameObject("Kiln-swifts").AddComponent<KilnSwifts>(); ks.Frames = sw; ks.Flues = flues.ToArray();
            }
            if (door != null)
            {
                var mf = new Sprite[2];
                for (int i = 0; i < 2; i++) mf[i] = WorldPainterly.Import($"{A}fx_moth_{i}.png", 48f / 0.065f, new Vector2(0.5f, 0.5f), 64, false);
                var cm = new GameObject("Chalk-moths").AddComponent<ChalkMoths>(); cm.Frames = mf; cm.Centre = (Vector2)door.position + new Vector2(0.35f, -0.1f);
            }
        }

        /// <summary>The director that paces the giants: who they may look at (the children, the old quarter's workers).</summary>
        static void AddGiantDirector()
        {
            var giants = UnityEngine.Object.FindObjectsByType<GiantActor>(FindObjectsSortMode.None);
            if (giants.Length == 0) return;
            System.Array.Sort(giants, (a, b) => string.CompareOrdinal(a.name, b.name));
            var dir = new GameObject("Giant director").AddComponent<GiantDirector>();
            dir.Giants = giants;
            var kids = new System.Collections.Generic.List<Transform>();
            foreach (var pc in UnityEngine.Object.FindObjectsByType<Ochrebound.Game.PlatformerController>(FindObjectsSortMode.None)) kids.Add(pc.transform);
            dir.Kids = kids.ToArray();
            var workers = new System.Collections.Generic.List<Transform>();
            foreach (var fa in UnityEngine.Object.FindObjectsByType<FlipbookActor>(FindObjectsSortMode.None)) workers.Add(fa.transform);
            foreach (var pr in UnityEngine.Object.FindObjectsByType<PorterRoutine>(FindObjectsSortMode.None)) workers.Add(pr.transform);
            dir.Workers = workers.ToArray();
            dir.Echoes = UnityEngine.Object.FindObjectsByType<TitanEcho>(FindObjectsSortMode.None);
        }

        static FlipbookActor Flip(string key, SpriteJ sj, Transform host, int order, Material mat)
        {
            string dir = $"{Dir}/flipbooks/{key}", jp = $"{dir}/{key}.json";
            if (!File.Exists(jp)) return null;
            if (File.ReadAllText(jp).Contains("\"version\": 2")) return Flip2(key, dir, jp, host, order, mat);
            var fj = JsonUtility.FromJson<FlipJ>(File.ReadAllText(jp));
            if (fj.files == null || fj.files.Length == 0) return null;
            bool walk = fj.kind == "walk_in_place";
            Vector2 pivot = walk ? new Vector2(0.5f, Mathf.Clamp01((fj.size_px[1] - fj.feet_px) / Mathf.Max(1f, fj.size_px[1]))) : Vector2.zero;
            var frames = new Sprite[fj.files.Length];
            for (int i = 0; i < frames.Length; i++) frames[i] = WorldPainterly.Import($"{dir}/{fj.files[i]}", ppm, pivot, 2048, false, null, 512, true);   // no mips: shown near their own size; sides in 4s, so BC7
            var go = new GameObject($"Plate {key} (flipbook)"); go.transform.SetParent(host, false);
            Vector2 at = walk ? W((sj.rect_px[0] + sj.rect_px[2]) / 2f, sj.rect_px[3]) : W(fj.plate_box_px[0] + pad, fj.plate_box_px[3] + pad);
            go.transform.localPosition = new Vector3(at.x, at.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = frames[0]; sr.sharedMaterial = mat; sr.sortingOrder = order;
            var fa = go.AddComponent<FlipbookActor>(); fa.Frames = frames; fa.Fps = fj.fps > 0 ? fj.fps : 12f; fa.BurstFrames = fj.bursts;
            if (walk) { fa.Walk = true; fa.XA = 20.8f; fa.XB = 26.4f; fa.Speed = fj.speed > 0f ? fj.speed : 1.0f; }
            return fa;
        }

        [Serializable] class PJClip { public int frames; public string[] files; public int[] crops; }
        [Serializable] class PJClips { public PJClip walk, drop, empty, lift, rest; }
        [Serializable] class PJPlan { public int walk_in, walk_frames, drop_in, drop_out, empty_in, empty_frames, lift_in, lift_out, rest_at = -1; public float walk_from, walk_to, drop_at, empty_from, empty_to, lift_at; }
        [Serializable] class PJ { public PJClips clips; public PJPlan plan; public float[] size_px, pivot_px; public int fps; }

        /// <summary>The porter's job (tools/art/porter_job.py, four Flow clips on one pivot): PorterRoutine carries flour
        /// sacks from the pile by the carpenter's to the bakery's stack; the sacks lying at both ends are cut from the
        /// clips. False when the flipbooks have not been made (the old walk then stands in).</summary>
        static bool PorterJob(SpriteJ sj, Transform host, int order, Material mat)
        {
            string dir = $"{Dir}/flipbooks/porter_job", jp = $"{dir}/porter_job.json";
            if (!File.Exists(jp)) return false;
            var pj = JsonUtility.FromJson<PJ>(File.ReadAllText(jp));
            if (pj.clips == null || pj.clips.walk == null || pj.clips.lift == null || pj.plan == null) return false;
            var pivot = new Vector2(pj.pivot_px[0] / pj.size_px[0], pj.pivot_px[1] / pj.size_px[1]);
            Sprite[] Load(string clip, PJClip c)
            {
                if (c == null || c.files == null) return null;
                var a = new Sprite[c.files.Length];
                for (int i = 0; i < a.Length; i++)
                {
                    var pv = pivot;
                    if (c.crops != null && c.crops.Length >= 4 * (i + 1))
                    {   // a tight crop: its bottom-left sits at (cx, cy) px in the shared frame; the shared pivot, in its own terms
                        float cx = c.crops[4 * i], cy = c.crops[4 * i + 1], wp = c.crops[4 * i + 2], hp = c.crops[4 * i + 3];
                        pv = new Vector2((pj.pivot_px[0] - cx) / wp, (pj.pivot_px[1] - cy) / hp);
                    }
                    a[i] = WorldPainterly.Import($"{dir}/{clip}/{c.files[i]}", ppm, pv, 2048, false, null, 512, true);
                }
                return a;
            }
            float y = W(0f, sj.rect_px[3]).y;
            const float XA = 21.9f;                                   // the pile by the carpenter's post (the bakery's table ~4.1 m on)
            // 25 Nov 2026 (the live audit, D-13): drawn at the clips' scale he stood 250 px tall at 768p, 1.7x the baker and
            // 2x Kai; at 0.62 he is the baker's and the carpenter's height (~155 px), his sacks and his strides with him
            const float K = 0.62f;
            // and he walks the street's near lane, in front of the children (D-05: they stamped over his sacks): the porter,
            // his sacks and his shadow sort above Kai (9) and Ishia (10), below the framing leaves (40)
            order = 23;
            var go = new GameObject("Porter (his job)"); go.transform.SetParent(host, false);
            go.transform.localScale = new Vector3(K, K, 1f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = mat; sr.sortingOrder = order;
            var pr = go.AddComponent<PorterRoutine>();
            pr.Walk = Load("walk", pj.clips.walk); pr.Drop = Load("drop", pj.clips.drop); pr.Empty = Load("empty", pj.clips.empty); pr.Lift = Load("lift", pj.clips.lift);
            pr.Rest = Load("rest", pj.clips.rest); pr.RestAt = pj.plan.rest_at;
            sr.sprite = pr.Walk[0];
            pr.Fps = pj.fps > 0 ? pj.fps : 24; pr.X0 = XA; pr.Y = y; pr.Offset = 3.0f; pr.Scale = K; pr.Breather = Vector2.zero;
            var p = pj.plan;
            pr.WalkIn = p.walk_in; pr.WalkFrames = p.walk_frames; pr.DropIn = p.drop_in; pr.DropOut = p.drop_out;
            pr.EmptyIn = p.empty_in; pr.EmptyFrames = p.empty_frames; pr.LiftIn = p.lift_in; pr.LiftOut = p.lift_out;
            pr.WalkFrom = p.walk_from; pr.WalkTo = p.walk_to; pr.DropAt = p.drop_at; pr.EmptyFrom = p.empty_from; pr.EmptyTo = p.empty_to; pr.LiftAt = p.lift_at;
            go.transform.localPosition = new Vector3(XA, y, 0f);
            // the sacks lying at both ends (cut from the clips: the one he sets down, the one he heaves up), on the ground
            foreach (var (file, x) in new[] { ("sack_drop.png", XA + p.drop_at * K), ("sack_lift.png", XA + p.lift_at * K) })
            {
                if (!File.Exists($"{dir}/{file}")) continue;
                var sk = new GameObject($"Flour sack ({file})"); sk.transform.SetParent(host, false); sk.transform.localPosition = new Vector3(x, y, -0.05f);   // nearer than the shops' flipbooks (same order): a sack is never hidden behind the baker's matte
                sk.transform.localScale = new Vector3(K, K, 1f);
                var sackSp = WorldPainterly.Import($"{dir}/{file}", ppm, pivot, 2048, false, null, 512, true);
                var ssr = sk.AddComponent<SpriteRenderer>(); ssr.sprite = sackSp;
                ssr.sharedMaterial = mat; ssr.sortingOrder = order - 1;
                if (file == "sack_drop.png") pr.SackDrop = ssr; else pr.SackLift = ssr;
                // the rest of the pile / the bakery's stack: one more sack lying just behind it (a little further back on
                // the street, a touch smaller with distance, outward from his path), so the sack he lifts is taken from a
                // heap and the one he sets down joins one. Never mirrored: the drawings' pivot is his feet, not the sack's
                var bk = new GameObject($"Flour sack behind ({file})"); bk.transform.SetParent(host, false);
                bk.transform.localPosition = new Vector3(x + (file == "sack_drop.png" ? 0.22f : -0.22f), y + 0.06f, -0.04f);
                bk.transform.localScale = new Vector3(K * 0.95f, K * 0.95f, 1f);
                var bsr = bk.AddComponent<SpriteRenderer>(); bsr.sprite = sackSp; bsr.sharedMaterial = mat; bsr.sortingOrder = order - 3;
                bsr.color = new Color(0.86f, 0.84f, 0.82f, 1f);
            }
            // a soft contact shadow under him, carried along
            var shadowSp = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/World/actors/contact_shadow.png");
            if (shadowSp != null)
            {
                var sh = new GameObject("Contact shadow"); sh.transform.SetParent(go.transform, false);
                sh.transform.localPosition = new Vector3(0f, 0.01f, 0f); sh.transform.localScale = new Vector3(0.8f, 0.5f, 1f);
                var s2 = sh.AddComponent<SpriteRenderer>(); s2.sprite = shadowSp; s2.sharedMaterial = ProjectSetup.SpriteUnlit; s2.sortingOrder = order - 2;
            }
            return true;
        }

        [Serializable] class BirdJ { public string file; public int w, h; public int[] at_px; }

        static System.Collections.Generic.Dictionary<string, float> birdLift;
        /// <summary>How high an ink bird's wings are (its painted stroke's h / w, as hero_frame.json records it): the key every
        /// flap cycle is sorted by. The sprites carry clear air round their wings now (tools/art/bird_air.py, 27 Nov 2026),
        /// so their own rects no longer say it; a sprite the json does not list falls back to its rect.</summary>
        static float BirdLift(Sprite s)
        {
            if (birdLift == null)
            {
                birdLift = new System.Collections.Generic.Dictionary<string, float>();
                string hj = File.Exists($"{Dir}/hero_frame.json") ? File.ReadAllText($"{Dir}/hero_frame.json") : "";
                for (int b = 0; b < 16; b++)
                {
                    int at = hj.IndexOf($"\"B_bird_{b}.png\"", StringComparison.Ordinal);
                    if (at < 0) continue;
                    int e = hj.IndexOf('}', at);
                    var bj = JsonUtility.FromJson<BirdJ>("{\"file\":" + hj.Substring(at, e - at + 1));
                    if (bj != null && bj.w > 0) birdLift[$"B_bird_{b}"] = bj.h / (float)bj.w;
                }
            }
            return birdLift.TryGetValue(s.name, out var v) ? v : s.rect.height / s.rect.width;
        }

        static void AddBirds(string txt, Transform plane)
        {
            int i = txt.IndexOf("\"birds\":", StringComparison.Ordinal);
            if (i < 0) return;
            int a = txt.IndexOf('[', i), depth = 0, e = a;
            for (int k = a; k < txt.Length; k++) { if (txt[k] == '[') depth++; else if (txt[k] == ']' && --depth == 0) { e = k; break; } }
            var arr = JsonUtility.FromJson<BirdList>("{\"items\":" + txt.Substring(a, e - a + 1) + "}").items;
            if (arr == null || arr.Length == 0) return;
            var frames = new System.Collections.Generic.List<(float lift, Sprite sp)>();
            foreach (var b in arr)
            {
                var sp = WorldPainterly.Import($"{Dir}/{b.file}", ppm, new Vector2(0.5f, 0.5f), 256, true, null, 512, true);
                if (sp != null) frames.Add((b.h / (float)Mathf.Max(1, b.w), sp));
            }
            frames.Sort((x, y) => y.lift.CompareTo(x.lift));                  // wings highest first: a flap cycle
            var cycle = new System.Collections.Generic.List<Sprite>();
            foreach (var f in frames) cycle.Add(f.sp);
            for (int k = frames.Count - 2; k > 0; k--) cycle.Add(frames[k].sp);
            // a loop through the big aqueduct's arches and back high over its deck (plate px, reference x 2)
            var pathPx = new[] { new Vector2(2050, 520), new Vector2(2380, 610), new Vector2(2640, 630), new Vector2(2900, 600), new Vector2(3200, 520),
                                 new Vector2(3420, 420), new Vector2(3000, 330), new Vector2(2500, 360), new Vector2(2200, 430) };
            var path = new Vector2[pathPx.Length];
            for (int k = 0; k < path.Length; k++) path[k] = W(pathPx[k].x + pad, pathPx[k].y + pad);
            var lit = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/HeroFrame_Sprite.mat");
            for (int n = 0; n < 5; n++)
            {
                var go = new GameObject($"Bird {n}"); go.transform.SetParent(plane, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = cycle[0]; sr.sortingOrder = -78; sr.sharedMaterial = lit;
                go.transform.localScale = Vector3.one * (0.85f + 0.08f * n);
                var bf = go.AddComponent<BirdFlight>(); bf.Frames = cycle.ToArray(); bf.Path = path; bf.Speed = 0.55f + 0.06f * n; bf.Fps = 8f + n; bf.Offset = n * 0.19f; bf.Seed = n + 1;
                go.transform.localPosition = path[n % path.Length];
            }
        }

        [Serializable] class BirdList { public BirdJ[] items; }

        /// <summary>One pool of painted ground motes for both children (GroundFX), lifted by FootstepSurfaceFX on each child
        /// on the exact drawing a boot is planted: ochre dust off stone, cut blades and pollen off the Door's grass, pale
        /// mortar flecks off the stairs (owner, 26 Nov 2026). The old FootDust is no longer added.</summary>
        public static void FootstepDust(PlatformerController a, CharacterAnimationDriver da, PlatformerController b, CharacterAnimationDriver db)
        {
            var blot = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/World/dust.png");
            if (blot == null || a == null) return;
            var fleck = WorldPainterly.Import(ProjectSetup.Root + "/Art/World/fx_fleck.png", 48f / 0.05f, new Vector2(0.5f, 0.5f), 64, false);
            var blade = WorldPainterly.Import(ProjectSetup.Root + "/Art/World/fx_blade.png", 72f / 0.05f, new Vector2(0.5f, 0.1f), 128, false);
            var fx = new GameObject("Footstep motes").AddComponent<GroundFX>(); fx.Dust = blot; fx.Fleck = fleck; fx.Blade = blade; fx.Pool = 48; fx.SortingOrder = 8;
            foreach (var (pc, drv) in new[] { (a, da), (b, db) })
            {
                if (pc == null) continue;
                var old = pc.GetComponent<FootDust>(); if (old != null) UnityEngine.Object.DestroyImmediate(old);
                var fs = pc.GetComponent<FootstepSurfaceFX>(); if (fs == null) fs = pc.gameObject.AddComponent<FootstepSurfaceFX>();   // never ?? on a Unity object
                fs.Fx = fx; fs.Body = pc; fs.Driver = drv;
            }
        }

        /// <summary>Ishia and Kai between steps and as they stroll (owner, 26 Nov 2026): heads that turn toward the workshops,
        /// the Door, the smoke and the ships (CharacterAwareness), and the sibling beats and giant-laugh reactions
        /// (SiblingDirector).</summary>
        static void AddSiblings()
        {
            CharacterAnimationDriver ishia = null, kai = null;
            foreach (var d in UnityEngine.Object.FindObjectsByType<CharacterAnimationDriver>(FindObjectsSortMode.None))
                if (d.GetComponent<Companion>() != null) kai = d; else ishia = d;
            if (ishia == null || kai == null) return;
            Debug.Log("Ochrebound: " + CommaParts());
            var pts = new System.Collections.Generic.List<Transform>(); var kinds = new System.Collections.Generic.List<int>();
            foreach (var fa in UnityEngine.Object.FindObjectsByType<FlipbookActor>(FindObjectsSortMode.None)) { pts.Add(fa.transform); kinds.Add(0); }
            foreach (var cc in UnityEngine.Object.FindObjectsByType<CommaCat>(FindObjectsSortMode.None)) { pts.Add(cc.transform); kinds.Add(0); }
            foreach (var pr in UnityEngine.Object.FindObjectsByType<PorterRoutine>(FindObjectsSortMode.None)) { pts.Add(pr.transform); kinds.Add(0); }
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                string n = t.name;
                if (n.StartsWith("Plate ship") || n == "Plate smoke" || n.StartsWith("Kiln chimney smoke")) { pts.Add(t); kinds.Add(1); }
                else if (n == "The Door's warmth") { pts.Add(t); kinds.Add(0); }
            }
            CharacterAwareness Eyes(CharacterAnimationDriver d, int seed, Vector2 every, float aqueduct)
            {
                var e = d.GetComponent<CharacterAwareness>(); if (e == null) e = d.gameObject.AddComponent<CharacterAwareness>();
                e.Driver = d; e.Body = d.Body; e.Points = pts.ToArray(); e.Kinds = kinds.ToArray(); e.Seed = seed; e.Every = every; e.IdleLookChance = aqueduct;
                return e;
            }
            var ie = Eyes(ishia, 3, new Vector2(3.5f, 7f), 0.12f);
            var ke = Eyes(kai, 7, new Vector2(4.5f, 9f), 0.35f);
            var sd = new GameObject("Sibling director").AddComponent<SiblingDirector>();
            sd.Ishia = ishia; sd.Kai = kai; sd.IshiaEyes = ie; sd.KaiEyes = ke;
            Debug.Log($"Ochrebound: siblings wired ({pts.Count} places worth a glance)");
            AddOccluders();
            AddStreetDepth(ie, ke);
            Debug.Log("Ochrebound: " + ClimbParts());
            Debug.Log("Ochrebound: " + SkyBackstopParts());
            Debug.Log("Ochrebound: " + HomeArchParts());
            Debug.Log("Ochrebound: " + ChimneySmokeParts());
        }

        /// <summary>The sky has no holes at any aspect (28 Nov 2026: at 21:9 a camera between x 42 and 53 saw the clear colour
        /// through a sliver at the top right, where one sky panel ends and the next one's feathered edge is still clear).
        /// Behind every sky panel a mirror of that panel is laid against its right edge (and one against the first panel's
        /// left edge): continuous at the seam (a mirror), the same paint and grain, never in front of anything.</summary>
        public static string AddSkyBackstop()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "REFUSED: open " + ScenePath + " first (active: " + scene.path + ")";
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "REFUSED: leave Play mode first";
            string r = SkyBackstopParts();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return r;
        }

        static string SkyBackstopParts()
        {
            var l0 = GameObject.Find("Plane L0");
            if (l0 == null) return "sky backstop: no Plane L0";
            int removed = 0;
            foreach (var t in l0.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name.StartsWith("Sky backstop")) { UnityEngine.Object.DestroyImmediate(t.gameObject); removed++; }
            var panels = new System.Collections.Generic.List<SpriteRenderer>();
            foreach (Transform c in l0.transform)
                if ((c.name == "L0" || c.name.StartsWith("L0 (panel")) && c.GetComponent<SpriteRenderer>() is SpriteRenderer sr && sr.sprite != null) panels.Add(sr);
            panels.Sort((a, b) => a.transform.localPosition.x.CompareTo(b.transform.localPosition.x));
            int made = 0;
            for (int i = 0; i < panels.Count; i++)
            {
                var src = panels[i]; float w = src.sprite.rect.width / src.sprite.pixelsPerUnit;
                foreach (int side in i == 0 ? new[] { -1, 1 } : new[] { 1 })
                {
                    var go = new GameObject($"Sky backstop ({src.name}, {(side > 0 ? "right" : "left")})"); go.transform.SetParent(l0.transform, false);
                    var lp = src.transform.localPosition;
                    // flipX mirrors about the sprite's pivot (its left edge): set at +2w it spans [w, 2w] right of the panel
                    go.transform.localPosition = new Vector3(lp.x + (side > 0 ? 2f * w : 0f), lp.y, lp.z);
                    go.transform.localScale = src.transform.localScale;
                    var b = go.AddComponent<SpriteRenderer>(); b.sprite = src.sprite; b.sharedMaterial = src.sharedMaterial; b.flipX = true;
                    b.sortingOrder = -110;
                    made++;
                }
            }
            return $"sky backstop: {made} mirrored panels behind {panels.Count} sky panels ({removed} old replaced)";
        }

        /// <summary>The dye-makers' stair and THE HIGH PARAPET into the open street scene (28 Nov 2026), without rebuilding the
        /// rest: Build runs the same ClimbParts.</summary>
        public static string AddClimb()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "REFUSED: open " + ScenePath + " first (active: " + scene.path + ")";
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "REFUSED: leave Play mode first";
            var meta = JsonUtility.FromJson<MetaJ>(File.ReadAllText(Dir + "/hero_frame.json"));
            ppm = meta.ppm; pad = meta.pad_px; plateW = meta.plate_px[0]; plateH = meta.plate_px[1];
            string r = ClimbParts() + "; " + FigCrownTop();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return r;
        }

        /// <summary>The stair's occluders (the balustrade and finial, the pot of jasmine, the ivy: off until a child climbs),
        /// the landing cut out as the High Parapet's perch (its own object at the place it was cut from, off until the
        /// vista), the climb and the vista, the inked W at the stair's foot and sunlit motes drifting up the steps
        /// (tools/art/occluders.py stair_*; World.DepthClimbPath, World.VistaOverlookZone).</summary>
        [Serializable] class CrownJ { public string file; public int tex_left_px, tex_bottom_row, tex_h, order; }

        /// <summary>The fig over the dye-makers' stair, whole (owner, 28 Nov 2026: "show everything completely, nothing should
        /// be cut in half"): the street's painting ends in a straight line through the fig's crown, which the crane to the
        /// High Parapet lowers into view; tools/art/fig_crown_top.py paints the rest of the crown (one sprite, joined to the
        /// plate along a minimum-difference seam), placed here on panel 4's plate with that plate's own material.</summary>
        static string FigCrownTop()
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && t.name == "Fig crown (top)") UnityEngine.Object.DestroyImmediate(t.gameObject);
            string pdir = Dir + "/Panel4", jp = pdir + "/crown_top.json";
            if (!File.Exists(jp)) { Debug.LogError("Ochrebound: no Panel4/crown_top.json (tools/art/fig_crown_top.py)"); return "crown: MISSING"; }
            var cj = JsonUtility.FromJson<CrownJ>(File.ReadAllText(jp));
            var plane = FindRenderer("L4 (panel 4)", "Plane L4");
            if (plane == null) { Debug.LogError("Ochrebound: fig crown: no street plane for panel 4"); return "crown: no plane"; }
            float ppu = ppm * PlaneScale();
            var sp = WorldPainterly.Import($"{pdir}/{cj.file}", ppu, Vector2.zero, 4096, true, Dir + "/mask_r.png", 2048);
            var go = new GameObject("Fig crown (top)");
            go.transform.SetParent(plane.transform, false);
            go.transform.localPosition = new Vector3(cj.tex_left_px / ppu, (cj.tex_h - cj.tex_bottom_row) / ppu, 0f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = plane.sharedMaterial; sr.sortingOrder = cj.order;
            return $"crown: {sp.texture.width}x{sp.texture.height} at {go.transform.position}";
        }

        static string ClimbParts()
        {
            int removed = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && (t.name == "Dye-makers' Steps (W climb)" || t.name == "The High Parapet (vista)" || t.name == "High Parapet perch"
                    || t.name == "Sunlit motes up the dye-makers' steps" || t.name.StartsWith("Occluder stair_")))
                { UnityEngine.Object.DestroyImmediate(t.gameObject); removed++; }
            string pdir = Dir + "/Panel4", jp = pdir + "/occluders.json";
            if (!File.Exists(jp)) return "climb: no Panel4/occluders.json";
            var plane = FindRenderer("L4 (panel 4)", "Plane L4");
            if (plane == null) return "climb: no street plane for panel 4";
            string maskR = Dir + "/mask_r.png";
            var lit = Mat("HeroFrame_Plate", "Ochrebound/WorldLit");
            float ppu = ppm * PlaneScale();
            var occ = new System.Collections.Generic.List<SpriteRenderer>();
            var occDepth = new System.Collections.Generic.List<float>();
            string text = File.ReadAllText(jp);
            foreach (var name in Keys(text))
            {
                var oj = JsonUtility.FromJson<OccJ>(Obj(text, name));
                if (!oj.climb) continue;
                string path = $"{pdir}/{oj.file}";
                var sp = WorldPainterly.Import(path, ppu, Vector2.zero, 2048, true, maskR, 2048);
                if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.filterMode != FilterMode.Trilinear || ti.mipMapBias != -0.5f))
                { ti.filterMode = FilterMode.Trilinear; ti.mipMapBias = -0.5f; ti.SaveAndReimport(); }
                // the landing's cut-out was the 28 Nov first vista's perch; the parapet now has its own painting (AddVista)
                if (name == "stair_perch") continue;
                var go = new GameObject($"Occluder {name} (panel 4)");
                go.transform.SetParent(plane.transform, false);
                go.transform.localPosition = new Vector3(oj.rect_tex[0] / ppu, (oj.tex_size[1] - oj.rect_tex[3]) / ppu, 0f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = lit; sr.sortingOrder = oj.order; sr.enabled = false;
                occ.Add(sr); occDepth.Add(oj.depth);
            }
            var ishia = GameObject.Find("Player")?.GetComponent<PlatformerController>();
            var kai = GameObject.Find("Kai")?.GetComponent<PlatformerController>();
            if (ishia == null || kai == null) return "climb: the children are missing";
            var climb = new GameObject("Dye-makers' Steps (W climb)").AddComponent<DepthClimbPath>();
            climb.Ishia = ishia; climb.Kai = kai;
            climb.IshiaAnim = ishia.GetComponent<CharacterAnimationDriver>(); climb.KaiAnim = kai.GetComponent<CharacterAnimationDriver>();
            climb.Occluders = occ.ToArray(); climb.OccluderDepth = occDepth.ToArray(); climb.Fx = UnityEngine.Object.FindAnyObjectByType<GroundFX>();
            var vista = new GameObject("The High Parapet (vista)").AddComponent<VistaOverlookZone>();
            climb.Vista = vista;
            string vparts = VistaParts(vista);
            // the cue: one inked W in the book's own serif, breathing just above the bottom step (DepthClimbPath fades it)
            var style = Ochrebound.Game.Menu.MenuStyle.Load();
            var gGo = new GameObject("W glyph"); gGo.transform.SetParent(climb.transform, false);
            gGo.transform.position = new Vector3(climb.FootX, 2.24f, 0f);
            var tmp = gGo.AddComponent<TMPro.TextMeshPro>();
            if (style != null && style.Serif != null) tmp.font = style.Serif; else Debug.LogError("Ochrebound: climb: MenuStyle serif missing (the W would fall back to a default font)");
            tmp.text = "W"; tmp.fontSize = 2f; tmp.alignment = TMPro.TextAlignmentOptions.Center; tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tmp.color = new Color(0.165f, 0.106f, 0.071f, 0f); tmp.sortingOrder = 8;
            tmp.ForceMeshUpdate();
            float h = tmp.textBounds.size.y; if (h > 1e-4f) gGo.transform.localScale = Vector3.one * (0.17f / h);
            tmp.enabled = false; climb.Glyph = tmp;
            // sunlit motes drifting up the steps (the Door's own motes, given the stair's shape)
            string motes = "none";
            var src = GameObject.Find("Sunlit motes at the Door");
            if (src != null)
            {
                var m = UnityEngine.Object.Instantiate(src); m.name = "Sunlit motes up the dye-makers' steps";
                m.transform.position = new Vector3(43.35f, 3.45f, src.transform.position.z);
                var ps = m.GetComponent<ParticleSystem>();
                var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1.3f, 2.6f, 0.05f);
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-0.01f, 0.02f); vel.y = new ParticleSystem.MinMaxCurve(0.03f, 0.08f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                motes = "up the steps";
            }
            else Debug.LogError("Ochrebound: climb: 'Sunlit motes at the Door' not found, no motes on the stair");
            return $"climb: {occ.Count} occluders, glyph h {h:0.000}, motes {motes}, {removed} old object(s) replaced; {vparts}";
        }

        // ------------------------------------------------------------------------------------------------ 29 Nov 2026
        /// <summary>The owner's 29 Nov 2026 round into the OPEN street scene without rebuilding the rest (Build runs the same
        /// parts): the street's west end at the painting's edge, the children's home behind the laundry arch (W in, S out),
        /// and smoke from every working chimney.
        ///     Ochrebound.EditorTools.HeroFrameBuilder.AddHomeAndSmoke()</summary>
        public static string AddHomeAndSmoke()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "REFUSED: open " + ScenePath + " first (active: " + scene.path + ")";
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "REFUSED: leave Play mode first";
            var meta = JsonUtility.FromJson<MetaJ>(File.ReadAllText(Dir + "/hero_frame.json"));
            ppm = meta.ppm; pad = meta.pad_px; plateW = meta.plate_px[0]; plateH = meta.plate_px[1];
            string r = WestEnd() + "; " + HomeArchParts() + "; " + ChimneySmokeParts();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return r;
        }

        /// <summary>The west wall moved to the painting's edge margin (Build makes it there).</summary>
        static string WestEnd()
        {
            var w = GameObject.Find("wall west");
            var bc = w != null ? w.GetComponent<BoxCollider2D>() : null;
            if (bc == null) return "west end: no 'wall west' collider";
            const float EndMargin = 0.7f, x0 = -2f;
            var p = w.transform.position;
            w.transform.position = new Vector3((x0 + EndMargin) * 0.5f, p.y, p.z);
            bc.size = new Vector2(EndMargin - x0, bc.size.y); bc.offset = Vector2.zero;
            return $"west end: wall to x {EndMargin} m (its centre was at {p.x:0.00} m)";
        }

        [Serializable] class HomeJ { public string file; public int[] rect_tex, tex_size; public int order; public float centre_x_m, sill_y_m, stair_foot_y_m, stair_far_y_m; }

        /// <summary>The children's home behind the laundry arch on Panel 2 (owner, 29 Nov 2026): the arch's stone ring, its
        /// oil jar and the leaning sticks cut from the shipped street plane (tools/art/home_arch.py), laid over the plane at the
        /// place they were cut from (off until a child walks in), World.HomeArch with the measured walk, and the inked W and
        /// S on its sill in the book's own serif.</summary>
        static string HomeArchParts()
        {
            int removed = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && (t.name == "Home arch (W in, S out)" || t.name == "Occluder home arch (panel 2)"))
                { UnityEngine.Object.DestroyImmediate(t.gameObject); removed++; }
            string pdir = Dir + "/Panel2", jp = pdir + "/home_arch.json";
            if (!File.Exists(jp)) { Debug.LogError("Ochrebound: home: no Panel2/home_arch.json (tools/art/home_arch.py)"); return "home: MISSING json"; }
            var hj = JsonUtility.FromJson<HomeJ>(File.ReadAllText(jp));
            var plane = FindRenderer("L4 (panel 2)", "Plane L4");
            if (plane == null) { Debug.LogError("Ochrebound: home: no street plane for panel 2"); return "home: no plane"; }
            var lit = Mat("HeroFrame_Plate", "Ochrebound/WorldLit");
            float ppu = ppm * PlaneScale();
            string path = $"{pdir}/{hj.file}";
            var sp = WorldPainterly.Import(path, ppu, Vector2.zero, 2048, true, Dir + "/mask_r.png", 2048);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.filterMode != FilterMode.Trilinear || ti.mipMapBias != -0.5f))
            { ti.filterMode = FilterMode.Trilinear; ti.mipMapBias = -0.5f; ti.SaveAndReimport(); }
            var og = new GameObject("Occluder home arch (panel 2)");
            og.transform.SetParent(plane.transform, false);
            og.transform.localPosition = new Vector3(hj.rect_tex[0] / ppu, (hj.tex_size[1] - hj.rect_tex[3]) / ppu, 0f);
            var osr = og.AddComponent<SpriteRenderer>(); osr.sprite = sp; osr.sharedMaterial = lit; osr.sortingOrder = hj.order; osr.enabled = false;
            var ishia = GameObject.Find("Player")?.GetComponent<PlatformerController>();
            var kai = GameObject.Find("Kai")?.GetComponent<PlatformerController>();
            if (ishia == null || kai == null) return "home: the children are missing";
            var home = new GameObject("Home arch (W in, S out)").AddComponent<HomeArch>();
            home.Ishia = ishia; home.Kai = kai;
            home.IshiaAnim = ishia.GetComponent<CharacterAnimationDriver>(); home.KaiAnim = kai.GetComponent<CharacterAnimationDriver>();
            home.Occluder = osr; home.Fx = UnityEngine.Object.FindAnyObjectByType<GroundFX>();
            home.CentreX = hj.centre_x_m; home.SillY = hj.sill_y_m; home.StairFootY = hj.stair_foot_y_m; home.StairFarY = hj.stair_far_y_m;
            var style = Ochrebound.Game.Menu.MenuStyle.Load();
            float gh = 0f;
            TMPro.TextMeshPro Cue(string letter)
            {
                var gGo = new GameObject($"{letter} glyph"); gGo.transform.SetParent(home.transform, false);
                gGo.transform.position = new Vector3(home.CentreX, home.SillY + 0.16f, 0f);
                var tmp = gGo.AddComponent<TMPro.TextMeshPro>();
                if (style != null && style.Serif != null) tmp.font = style.Serif; else Debug.LogError("Ochrebound: home: MenuStyle serif missing (the cue would fall back to a default font)");
                tmp.text = letter; tmp.fontSize = 2f; tmp.alignment = TMPro.TextAlignmentOptions.Center; tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                tmp.color = new Color(0.165f, 0.106f, 0.071f, 0f); tmp.sortingOrder = 12;
                tmp.ForceMeshUpdate();
                float h = tmp.textBounds.size.y; if (h > 1e-4f) { gGo.transform.localScale = Vector3.one * (0.17f / h); gh = h; }
                tmp.enabled = false;
                return tmp;
            }
            home.GlyphW = Cue("W"); home.GlyphS = Cue("S");
            return $"home: arch at x {hj.centre_x_m:0.00} m, sill {hj.sill_y_m:0.00} m, occluder {sp.texture.width}x{sp.texture.height} order {hj.order}, glyph h {gh:0.000}, {removed} old object(s) replaced";
        }

        /// <summary>Smoke from every working chimney (owner, 29 Nov 2026), World.ChimneySmoke, at the mouths measured on the
        /// shipped planes (texels -> world m): the terrace house on Panel 1's mid-town plane (its plume rides that plane's
        /// parallax and is drawn at its distance), the smithy's forge on Panel 2, the kiln-bakery's two brick stacks on
        /// Panel 4 (which had none) and Old Kiln Square's bakery, from behind its ridge. The two faint additive puffs that stood for the first two are switched off (kept in
        /// the scene; NatureFX still finds the forge's for its embers).</summary>
        static string ChimneySmokeParts()
        {
            int removed = 0, off = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t == null) continue;
                if (t.name.StartsWith("Chimney smoke \u00b7")) { UnityEngine.Object.DestroyImmediate(t.gameObject); removed++; continue; }
                // 1 Dec 2026: also switch off the old 25 Nov additive kiln puffs (they blew left over the new right-leaning gouache plumes)
                if ((t.name == "Chimney smoke" || t.name == "Forge chimney smoke"
                     || t.name == "Kiln chimney smoke (left)" || t.name == "Kiln chimney smoke (right)")
                    && t.gameObject.activeSelf) { t.gameObject.SetActive(false); off++; }
            }
            var sites = new (string name, string host, float x, float y, float mouth, float strength, float size, float scale, int order)[]
            {
                ("the terrace house", "Plane L3", 4.992f, 5.69f, 0.2f, 0.85f, 0.34f, 0.62f, -58),     // mid-town: drawn at its distance
                ("the forge", "Plane L4", 19.378f, 5.981f, 0.36f, 1.0f, 0.34f, 1f, -28),
                ("the kiln, west stack", "Plane L4", 46.893f, 6.428f, 0.42f, 1.25f, 0.38f, 1f, -28),
                ("the kiln, east stack", "Plane L4", 48.089f, 6.346f, 0.4f, 1.2f, 0.38f, 1f, -28),
                // Old Kiln Square's bakery: its oven burns below and the painter drew its smoke rising from behind the roof's
                // ridge (no stack in view): the plume rises from behind the ridge, under the street plane's paint
                ("the bakery, behind its ridge", "Plane L4", 30.607f, 6.18f, 0.5f, 0.7f, 0.3f, 1f, -34),
            };
            int made = 0;
            foreach (var s in sites)
            {
                var host = GameObject.Find(s.host);
                if (host == null) { Debug.LogError($"Ochrebound: chimney smoke: no '{s.host}' for {s.name}"); continue; }
                var go = new GameObject($"Chimney smoke \u00b7 {s.name}");
                go.transform.SetParent(host.transform, false);
                go.transform.localPosition = new Vector3(s.x, s.y, 0f);
                go.transform.localScale = Vector3.one * s.scale;
                var pps = go.AddComponent<ParticleSystem>(); var pm = pps.main; pm.playOnAwake = false;   // ChimneySmoke sets it up
                var cs = go.AddComponent<ChimneySmoke>();
                cs.Mouth = new Vector2(s.mouth / s.scale, 0.06f); cs.Strength = s.strength; cs.Size = s.size; cs.Order = s.order;
                made++;
            }
            return $"chimney smoke: {made} plumes ({removed} old replaced), {off} authored puff(s) switched off";
        }

        [Serializable] class VistaJ { public float[] box_m; public float px_per_m; public int[] px; }

        /// <summary>The High Parapet's own planes (28 Nov 2026 v3): the painted terrace and town below
        /// (tools/art/vista_parapet.py: vista/parapet.png + parapet.json, its box in metres from the far view's camera centre)
        /// and the fig's nearest leaves the camera rises through (tools/art/vista_leaves.py: vista/leaves.png). Both off
        /// until the crane; VistaOverlookZone places and moves them.</summary>
        static string VistaParts(VistaOverlookZone vista)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && (t.name == "Plane Vista parapet" || t.name == "Plane Vista leaves")) UnityEngine.Object.DestroyImmediate(t.gameObject);
            string vdir = Dir + "/vista", pj = vdir + "/parapet.json";
            if (!File.Exists(pj) || !File.Exists(vdir + "/parapet.png")) return "vista: NO parapet painting (tools/art/vista_parapet.py)";
            var meta = JsonUtility.FromJson<VistaJ>(File.ReadAllText(pj));
            var lit = Mat("HeroFrame_Plate", "Ochrebound/WorldLit");
            // the painting padded to 8192x2048 for the web's BC7 with mips (tools/art/pad_web_pot.py --mode edge, 8 Dec 2026): its
            // importer then holds ONE sprite "parapet" with the painting's own rect (parapet.json px) at file ID 21300000, so
            // the quad is the painting's, never the repeated border. A fresh unpadded export imports as before.
            Sprite sp;
            var pti = AssetImporter.GetAtPath(vdir + "/parapet.png") as TextureImporter;
            int tw = 0, th = 0; if (pti != null) pti.GetSourceTextureWidthAndHeight(out tw, out th);
            if (meta.px != null && meta.px.Length == 2 && pti != null && (tw > meta.px[0] || th > meta.px[1]) && pti.spriteImportMode == SpriteImportMode.Multiple)
                sp = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.OfType<Sprite>(AssetDatabase.LoadAllAssetsAtPath(vdir + "/parapet.png")), x => x.name == "parapet");
            else sp = WorldPainterly.Import(vdir + "/parapet.png", meta.px_per_m, Vector2.zero, 8192, true);
            if (sp == null) return "vista: parapet.png is padded but has no sprite named 'parapet' (set its importer: Multiple, rect = parapet.json px)";
            if (AssetImporter.GetAtPath(vdir + "/parapet.png") is TextureImporter ti && (ti.filterMode != FilterMode.Trilinear || ti.mipMapBias != -0.5f))
            { ti.filterMode = FilterMode.Trilinear; ti.mipMapBias = -0.5f; ti.SaveAndReimport(); }
            var pGo = new GameObject("Plane Vista parapet"); var pl = pGo.AddComponent<ParallaxLayer>();
            var child = new GameObject("The High Parapet (painted)"); child.transform.SetParent(pGo.transform, false);
            // the box's left edge is measured from the far view's camera x, its bottom from its camera centre: the plane's
            // origin is put at that centre by VistaOverlookZone (Offset), so the sprite sits at the box's own corner
            child.transform.localPosition = new Vector3(meta.box_m[0], meta.box_m[1], 0f);
            var sr = child.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = lit; sr.sortingOrder = -40; sr.enabled = false;
            vista.Parapet = pl;
            string leaves = "no leaves";
            if (File.Exists(vdir + "/leaves.png"))
            {
                // the leaves span the widest frame (21:9, 17.8 m) with room either side: 21.4 m across
                const float w = 21.4f;
                var leavesSp = WorldPainterly.Import(vdir + "/leaves.png", 1f, new Vector2(0.5f, 0f), 4096, true);
                leavesSp = WorldPainterly.Import(vdir + "/leaves.png", leavesSp.rect.width / w, new Vector2(0.5f, 0f), 4096, true);
                var fGo = new GameObject("Plane Vista leaves"); var fl = fGo.AddComponent<ParallaxLayer>();
                var lc = new GameObject("The fig's nearest leaves"); lc.transform.SetParent(fGo.transform, false);
                var lsr = lc.AddComponent<SpriteRenderer>(); lsr.sprite = leavesSp; lsr.sharedMaterial = lit; lsr.sortingOrder = 70; lsr.enabled = false;
                vista.Foliage = fl;
                leaves = $"leaves {w:0.0} m wide";
            }
            return $"vista: parapet {sp.rect.width}x{sp.rect.height} at {meta.px_per_m:0.0} px/m, {leaves}; {VistaMends()}";
        }

        [Serializable] class MendRender { public float rise, tilt, camera_x, camera_y, ortho; public int[] px; }
        [Serializable] class MendPatch { public string name, file, plane, plate; public int order; public int[] box_render_px; }
        [Serializable] class MendJ { public MendRender render; public float px_per_m; public MendPatch[] patches; }

        /// <summary>The far planes' mends (tools/art/vista_far_mend.py): each painted patch is a child of the plane its object
        /// lives on, placed so that at the High Parapet's finished crane (the render it was painted over) it lies exactly on
        /// the pixels it mends; it moves with that plane everywhere else.</summary>
        static string VistaMends()
        {
            int removed = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && t.name.StartsWith("Mend (")) { UnityEngine.Object.DestroyImmediate(t.gameObject); removed++; }
            string vdir = Dir + "/vista", mj = vdir + "/mend.json";
            if (!File.Exists(mj)) return "mends: none (tools/art/vista_far_mend.py)";
            var meta = JsonUtility.FromJson<MendJ>(File.ReadAllText(mj));
            var lit = Mat("HeroFrame_Plate", "Ochrebound/WorldLit");
            var r = meta.render; float ppmR = r.px[1] / (2f * r.ortho);
            var made = new System.Collections.Generic.List<string>();
            foreach (var pm in meta.patches)
            {
                var go = GameObject.Find(pm.plane);
                var pl = go != null ? go.GetComponent<ParallaxLayer>() : null;
                if (pl == null) { Debug.LogError($"Ochrebound: mend {pm.name}: no plane '{pm.plane}'"); continue; }
                float fy = pl.VerticalFactor < 0f ? pl.Factor : pl.VerticalFactor;
                float drop = (1f - fy) * r.rise - r.tilt;
                var origin = new Vector2(r.camera_x * pl.Factor + pl.Offset.x, r.camera_y * fy + pl.Offset.y - drop);
                var b = pm.box_render_px;
                var bl = new Vector2(r.camera_x + (b[0] - r.px[0] * 0.5f) / ppmR, r.camera_y + (r.px[1] * 0.5f - b[3]) / ppmR);
                string path = $"{vdir}/{pm.file}";
                var sp = WorldPainterly.Import(path, meta.px_per_m * pl.Scale, Vector2.zero, 4096, true);
                var c = new GameObject($"Mend ({pm.name})"); c.transform.SetParent(go.transform, false);
                c.transform.localPosition = new Vector3((bl.x - origin.x) / pl.Scale, (bl.y - origin.y) / pl.Scale, 0f);
                // the plate's own material: the same lights, sun and cloud-shadow depth as the land the patch mends
                // (its colours were taken back through that plate's measured render, tools/art/vista_far_mend.py)
                var plate = string.IsNullOrEmpty(pm.plate) ? null : FindRenderer(pm.plate, "Plane " + pm.plate);
                if (!string.IsNullOrEmpty(pm.plate) && plate == null) Debug.LogError($"Ochrebound: mend {pm.name}: no plate '{pm.plate}' under 'Plane {pm.plate}'");
                var sr = c.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = plate != null ? plate.sharedMaterial : lit; sr.sortingOrder = pm.order;
                made.Add(pm.name);
            }
            return $"mends: {string.Join(", ", made)} ({removed} old replaced)";
        }

        [Serializable] class OccJ { public string file; public int[] rect_tex, tex_size; public int order; public string[] raise; public bool climb; public float depth; }
        [Serializable] class LaneF { public string name; public int panel; public float x0_px, x1_px, ramp_px, depth_px, scale; public bool glance; }
        [Serializable] class OriginJ { public float[] origin_px; }
        [Serializable] class LaneJ { public LaneF[] features; }

        static SpriteRenderer FindRenderer(string name, string parent = null)
        {
            foreach (var r in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.name == name && (parent == null || (r.transform.parent != null && r.transform.parent.name == parent))) return r;
            return null;
        }

        /// <summary>Props the children pass behind (27 Nov 2026; tools/art/occluders.py): each one cut out of its panel's
        /// shipped street plane, pixel for pixel (its colour, normals, sun mask, material and filtering are the plane's), and
        /// laid over the plane at the texels it came from, drawn above the children: invisible while nobody is behind it.
        /// Sprites that belong in front of it (the well's bucket) are raised over it.</summary>
        static void AddOccluders()
        {
            string maskR = Dir + "/mask_r.png";
            var lit = Mat("HeroFrame_Plate", "Ochrebound/WorldLit");
            float ppu = ppm * PlaneScale();
            for (int pn = 1; pn <= 9; pn++)
            {
                string pdir = pn == 1 ? Dir : $"{Dir}/Panel{pn}", jp = $"{pdir}/occluders.json";
                if (!File.Exists(jp)) continue;
                var plane = FindRenderer(pn == 1 ? "L4" : $"L4 (panel {pn})", "Plane L4");
                if (plane == null) { Debug.LogError($"Ochrebound: panel {pn} has occluders but no street plane"); continue; }
                string text = File.ReadAllText(jp);
                foreach (var name in Keys(text))
                {
                    var oj = JsonUtility.FromJson<OccJ>(Obj(text, name));
                    if (oj.climb) continue;                                    // the stair's: placed by ClimbParts, off in the street
                    string path = $"{pdir}/{oj.file}";
                    var sp = WorldPainterly.Import(path, ppu, Vector2.zero, 2048, true, maskR, 2048);
                    // sampled as the plane is (ParallaxLayer gives the big planes trilinear, bias -0.5)
                    if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.filterMode != FilterMode.Trilinear || ti.mipMapBias != -0.5f))
                    { ti.filterMode = FilterMode.Trilinear; ti.mipMapBias = -0.5f; ti.SaveAndReimport(); }
                    var go = new GameObject($"Occluder {name} (panel {pn})"); go.transform.SetParent(plane.transform, false);
                    go.transform.localPosition = new Vector3(oj.rect_tex[0] / ppu, (oj.tex_size[1] - oj.rect_tex[3]) / ppu, 0f);
                    var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = lit; sr.sortingOrder = oj.order;
                    if (oj.raise != null)
                        foreach (var rn in oj.raise)
                        {
                            var r = FindRenderer(rn);
                            if (r != null) r.sortingOrder = oj.order + 1; else Debug.LogError($"Ochrebound: occluder {name}: no '{rn}' to raise");
                        }
                    Debug.Log($"Ochrebound: occluder {name} (panel {pn}) at texel {oj.rect_tex[0]},{oj.rect_tex[1]}, order {oj.order}");
                }
            }
        }

        /// <summary>The children's lane up the paving behind those props (World.StreetDepthLane; Art/HeroFrame/lane.json in
        /// the painting's plate px).</summary>
        static void AddStreetDepth(CharacterAwareness ie, CharacterAwareness ke)
        {
            string lp = Dir + "/lane.json";
            if (!File.Exists(lp)) return;
            var lj = JsonUtility.FromJson<LaneJ>(File.ReadAllText(lp));
            if (lj.features == null || lj.features.Length == 0) return;
            var lane = new GameObject("Street depth lane").AddComponent<StreetDepthLane>();
            lane.Features = new StreetDepthLane.Feature[lj.features.Length];
            for (int i = 0; i < lj.features.Length; i++)
            {
                var f = lj.features[i];
                // the panel's canvas px -> metres, as its planes are placed (origin - pad, at ppm)
                float o = 0f;
                if (f.panel > 1)
                {
                    var oj = JsonUtility.FromJson<OriginJ>(File.ReadAllText($"{Dir}/Panel{f.panel}/panel{f.panel}.json"));
                    o = oj.origin_px != null && oj.origin_px.Length > 0 ? oj.origin_px[0] : 0f;
                }
                float x0 = (o - pad + f.x0_px) / ppm, x1 = (o - pad + f.x1_px) / ppm;
                lane.Features[i] = new StreetDepthLane.Feature
                {
                    Name = f.name, X0 = x0, X1 = x1, Ramp = f.ramp_px / ppm, Depth = f.depth_px / ppm,
                    Scale = f.scale > 0f ? f.scale : 1f, Glance = f.glance,
                };
            }
            lane.Lookers = new[] { ie, ke };
            Debug.Log($"Ochrebound: street depth lane, {lj.features.Length} arc(s)");
        }

        static void Grade(Camera cam)
        {
            string path = ProjectSetup.Materials + "/HeroFrameGrade.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            T C<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var c)) { c = profile.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, profile); }
                c.active = true; return c;
            }
            C<Tonemapping>().mode.Override(TonemappingMode.None);      // the plate is display-referred paint: no highlight roll-off
            string lutPath = Dir + "/grade_lut.png";
            if (AssetImporter.GetAtPath(lutPath) is TextureImporter lti)
            {
                lti.textureType = TextureImporterType.Default; lti.sRGBTexture = false; lti.mipmapEnabled = false; lti.npotScale = TextureImporterNPOTScale.None;
                lti.textureCompression = TextureImporterCompression.Uncompressed; lti.wrapMode = TextureWrapMode.Clamp; lti.SaveAndReimport();
                var lut = C<ColorLookup>(); lut.texture.Override(AssetDatabase.LoadAssetAtPath<Texture2D>(lutPath)); lut.contribution.Override(0.8f);
            }
            // no post bloom (owner, 24 Nov: "that burn effect ... should absolutely be resolved"): the plate is LDR paint, so
            // URP's soft knee (threshold x 0.5) took every pale wall into the bloom; on whites already clipped in red it
            // could only raise green and blue, bleaching warm limestone to a cold burnt white (white clipping 1.9 % ->
            // 4.1 % of the opening frame) for a mean gain of 1/255. The lamps, the forge and the Door glow by their own
            // painted additive light.
            var bl = C<Bloom>(); bl.threshold.Override(0.92f); bl.intensity.Override(0f); bl.scatter.Override(0.55f); bl.tint.Override(new Color(1f, 0.9f, 0.75f));
            bl.active = false;
            var vg = C<Vignette>(); vg.intensity.Override(0.2f); vg.smoothness.Override(0.42f); vg.color.Override(new Color(0.14f, 0.1f, 0.08f));
            EditorUtility.SetDirty(profile); foreach (var c in profile.components) EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
            var v = new GameObject("Hero grade").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = profile;
            Debug.Log("Ochrebound: " + CinemaPrintSetup.Ensure());       // the film print over the grade (renderer feature)
        }
    }
}
