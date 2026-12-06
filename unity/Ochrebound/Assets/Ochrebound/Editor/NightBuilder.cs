using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Builds the Night of the Basin into the Hero Frame scene (and can be run again: it replaces what it made before).
    /// The sky's night (wash, two star fields, the moon, a shooting star) goes on Plane L0 so it travels with the painted
    /// sky; the town's warm lights come from art/spec/world/night_lights.json (window and lantern glows on their planes,
    /// Light2D pools on the paving); the daytime walkers and birds are listed to go home, and every boxed worker is listed
    /// to retire, behind its stall's empty night drawing when Art/Night/stalls/KEY.png exists. Textures are made by
    /// tools/art/night_sky.py. Run from the menu (Ochrebound / Build Night of the Basin) or <see cref="Run"/>.
    /// </summary>
    public static class NightBuilder
    {
        const string Dir = ProjectSetup.Root + "/Art/Night";
        const string LightsJson = "../../../art/spec/world/night_lights.json";
        const float PoolReach = 1.7f, PoolGain = 1.6f, MothSize = 0.075f;
        /// <summary>Full nocturnal curfew: every daytime street worker shelters indoors behind lit shutters, banked
        /// ovens and empty stalls while the rain and distant storm roll across the Basin (eliminating daylight diff-matted
        /// worker halos and honoring curfew realism).</summary>
        public static readonly string[] NightShift = System.Array.Empty<string>();
        static readonly string[] Workers = { "press", "market", "balcony", "smith", "carpenter", "baker", "scribe", "potter", "binder", "reader" };

        [System.Serializable] class LightJ { public string name, plane; public float x, y, w, h, alpha = 0.6f; public string kind = "window"; public float r = 0f, intensity = 0f; public float[] tint; }
        [System.Serializable] class LightsJ { public LightJ[] lights; }

        [MenuItem("Ochrebound/Build Night of the Basin")]
        public static void Menu() => Debug.Log("Ochrebound: " + Run());

        public static string Run()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != HeroFrameBuilder.ScenePath) scene = EditorSceneManager.OpenScene(HeroFrameBuilder.ScenePath);
            ImportTextures();

            foreach (var old in Object.FindObjectsByType<NightOfTheBasin>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && t.name.StartsWith("Night (")) Object.DestroyImmediate(t.gameObject);

            var root = new GameObject("Night of the Basin");
            var night = root.AddComponent<NightOfTheBasin>();
            var unlit = UnlitMat();
            var add = GlowMat();   // reads the sprite's colour (FxAdditive's shader ignores it in Unity 6)

            // 1. The sky, over every painted sky panel (and the mirrored backstops at its ends)
            var l0 = GameObject.Find("Plane L0");
            if (l0 == null) return "night: no Plane L0";
            var skyRs = l0.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.sprite != null).ToArray();
            var b = skyRs[0].bounds; foreach (var r in skyRs) b.Encapsulate(r.bounds);
            var lt = l0.transform;
            Vector3 lmin = lt.InverseTransformPoint(b.min), lmax = lt.InverseTransformPoint(b.max);
            var lb = new Bounds((lmin + lmax) * 0.5f, new Vector3(Mathf.Abs(lmax.x - lmin.x), Mathf.Abs(lmax.y - lmin.y), 0f));
            float z = 0f;

            // orders: the painted sky -103..-100, its clouds -99, the night wash -98 (over the clouds: they show through it as
            // dim night clouds), the day's unlit wisps -97 (they go home), stars -96/-95, the moon and a shooting star -94;
            // the far range on L1 starts at -93
            night.Wash = Sprite(lt, "Night (sky wash)", "night_wash.png", unlit, -98, lb.center, z);
            Fit(night.Wash, lb.size * 1.02f);
            var starsMat = StarsMat();     // NightGlow with _MoonHole: no star shines through the moon's disk, nor a cloud
            BakeStarMask(skyRs, lt, lb, starsMat);
            night.StarsSteady = Tiled(lt, "Night (stars, steady)", "stars_a.png", starsMat, -96, lb, z, 0.85f);
            night.StarsBreath = Tiled(lt, "Night (stars, breathing)", "stars_b.png", starsMat, -95, lb, z, 0.85f);
            // tonight's moon (round 2): the Moon's real face (tools/art/night_moon.py, NASA LRO) lit with the real phase by
            // NightMoon; high on the right, in the open sky over the far range (NightOfTheBasin.MoonViewport pins it in the
            // view). Its disk is half the sprite: 0.42 m across in the world (about 60 px of a 1080 p frame)
            night.Moon = Sprite(lt, "Night (moon)", "moon_face.png", MoonMat(), -94, new Vector3(lb.min.x + lb.size.x * 0.3f, lb.max.y - lb.size.y * 0.22f, z), z);
            night.Moon.transform.localScale = Vector3.one * (0.84f / Mathf.Max(0.01f, night.Moon.sprite.bounds.size.y * lt.lossyScale.y));
            night.RealMoon = true;
            night.AirStops = WashStops();
            // the daylight sky painted inside the Door's fig, the stair's tree, the big lantern's iron scrollwork and the vines
            // over the walled-up arch: each street plate's night paint with that sky taken out (tools/art/night_sky_cut.py)
            night.PlateSkies = PlateSkies();
            night.Streak = Sprite(lt, "Night (shooting star)", "streak.png", add, -94, lb.center, z);
            night.Streak.transform.localScale = Vector3.one * (1.6f / Mathf.Max(0.01f, night.Streak.sprite.bounds.size.x));   // a 1.6 m tail
            foreach (var sr in new[] { night.Wash, night.StarsSteady, night.StarsBreath, night.Moon, night.Streak }) { var c = sr.color; c.a = 0f; sr.color = c; sr.enabled = false; }

            // 2. The town's warm lights (authored per plane in night_lights.json): a lit pane and its spill on the wall flicker
            // together (one phase per light); a closed shutter only seeps; a banked oven glows low and red
            var glows = new List<SpriteRenderer>(); var glowA = new List<float>(); var glowP = new List<float>(); var glowG = new List<int>();
            var pools = new List<Light2D>(); var poolI = new List<float>(); var poolG = new List<int>(); var lives = new List<float>();
            string lp = Path.GetFullPath(Path.Combine(Application.dataPath, LightsJson));
            int li = 0;
            if (File.Exists(lp))
            {
                var lj = JsonUtility.FromJson<LightsJ>(File.ReadAllText(lp));
                foreach (var l in lj.lights ?? new LightJ[0])
                {
                    var plane = GameObject.Find(l.plane);
                    if (plane == null) continue;
                    var tint = l.tint != null && l.tint.Length >= 3 ? new Color(l.tint[0], l.tint[1], l.tint[2]) : new Color(1f, 0.56f, 0.22f);   // amber glass, never white
                    int group = li; float phase = li++ * 1.618f;
                    lives.Add(l.kind == "embers" ? 0f : 1f);           // people live behind windows, doors and shutters
                    void Glow(string file, float w, float h, float a, int order)
                    {
                        var g = Sprite(plane.transform, $"Night ({l.name})", file, add, order, new Vector3(l.x, l.y, 0f), 0f);
                        Fit(g, new Vector2(w, h));
                        g.color = new Color(tint.r, tint.g, tint.b, 0f); g.enabled = false;
                        glows.Add(g); glowA.Add(a); glowP.Add(phase); glowG.Add(group);
                    }
                    int baseOrder = l.plane == "Plane L3" ? -58 : l.plane == "Plane L2" ? -77 : -26;
                    switch (l.kind)
                    {
                        case "shutter": Glow("glow.png", l.w * 2.0f, l.h * 1.6f, l.alpha * 0.40f, baseOrder); Glow("window.png", l.w, l.h, l.alpha * 0.22f, baseOrder); break;
                        case "embers": Glow("glow.png", l.w * 1.3f, l.h * 1.15f, l.alpha, baseOrder); break;
                        default: Glow("glow.png", l.w * 2.6f, l.h * 1.8f, l.alpha * 0.28f, baseOrder); Glow("window.png", l.w, l.h, l.alpha, baseOrder); break;
                    }
                    if (l.r > 0f && l.intensity > 0f)
                    {   // the pool reaches further and burns brighter than the json's first values (5 Dec 2026, round 2: a 1 to
                        // 1.6 m pool of a third of a light read as a smudge; a lit window lights the wall and paving around it)
                        var go = new GameObject($"Night ({l.name}, pool)"); go.transform.SetParent(plane.transform, false);
                        go.transform.localPosition = new Vector3(l.x, l.y - l.h * 0.35f, 0f);
                        var lt2 = go.AddComponent<Light2D>(); lt2.lightType = Light2D.LightType.Point; lt2.blendStyleIndex = 0;
                        float r = l.r * PoolReach;
                        lt2.pointLightOuterRadius = r; lt2.pointLightInnerRadius = r * 0.10f; lt2.color = tint; lt2.intensity = 0f; lt2.falloffIntensity = 0.62f;
                        lt2.enabled = false;
                        pools.Add(lt2); poolI.Add(l.intensity * PoolGain); poolG.Add(group);
                    }
                }
            }
            night.Glows = glows.ToArray(); night.GlowAlpha = glowA.ToArray(); night.GlowPhase = glowP.ToArray();
            night.GlowGroup = glowG.ToArray(); night.GroupLives = lives.ToArray();
            // the bridge face falls into the night (the moon is high; the arches' painted daylight valley would glow pale):
            // a fade from clear at the deck's lip (y 1.15) to deep blue at the bridge's foot, over the whole street
            var shades = new List<SpriteRenderer>(); var shadeA = new List<float>();
            var l4 = GameObject.Find("Plane L4");
            if (l4 != null)
            {
                var sh = Sprite(l4.transform, "Night (bridge face in shadow)", "shade_v.png", unlit, -24, new Vector3(39f, 0.175f, 0f), 0f);
                Fit(sh, new Vector2(84f, 2.15f));
                sh.color = new Color(0.015f, 0.024f, 0.068f, 0f); sh.enabled = false;
                shades.Add(sh); shadeA.Add(0.95f);
            }
            night.Shades = shades.ToArray(); night.ShadeAlpha = shadeA.ToArray();
            // moths at every street lantern (the canon's chalk-moths swarm the lights): five specks per flame, flown by
            // NightOfTheBasin.Flutter, children of the lantern's own parent so they stay with its plane
            var moths = new List<SpriteRenderer>(); var mothC = new List<Vector3>();
            foreach (var lf in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (lf == null || lf.name != "Lantern flame" || lf.transform.parent == null) continue;
                var c = lf.transform.parent.InverseTransformPoint(lf.transform.position);
                for (int k = 0; k < 5; k++)
                {
                    var m = Sprite(lf.transform.parent, "Night (moth)", "glow.png", add, 12, c, 0f);
                    Fit(m, new Vector2(MothSize, MothSize));
                    m.color = new Color(1f, 0.86f, 0.62f, 0f); m.enabled = false;
                    moths.Add(m); mothC.Add(c);
                }
            }
            night.Moths = moths.ToArray(); night.MothCentre = mothC.ToArray();
            night.Lanterns = Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(lf => lf != null && lf.name == "Lantern flame").OrderBy(lf => lf.transform.position.x).ToArray();
            night.MoonViewport = new Vector2(0.735f, 0.905f);
            // the town's lit windows in the High Parapet vista (art/spec/world/night_vista_windows.json, picked on the
            // painting): children of the painted vista, so they go wherever it goes and are shown only with it
            var vg = new List<SpriteRenderer>(); var va = new List<float>();
            var vistaGo = GameObject.Find("The High Parapet (painted)");
            string vj = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../art/spec/world/night_vista_windows.json"));
            if (vistaGo != null && File.Exists(vj))
            {
                var vsr = vistaGo.GetComponent<SpriteRenderer>();
                float ppm = vsr.sprite.pixelsPerUnit, hpx = vsr.sprite.rect.height;
                var wins = JsonUtility.FromJson<VistaWinsJ>(File.ReadAllText(vj));
                var spillCol = new Color(1.00f, 0.56f, 0.20f, 0f);
                var midCol   = new Color(1.00f, 0.72f, 0.30f, 0f);
                var coreCol  = new Color(1.00f, 0.90f, 0.62f, 0f);
                foreach (var wr in wins.windows)
                {
                    var c = new Vector3(wr.v[0] / ppm, (hpx - wr.v[1]) / ppm, 0f);
                    float wm = wr.v[2] / ppm, hm = wr.v[3] / ppm;
                    bool farTiny = wr.v[2] < 22f;
                    // 3 layered candlelit shells: soft warm plaster wall spill + golden amber pane + warm cream-gold heart
                    var halo = Sprite(vistaGo.transform, "Night (vista window spill)", "glow.png", add, vsr.sortingOrder + 1, c, 0f);
                    Fit(halo, new Vector2(wm * 4.2f, hm * 3.0f)); halo.color = spillCol; halo.enabled = false;
                    var pane = Sprite(vistaGo.transform, "Night (vista window)", "window.png", add, vsr.sortingOrder + 1, c, 0f);
                    Fit(pane, new Vector2(wm * 1.15f, hm * 1.15f)); pane.color = midCol; pane.enabled = false;
                    var core = Sprite(vistaGo.transform, "Night (vista window core)", "window.png", add, vsr.sortingOrder + 1, c, 0f);
                    Fit(core, new Vector2(wm * 0.74f, hm * 0.74f)); core.color = coreCol; core.enabled = false;
                    vg.Add(halo); va.Add(farTiny ? 0.22f : 0.28f);
                    vg.Add(pane); va.Add(farTiny ? 0.44f : 0.58f);
                    vg.Add(core); va.Add(farTiny ? 0.48f : 0.66f);
                }
                night.VistaPainting = vsr;
            }
            night.VistaGlows = vg.ToArray(); night.VistaGlowAlpha = va.ToArray();
            night.Pools = pools.ToArray(); night.PoolIntensity = poolI.ToArray(); night.PoolGroup = poolG.ToArray();
            string lifeNote = BuildLife(add);
            string commaNote = BuildComma(night);

            // 3. The street goes home: the boxed workers retire, the walkers and the day's birds leave
            var retire = new List<FlipbookActor>(); var retireNight = new List<SpriteRenderer>(); int withNight = 0;
            foreach (var fa in Object.FindObjectsByType<FlipbookActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string key = Workers.FirstOrDefault(k => fa.name == $"Plate {k} (flipbook)");
                if (key == null) continue;
                retire.Add(fa);
                SpriteRenderer nsr = null;
                string np = $"{Dir}/stalls/{key}.png";
                var still = fa.transform.Find("Still");
                if (File.Exists(np) && still != null && !NightShift.Contains(key))
                {
                    var ssr = still.GetComponent<SpriteRenderer>();
                    ImportStall(np, ssr.sprite);
                    var go = new GameObject("Night (empty stall)"); go.transform.SetParent(fa.transform, false);
                    go.transform.localPosition = still.localPosition; go.transform.localScale = still.localScale;
                    nsr = go.AddComponent<SpriteRenderer>(); nsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(np);
                    nsr.sharedMaterial = ssr.sharedMaterial; nsr.sortingLayerID = ssr.sortingLayerID;
                    var fsr = fa.GetComponent<SpriteRenderer>(); nsr.sortingOrder = fsr != null ? fsr.sortingOrder : ssr.sortingOrder + 1;
                    nsr.color = new Color(1f, 1f, 1f, 0f); nsr.enabled = false; withNight++;
                }
                retireNight.Add(nsr);
            }
            night.Retire = retire.ToArray(); night.RetireNight = retireNight.ToArray();
            var day = new List<GameObject>();
            foreach (var t in new[] { typeof(PorterRoutine), typeof(CutoutWalker), typeof(PigeonFlock), typeof(PerchedBird), typeof(KilnSwifts), typeof(BirdFlight), typeof(RooftopRunner) })
                foreach (var c in Object.FindObjectsByType(t, FindObjectsInactive.Include, FindObjectsSortMode.None)) day.Add(((Component)c).gameObject);
            foreach (var sd in l0.GetComponentsInChildren<SkyDrift>(true))                         // the unlit cloud wisps would glow
                if (sd.GetComponent<SpriteRenderer>() is SpriteRenderer wr && wr.sharedMaterial != null && wr.sharedMaterial.shader.name.Contains("Unlit")) day.Add(sd.gameObject);
            var glint = GameObject.Find("Potter's wheel glint"); if (glint != null) day.Add(glint);   // a sunlit glint
            // the sky-ships moor at night (5 Dec 2026, the live walk: a pale sail drifting across the night sky read as a
            // daylight cut-out left in the dark)
            foreach (var sd in Object.FindObjectsByType<SkyDrift>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (sd.name.StartsWith("Plate ship_")) day.Add(sd.gameObject);
            night.DayOnly = day.Distinct().ToArray();
            // the day's particles: what the sun lit stops, the chimneys thin
            var quiet = new List<ParticleSystem>(); var keep = new List<float>();
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string n = ps.name.ToLowerInvariant();
                float k = n.Contains("chimney smoke") ? 0.22f                // a thin night plume (round 6: at 0.4 it piled into storm clouds over the giants)
                        : n.Contains("sunlit") || n.Contains("petal") || n.Contains("sawdust") || n.Contains("sparks") || n.Contains("bokeh") ? 0f : -1f;
                if (k < 0f) continue;
                quiet.Add(ps); keep.Add(k);
            }
            night.Quiet = quiet.ToArray(); night.QuietKeep = keep.ToArray();

            string giantsNote = AddNightLoops();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"night: sky over {skyRs.Length} sky sprites ({lb.size.x:F1} x {lb.size.y:F1} m local), {glows.Count} glows, {pools.Count} pools, " +
                   $"{retire.Count} workers to retire ({withNight} with an empty night stall), {night.DayOnly.Length} day-only walkers and birds, {quiet.Count} day particles quieted, " +
                   $"{moths.Count} moths, {vg.Count / 3} vista windows; {lifeNote}; {commaNote}; giants: {giantsNote}";
        }

        [System.Serializable] class VistaWinJ { public float[] v; }
        [System.Serializable] class VistaWinsJ { public VistaWinJ[] windows; }
        [System.Serializable] class GLoopJ { public string key, file; public bool laugh; public int frames; }
        [System.Serializable] class GVideoJ { public string name; public GLoopJ[] loops; }

        /// <summary>Each giant's night loops (its packed json's loops whose key begins "night": giants.py video G1/G2,
        /// orom_titan.py pack only=, ashkar_night.py) added to the giant already in the scene. Every loop of one giant
        /// shares its box, neck, deck, aspect and relief (one json, one box), so the new loop copies those from the giant's
        /// own first loop; the giant object, its rest drawing and every other loop stay exactly as they are. Idempotent.</summary>
        public static string AddNightLoops()
        {
            var byName = new Dictionary<string, GVideoJ>();
            foreach (var f in Directory.GetFiles(ProjectSetup.Root + "/Art/HeroFrame/flipbooks", "giant_*_video.json", SearchOption.AllDirectories))
            {
                var gj = JsonUtility.FromJson<GVideoJ>(File.ReadAllText(f));
                if (gj != null && !string.IsNullOrEmpty(gj.name)) byName[gj.name] = gj;
            }
            var notes = new List<string>();
            foreach (var ga in Object.FindObjectsByType<GiantActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (ga.Loops == null || ga.Loops.Length == 0 || !byName.TryGetValue(ga.DisplayName, out var gj) || gj.loops == null) continue;
                var loops = new List<GiantActor.Loop>(ga.Loops);
                int added = 0;
                foreach (var lp in gj.loops)
                {
                    if (lp.key == null || !lp.key.StartsWith("night") || loops.Any(l => l.Key == lp.key)) continue;
                    var b = ga.Loops[0];
                    loops.Add(new GiantActor.Loop
                    {
                        Key = lp.key, Laugh = false, File = lp.file, Frames = lp.frames, Keys = new Sprite[0], Flows = new Texture2D[0],
                        FlowScale = b.FlowScale, LocalPos = b.LocalPos, NeckUV = b.NeckUV, DeckV = b.DeckV, Aspect = b.Aspect, Relief = b.Relief,
                    });
                    added++;
                }
                if (added > 0) { ga.Loops = loops.ToArray(); EditorUtility.SetDirty(ga); }
                notes.Add($"{ga.DisplayName} +{added} ({ga.Loops.Count(l => l.Key != null && l.Key.StartsWith("night"))} night of {ga.Loops.Length})");
            }
            return string.Join(", ", notes);
        }

        // ---- round 2 (5 Dec 2026): the night's small lives and the survey lantern ----------------------------------------

        // the darkest nooks of the street at ground level (world = Plane L4 local), measured on night captures (L* under 30)
        // and checked clear of any occluder in front: under the press's counter, among the rocks by the Door's steps, the
        // smith's corner, under the bread table, the scribe's, the potter's, the binder's table, under the reader's bench,
        // and among the pots at the walled-up arch
        static readonly Vector2[] CatNooks =
        {
            new Vector2(3.0f, 2.13f), new Vector2(10.8f, 2.22f), new Vector2(22.6f, 2.2f), new Vector2(28.8f, 2.15f), new Vector2(31.9f, 2.2f),
            new Vector2(38.3f, 2.2f), new Vector2(50.1f, 2.13f), new Vector2(54.3f, 2.14f), new Vector2(56.9f, 2.2f),
        };
        // the far aqueduct's deck on Plane L2 (plane-local, from the L2 plates' own alpha: the deck top rises to 6.27 m mid-span
        // and falls to 6.0 m at 21 m), each warden's lantern a few centimetres over it
        static readonly Vector2[] FlyHomes =
        {
            new Vector2(8.6f, 3.1f), new Vector2(9.5f, 3.7f), new Vector2(12.4f, 3.6f), new Vector2(13.1f, 4.5f), new Vector2(14.8f, 3.9f),
            new Vector2(15.6f, 4.8f), new Vector2(51.2f, 3.4f), new Vector2(52.0f, 4.3f), new Vector2(57.6f, 3.8f), new Vector2(58.4f, 4.6f),
            new Vector2(59.6f, 3.3f),
        };
        static readonly Vector4[] WardenRounds = { new Vector4(13.4f, 17.6f, 6.21f, 6.32f), new Vector4(18.6f, 20.9f, 6.28f, 6.02f) };

        static string BuildLife(Material add)
        {
            // the cats' eyes: two per nook, green-gold (a cat's eyeshine), children of the street's plane, over the stalls'
            // night drawings (-24/-25) and under everything the children stand in front of
            var l4 = GameObject.Find("Plane L4");
            var l2 = GameObject.Find("Plane L2");
            var go = new GameObject("Night (creatures)");
            var nc = go.AddComponent<NightCreatures>();
            var eyes = new List<SpriteRenderer>(); var nooks = new List<Vector3>();
            if (l4 != null)
                foreach (var n in CatNooks)
                {
                    var c = l4.transform.InverseTransformPoint(new Vector3(n.x, n.y, 0f)); c.z = 0f;
                    for (int k = 0; k < 2; k++)
                    {
                        var e = Sprite(l4.transform, "Night (cat eye)", "eye.png", add, -23, c, 0f);
                        Fit(e, new Vector2(0.042f, 0.042f));
                        e.color = new Color(0.80f, 1.0f, 0.46f, 0f); e.enabled = false;
                        eyes.Add(e);
                    }
                    nooks.Add(c);
                }
            nc.CatEyes = eyes.ToArray(); nc.CatNook = nooks.ToArray();
            var wardens = new List<SpriteRenderer>();
            if (l2 != null)
                foreach (var r in WardenRounds)
                {
                    var g = Sprite(l2.transform, "Night (warden's lantern)", "glow.png", add, -77, new Vector3(r.x, r.z, 0f), 0f);
                    Fit(g, new Vector2(0.075f, 0.075f));
                    g.color = new Color(1f, 0.66f, 0.30f, 0f); g.enabled = false;
                    wardens.Add(g);
                }
            nc.Wardens = wardens.ToArray(); nc.WardenRound = l2 != null ? WardenRounds : new Vector4[0];
            // fireflies in the greenery (round 3): the tree and ivy by the Door, the vines on the white wall at the Shared
            // Bridge and on the long wall at the Eastern Scar (the dye-makers' stair keeps its own, StairFireflies)
            var flies = new List<SpriteRenderer>(); var homes = new List<Vector3>();
            if (l4 != null)
                foreach (var hm in FlyHomes)
                {
                    var c = l4.transform.InverseTransformPoint(new Vector3(hm.x, hm.y, 0f)); c.z = 0f;
                    var fl = Sprite(l4.transform, "Night (firefly)", "eye.png", add, -22, c, 0f);
                    Fit(fl, new Vector2(0.05f, 0.05f));
                    fl.color = new Color(0.78f, 1.0f, 0.42f, 0f); fl.enabled = false;
                    flies.Add(fl); homes.Add(c);
                }
            nc.Flies = flies.ToArray(); nc.FlyHome = homes.ToArray();

            // the Giant Survey Lantern: a Light2D cone and its beam in the air, both turned by SurveyLantern
            var sl = new GameObject("Night (survey lantern)").AddComponent<SurveyLantern>();
            var lg = new GameObject("Night (survey lantern, light)"); lg.transform.SetParent(sl.transform, false);
            var light = lg.AddComponent<Light2D>(); light.lightType = Light2D.LightType.Point; light.blendStyleIndex = 0;
            light.pointLightOuterRadius = 17f; light.pointLightInnerRadius = 6f; light.pointLightInnerAngle = 7f; light.pointLightOuterAngle = 19f;
            light.falloffIntensity = 0.5f; light.color = new Color(1f, 0.74f, 0.42f); light.intensity = 0f; light.enabled = false;
            sl.Light = light;
            sl.Intensity = 0.75f;      // round 3: at 0.95 a near wall in the shaft read almost as daylight; a lantern, not a searchlight
            var beam = Sprite(sl.transform, "Night (survey lantern, beam)", "survey_beam.png", add, 20, Vector3.zero, 0f);
            float len = 13f, half = 7f * Mathf.Deg2Rad;
            Fit(beam, new Vector2(2f * len * Mathf.Tan(half), len));
            beam.color = new Color(1f, 0.80f, 0.52f, 0f); beam.enabled = false;
            sl.Shaft = beam;
            return $"{nooks.Count} cat nooks, {wardens.Count} wardens, {flies.Count} fireflies, the survey lantern";
        }

        /// <summary>The wash's colour (display, as stored) at 0, 0.55, 0.85 and 1 of its height, each the mean of a few rows
        /// across its width (the grain averages out): the night air of NightAir.hlsl.</summary>
        static Color[] WashStops()
        {
            var t = new Texture2D(2, 2);
            try
            {
                t.LoadImage(File.ReadAllBytes($"{Dir}/night_wash.png"));
                var px = t.GetPixels32(); int w = t.width, h = t.height;
                var stops = new Color[4]; var fs = new[] { 0f, 0.55f, 0.85f, 1f };
                for (int k = 0; k < 4; k++)
                {
                    int row = Mathf.Clamp(Mathf.RoundToInt((1f - fs[k]) * (h - 1)), 2, h - 3);   // texture rows count up from the bottom
                    double r = 0, g = 0, bl = 0; int n = 0;
                    for (int y = row - 2; y <= row + 2; y++) for (int x = 0; x < w; x++) { var c = px[y * w + x]; r += c.r; g += c.g; bl += c.b; n++; }
                    stops[k] = new Color((float)(r / n / 255.0), (float)(g / n / 255.0), (float)(bl / n / 255.0), 1f);
                }
                return stops;
            }
            finally { Object.DestroyImmediate(t); }
        }

        /// <summary>Where the painted sky is clear (round 4: stars shone through the painted clouds): the sky plane's own
        /// panels (not its drifting cloud sprites) read into a mask in the plane's coordinates, 16 px a metre, 1 where the
        /// daylight painting is blue sky, 0 where it is cloud (white or cream: no bluer than it is red), softened a little. Saved as Art/Night/star_mask.png and handed to the stars' material.</summary>
        static void BakeStarMask(SpriteRenderer[] skyRs, Transform l0, Bounds lb, Material starsMat)
        {
            const float ppm = 16f;
            int W = Mathf.CeilToInt(lb.size.x * ppm), H = Mathf.CeilToInt(lb.size.y * ppm);
            var clear = new float[W * H]; for (int i = 0; i < clear.Length; i++) clear[i] = 1f;
            var cache = new Dictionary<string, Texture2D>();
            try
            {
                foreach (var sr in skyRs.Where(r => !r.name.StartsWith("Cloud") && !r.name.StartsWith("Night (")).OrderBy(r => r.sortingOrder))
                {
                    string path = AssetDatabase.GetAssetPath(sr.sprite.texture);
                    if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
                    if (!cache.TryGetValue(path, out var tex)) { tex = new Texture2D(2, 2); tex.LoadImage(File.ReadAllBytes(path)); cache[path] = tex; }
                    var rect = sr.sprite.rect; var px = tex.GetPixels32(); int tw = tex.width, th = tex.height;
                    Vector3 bmin = l0.InverseTransformPoint(sr.bounds.min), bmax = l0.InverseTransformPoint(sr.bounds.max);
                    for (int y = 0; y < H; y++)
                    {
                        float ly = lb.min.y + (y + 0.5f) / ppm; float v = (ly - bmin.y) / Mathf.Max(1e-4f, bmax.y - bmin.y);
                        if (v < 0f || v >= 1f) continue;
                        for (int x = 0; x < W; x++)
                        {
                            float lx = lb.min.x + (x + 0.5f) / ppm; float u = (lx - bmin.x) / Mathf.Max(1e-4f, bmax.x - bmin.x);
                            if (u < 0f || u >= 1f) continue;
                            if (sr.flipX ^ (sr.transform.lossyScale.x < 0f)) u = 1f - u;     // the mirrored backstops
                            int tx = Mathf.Clamp((int)(rect.x + u * rect.width), 0, tw - 1), ty = Mathf.Clamp((int)(rect.y + v * rect.height), 0, th - 1);
                            var c = px[ty * tw + tx];
                            if (c.a < 128) continue;
                            // blue sky is bluer than it is red, even pale by the horizon; a cloud is white or cream
                            float blue = (c.b - c.r) / 255f;
                            clear[y * W + x] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.07f, blue));
                        }
                    }
                }
            }
            finally { foreach (var t in cache.Values) Object.DestroyImmediate(t); }
            // soften by a few pixels (a star near a cloud's edge thins out, never cuts off)
            var soft = new float[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float sum = 0f; int n = 0;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                {
                    int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                    sum += clear[yy * W + xx]; n++;
                }
                soft[y * W + x] = sum / n;
            }
            var mask = new Texture2D(W, H, TextureFormat.RGBA32, false, true);
            var outPx = new Color32[W * H];
            for (int i = 0; i < outPx.Length; i++) { byte b = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(soft[i])); outPx[i] = new Color32(b, b, b, 255); }
            mask.SetPixels32(outPx); mask.Apply();
            string mp = $"{Dir}/star_mask.png";
            File.WriteAllBytes(mp, mask.EncodeToPNG()); Object.DestroyImmediate(mask);
            AssetDatabase.ImportAsset(mp, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(mp) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; ti.mipmapEnabled = false; ti.alphaSource = TextureImporterAlphaSource.None;
                ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear; ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None; ti.SaveAndReimport();
            }
            starsMat.SetTexture("_StarMask", AssetDatabase.LoadAssetAtPath<Texture2D>(mp));
            starsMat.SetVector("_StarMaskRect", new Vector4(lb.min.x, lb.min.y, lb.size.x, lb.size.y));
            EditorUtility.SetDirty(starsMat);
        }

        [System.Serializable] class CommaNightJ { public int[] size_px; public float[] pivot; public float fps; public string[] a, b; }
        /// <summary>The Door of the Kiln's top step, left of the door (Plane L4 = world): where Comma sleeps at night.</summary>
        static readonly Vector2 CommaStep = new Vector2(13.12f, 2.78f);

        /// <summary>Comma by the warm kiln (round 5; the Night mandate): her own drawings, both loops, cut free of the press's
        /// stack by tools/art/comma_night.py, imported as her day drawings are (their pixels per unit, compression and
        /// platform settings), asleep on her sheet on the Door of the Kiln's top step in the Door's warm light, with her own
        /// CommaCat (she wakes and looks when a child stops beside her, as she does by day). NightOfTheBasin shows her at
        /// night and the press's Comma by day.</summary>
        static string BuildComma(NightOfTheBasin night)
        {
            var day = CommaCat.Day;
            string jp = $"{Dir}/comma/comma_night.json";
            if (day == null || day.Frames == null || day.Frames.Length == 0 || !File.Exists(jp)) return "comma: no night drawings";
            var j = JsonUtility.FromJson<CommaNightJ>(File.ReadAllText(jp));
            var like = day.Frames[day.Frames.Length / 2];
            var likeTi = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(like.texture)) as TextureImporter;
            if (likeTi == null) return "comma: no day import to copy";
            var files = j.a.Concat(j.b).Select(f => $"{Dir}/comma/{f}").ToArray();
            AssetDatabase.Refresh();
            var pivot = new Vector2(j.pivot[0], j.pivot[1]);
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var p in files)
                {
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    if (ti.textureType == TextureImporterType.Sprite && Mathf.Approximately(ti.spritePixelsPerUnit, like.pixelsPerUnit) && ti.spritePivot == pivot) continue;
                    var ts = new TextureImporterSettings(); likeTi.ReadTextureSettings(ts);
                    ts.spriteMode = (int)SpriteImportMode.Single; ts.spriteAlignment = (int)SpriteAlignment.Custom; ts.spritePivot = pivot;
                    ts.spriteMeshType = SpriteMeshType.FullRect; ts.spritePixelsPerUnit = like.pixelsPerUnit;
                    ti.SetTextureSettings(ts);
                    foreach (var plat in new[] { "WebGL", "Standalone" })
                    {
                        var ps = likeTi.GetPlatformTextureSettings(plat);
                        if (ps.overridden) { ps.name = plat; ti.SetPlatformTextureSettings(ps); }
                    }
                    ti.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            var sprites = files.Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).ToArray();
            if (sprites.Any(sp => sp == null)) return "comma: night drawings did not import";
            var l4 = GameObject.Find("Plane L4");
            if (l4 == null) return "comma: no street plane";
            var go = new GameObject("Night (Comma by the kiln door)"); go.transform.SetParent(l4.transform, false);
            go.transform.position = new Vector3(CommaStep.x, CommaStep.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            var daySr = day.GetComponent<SpriteRenderer>();
            sr.sprite = sprites[0]; sr.sharedMaterial = daySr.sharedMaterial; sr.sortingLayerID = daySr.sortingLayerID;
            // in the Door's grass: over its back tufts (6), under its front tuft (11) and the children (9, 10)
            sr.sortingOrder = 8;
            sr.color = new Color(1f, 1f, 1f, 0f); sr.enabled = false;
            var cc = go.AddComponent<CommaCat>();
            cc.NightCopy = true;
            cc.Frames = sprites; cc.LoopStarts = new[] { 0, j.a.Length }; cc.LoopLengths = new[] { j.a.Length, j.b.Length };
            cc.Fps = j.fps > 0f ? j.fps : day.Fps; cc.SleepRestFrames = day.SleepRestFrames;
            cc.NoticeRadius = day.NoticeRadius; cc.NoticeAfter = day.NoticeAfter; cc.Cooldown = day.Cooldown; cc.OwnWake = day.OwnWake;
            cc.Seed = day.Seed + 7; cc.CentreOffset = 0f;
            cc.LiveReset();
            var still = day.transform.Find("Still");
            night.CommaDay = still != null ? new[] { daySr, still.GetComponent<SpriteRenderer>() } : new[] { daySr };
            night.CommaNight = sr;
            // the Door's light spilling across its threshold: it warms her, the step and the grass she lies in (the Door's
            // own glow is a sprite drawn under the grass, so it never reached her). A night pool like the windows' (no life)
            var spill = new GameObject("Night (the Door's light on its step)"); spill.transform.SetParent(l4.transform, false);
            spill.transform.position = new Vector3(CommaStep.x + 0.15f, CommaStep.y + 0.35f, 0f);
            var sl = spill.AddComponent<Light2D>(); sl.lightType = Light2D.LightType.Point; sl.blendStyleIndex = 0;
            sl.pointLightOuterRadius = 1.0f; sl.pointLightInnerRadius = 0.12f; sl.falloffIntensity = 0.6f;
            sl.color = new Color(1f, 0.72f, 0.42f); sl.intensity = 0f; sl.enabled = false;
            night.Pools = (night.Pools ?? new Light2D[0]).Concat(new[] { sl }).ToArray();
            night.PoolIntensity = (night.PoolIntensity ?? new float[0]).Concat(new[] { 0.75f }).ToArray();
            night.PoolGroup = (night.PoolGroup ?? new int[0]).Concat(new[] { -1 }).ToArray();
            return $"Comma by the kiln door ({sprites.Length} drawings)";
        }

        static Material MoonMat()
        {
            string p = ProjectSetup.Materials + "/Night_Moon.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null) return m;
            m = new Material(Shader.Find("Ochrebound/NightMoon"));
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static Material StarsMat()
        {
            string p = ProjectSetup.Materials + "/Night_Stars.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Ochrebound/NightGlow")); AssetDatabase.CreateAsset(m, p); }
            m.SetFloat("_MoonHole", 1f); EditorUtility.SetDirty(m);
            return m;
        }

        static Material GlowMat()
        {
            string p = ProjectSetup.Materials + "/Night_Glow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null) return m;
            m = new Material(Shader.Find("Ochrebound/NightGlow"));
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static Material UnlitMat()
        {
            string p = ProjectSetup.Materials + "/Night_SkyUnlit.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static SpriteRenderer Sprite(Transform parent, string name, string file, Material mat, int order, Vector3 localPos, float z)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localPos.x, localPos.y, z);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Dir}/{file}");
            sr.sharedMaterial = mat; sr.sortingOrder = order;
            return sr;
        }

        static void Fit(SpriteRenderer sr, Vector2 size)
        {
            var s = sr.sprite.bounds.size;
            sr.transform.localScale = new Vector3(size.x / s.x, size.y / s.y, 1f);
        }

        static SpriteRenderer Tiled(Transform parent, string name, string file, Material mat, int order, Bounds lb, float z, float tileHeightShare)
        {
            var sr = Sprite(parent, name, file, mat, order, lb.center, z);
            var s = sr.sprite.bounds.size;
            float k = lb.size.y * tileHeightShare / s.y;                 // one tile spans most of the sky's height
            sr.transform.localScale = new Vector3(k, k, 1f);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(lb.size.x / k, lb.size.y / k);
            sr.transform.localPosition = new Vector3(lb.center.x, lb.center.y, z);
            return sr;
        }

        [System.Serializable] class SkyCutPlateJ { public string key, plate, renderer, atlas; public int[] plate_px, atlas_px, crops, at; }
        [System.Serializable] class SkyCutJ { public SkyCutPlateJ[] plates; }
        /// <summary>A crop's border is never sampled: the boxes handed to WorldLit sit this many pixels inside the crop
        /// (bilinear and the first mips read only the crop's own, unchanged paint there).</summary>
        const int SkyCutInset = 8;

        /// <summary>Each street plate's night paint (Art/Night/skycut, tools/art/night_sky_cut.py), imported exactly as its
        /// plate is (sRGB, mips, alpha is transparency, the same compression, BC7 on the web, never resized) and bound to the
        /// plate's renderer with its boxes in plate uv and atlas uv.</summary>
        static NightOfTheBasin.PlateNight[] PlateSkies()
        {
            string jp = $"{Dir}/skycut/skycut.json";
            if (!File.Exists(jp)) { Debug.LogWarning("[Ochrebound] night: no " + jp); return new NightOfTheBasin.PlateNight[0]; }
            var j = JsonUtility.FromJson<SkyCutJ>(File.ReadAllText(jp));
            var all = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var list = new List<NightOfTheBasin.PlateNight>();
            foreach (var pj in j.plates ?? new SkyCutPlateJ[0])
            {
                var plate = all.FirstOrDefault(r => r.name == pj.renderer && r.sprite != null && AssetDatabase.GetAssetPath(r.sprite.texture) == pj.plate);
                if (plate == null) { Debug.LogWarning($"[Ochrebound] night: no plate '{pj.renderer}' ({pj.plate})"); continue; }
                string ap = $"{Dir}/skycut/{pj.atlas}";
                AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceSynchronousImport);
                var ti = AssetImporter.GetAtPath(ap) as TextureImporter;
                var src = AssetImporter.GetAtPath(pj.plate) as TextureImporter;
                if (ti == null || src == null) continue;
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = true; ti.mipmapFilter = src.mipmapFilter; ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = src.alphaIsTransparency; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.maxTextureSize = 4096; ti.isReadable = false;
                ti.SaveAndReimport();
                WorldPainterly.WebFormat(ti);
                var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(ap);
                int n = Mathf.Min(3, (pj.crops?.Length ?? 0) / 4);
                var cuts = new Vector4[n]; var at = new Vector4[n];
                float W = pj.plate_px[0], H = pj.plate_px[1], aw = pj.atlas_px[0], ah = pj.atlas_px[1];
                for (int k = 0; k < n; k++)
                {
                    int[] c = pj.crops, a = pj.at; int o = 4 * k; const int e = SkyCutInset;
                    cuts[k] = new Vector4((c[o] + e) / W, 1f - (c[o + 3] - e) / H, (c[o + 2] - e) / W, 1f - (c[o + 1] + e) / H);
                    at[k] = new Vector4((a[o] + e) / aw, 1f - (a[o + 3] - e) / ah, (a[o + 2] - e) / aw, 1f - (a[o + 1] + e) / ah);
                }
                list.Add(new NightOfTheBasin.PlateNight { Plate = plate, Atlas = atlas, Cuts = cuts, At = at });
            }
            return list.ToArray();
        }

        static void ImportTextures()
        {
            foreach (var f in new[] { "night_wash.png", "stars_a.png", "stars_b.png", "moon.png", "streak.png", "glow.png", "shade_v.png", "window.png", "moon_face.png", "survey_beam.png", "eye.png" })
            {
                string p = $"{Dir}/{f}";
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                bool tiled = f.StartsWith("stars");
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 100f; ti.mipmapEnabled = false; ti.alphaIsTransparency = true;
                ti.wrapMode = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                var ts = new TextureImporterSettings(); ti.ReadTextureSettings(ts);
                // the survey lantern's beam turns about the lantern: its pivot is the top of the wedge
                ts.spriteMeshType = SpriteMeshType.FullRect; ts.spriteAlignment = (int)(f == "survey_beam.png" ? SpriteAlignment.TopCenter : SpriteAlignment.Center); ti.SetTextureSettings(ts);
                // the stars are single pixels of light, the moon's face is fine detail and an eye is a few pixels: block
                // compression would smear them, so they stay uncompressed
                bool exact = tiled || f == "moon_face.png" || f == "eye.png";
                ti.textureCompression = exact ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
        }

        /// <summary>The night drawing imports exactly as its base drawing does (all texture settings and the WebGL
        /// override: premultiplied cut-outs, no alpha-is-transparency fill, the same compression for TextureBudget), plus
        /// a lighting mask: R 1 (the sun term, moonlight at night, as an unmasked sprite gets) and G 0, so the children's
        /// hero rim light (blend style 3, mask G) never lights the stall behind them (5 Dec 2026: at night the rim is 1.3 and
        /// drew a pale glow round them on the reader's wall). Its pivot, mesh and pixels per unit are the base's.</summary>
        static void ImportStall(string p, Sprite like)
        {
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            var src = like != null ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(like)) as TextureImporter : null;
            if (ti == null) return;
            if (src != null)
            {
                var a = new TextureImporterSettings(); src.ReadTextureSettings(a);
                ti.SetTextureSettings(a);
                ti.spritePixelsPerUnit = src.spritePixelsPerUnit;
                foreach (var plat in new[] { "WebGL", "Standalone" })
                {
                    var ps = src.GetPlatformTextureSettings(plat);
                    var mine = ti.GetPlatformTextureSettings(plat);
                    mine.overridden = ps.overridden; mine.format = ps.format; mine.maxTextureSize = ps.maxTextureSize;
                    mine.textureCompression = ps.textureCompression; mine.compressionQuality = ps.compressionQuality; mine.crunchedCompression = ps.crunchedCompression;
                    ti.SetPlatformTextureSettings(mine);
                }
                var def = src.GetDefaultPlatformTextureSettings(); var md = ti.GetDefaultPlatformTextureSettings();
                md.format = def.format; md.maxTextureSize = def.maxTextureSize; md.textureCompression = def.textureCompression; md.crunchedCompression = def.crunchedCompression;
                ti.SetPlatformTextureSettings(md);
            }
            else { ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false; }
            ti.secondarySpriteTextures = new[] { new SecondarySpriteTexture { name = "_MaskTex", texture = NoRimMask() } };
            ti.SaveAndReimport();
        }

        static Texture2D NoRimMask()
        {
            string p = Dir + "/stalls/mask_no_rim.png";
            if (!File.Exists(p))
            {
                var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 0, 0, 255);
                t.SetPixels32(px); t.Apply();
                File.WriteAllBytes(p, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
                var mi = (TextureImporter)AssetImporter.GetAtPath(p);
                mi.textureType = TextureImporterType.Default; mi.sRGBTexture = false; mi.mipmapEnabled = false; mi.filterMode = FilterMode.Point;
                mi.textureCompression = TextureImporterCompression.Uncompressed; mi.alphaIsTransparency = false;
                mi.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
    }
}
