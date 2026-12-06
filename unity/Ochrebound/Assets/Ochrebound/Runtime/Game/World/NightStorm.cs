using System;
using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Audio;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Night of the Basin nocturnal storm atmosphere: light-aware painterly rain curtains (far aqueduct drizzle +
    /// foreground street rain that catches honey-gold light inside street lanterns &amp; hearths), subtle wet cobblestone
    /// raindrop splashes along the street deck, and occasional distant sheet lightning behind the mountains that throws
    /// the colossal Giants and aqueduct into silver-blue backlit silhouette before rolling canyon thunder answers 1.1-2.2 s later.
    ///
    /// Strictly zero cost &amp; zero effect by day (SceneLighting.Night == 0), zero per-frame GC allocations, synced to
    /// LiveClock.Time (freezes cleanly on Pause / Viewfinder), scaled across PerformanceGovernor tiers (Eco -> PainterlyHigh),
    /// and holds strictly still with zero flashes under Reduced Motion.
    /// </summary>
    [DefaultExecutionOrder(126)]
    public sealed class NightStorm : MonoBehaviour
    {
        public static NightStorm Instance { get; private set; }

        /// <summary>QA / telemetry: current distant sheet lightning intensity (0..1; strictly 0 by day or Reduced Motion).</summary>
        public float LightningNow => lightningVal;
        /// <summary>QA / telemetry: number of distant storm flashes fired this session.</summary>
        public int FlashesShown { get; private set; }
        /// <summary>QA / telemetry: whether rain curtains are currently rendering.</summary>
        public bool RainActive => nearRainMr != null && nearRainMr.enabled;

        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int DensityId = Shader.PropertyToID("_Density");
        static readonly int SpeedId = Shader.PropertyToID("_Speed");
        static readonly int SlantId = Shader.PropertyToID("_Slant");
        static readonly int SeedId = Shader.PropertyToID("_Seed");
        static readonly int WarmGainId = Shader.PropertyToID("_WarmGain");
        static readonly int LightningId = Shader.PropertyToID("_OchreLightning");
        static readonly int LightningXId = Shader.PropertyToID("_OchreLightningX");

        MeshRenderer farRainMr, nearRainMr, splashMr, flashMr;
        Material farRainMat, nearRainMat, splashMat, flashMat;
        Transform nearRainTf, splashTf, flashTf;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>(16);

        QualityTier activeTier = QualityTier.PainterlyHigh;
        bool reducedMotion;
        float lightningVal, lightningX = 18f;
        float nextFlashAt = -1f, flashAge = -1f, flashStrength = 1f, flashDur = 0.58f;
        float pendingThunderAt = -1f, pendingThunderStrength, pendingThunderPan;
        uint rng = 0x6C8E9CF5u;

        float Rand() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }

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
            var go = new GameObject("Night storm");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<NightStorm>();
        }

        void Awake()
        {
            Instance = this;
            var sh = Resources.Load<Shader>("Shaders/OchreNightRain");
            if (sh == null)
            {
                Debug.LogWarning("[Ochrebound] Resources/Shaders/OchreNightRain missing: night rain & lightning skipped");
                enabled = false;
                return;
            }

            Transform l0 = null, l2 = null;
            foreach (var pl in FindObjectsByType<ParallaxLayer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (pl.name == "Plane L0") l0 = pl.transform;
                else if (pl.name == "Plane L2") l2 = pl.transform;
            }

            // 1. Behind-mountains distant sheet lightning glow (Plane L0, order -97: over sky wash -98, behind stars -96 & storm clouds -95)
            if (l0 != null)
            {
                (flashTf, flashMr, flashMat) = MakeLayer("Night (distant lightning)", l0, sh, -97, 30f, 12f, 1f, 0f, 0f, 0f, 1f, 0f);
                flashTf.localPosition = new Vector3(12f, 7.2f, 0f);
            }

            // 2. Far misty basin drizzle over the aqueduct & Giants (Plane L2, order -77: ahead of aqueduct -80 & Giants -79, behind L3/L4)
            if (l2 != null)
            {
                var (tf, mr, mat) = MakeLayer("Night (basin drizzle)", l2, sh, -77, 72f, 18f, 0f, 9.5f, 9.0f, -0.15f, 3.7f, 0.35f);
                tf.localPosition = new Vector3(18f, 6.2f, 0f);
                farRainMr = mr; farRainMat = mat;
            }

            // 3. Street-level light-aware painterly rain curtain (camera-tracked, order 18: catches warm lantern & hearth cones)
            (nearRainTf, nearRainMr, nearRainMat) = MakeLayer("Night (street rain)", transform, sh, 18, 22f, 12f, 0f, 6.8f, 13.5f, -0.19f, 11.3f, 1.85f);

            // 4. Wet cobblestone raindrop splash ticks along the horizontal street deck (camera-tracked in X, fixed at y = 1.66, order 14)
            (splashTf, splashMr, splashMat) = MakeLayer("Night (cobble splashes)", transform, sh, 14, 18f, 0.52f, 2f, 0f, 0f, 0f, 29.1f, 1.4f);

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
            ClearLightning();
        }

        void OnDestroy()
        {
            ClearLightning();
            if (flashTf != null) Destroy(flashTf.gameObject);
            if (farRainMr != null) Destroy(farRainMr.gameObject);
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

        void ClearLightning()
        {
            lightningVal = 0f;
            flashAge = -1f;
            pendingThunderAt = -1f;
            SceneLighting.LightningPulse = 0f;
            Shader.SetGlobalFloat(LightningId, 0f);
            if (flashMr != null && flashMr.enabled) flashMr.enabled = false;
        }

        void SetAllOff()
        {
            if (farRainMr != null && farRainMr.enabled) farRainMr.enabled = false;
            if (nearRainMr != null && nearRainMr.enabled) nearRainMr.enabled = false;
            if (splashMr != null && splashMr.enabled) splashMr.enabled = false;
            ClearLightning();
        }

        /// <summary>QA / inspection helper: triggers a distant sheet lightning flash immediately if Night is active.</summary>
        public void TriggerFlash(float worldX, float strength = 0.85f)
        {
            if (SceneLighting.Night < 0.5f || reducedMotion) return;
            lightningX = worldX;
            flashAge = 0f;
            flashStrength = Mathf.Clamp(strength, 0.3f, 1.0f);
            flashDur = 0.56f;
            FlashesShown++;
            float now = LiveClock.Time;
            pendingThunderAt = now + 1.35f;
            pendingThunderStrength = flashStrength;
            var cam = Camera.main;
            pendingThunderPan = cam != null ? Mathf.Clamp((worldX - cam.transform.position.x) / 14f, -0.75f, 0.75f) : 0f;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            float w = SceneLighting.Night;
            if (w <= 0.002f)
            {
                nextFlashAt = -1f;
                SetAllOff();
                return;
            }

            bool home = HomeFilm.Instance != null && HomeFilm.Instance.Showing;
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            var cam = Camera.main;
            float now = LiveClock.Time;
            float dt = WorldPauseClock.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f);

            // Wind-coupled gentle rain slant (softly responds to Basin Wind mood)
            float wind = GlobalWindField.Instance != null ? GlobalWindField.Instance.EffectiveCalm : 1f;
            float slant = -Mathf.Lerp(0.11f, 0.28f, Mathf.Clamp01(wind * 0.55f));
            bool eco = activeTier == QualityTier.Eco;
            float rainFade = home || reducedMotion ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((w - 0.15f) / 0.85f));

            // 1. Far misty drizzle over the aqueduct & Giants (skipped on Eco for extra headroom)
            if (farRainMr != null && farRainMat != null)
            {
                float a = eco ? 0f : rainFade * (onParapet ? 0.20f : 0.15f);
                bool show = a > 0.003f;
                if (farRainMr.enabled != show) farRainMr.enabled = show;
                if (show)
                {
                    farRainMat.SetFloat(AlphaId, a);
                    farRainMat.SetFloat(SlantId, slant * 0.85f);
                }
            }

            // 2. Camera-tracked street-level painterly rain curtain (light-aware via _ShapeLightTexture0)
            if (nearRainMr != null && nearRainMat != null && cam != null)
            {
                float tierMul = eco ? 0.55f : (activeTier == QualityTier.LaptopCool ? 0.80f : 1.0f);
                float a = rainFade * tierMul * (onParapet ? 0.18f : 0.26f);
                bool show = a > 0.003f;
                if (nearRainMr.enabled != show) nearRainMr.enabled = show;
                if (show)
                {
                    var cp = cam.transform.position;
                    nearRainTf.position = new Vector3(cp.x, cp.y, 0f);
                    nearRainMat.SetFloat(AlphaId, a);
                    nearRainMat.SetFloat(SlantId, slant);
                }
            }

            // 3. Delicate wet cobblestone raindrop splashes along the street deck (hidden on Parapet, Eco, Home, ReducedMotion)
            if (splashMr != null && splashMat != null && cam != null)
            {
                float a = (eco || onParapet) ? 0f : rainFade * 0.44f;
                bool show = a > 0.003f;
                if (splashMr.enabled != show) splashMr.enabled = show;
                if (show)
                {
                    splashTf.position = new Vector3(cam.transform.position.x, 1.66f, 0f);
                    splashMat.SetFloat(AlphaId, a);
                }
            }

            // 4. Distant sheet lightning behind the mountains + speed-of-sound rolling thunder (disabled under ReducedMotion & Automated QA)
            if (reducedMotion || home || w < 0.80f || LaunchArgs.Automated)
            {
                ClearLightning();
                if (w < 0.80f) nextFlashAt = -1f;
                return;
            }

            if (nextFlashAt < 0f) nextFlashAt = now + Mathf.Lerp(7.0f, 11.5f, Rand());
            if (flashAge < 0f && now >= nextFlashAt && cam != null)
            {
                float halfW = cam.orthographicSize * cam.aspect;
                lightningX = cam.transform.position.x + Mathf.Lerp(-halfW * 0.72f, halfW * 0.72f, Rand());
                flashAge = 0f;
                flashStrength = Mathf.Lerp(0.62f, 0.96f, Rand());
                flashDur = Mathf.Lerp(0.48f, 0.66f, Rand());
                FlashesShown++;
                nextFlashAt = now + Mathf.Lerp(17f, 30f, Rand());

                // Speed-of-sound delay: thunder rolls in 1.15 - 2.15 s after the distant storm flash
                pendingThunderAt = now + Mathf.Lerp(1.15f, 2.15f, Rand());
                pendingThunderStrength = flashStrength;
                pendingThunderPan = Mathf.Clamp((lightningX - cam.transform.position.x) / Mathf.Max(halfW * 1.4f, 6f), -0.75f, 0.75f);
            }

            if (flashAge >= 0f)
            {
                flashAge += dt;
                float u = flashAge / Mathf.Max(flashDur, 0.1f);
                if (u >= 1f)
                {
                    flashAge = -1f;
                    lightningVal = 0f;
                }
                else
                {
                    // Natural organic double-pulse sheet lightning (no harsh white strobe): soft peak + dimmer echo
                    float p1 = Mathf.Exp(-Mathf.Pow((u - 0.13f) / 0.10f, 2f));
                    float p2 = 0.62f * Mathf.Exp(-Mathf.Pow((u - 0.44f) / 0.14f, 2f));
                    float tail = 0.25f * Mathf.Exp(-Mathf.Pow((u - 0.68f) / 0.18f, 2f));
                    lightningVal = Mathf.Clamp01((p1 + p2 + tail) * flashStrength) * Mathf.Clamp01((w - 0.80f) / 0.20f);
                }
            }
            else lightningVal = 0f;

            SceneLighting.LightningPulse = lightningVal;
            Shader.SetGlobalFloat(LightningId, lightningVal);
            Shader.SetGlobalFloat(LightningXId, lightningX);

            if (flashMr != null && flashMat != null && flashTf != null && cam != null)
            {
                bool showFlash = lightningVal > 0.005f;
                if (flashMr.enabled != showFlash) flashMr.enabled = showFlash;
                if (showFlash)
                {
                    var par = flashTf.parent;
                    var worldTarget = new Vector3(lightningX, cam.transform.position.y + cam.orthographicSize * 0.42f, 0f);
                    flashTf.localPosition = par != null ? par.InverseTransformPoint(worldTarget) : worldTarget;
                    flashMat.SetFloat(AlphaId, 0.46f);
                }
            }

            if (pendingThunderAt > 0f && now >= pendingThunderAt)
            {
                pendingThunderAt = -1f;
                WorldSoundscape.TriggerThunder(pendingThunderStrength, pendingThunderPan);
            }
        }
    }
}
