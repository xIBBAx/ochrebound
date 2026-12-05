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
            night.StarsSteady = Tiled(lt, "Night (stars, steady)", "stars_a.png", add, -96, lb, z, 0.85f);
            night.StarsBreath = Tiled(lt, "Night (stars, breathing)", "stars_b.png", add, -95, lb, z, 0.85f);
            // the moon high on the right of the street's sky, where it rims the town from the right (SceneLighting Night key)
            night.Moon = Sprite(lt, "Night (moon)", "moon.png", add, -94, new Vector3(lb.min.x + lb.size.x * 0.62f, lb.max.y - lb.size.y * 0.22f, z), z);
            night.Moon.transform.localScale = Vector3.one * Mathf.Max(0.05f, lb.size.y * 0.30f / Mathf.Max(0.01f, night.Moon.sprite.bounds.size.y));
            night.Streak = Sprite(lt, "Night (shooting star)", "streak.png", add, -94, lb.center, z);
            night.Streak.transform.localScale = Vector3.one * (1.6f / Mathf.Max(0.01f, night.Streak.sprite.bounds.size.x));   // a 1.6 m tail
            foreach (var sr in new[] { night.Wash, night.StarsSteady, night.StarsBreath, night.Moon, night.Streak }) { var c = sr.color; c.a = 0f; sr.color = c; sr.enabled = false; }

            // 2. The town's warm lights (authored per plane in night_lights.json): a lit pane and its spill on the wall flicker
            // together (one phase per light); a closed shutter only seeps; a banked oven glows low and red
            var glows = new List<SpriteRenderer>(); var glowA = new List<float>(); var glowP = new List<float>();
            var pools = new List<Light2D>(); var poolI = new List<float>();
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
                    float phase = li++ * 1.618f;
                    void Glow(string file, float w, float h, float a, int order)
                    {
                        var g = Sprite(plane.transform, $"Night ({l.name})", file, add, order, new Vector3(l.x, l.y, 0f), 0f);
                        Fit(g, new Vector2(w, h));
                        g.color = new Color(tint.r, tint.g, tint.b, 0f); g.enabled = false;
                        glows.Add(g); glowA.Add(a); glowP.Add(phase);
                    }
                    switch (l.kind)
                    {
                        case "shutter": Glow("glow.png", l.w * 2.0f, l.h * 1.6f, l.alpha * 0.40f, -26); Glow("window.png", l.w, l.h, l.alpha * 0.22f, -26); break;
                        case "embers": Glow("glow.png", l.w * 1.3f, l.h * 1.15f, l.alpha, -26); break;
                        default: Glow("glow.png", l.w * 2.6f, l.h * 1.8f, l.alpha * 0.28f, -26); Glow("window.png", l.w, l.h, l.alpha, -26); break;
                    }
                    if (l.r > 0f && l.intensity > 0f)
                    {
                        var go = new GameObject($"Night ({l.name}, pool)"); go.transform.SetParent(plane.transform, false);
                        go.transform.localPosition = new Vector3(l.x, l.y - l.h * 0.35f, 0f);
                        var lt2 = go.AddComponent<Light2D>(); lt2.lightType = Light2D.LightType.Point; lt2.blendStyleIndex = 0;
                        lt2.pointLightOuterRadius = l.r; lt2.pointLightInnerRadius = l.r * 0.12f; lt2.color = tint; lt2.intensity = 0f; lt2.falloffIntensity = 0.7f;
                        lt2.enabled = false;
                        pools.Add(lt2); poolI.Add(l.intensity);
                    }
                }
            }
            night.Glows = glows.ToArray(); night.GlowAlpha = glowA.ToArray(); night.GlowPhase = glowP.ToArray();
            // the bridge face falls into the night (the moon is high; the arches' painted daylight valley would glow pale):
            // a fade from clear at the deck's lip (y 1.15) to deep blue at the bridge's foot, over the whole street
            var shades = new List<SpriteRenderer>(); var shadeA = new List<float>();
            var l4 = GameObject.Find("Plane L4");
            if (l4 != null)
            {
                var sh = Sprite(l4.transform, "Night (bridge face in shadow)", "shade_v.png", unlit, -24, new Vector3(39f, 0.175f, 0f), 0f);
                Fit(sh, new Vector2(84f, 2.15f));
                sh.color = new Color(0.03f, 0.04f, 0.09f, 0f); sh.enabled = false;
                shades.Add(sh); shadeA.Add(0.92f);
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
                    Fit(m, new Vector2(0.05f, 0.05f));
                    m.color = new Color(1f, 0.86f, 0.62f, 0f); m.enabled = false;
                    moths.Add(m); mothC.Add(c);
                }
            }
            night.Moths = moths.ToArray(); night.MothCentre = mothC.ToArray();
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
                var amber = new Color(1f, 0.58f, 0.24f, 0f);
                foreach (var wr in wins.windows)
                {
                    var c = new Vector3(wr.v[0] / ppm, (hpx - wr.v[1]) / ppm, 0f);
                    var halo = Sprite(vistaGo.transform, "Night (vista window glow)", "glow.png", add, vsr.sortingOrder + 1, c, 0f);
                    Fit(halo, new Vector2(wr.v[2] / ppm * 3.2f, wr.v[3] / ppm * 2.2f)); halo.color = amber; halo.enabled = false;
                    var pane = Sprite(vistaGo.transform, "Night (vista window)", "window.png", add, vsr.sortingOrder + 1, c, 0f);
                    Fit(pane, new Vector2(wr.v[2] / ppm, wr.v[3] / ppm)); pane.color = amber; pane.enabled = false;
                    vg.Add(halo); va.Add(0.30f); vg.Add(pane); va.Add(0.55f);
                }
                night.VistaPainting = vsr;
            }
            night.VistaGlows = vg.ToArray(); night.VistaGlowAlpha = va.ToArray();
            night.Pools = pools.ToArray(); night.PoolIntensity = poolI.ToArray();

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
                if (File.Exists(np) && still != null)
                {
                    var ssr = still.GetComponent<SpriteRenderer>();
                    ImportStall(np, ssr.sprite);
                    var go = new GameObject("Night (empty stall)"); go.transform.SetParent(fa.transform, false);
                    go.transform.localPosition = still.localPosition; go.transform.localScale = still.localScale;
                    nsr = go.AddComponent<SpriteRenderer>(); nsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(np);
                    nsr.sharedMaterial = ssr.sharedMaterial; nsr.sortingLayerID = ssr.sortingLayerID;
                    var fsr = fa.GetComponent<SpriteRenderer>(); nsr.sortingOrder = fsr != null ? fsr.sortingOrder + 1 : ssr.sortingOrder + 2;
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
                float k = n.Contains("chimney smoke") ? 0.4f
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
                   $"{moths.Count} moths, {vg.Count / 2} vista windows; giants: {giantsNote}";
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

        static void ImportTextures()
        {
            foreach (var f in new[] { "night_wash.png", "stars_a.png", "stars_b.png", "moon.png", "streak.png", "glow.png", "shade_v.png", "window.png" })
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
                ts.spriteMeshType = SpriteMeshType.FullRect; ts.spriteAlignment = (int)SpriteAlignment.Center; ti.SetTextureSettings(ts);
                // the stars are single pixels of light: block compression would smear them, so they stay uncompressed
                ti.textureCompression = tiled ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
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
