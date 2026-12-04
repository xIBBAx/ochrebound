using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The air's life from the two downloaded nature templates (owner, 29 Nov 2026: 2-4 CC0/MIT templates, filtered into the
    /// gouache; ArtDirection/nature/LEDGER.md, tools/art/nature_templates.py -> Resources/Nature):
    ///   * valley fog wisps drifting behind the aqueducts (Kenney smoke 01/02), on the far city's own parallax plane;
    ///   * the forge's and the oven's chimney smoke, curling (Kenney smoke 07, alpha-blended gouache that shades as well as
    ///     lights) in place of the authored additive puffs on Laptop Cool and up; Eco keeps the authored smoke exactly;
    ///   * fig leaves tumbling in three dimensions off the fig at the Door, by the dye-makers' stair and below the High
    ///     Parapet (OpenGameArt LeafA), pushed by the wind field (WindService) and shaken loose by a giant's shockwave;
    ///   * now and then a warm ember lifting from the smithy's chimney, and faint chalk dust in the air toward the Eastern
    ///     Scar (the street grows paler and drier as it nears the quarry wall).
    /// Tiers (PerformanceGovernor): Eco off; Laptop Cool lean (the smoke curls, a few leaves at the fig); Balanced standard;
    /// Painterly High lush. Particles live on scaled time: the pause holds every wisp, leaf and ember where it is.
    /// Allocation-free per frame (module values are structs; the wind is sampled once per site).
    /// </summary>
    [DefaultExecutionOrder(800)]
    public sealed class NatureFX : MonoBehaviour
    {
        public static NatureFX Instance { get; private set; }
        /// <summary>QA: live particles across every system this component drives, and the tier it was last set for.</summary>
        public static int LiveParticles { get { if (Instance == null) return 0; int n = 0; foreach (var s in Instance.all) if (s != null) n += s.particleCount; return n; } }
        public static QualityTier AppliedTier => Instance != null ? Instance.applied : QualityTier.Eco;

        sealed class SmokeOriginal
        {
            public ParticleSystem Ps; public ParticleSystemRenderer R; public Material Mat; public ParticleSystem.MinMaxGradient Color;
            public ParticleSystem.MinMaxCurve Size, Rate; public float NoiseStrength, NoiseFrequency; public int NoiseOctaves; public bool Rotation, Sheet;
        }
        sealed class LeafSite { public ParticleSystem Ps; public Vector2 At; public float Weight; }

        readonly List<ParticleSystem> all = new List<ParticleSystem>();
        readonly List<SmokeOriginal> smokes = new List<SmokeOriginal>();
        readonly List<LeafSite> leaves = new List<LeafSite>();
        ParticleSystem fog, embers, chalk;
        Material smokeMat, leafMat, fogMat, chalkMat;
        QualityTier applied = (QualityTier)(-1);
        int lastFronts; float gustUntil = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            var go = new GameObject("Ochrebound nature");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<NatureFX>();
        }

        void Awake()
        {
            Instance = this;
            var sh = Resources.Load<Shader>("Shaders/OchreNatureParticle");
            var smokeTex = Resources.Load<Texture2D>("Nature/smoke_sheet");
            var leafTex = Resources.Load<Texture2D>("Nature/leaf");
            if (sh == null || smokeTex == null || leafTex == null)
            {
                Debug.LogError("[Ochrebound] Resources/Nature or Shaders/OchreNatureParticle is missing: no fog, curling smoke or leaves");
                enabled = false; return;
            }
            smokeMat = Mat(sh, smokeTex, "Gouache smoke (live)");
            fogMat = Mat(sh, smokeTex, "Valley fog (live)");
            leafMat = Mat(sh, leafTex, "Fig leaf (live)");
            chalkMat = Mat(sh, Ink.Radial(), "Chalk dust (live)");
            BuildSmoke();
            BuildFog();
            BuildLeaves();
            BuildEmbers();
            BuildChalk();
            lastFronts = SeismicEmpowerment.Fronts;
            PerformanceGovernor.Changed += Apply;
            SettingsService.Changed += OnSettingsDomains;
            Apply();
            Debug.Log($"[Ochrebound] nature: fog {(fog != null)}, {smokes.Count} chimneys, {leaves.Count} leaf sites, embers {(embers != null)}, chalk {(chalk != null)}");
        }

        void OnDestroy()
        {
            PerformanceGovernor.Changed -= Apply;
            SettingsService.Changed -= OnSettingsDomains;
            if (fog != null) Destroy(fog.gameObject);
            foreach (var o in smokes) Restore(o);                       // the authored smoke, exactly as it was
            foreach (var m in new[] { smokeMat, fogMat, leafMat, chalkMat }) if (m != null) Destroy(m);
            if (Instance == this) Instance = null;
        }

        static Material Mat(Shader sh, Texture tex, string name) => new Material(sh) { name = name, mainTexture = tex, hideFlags = HideFlags.HideAndDontSave };

        ParticleSystem NewSystem(string name, Transform parent, Vector3 at, Material mat, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.sortingOrder = order;
            var mm = ps.main; mm.loop = true; mm.playOnAwake = false; mm.simulationSpace = ParticleSystemSimulationSpace.World; mm.useUnscaledTime = false;
            all.Add(ps);
            return ps;
        }

        static Gradient Fade(Color c, float inK, float outK)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inK), new GradientAlphaKey(1f, outK), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        // ---- the chimneys: the authored additive puffs, curled in gouache on Laptop Cool and up ----
        void BuildSmoke()
        {
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include))
            {
                string n = ps.gameObject.name;
                if (n != "Chimney smoke" && n != "Forge chimney smoke") continue;
                var r = ps.GetComponent<ParticleSystemRenderer>(); var mm = ps.main; var nz = ps.noise; var em = ps.emission;
                smokes.Add(new SmokeOriginal { Ps = ps, R = r, Mat = r.sharedMaterial, Color = mm.startColor, Size = mm.startSize, Rate = em.rateOverTime,
                                               NoiseStrength = nz.strength.constant, NoiseFrequency = nz.frequency, NoiseOctaves = nz.octaveCount,
                                               Rotation = ps.rotationOverLifetime.enabled, Sheet = ps.textureSheetAnimation.enabled });
            }
        }

        void Restore(SmokeOriginal o)
        {
            if (o.Ps == null) return;
            o.R.sharedMaterial = o.Mat;
            var mm = o.Ps.main; mm.startColor = o.Color; mm.startSize = o.Size;
            var em = o.Ps.emission; em.rateOverTime = o.Rate;
            var nz = o.Ps.noise; nz.strength = o.NoiseStrength; nz.frequency = o.NoiseFrequency; nz.octaveCount = o.NoiseOctaves;
            var ro = o.Ps.rotationOverLifetime; ro.enabled = o.Rotation;
            var ts = o.Ps.textureSheetAnimation; ts.enabled = o.Sheet;
        }

        void Curl(SmokeOriginal o, bool lush)
        {
            o.R.sharedMaterial = smokeMat;
            var mm = o.Ps.main;
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.85f, 0.8f, lush ? 0.2f : 0.16f), new Color(0.8f, 0.77f, 0.72f, lush ? 0.17f : 0.13f));
            mm.startSize = new ParticleSystem.MinMaxCurve(0.38f, 0.62f);
            var ts = o.Ps.textureSheetAnimation; ts.enabled = true; ts.mode = ParticleSystemAnimationMode.Grid; ts.numTilesX = 3; ts.numTilesY = 1;
            ts.animation = ParticleSystemAnimationType.WholeSheet; ts.frameOverTime = new ParticleSystem.MinMaxCurve(2f / 3f);   // the puff cell (07)
            var ro = o.Ps.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-35f * Mathf.Deg2Rad, 35f * Mathf.Deg2Rad);
            var nz = o.Ps.noise; nz.strength = lush ? 0.24f : 0.18f; nz.frequency = 0.32f; nz.octaveCount = lush ? 2 : 1; nz.scrollSpeed = 0.08f;
            var em = o.Ps.emission; em.rateOverTime = new ParticleSystem.MinMaxCurve(o.Rate.constant * (lush ? 1.15f : 0.85f));
        }

        // ---- valley fog behind the aqueducts, on the far city's own parallax plane ----
        void BuildFog()
        {
            Transform l2 = null;
            foreach (var pl in FindObjectsByType<ParallaxLayer>(FindObjectsInactive.Exclude))
                if (pl.name == "Plane L2") { l2 = pl.transform; break; }
            if (l2 == null) { Debug.LogWarning("[Ochrebound] nature: no 'Plane L2' in the street: no valley fog"); return; }
            int order = int.MinValue;
            bool haveBounds = false; Bounds b = default;
            foreach (var sr in l2.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.sprite == null || sr.bounds.size.x < 4f) continue;
                if (sr.sortingOrder > order) order = sr.sortingOrder;
                if (!haveBounds) { b = sr.bounds; haveBounds = true; } else b.Encapsulate(sr.bounds);
            }
            if (!haveBounds) return;
            // the lower third of the far city across ALL L2 panels: the valley floor's haze, in front of the city, behind the near planes
            fog = NewSystem("Valley fog wisps", l2, new Vector3(b.center.x, b.min.y + b.size.y * 0.2f, 0f), fogMat, order + 1);
            var mm = fog.main; mm.simulationSpace = ParticleSystemSimulationSpace.Local; mm.prewarm = true;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(28f, 40f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(3f, 6f);
            mm.startColor = new Color(0.94f, 0.95f, 0.97f, 0.08f); mm.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f); mm.maxParticles = 48;
            var sh = fog.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(b.size.x, b.size.y * 0.28f, 0.1f);
            var v = fog.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local;
            v.x = new ParticleSystem.MinMaxCurve(0.06f, 0.13f); v.y = new ParticleSystem.MinMaxCurve(-0.01f, 0.02f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var ro = fog.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-3f * Mathf.Deg2Rad, 3f * Mathf.Deg2Rad);
            var ts = fog.textureSheetAnimation; ts.enabled = true; ts.numTilesX = 3; ts.numTilesY = 1; ts.animation = ParticleSystemAnimationType.WholeSheet;
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 1.9f / 3f);                  // a wisp cell (01 or 02) per particle
            var col = fog.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.25f, 0.7f);
        }

        // ---- fig leaves ----
        void BuildLeaves()
        {
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            float ground = float.NaN;
            foreach (var gs in FindObjectsByType<GroundShadow>(FindObjectsInactive.Exclude)) { ground = gs.transform.position.y; break; }
            // Door fig canopy (x ~ 13.8 m, above The Door of the Kiln), not Panel 4's stair fig crown
            float doorX = 13.8f;
            foreach (var p in PlaceLedger.Places) if (p.Id == "door") { doorX = (p.From + p.To) * 0.5f; break; }
            float baseG = float.IsNaN(ground) ? 1.5f : ground;
            AddLeaves("Leaves off the fig", new Vector3(doorX, baseG + 3.4f, 0f), new Vector2(2.4f, 0.7f), quad, 1f);
            if (!float.IsNaN(ground))
            {
                foreach (var p in PlaceLedger.Places)
                    if (p.Id == "steps") AddLeaves("Leaves by the dye-makers' stair", new Vector3((p.From + p.To) * 0.5f, ground + 2.6f, 0f), new Vector2(2.4f, 0.6f), quad, 0.6f);
            }
            var vista = FindAnyObjectByType<VistaOverlookZone>();
            if (vista != null) AddLeaves("Leaves below the parapet", new Vector3(vista.RefCameraX, 5.9f, 0f), new Vector2(4.2f, 0.6f), quad, 0.7f);
        }

        void AddLeaves(string name, Vector3 at, Vector2 box, Mesh quad, float weight)
        {
            var ps = NewSystem(name, null, at, leafMat, 8);             // over the paving and its shadows, behind the children
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (quad != null) { r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = quad; r.alignment = ParticleSystemRenderSpace.World; }
            var mm = ps.main; mm.prewarm = false; mm.startLifetime = new ParticleSystem.MinMaxCurve(7f, 10f); mm.startSpeed = 0f;
            mm.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.17f); mm.maxParticles = 30; mm.gravityModifier = 0.025f;
            mm.startRotation3D = true;
            mm.startRotationX = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI); mm.startRotationY = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI); mm.startRotationZ = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 0.92f, 1f), new Color(0.86f, 0.8f, 0.62f, 1f));   // olive to sere
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(box.x, box.y, 0.1f);
            var ro = ps.rotationOverLifetime; ro.enabled = true; ro.separateAxes = true;          // the three-dimensional tumble
            ro.x = new ParticleSystem.MinMaxCurve(-3.2f, 3.2f); ro.y = new ParticleSystem.MinMaxCurve(-2.4f, 2.4f); ro.z = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0.1f, 0.3f); v.y = new ParticleSystem.MinMaxCurve(-0.22f, -0.1f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var nz = ps.noise; nz.enabled = true; nz.strength = 0.35f; nz.frequency = 0.45f; nz.scrollSpeed = 0.2f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.08f, 0.82f);
            leaves.Add(new LeafSite { Ps = ps, At = at, Weight = weight });
        }

        // ---- the smithy's embers and the eastern chalk ----
        void BuildEmbers()
        {
            SmokeOriginal forge = null;
            foreach (var s in smokes) if (s.Ps.gameObject.name == "Forge chimney smoke") forge = s;
            if (forge == null || forge.Mat == null) return;
            embers = NewSystem("Forge embers", null, forge.Ps.transform.position + new Vector3(0f, 0.05f, 0f), forge.Mat, forge.R.sortingOrder + 1);
            var mm = embers.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 4f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.034f);
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.66f, 0.32f, 0.9f), new Color(1f, 0.52f, 0.22f, 0.8f)); mm.maxParticles = 20;
            var sh = embers.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.08f;
            var v = embers.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0.02f, 0.12f); v.y = new ParticleSystem.MinMaxCurve(0.35f, 0.65f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var nz = embers.noise; nz.enabled = true; nz.strength = 0.3f; nz.frequency = 0.8f;
            var col = embers.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.05f, 0.5f);
        }

        void BuildChalk()
        {
            float ground = float.NaN;
            foreach (var gs in FindObjectsByType<GroundShadow>(FindObjectsInactive.Exclude)) { ground = gs.transform.position.y; break; }
            float x0 = float.NaN, x1 = float.NaN;
            foreach (var p in PlaceLedger.Places) { if (p.Id == "scar") x0 = p.From; if (p.Id == "walled") x1 = p.To; }
            if (float.IsNaN(ground) || float.IsNaN(x0) || float.IsNaN(x1)) return;
            chalk = NewSystem("Chalk dust toward the Scar", null, new Vector3((x0 + x1) * 0.5f, ground + 1.6f, 0f), chalkMat, 8);
            var mm = chalk.main; mm.prewarm = true; mm.startLifetime = new ParticleSystem.MinMaxCurve(8f, 13f); mm.startSpeed = 0f;
            mm.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.032f); mm.startColor = new Color(0.94f, 0.92f, 0.86f, 0.55f); mm.maxParticles = 60;
            var sh = chalk.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(x1 - x0, 3f, 0.1f);
            var v = chalk.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.04f); v.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var nz = chalk.noise; nz.enabled = true; nz.strength = 0.08f; nz.frequency = 0.3f;
            var col = chalk.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.2f, 0.75f);
        }

        int appliedMotion = -99;
        bool appliedReduced;

        // ---- tiers + World Life option ----
        /// <summary>Settings changed: acts only when its own domains did (the tier and motion density; Reduced Motion).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.Graphics | Ochrebound.Core.Settings.SettingsDomain.Accessibility)) != 0) Apply(); }

        void Apply()
        {
            var tier = PerformanceGovernor.ActiveTier;
            var cur = SettingsService.Current;
            int motion = cur != null ? cur.Motion : -1;
            bool reduced = cur != null && cur.ReducedMotion;
            if (tier == applied && motion == appliedMotion && reduced == appliedReduced) return;
            applied = tier; appliedMotion = motion; appliedReduced = reduced;
            float lifeScale = motion == 0 ? 0.45f : motion == 1 ? 0.78f : 1f;
            if (reduced) lifeScale *= 0.55f;
            bool cool = tier == QualityTier.LaptopCool, lush = tier == QualityTier.PainterlyHigh, on = tier >= QualityTier.Balanced;
            foreach (var s in smokes) { if (tier == QualityTier.Eco) Restore(s); else Curl(s, lush); }
            Set(fog, on, (lush ? 1.15f : 0.7f) * lifeScale, lush ? 48 : 30);
            for (int i = 0; i < leaves.Count; i++)
            {
                var L = leaves[i];
                bool siteOn = on || (cool && i == 0);                       // Laptop Cool: the fig at the Door only
                Set(L.Ps, siteOn, L.Weight * (lush ? 0.8f : on ? 0.45f : 0.18f) * lifeScale, lush ? 30 : 18);
            }
            Set(embers, on, (lush ? 1.0f : 0.55f) * lifeScale, 20);
            Set(chalk, on, (lush ? 4f : 2.5f) * lifeScale, lush ? 60 : 36);
        }

        static void Set(ParticleSystem ps, bool on, float rate, int max)
        {
            if (ps == null) return;
            var em = ps.emission; em.rateOverTime = rate;
            var mm = ps.main; mm.maxParticles = max;
            if (on && !ps.isPlaying) ps.Play(true);
            else if (!on && (ps.isPlaying || ps.particleCount > 0)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void LateUpdate()
        {
            if (Time.timeScale == 0f) return;                                 // the pause: the air holds still
            // a giant's shockwave shakes leaves loose and the air gusts for a moment
            int fronts = SeismicEmpowerment.Fronts;
            if (fronts != lastFronts)
            {
                lastFronts = fronts; gustUntil = Time.time + 1.6f;
                foreach (var L in leaves) if (L.Ps.isPlaying) L.Ps.Emit(Mathf.RoundToInt(5f * L.Weight) + 1);
            }
            float gust = Time.time < gustUntil ? 1f + 2.2f * Mathf.Sin((gustUntil - Time.time) / 1.6f * Mathf.PI) : 1f;
            var gwf = GlobalWindField.Instance;
            foreach (var L in leaves)
            {
                if (!L.Ps.isPlaying) continue;
                Vector2 w = gwf != null ? GlobalWindField.AirAt(L.At) : WindService.At(L.At);
                var v = L.Ps.velocityOverLifetime;
                v.x = new ParticleSystem.MinMaxCurve((0.08f + w.x * 0.35f) * gust, (0.3f + w.x * 0.6f) * gust);
            }
        }
    }
}
