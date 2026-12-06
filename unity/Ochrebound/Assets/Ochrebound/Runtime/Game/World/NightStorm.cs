using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Night of the Basin luminous nocturnal valley mist (R7 art-direction pass): silky drifting periwinkle-indigo
    /// mist ribbons pooling along the lower aqueduct arches and kissing the monumental Giants' hems (Plane L2, order -78)
    /// plus a hushed royal-indigo valley haze rising behind the 60 m lower-quarter roofs (Plane L3, order -59).
    /// Zero rain streaks, zero cobble splashes, zero lightning flashes, strictly zero cost by day (SceneLighting.Night == 0),
    /// synced to LiveClock.Time, scaled across PerformanceGovernor tiers, and calm under Reduced Motion.
    /// </summary>
    [DefaultExecutionOrder(126)]
    public sealed class NightStorm : MonoBehaviour
    {
        public static NightStorm Instance { get; private set; }

        /// <summary>QA / telemetry: clear starlit midnight keeps lightning strictly at 0.</summary>
        public float LightningNow => 0f;
        /// <summary>QA / telemetry: clear starlit midnight fires 0 lightning flashes.</summary>
        public int FlashesShown => 0;
        /// <summary>QA / telemetry: rain curtains disabled in R7 luminous midnight.</summary>
        public bool RainActive => false;
        /// <summary>QA / telemetry: whether luminous nocturnal valley mist ribbons are currently rendering.</summary>
        public bool MistActive => farMistMr != null && farMistMr.enabled;

        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int DensityId = Shader.PropertyToID("_Density");
        static readonly int SpeedId = Shader.PropertyToID("_Speed");
        static readonly int SlantId = Shader.PropertyToID("_Slant");
        static readonly int SeedId = Shader.PropertyToID("_Seed");
        static readonly int WarmGainId = Shader.PropertyToID("_WarmGain");
        static readonly int LightningId = Shader.PropertyToID("_OchreLightning");
        static readonly int LightningXId = Shader.PropertyToID("_OchreLightningX");

        MeshRenderer farMistMr, midMistMr;
        Material farMistMat, midMistMat;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>(8);

        QualityTier activeTier = QualityTier.PainterlyHigh;
        bool reducedMotion;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            SceneLighting.LightningPulse = 0f;
            Shader.SetGlobalFloat(LightningId, 0f);
            Shader.SetGlobalFloat(LightningXId, 0f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
            Join(SceneManager.GetActiveScene());
        }

        static void OnScene(Scene s, LoadSceneMode m) => Join(s);

        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null) return;
            var go = new GameObject("Night valley mist");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<NightStorm>();
        }

        void Awake()
        {
            Instance = this;
            var sh = Resources.Load<Shader>("Shaders/OchreNightRain");
            if (sh == null)
            {
                Debug.LogWarning("[Ochrebound] Resources/Shaders/OchreNightRain missing: nocturnal valley mist skipped");
                enabled = false;
                return;
            }

            Transform l2 = null, l3 = null;
            foreach (var pl in FindObjectsByType<ParallaxLayer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (pl.name == "Plane L2") l2 = pl.transform;
                else if (pl.name == "Plane L3") l3 = pl.transform;
            }

            // 1. Luminous periwinkle-indigo mist bank pooling through the lower aqueduct arches & Giants' hems (Plane L2, order -78)
            if (l2 != null)
            {
                var (tf, mr, mat) = MakeLayer("Night (aqueduct valley mist)", l2, sh, -78, 78f, 3.8f, 0f, 0.042f, 0.011f, 0.35f, 3.7f, 0.20f);
                tf.localPosition = new Vector3(18f, 2.75f, 0f);
                farMistMr = mr; farMistMat = mat;
            }

            // 2. Hushed distant basin mist rising softly behind the lower-quarter roofs (Plane L3, order -59)
            if (l3 != null)
            {
                var (tf, mr, mat) = MakeLayer("Night (basin hollow mist)", l3, sh, -59, 86f, 4.2f, 1f, 0.055f, 0.016f, 0.35f, 11.3f, 0.20f);
                tf.localPosition = new Vector3(34f, 4.25f, 0f);
                midMistMr = mr; midMistMat = mat;
            }

            ApplyTier();
            SetAllOff();
        }

        (Transform, MeshRenderer, Material) MakeLayer(string name, Transform parent, Shader sh, int order, float w, float h,
                                                      float mode, float density, float speed, float slant, float seed, float warmGain)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = name + " quad", hideFlags = HideFlags.HideAndDontSave };
            float hw = w * 0.5f, hh = h * 0.5f;
            mesh.vertices = new[] { new Vector3(-hw, -hh), new Vector3(hw, -hh), new Vector3(hw, hh), new Vector3(-hw, hh) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            owned.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            var mat = new Material(sh) { name = name + " (live)", hideFlags = HideFlags.HideAndDontSave };
            mat.SetFloat(AlphaId, 0f);
            mat.SetFloat(ModeId, mode);
            mat.SetFloat(DensityId, density);
            mat.SetFloat(SpeedId, speed);
            mat.SetFloat(SlantId, slant);
            mat.SetFloat(SeedId, seed);
            mat.SetFloat(WarmGainId, warmGain);
            owned.Add(mat);

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;
            return (go.transform, mr, mat);
        }

        void OnEnable()
        {
            PerformanceGovernor.Changed += ApplyTier;
            SettingsService.Changed += OnSettings;
            ApplyTier();
        }

        void OnDisable()
        {
            PerformanceGovernor.Changed -= ApplyTier;
            SettingsService.Changed -= OnSettings;
            ClearGlobals();
        }

        void OnDestroy()
        {
            ClearGlobals();
            if (farMistMr != null) Destroy(farMistMr.gameObject);
            if (midMistMr != null) Destroy(midMistMr.gameObject);
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
            if (Instance == this) Instance = null;
        }

        void OnSettings(SettingsDomain d)
        {
            if ((d & (SettingsDomain.Graphics | SettingsDomain.Accessibility)) != 0) ApplyTier();
        }

        void ApplyTier()
        {
            activeTier = PerformanceGovernor.StoodDown ? QualityTier.PainterlyHigh : PerformanceGovernor.ActiveTier;
            reducedMotion = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
        }

        void ClearGlobals()
        {
            SceneLighting.LightningPulse = 0f;
            Shader.SetGlobalFloat(LightningId, 0f);
        }

        void SetAllOff()
        {
            if (farMistMr != null && farMistMr.enabled) farMistMr.enabled = false;
            if (midMistMr != null && midMistMr.enabled) midMistMr.enabled = false;
            ClearGlobals();
        }

        /// <summary>Retained for backwards API compatibility; clear luminous midnight fires no flashes.</summary>
        public void TriggerFlash(float worldX, float strength = 0.85f) { }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            float w = SceneLighting.Night;
            if (w <= 0.002f)
            {
                SetAllOff();
                return;
            }

            ClearGlobals();
            bool home = HomeFilm.Instance != null && HomeFilm.Instance.Showing;
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            bool eco = activeTier == QualityTier.Eco;
            float wind = GlobalWindField.Instance != null ? GlobalWindField.Instance.EffectiveCalm : 1f;
            float drift = reducedMotion ? 0f : Mathf.Lerp(0.006f, 0.018f, Mathf.Clamp01(wind * 0.5f));
            float fade = home ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((w - 0.12f) / 0.88f));

            // 1. Aqueduct & Giants lower-tier luminous valley mist (all tiers including Eco)
            if (farMistMr != null && farMistMat != null)
            {
                float a = fade * (onParapet ? 0.34f : 0.24f);
                bool show = a > 0.003f;
                if (farMistMr.enabled != show) farMistMr.enabled = show;
                if (show)
                {
                    farMistMat.SetFloat(AlphaId, a);
                    farMistMat.SetFloat(SpeedId, drift);
                }
            }

            // 2. Lower-quarter distant roof mist (skipped on Eco for extra headroom)
            if (midMistMr != null && midMistMat != null)
            {
                float a = (eco || onParapet) ? 0f : fade * 0.22f;
                bool show = a > 0.003f;
                if (midMistMr.enabled != show) midMistMr.enabled = show;
                if (show)
                {
                    midMistMat.SetFloat(AlphaId, a);
                    midMistMat.SetFloat(SpeedId, drift * 1.35f);
                }
            }
        }
    }
}
