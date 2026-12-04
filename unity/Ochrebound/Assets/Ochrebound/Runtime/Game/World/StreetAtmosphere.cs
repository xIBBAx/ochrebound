using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Grounded 2.5D atmosphere & physical micro-phenomena for the Old Quarter (Dec 2026):
    ///   1. (Retired 2 Dec 2026: the three half-transparent "foreground bokeh" cut-outs, fig bough, coping ivy and ochre
    ///      eave, drawn at 50-58 % alpha at the frame's top and bottom edges. A near object is never see-through, so
    ///      they read as ghosts over the street and the bridge. Owner: "nothing should feel unnecessary added or not
    ///      natural at all".)
    ///   2. One Living Distant Background Plate (cap = 1): a delicate Kharuvethal aqueduct valley mist ribbon behind
    ///      Old Kiln Square (sortingOrder -74, Factor 0.72), synced to LiveClock.Time (freezes cleanly on Pause, static
    ///      painted mist fallback on Eco tier / Reduced Motion), passed through CinemaPrint grain.
    ///   3. Wet Flagstone / Basin Puddle beside Old Kiln Square's well (x 33.90 m): mirrors the active Hour of the Quarter
    ///      sky tint and ripples on LiveClock when Ishia or Kai step across it.
    /// Zero extra external assets, zero extra RenderTextures, auto-hidden on the High Parapet (VistaOverlookZone.OnParapet).
    /// </summary>
    [DefaultExecutionOrder(125)]
    public sealed class StreetAtmosphere : MonoBehaviour
    {
        public static StreetAtmosphere Instance { get; private set; }

        // Wet flagstone puddle on the sunlit cobbles right beside Old Kiln Square's well (matches FootstepSurfaceFX Damp zone)
        public static readonly Vector2 PuddlePos = new Vector2(33.10f, 1.97f);
        public const float PuddleWidth = 2.45f, PuddleHeight = 0.34f;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int MotionId = Shader.PropertyToID("_Motion");
        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int Ripple0Id = Shader.PropertyToID("_OchrePuddleRipple0");
        static readonly int Ripple1Id = Shader.PropertyToID("_OchrePuddleRipple1");

        struct Ripple { public float U, V, StartTime, Strength; }
        readonly Ripple[] ripples = new Ripple[2];
        int nextRipple;

        Material puddleMat, mistMat, canyonMat;
        Mesh puddleMesh, mistMesh, canyonMesh;
        MeshRenderer puddleMr, mistMr, canyonMr;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>(18);
        GameObject mistRoot, canyonRoot;
        bool canyonAllowed = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null) return;
            var go = new GameObject("Street atmosphere");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<StreetAtmosphere>();
        }

        void Awake()
        {
            Instance = this;
            ripples[0].StartTime = ripples[1].StartTime = -999f;
            var shader = Resources.Load<Shader>("Shaders/OchreMicroFX");
            if (shader != null)
            {
                BuildPuddle(shader);
                BuildAqueductMist(shader);
                BuildCanyonMist(shader);
            }
            else Debug.LogWarning("[Ochrebound] Resources/Shaders/OchreMicroFX is missing: puddle and aqueduct mist skipped");
        }

        void OnEnable()
        {
            FootstepSurfaceFX.Planted += OnFootPlanted;
            PerformanceGovernor.Changed += ApplyTier;
            SettingsService.Changed += OnSettingsDomains;
            ApplyTier();
        }

        void OnDisable()
        {
            FootstepSurfaceFX.Planted -= OnFootPlanted;
            PerformanceGovernor.Changed -= ApplyTier;
            SettingsService.Changed -= OnSettingsDomains;
        }

        void OnDestroy()
        {
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
            if (Instance == this) Instance = null;
        }

        Mesh MakeQuad(string name, float w, float h)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            float hw = w * 0.5f, hh = h * 0.5f;
            m.vertices = new[] { new Vector3(-hw, -hh), new Vector3(hw, -hh), new Vector3(hw, hh), new Vector3(-hw, hh) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            owned.Add(m);
            return m;
        }

        void BuildPuddle(Shader shader)
        {
            var street = GameObject.Find("Plane L4");
            var go = new GameObject("Well flagstone puddle");
            go.transform.SetParent(street != null ? street.transform : transform, true);
            go.transform.position = new Vector3(PuddlePos.x, PuddlePos.y, 0f);
            puddleMesh = MakeQuad("Well puddle quad", PuddleWidth, PuddleHeight);
            go.AddComponent<MeshFilter>().sharedMesh = puddleMesh;
            puddleMat = new Material(shader) { name = "Well puddle (live)", hideFlags = HideFlags.HideAndDontSave };
            owned.Add(puddleMat);
            puddleMat.SetFloat(AlphaId, 0.86f);
            puddleMat.SetFloat(MotionId, 1f);
            puddleMat.SetFloat(ModeId, 0f);
            puddleMr = go.AddComponent<MeshRenderer>();
            puddleMr.sharedMaterial = puddleMat;
            var refSr = street != null ? street.GetComponentInChildren<SpriteRenderer>() : null;
            if (refSr != null) puddleMr.sortingLayerID = refSr.sortingLayerID;
            puddleMr.sortingOrder = 8;      // cleanly over paving & shadows (7), under Ishia & Kai's boots (9, 10)
            puddleMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            puddleMr.receiveShadows = false;
        }

        void BuildAqueductMist(Shader shader)
        {
            // Distant living basin valley mist along the Kharuvethal horizon (Factor 0.82, synced to refCam (7.614, 3.807)
            // so VistaOverlookZone cranes it smoothly and it remains alive on the High Parapet overlooking the whole basin).
            mistRoot = new GameObject("Aqueduct valley mist (L1.5)");
            mistRoot.transform.SetParent(transform, false);
            var pl = mistRoot.AddComponent<ParallaxLayer>();
            pl.Factor = 0.82f;
            pl.VerticalFactor = 0.82f;
            pl.Scale = 1f;
            pl.Offset = -new Vector2(7.614f, 3.807f) * 0.82f;

            var quad = new GameObject("Valley mist ribbon");
            quad.transform.SetParent(mistRoot.transform, false);
            // Spans full visible local x [-1.6..25.3] across all 64 m of the street + the High Parapet basin view
            quad.transform.localPosition = new Vector3(12.2f, 4.15f, 0f);
            mistMesh = MakeQuad("Aqueduct mist quad", 34f, 2.75f);
            quad.AddComponent<MeshFilter>().sharedMesh = mistMesh;
            mistMat = new Material(shader) { name = "Aqueduct mist (live)", hideFlags = HideFlags.HideAndDontSave };
            owned.Add(mistMat);
            mistMat.SetColor(TintId, new Color(0.96f, 0.90f, 0.81f, 1f));
            mistMat.SetFloat(AlphaId, 0.23f);   // the street value it was held at each frame
            mistMat.SetFloat(MotionId, 1f);
            mistMat.SetFloat(ModeId, 1f);

            mistMr = quad.AddComponent<MeshRenderer>();
            mistMr.sharedMaterial = mistMat;
            mistMr.sortingOrder = -74;     // behind mid-town L3 (-60), softly veiling the lower basin below the aqueduct
            mistMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mistMr.receiveShadows = false;
        }

        void BuildCanyonMist(Shader shader)
        {
            // Subtle sunlit gorge updraft mist drifting far below the near walkway bridge deck, seen ONLY through the
            // open stone arches of Plane L4's lower arcade (order -35: behind L4 -30, ahead of L3 -60; auto-hidden on Parapet).
            canyonRoot = new GameObject("Bridge canyon mist (below L4)");
            canyonRoot.transform.SetParent(transform, false);
            var pl = canyonRoot.AddComponent<ParallaxLayer>();
            pl.Factor = 0.36f;
            pl.VerticalFactor = 0.36f;
            pl.Scale = 1f;
            pl.Offset = -new Vector2(7.614f, 3.807f) * 0.36f;

            var quad = new GameObject("Canyon mist ribbon");
            quad.transform.SetParent(canyonRoot.transform, false);
            quad.transform.localPosition = new Vector3(23.0f, 0.72f, 0f);
            canyonMesh = MakeQuad("Canyon mist quad", 54f, 1.55f);
            quad.AddComponent<MeshFilter>().sharedMesh = canyonMesh;
            canyonMat = new Material(shader) { name = "Canyon mist (live)", hideFlags = HideFlags.HideAndDontSave };
            owned.Add(canyonMat);
            canyonMat.SetColor(TintId, new Color(0.95f, 0.89f, 0.80f, 1f));
            canyonMat.SetFloat(AlphaId, 0.19f);
            canyonMat.SetFloat(MotionId, 1f);
            canyonMat.SetFloat(ModeId, 1f);

            canyonMr = quad.AddComponent<MeshRenderer>();
            canyonMr.sharedMaterial = canyonMat;
            canyonMr.sortingOrder = -35;
            canyonMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            canyonMr.receiveShadows = false;
        }

        void OnFootPlanted(PlatformerController body, Vector2 at, FootstepSurfaceFX.Surface s, float strength, float speed)
        {
            if (VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet) return;
            float dx = at.x - PuddlePos.x;
            if (Mathf.Abs(dx) > PuddleWidth * 0.58f) return;
            float u = Mathf.Clamp01(0.5f + dx / PuddleWidth);
            float v = Mathf.Clamp01(0.5f + (at.y - PuddlePos.y) / Mathf.Max(0.1f, PuddleHeight));
            ripples[nextRipple] = new Ripple { U = u, V = Mathf.Clamp(v, 0.25f, 0.75f), StartTime = LiveClock.Time, Strength = Mathf.Clamp(strength * 1.6f, 0.45f, 1.15f) };
            nextRipple = (nextRipple + 1) % ripples.Length;
        }

        /// <summary>Settings changed: acts only when its own domains did (the tier; Reduced Motion).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.Graphics | Ochrebound.Core.Settings.SettingsDomain.Accessibility)) != 0) ApplyTier(); }

        void ApplyTier()
        {
            var tier = PerformanceGovernor.StoodDown ? QualityTier.PainterlyHigh : PerformanceGovernor.ActiveTier;
            bool eco = tier == QualityTier.Eco;
            bool reduced = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            float motion = (eco || reduced) ? 0f : 1f;
            canyonAllowed = tier >= QualityTier.Balanced;
            if (mistMat != null) mistMat.SetFloat(MotionId, motion);
            if (canyonMat != null) canyonMat.SetFloat(MotionId, motion);
            if (puddleMat != null) puddleMat.SetFloat(MotionId, reduced ? 0f : 1f);
        }

        void LateUpdate()
        {
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            if (puddleMr != null && puddleMr.enabled == onParapet) puddleMr.enabled = !onParapet;
            // The basin mist (order -74) draws in front of the far aqueduct (L2, -80) and the King and Queen (-79); at factor
            // 0.82 it rides up with the parapet crane across them, which veiled the King by about a quarter of his contrast
            // (live 2 Dec 2026). Hidden on the parapet as before; the overlook keeps the mountain clouds, which sit behind L2.
            if (mistMr != null && mistMr.enabled == onParapet) mistMr.enabled = !onParapet;
            bool showCanyon = !onParapet && canyonAllowed;
            if (canyonMr != null && canyonMr.enabled != showCanyon) canyonMr.enabled = showCanyon;
            if (onParapet) return;

            float now = LiveClock.Time;
            var r0 = ripples[0];
            var r1 = ripples[1];
            Shader.SetGlobalVector(Ripple0Id, new Vector4(r0.U, r0.V, now - r0.StartTime, r0.Strength));
            Shader.SetGlobalVector(Ripple1Id, new Vector4(r1.U, r1.V, now - r1.StartTime, r1.Strength));
        }
    }
}
