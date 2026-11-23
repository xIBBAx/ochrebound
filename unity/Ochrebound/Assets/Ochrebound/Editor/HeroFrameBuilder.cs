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
    public static class HeroFrameBuilder
    {
        public const string ScenePath = ProjectSetup.Root + "/Scenes/HeroFrame_OldQuarter.unity";
        const string Dir = ProjectSetup.Root + "/Art/HeroFrame";

        [Serializable] class LayerJ { public string file, normal; public float scroll; }
        [Serializable] class SpriteJ { public string file, host; public int[] rect_px; }
        [Serializable] class WalkJ { public float bridge_top_px, landing_top_px; public float[] landing_x_px, door_px, lantern_px, chimney_px; }
        [Serializable] class MetaJ { public int[] canvas_px, plate_px; public int pad_px; public float ppm; }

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

        static float ppm, pad, plateH, plateW;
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
            new GameObject("Wind").AddComponent<WindService>();
            var lit = Mat("HeroFrame_Plate", "Ochrebound/WorldLit");
            var planeOrder = new System.Collections.Generic.Dictionary<string, int> { { "L0", -100 }, { "L1", -90 }, { "L2", -80 }, { "L3", -60 }, { "L4", -30 }, { "L5", 40 } };
            var planes = new System.Collections.Generic.Dictionary<string, Transform>();
            foreach (var k in new[] { "L0", "L1", "L2", "L3", "L4", "L5" })
            {
                var lj = JsonUtility.FromJson<LayerJ>(Obj(txt, k));
                var root = new GameObject($"Plane {k}").AddComponent<ParallaxLayer>();
                root.Factor = 1f - lj.scroll; root.VerticalFactor = root.Factor;
                root.Offset = -refCam * root.Factor; root.Scale = 1f;
                planes[k] = root.transform;
                if (k == "L5") continue;                                   // the framing leaves are sprites of their own
                var sp = WorldPainterly.Import($"{Dir}/{lj.file}", ppm, Vector2.zero, 4096, true, maskR, 2048);
                var go = new GameObject(k); go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(-pad / ppm, -pad / ppm, 0f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = lit; sr.sortingOrder = planeOrder[k];
                planes[k] = root.transform;
            }

            // what moves in the painting: the people at work (skinned cut-outs), the press screw riding the pull, the
            // sky-ships, the cloth and leaves on the wind, the lantern on its hook, the chimney's smoke
            var wind = Mat("HeroFrame_Wind", "Ochrebound/SpriteLitWind");
            wind.SetFloat("_Sway", 0.035f); wind.SetFloat("_Flutter", 0.35f); wind.SetFloat("_Speed", 1.2f); wind.SetFloat("_Bend", 1.8f); wind.SetFloat("_Anchor", 1f);
            var leafWind = Mat("HeroFrame_LeafWind", "Ochrebound/SpriteLitWind");
            leafWind.SetFloat("_Sway", 0.05f); leafWind.SetFloat("_Flutter", 0.5f); leafWind.SetFloat("_Speed", 0.9f); leafWind.SetFloat("_Bend", 1.4f); leafWind.SetFloat("_Anchor", 0f);
            Material Ripple(string n, float amp, float freq, float speed, float from, float to, float rise)
            {
                var r = Mat("HeroFrame_Ripple_" + n, "Ochrebound/SpriteLitRipple");
                r.SetFloat("_Amp", amp); r.SetFloat("_Freq", freq); r.SetFloat("_Speed", speed); r.SetFloat("_BandFrom", from); r.SetFloat("_BandTo", to); r.SetFloat("_Rise", rise);
                r.SetTexture("_MaskTex", AssetDatabase.LoadAssetAtPath<Texture2D>(maskR)); return r;
            }
            var cutoutMat = Mat("HeroFrame_Cutout", "Ochrebound/CutoutLit");
            cutoutMat.SetTexture("_MaskTex", AssetDatabase.LoadAssetAtPath<Texture2D>(maskR));
            Transform pressScrew = null; CutoutMotion pressman = null;
            foreach (var name in new[] { "platen", "pressman", "woman", "balcony", "market", "ship_big", "ship_small", "banner", "awning", "vines", "lantern", "smoke", "laundry_a", "laundry_b", "leaves_bl", "leaves_br", "leaves_bc" })
            {
                var o = Obj(txt, name);
                if (o == null) continue;
                var sj = JsonUtility.FromJson<SpriteJ>(o);
                var host = planes[sj.host];
                int order = planeOrder[sj.host] + (name == "platen" ? 4 : 5);
                if (Rigs.TryGetValue(name, out var rig))
                {
                    var at = W((sj.rect_px[0] + sj.rect_px[2]) / 2f, sj.rect_px[3]);
                    var sc = Skinned(name, $"{Dir}/{sj.file}", host, new Vector3(at.x, at.y, 0f), rig.bones, cutoutMat, order);
                    var mo = sc.gameObject.AddComponent<CutoutMotion>(); mo.Cutout = sc; mo.Channels = rig.channels; mo.Seed = name.Length * 7 + 3;
                    if (name == "pressman") pressman = mo;
                    continue;
                }
                bool ship = name.StartsWith("ship"), leaf = name.StartsWith("leaves"), hang = name == "banner" || name.StartsWith("laundry") || name == "lantern" || name == "vines" || name == "awning";
                var pivot = ship || name == "platen" || name == "smoke" ? new Vector2(0.5f, 0.5f) : leaf ? new Vector2(0.5f, 0f) : hang ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
                var sp = WorldPainterly.Import($"{Dir}/{sj.file}", ppm, pivot, 2048, true, maskR);
                float px = Mathf.Lerp(sj.rect_px[0], sj.rect_px[2], pivot.x), py = Mathf.Lerp(sj.rect_px[3], sj.rect_px[1], pivot.y);
                var pos = W(px, py);
                var go = new GameObject($"Plate {name}"); go.transform.SetParent(host, false);
                go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order; sr.sharedMaterial = lit;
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
                    var swing = go.AddComponent<WindSway>(); swing.Stiffness = 9f; swing.Damping = 0.8f; swing.Gain = 2.6f; swing.MaxAngle = 6f;
                    var l = new GameObject("Lantern flame").AddComponent<Light2D>(); l.transform.SetParent(go.transform, false);
                    l.transform.localPosition = new Vector3(0f, -sp.bounds.size.y * 0.55f, 0f);
                    l.lightType = Light2D.LightType.Point; l.color = new Color(1f, 0.7f, 0.38f); l.pointLightOuterRadius = 2.4f; l.pointLightInnerRadius = 0.25f; l.intensity = 0.55f;
                    var so = new SerializedObject(l); so.FindProperty("m_NormalMapQuality").intValue = (int)Light2D.NormalMapQuality.Accurate;
                    so.FindProperty("m_NormalMapDistance").floatValue = 0.8f; so.ApplyModifiedPropertiesWithoutUndo();
                    l.gameObject.AddComponent<LightFlicker>().Base = 0.55f;
                }
            }
            if (pressman != null && pressScrew != null) { pressman.Follower = pressScrew; pressman.FollowerMove = new Vector2(0f, -0.012f); }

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
            float stairX0 = 2580f / ppm, stairX1 = walk.landing_x_px[0] / ppm;
            Solid("bridge walkway", -1f, stairX0, bridge - 2f, bridge);
            int steps = 4;
            for (int i = 0; i < steps; i++)
            {
                float x0 = Mathf.Lerp(stairX0, stairX1, i / (float)steps), x1 = Mathf.Lerp(stairX0, stairX1, (i + 1) / (float)steps);
                Solid($"stair {i + 1}", x0, x1 + (i == steps - 1 ? 0f : 0.01f), bridge - 2f, Mathf.Lerp(bridge, landing, (i + 1) / (float)steps));
            }
            Solid("door landing", stairX1, Wm + 1f, landing - 2f, landing);
            Solid("wall west", -2f, 0f, -2f, Hm + 2f);
            Solid("wall east", Wm, Wm + 2f, -2f, Hm + 2f);

            // Ishia, playable, where the painted girl walked; Kai standing a step behind her, as the painting set them
            var body = WorldBuilder.BuildPlayer(new[] { 7.42f, bridge }, camGo, out var anim, out var driver);
            var ishiaArt = anim.Art;
            if (ishiaArt != null && ishiaArt.Get("idle") != null) body.Visual.GetComponent<SpriteRenderer>().sprite = ishiaArt.Get("idle").Drawings[0].Sprite;
            var kaiArt = AssetDatabase.LoadAssetAtPath<CharacterArt>(CharacterArtImporter.Root + "/Kai/KaiArt.asset");
            var kai = new GameObject("Kai (standing)"); kai.transform.position = new Vector3(6.21f, bridge, 0f);
            var ksr = kai.AddComponent<SpriteRenderer>(); ksr.sharedMaterial = ProjectSetup.CharacterDye != null ? ProjectSetup.CharacterDye : ProjectSetup.SpriteLit; ksr.sortingOrder = 9;
            var kanim = kai.AddComponent<FrameAnimator>(); kanim.Art = kaiArt;
            if (kaiArt != null && kaiArt.Get("idle") != null) ksr.sprite = kaiArt.Get("idle").Drawings[0].Sprite;
            var shadowSp = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectSetup.Root + "/Art/World/actors/contact_shadow.png");
            foreach (var (t, w) in new[] { (body.transform, 0.62f), (kai.transform, 0.66f) })
            {
                if (shadowSp == null) break;
                var sh = new GameObject("Contact shadow"); sh.transform.SetParent(t, false);
                sh.transform.localPosition = new Vector3(0.02f, 0.015f, 0f); sh.transform.localScale = new Vector3(w, 0.55f, 1f);
                var s = sh.AddComponent<SpriteRenderer>(); s.sprite = shadowSp; s.sharedMaterial = ProjectSetup.SpriteUnlit; s.sortingOrder = 7;
            }
            var gameplay = CameraRigBuilder.Build(cam, body, new Rect(0f, 0f, Wm, Hm), out var focus);
            var lens = gameplay.Lens; lens.OrthographicSize = Hm / 2f; gameplay.Lens = lens;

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
            Point("The Door's warmth", doorC + new Vector2(-0.4f, 0.2f), new Color(1f, 0.8f, 0.5f), 3.2f, 0.22f, 1.2f);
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
            { var n = motes.noise; n.enabled = true; n.strength = 0.12f; n.frequency = 0.3f; var v = motes.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0.02f, 0.08f); v.y = new ParticleSystem.MinMaxCurve(0.01f, 0.05f); }
            { var c = motes.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) }); c.color = g; }
            var smoke = Ps("Chimney smoke", W(walk.chimney_px[0] + pad, walk.chimney_px[1] + pad), planes["L3"], -59);
            { var mm = smoke.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f); mm.startColor = new Color(1f, 0.97f, 0.92f, 0.10f); mm.maxParticles = 40; }
            { var e = smoke.emission; e.rateOverTime = 2.2f; var v = smoke.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0.06f, 0.14f); v.y = new ParticleSystem.MinMaxCurve(0.18f, 0.3f); }
            { var sz = smoke.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.6f)); var n = smoke.noise; n.enabled = true; n.strength = 0.1f; n.frequency = 0.25f; }
            { var c = smoke.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(0, 1) }); c.color = g; }
            // (the plate already paints its birds around the aqueduct: no particle birds over them)

            var glowSp = WorldPainterly.Import(Dir + "/glow.png", 128f, new Vector2(0.5f, 0.5f), 256, false, null);
            if (glowSp != null)
            {
                var gl = new GameObject("The Door's breath of light"); gl.transform.position = new Vector3(doorC.x - 0.15f, doorC.y - 0.1f, 0f);
                gl.transform.localScale = Vector3.one * 1.9f;
                var gsr = gl.AddComponent<SpriteRenderer>(); gsr.sprite = glowSp; gsr.sortingOrder = -21; gsr.color = new Color(1f, 1f, 1f, 0.2f);
                gsr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/FxAdditive.mat");
                var life = gl.AddComponent<PlateLife>(); life.Kind = PlateLife.Mode.Breathe; life.Period = 5.5f; life.Amount = 6f;
            }
            var bridgeMotes = Ps("Sunlit dust over the bridge", new Vector2(Wm * 0.5f, bridge + 1.4f), null, 30);
            { var mm = bridgeMotes.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(8f, 13f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f); mm.startColor = new Color(1f, 0.88f, 0.6f, 0.55f); mm.maxParticles = 90; }
            { var e = bridgeMotes.emission; e.rateOverTime = 7f; var sh = bridgeMotes.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(Wm, 2.6f, 0.1f); }
            { var v = bridgeMotes.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0.05f, 0.16f); v.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.04f); var n = bridgeMotes.noise; n.enabled = true; n.strength = 0.1f; n.frequency = 0.3f; }
            { var c = bridgeMotes.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) }); c.color = g; }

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
            ti.textureType = TextureImporterType.Default; ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;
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

        [Serializable] class BirdJ { public string file; public int w, h; public int[] at_px; }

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
                var sp = WorldPainterly.Import($"{Dir}/{b.file}", ppm, new Vector2(0.5f, 0.5f), 256, true, null);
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
            var lit = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/HeroFrame_Plate.mat");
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
            var bl = C<Bloom>(); bl.threshold.Override(0.92f); bl.intensity.Override(0.28f); bl.scatter.Override(0.55f); bl.tint.Override(new Color(1f, 0.9f, 0.75f));
            var vg = C<Vignette>(); vg.intensity.Override(0.2f); vg.smoothness.Override(0.42f); vg.color.Override(new Color(0.14f, 0.1f, 0.08f));
            EditorUtility.SetDirty(profile); foreach (var c in profile.components) EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
            var v = new GameObject("Hero grade").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = profile;
        }
    }
}
