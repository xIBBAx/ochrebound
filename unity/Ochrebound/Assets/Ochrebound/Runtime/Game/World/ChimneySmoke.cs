using Ochrebound.Core.Performance;
using Ochrebound.Game.Performance;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Smoke from a working chimney (owner, 29 Nov 2026: "real smoke should come from the chimneys in this city, wherever the
    /// chimneys work; absolute perfect"): the terrace house's hearth, the smithy's forge and the kiln-bakery's two brick
    /// stacks in Old Kiln Square. One plume per chimney mouth, built the way wood smoke behaves:
    ///   * it leaves the mouth a warm grey breath and pales into the air as it cools and thins;
    ///   * it rises fast while hot and slows as it cools (buoyancy decays), widening the whole way (each billow grows
    ///     several times over its life);
    ///   * it curls (turbulence that grows with height) and leans with the street's own wind (WindService), so every plume
    ///     in the city bends the same way at the same moment, harder in a gust;
    ///   * it is alpha-blended gouache, not light: it shades what is behind it as much as it brightens it.
    /// The billows are Resources/Nature/smoke_billows.png (tools/art/smoke_puffs.py: eight self-shadowed billows lit from
    /// the afternoon sun's side). Simulated in the host plane's own space, so a plume on the mid-town plane keeps to its
    /// chimney as the plane drifts by in parallax. Scaled time: the pause holds every billow where it is.
    /// Tiers: always on (it is the city's life, not an extra); Eco thins it, Painterly High fills it out.
    /// 1 Dec 2026 (the live audit, 1:1 stills at the kiln): the first curves never showed smoke AT a mouth - each billow faded
    /// in over its first half-second while it was a few pixels across - and higher up the small billows, tinted to half
    /// grey, read as dark flecks against the sky (the bakery's "soot blots"). Now a billow is born at the mouth's own width,
    /// visible within its first sixth of a second, and they overlap into one column (more of them, larger), pale from warm
    /// grey to the sky's air; the drawings are broad gouache billows (tools/art/smoke_puffs.py wisp). Look-checked offline
    /// (tools/qa/plume_sim.py) before the build.
    /// </summary>
    [DefaultExecutionOrder(810)]
    public sealed class ChimneySmoke : MonoBehaviour
    {
        [Tooltip("The chimney mouth the smoke leaves from (m, in the host plane): width and depth of the emission box")]
        public Vector2 Mouth = new Vector2(0.3f, 0.06f);
        [Tooltip("How much this hearth breathes (a kiln more than a house fire)")]
        public float Strength = 1f;
        [Tooltip("Billow size at the mouth (m)")]
        public float Size = 0.36f;
        public int Order = -28;

        static Material shared;
        ParticleSystem ps;
        QualityTier applied = (QualityTier)(-1);
        float gustUntil = -1f; int lastFronts;

        /// <summary>QA: live billows over every plume.</summary>
        public static int LiveParticles
        {
            get { int n = 0; foreach (var s in FindObjectsByType<ChimneySmoke>(FindObjectsInactive.Exclude)) if (s.ps != null) n += s.ps.particleCount; return n; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { shared = null; }

        void Awake()
        {
            if (shared == null)
            {
                var sh = Resources.Load<Shader>("Shaders/OchreNatureParticle");
                var tex = Resources.Load<Texture2D>("Nature/smoke_billows");
                if (sh == null || tex == null) { Debug.LogError("[Ochrebound] chimney smoke: Shaders/OchreNatureParticle or Nature/smoke_billows is missing"); enabled = false; return; }
                shared = new Material(sh) { name = "Chimney smoke (live)", mainTexture = tex, hideFlags = HideFlags.HideAndDontSave };
            }
            ps = GetComponent<ParticleSystem>();
            if (ps == null) ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = shared; r.sortingOrder = Order; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.YoungestInFront;          // the dense breath at the mouth over the paler air above
            r.maxParticleSize = 4f;

            var mm = ps.main;
            mm.loop = true; mm.playOnAwake = false; mm.prewarm = true; mm.duration = 10f;
            mm.simulationSpace = ParticleSystemSimulationSpace.Local; mm.scalingMode = ParticleSystemScalingMode.Hierarchy;
            mm.useUnscaledTime = false; mm.startSpeed = 0f; mm.gravityModifier = 0f;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(6f, 8.5f);
            mm.startSize = new ParticleSystem.MinMaxCurve(Size * 1.05f, Size * 1.37f);
            mm.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
            float a = Mathf.Clamp01(0.92f + 0.16f * (Strength - 1f));
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, a), new Color(0.96f, 0.955f, 0.95f, a * 0.86f));
            mm.maxParticles = 150;

            var shp = ps.shape; shp.enabled = true; shp.shapeType = ParticleSystemShapeType.Box; shp.scale = new Vector3(Mouth.x, Mouth.y, 0.01f);

            // hot and quick at the mouth, slowing as it cools; a little lateral spread of its own
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local;
            var up0 = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.3f, 0.56f), new Keyframe(1f, 0.28f));
            var up1 = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.3f, 0.64f), new Keyframe(1f, 0.36f));
            v.y = new ParticleSystem.MinMaxCurve(0.42f * Strength, up0, up1);
            // Unity wants all three axes in the same mode (two curves here): the spread and the depth as flat curves
            v.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, -0.03f), AnimationCurve.Constant(0f, 1f, 0.05f));
            v.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 0f), AnimationCurve.Constant(0f, 1f, 0f));

            // the wind's lean (set every frame from WindService)
            var f = ps.forceOverLifetime; f.enabled = true; f.space = ParticleSystemSimulationSpace.Local;   // scaled with a far plume
            f.x = new ParticleSystem.MinMaxCurve(0.04f, 0.09f); f.y = new ParticleSystem.MinMaxCurve(0f, 0f); f.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            // it curls more the higher (and older) it gets
            var nz = ps.noise; nz.enabled = true; nz.separateAxes = false; nz.frequency = 0.36f; nz.scrollSpeed = 0.12f;
            nz.strength = new ParticleSystem.MinMaxCurve(0.3f, new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.4f, 0.75f), new Keyframe(1f, 1f)));
            nz.octaveCount = 2; nz.quality = ParticleSystemNoiseQuality.Medium; nz.damping = true;

            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.12f, 1.1f), new Keyframe(0.5f, 2.6f), new Keyframe(1f, 4f)));

            var ro = ps.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

            // warm grey breath at the mouth, pale air above; seen the moment it leaves the stack, thinning away to nothing
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.78f, 0.76f, 0.75f), 0f), new GradientColorKey(new Color(0.87f, 0.86f, 0.85f), 0.12f),
                              new GradientColorKey(new Color(0.96f, 0.955f, 0.95f), 0.4f), new GradientColorKey(new Color(1f, 1f, 1f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.62f, 0.015f), new GradientAlphaKey(0.5f, 0.15f),
                              new GradientAlphaKey(0.26f, 0.45f), new GradientAlphaKey(0.1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            // one of the eight billows per particle, kept for its life
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.mode = ParticleSystemAnimationMode.Grid; ts.numTilesX = 4; ts.numTilesY = 2;
            ts.animation = ParticleSystemAnimationType.WholeSheet;
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 7.99f / 8f);   // a random constant: one cell for its whole life

            lastFronts = SeismicEmpowerment.Fronts;
            PerformanceGovernor.Changed += Apply;
            Apply();
            ps.Play(true);
        }

        void OnDestroy() { PerformanceGovernor.Changed -= Apply; }

        void Apply()
        {
            if (ps == null) return;
            var tier = PerformanceGovernor.ActiveTier;
            if (tier == applied) return;
            applied = tier;
            float k = tier == QualityTier.Eco ? 0.55f : tier == QualityTier.LaptopCool ? 0.8f : tier == QualityTier.PainterlyHigh ? 1.15f : 1f;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 10.4f * Strength * k;
            var mm = ps.main; mm.maxParticles = Mathf.RoundToInt(120 * Strength * k) + 12;
            if (baseLife < 0f) baseLife = mm.startLifetimeMultiplier;
            baseMax = mm.maxParticles; appliedLife = -1f;                        // the plume's hour is applied again on the next frame
            var nz = ps.noise; nz.octaveCount = tier >= QualityTier.Balanced ? 2 : 1;
        }

        void LateUpdate()
        {
            if (ps == null || Time.timeScale == 0f) return;                      // the pause: the air holds still
            // a giant's shockwave: the plumes are torn sideways for a moment
            int fronts = SeismicEmpowerment.Fronts;
            if (fronts != lastFronts) { lastFronts = fronts; gustUntil = Time.time + 1.6f; }
            float gust = Time.time < gustUntil ? 1f + 1.8f * Mathf.Sin((gustUntil - Time.time) / 1.6f * Mathf.PI) : 1f;
            Vector2 w = WindService.At(transform.position);
            float lean = (0.05f + 0.16f * w.x) * gust;
            var f = ps.forceOverLifetime;
            f.x = new ParticleSystem.MinMaxCurve(lean * 0.7f, lean * 1.3f);
            // the town's day in the plume (8 Dec 2026): the ovens are fired at first light and the supper fires at dusk, so
            // the smoke rises fuller and taller then; the night's own thinning (NightOfTheBasin, the emission) is untouched,
            // this only lengthens how long the smoke lives, eased like the light
            var st = Ochrebound.Game.SettingsService.Current;
            int hour = st != null ? st.SunHour : Ochrebound.Core.Settings.GameSettings.SunAfternoon;
            float want = hour == Ochrebound.Core.Settings.GameSettings.SunMorning ? 1.3f : hour == Ochrebound.Core.Settings.GameSettings.SunDusk ? 1.12f : 1f;
            hourLife += (want - hourLife) * (1f - Mathf.Exp(-Time.deltaTime * 0.8f));
            if (Mathf.Abs(hourLife - appliedLife) > 0.004f)
            {
                appliedLife = hourLife;
                var mm = ps.main; mm.startLifetimeMultiplier = baseLife * hourLife;
                int cap = Mathf.RoundToInt(baseMax * hourLife) + 4;
                if (mm.maxParticles < cap) mm.maxParticles = cap;
            }
        }
        float hourLife = 1f, appliedLife = 1f, baseLife = -1f; int baseMax;
    }
}
