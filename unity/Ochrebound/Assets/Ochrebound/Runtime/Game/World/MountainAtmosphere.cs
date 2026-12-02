using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Layered painterly mountain clouds, orographic ridge mist, towering alpine cumulus, and distant crepuscular
    /// mountain sunbeams for Ochrebound's Old Quarter (2 Dec 2026).
    ///
    /// Built directly on the existing distant parallax planes so every cloud and sunbeam cranes cleanly with
    /// VistaOverlookZone onto the High Parapet without popping or extra RenderTextures:
    ///   * Plane L0 (order -95, behind L1 mountains, ahead of L0 sky): towering sunlit cumulus banks & high cirrus
    ///     drifting slowly behind the mountain skyline, giving the peaks unmistakable 2.5D silhouette depth.
    ///   * Plane L1 (order -86, ahead of L1 mountains & Titans' waists, behind ArchView -84 & far aqueduct L2):
    ///     silky orographic ridge mist & sunlit cloud scarves drifting across the mountain saddles, around the
    ///     domed mountain citadel, and along Ashkar-Dun's eastern basalt shoulder (leaving his face crisp & clear).
    ///   * Plane L1 (order -85): four soft volumetric alpine crepuscular sunbeams slanting diagonally from mountain
    ///     cloud gaps across the distant valley, breathing with _OchreCloudTex and tracking SceneLighting's Hour of
    ///     the Quarter (Golden Afternoon, Early Morning, Amber Dusk, Silver Overcast).
    ///   * Publishes _OchreAtmoScale & _OchreAtmoMotion for ArchView.shader's intermediate-depth (Factor 0.82)
    ///     aqueduct valley mist so three distinct depth planes read through every upper and lower aqueduct arch.
    ///
    /// Source aspect ratios of every cloud texture are preserved strictly (uniform scale only). Synced to
    /// LiveClock.Time (freezes cleanly on Pause / Viewfinder), respects GlobalWindField wind presets + Giant seismic
    /// fronts, zero per-frame allocations, and strictly gated across PerformanceGovernor tiers (Eco -> PainterlyHigh).
    /// </summary>
    [DefaultExecutionOrder(124)]
    public sealed class MountainAtmosphere : MonoBehaviour
    {
        public static MountainAtmosphere Instance { get; private set; }

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int MotionId = Shader.PropertyToID("_Motion");
        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int WarpAmpId = Shader.PropertyToID("_WarpAmp");
        static readonly int SeedId = Shader.PropertyToID("_Seed");
        static readonly int SunRimId = Shader.PropertyToID("_SunRim");
        static readonly int BaseHazeId = Shader.PropertyToID("_BaseHaze");
        static readonly int BeamAngleId = Shader.PropertyToID("_BeamAngle");
        static readonly int AtmoScaleId = Shader.PropertyToID("_OchreAtmoScale");
        static readonly int AtmoMotionId = Shader.PropertyToID("_OchreAtmoMotion");

        struct CloudBand
        {
            public Transform Tf;
            public MeshRenderer Mr;
            public Material Mat;
            public float StartX, BaseY, MinX, MaxX, Speed, BaseAlpha, BobAmp, BobPeriod, Seed, FadeEdge;
            public QualityTier MinTier;
        }

        struct Sunbeam
        {
            public MeshRenderer Mr;
            public Material Mat;
            public float BaseAlpha;
        }

        readonly List<CloudBand> clouds = new List<CloudBand>(16);
        readonly List<Sunbeam> beams = new List<Sunbeam>(4);
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>(54);
        MeshRenderer rainMr;
        Material rainMat;
        Transform rainTf;
        float rainStartX = 16.8f;
        const float RainY = 3.6f;

        float motionScale = 1f, beamTierScale = 1f, baseArchMist = 1f;
        float morningFogBlend, overcastRainBlend;
        float driftClock;
        float lastLiveTime = -1f;
        int lastFronts;
        float gustBoost;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Shader.SetGlobalFloat(AtmoScaleId, 0f);
            Shader.SetGlobalFloat(AtmoMotionId, 0f);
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
            var go = new GameObject("Mountain atmosphere");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<MountainAtmosphere>();
        }

        void Awake()
        {
            Instance = this;
            var sh = Resources.Load<Shader>("Shaders/OchreMountainAtmo");
            if (sh == null)
            {
                Debug.LogWarning("[Ochrebound] Resources/Shaders/OchreMountainAtmo missing: mountain clouds & sunbeams skipped");
                enabled = false;
                return;
            }

            Transform l0 = null, l1 = null;
            foreach (var pl in FindObjectsByType<ParallaxLayer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (pl.name == "Plane L0") l0 = pl.transform;
                else if (pl.name == "Plane L1") l1 = pl.transform;
            }
            if (l0 == null || l1 == null)
            {
                Debug.LogWarning("[Ochrebound] MountainAtmosphere: Plane L0 or Plane L1 not found; skipped");
                enabled = false;
                return;
            }

            var tCumulus = Resources.Load<Texture2D>("Atmosphere/mtn_cumulus");
            var tBroken = Resources.Load<Texture2D>("Atmosphere/mtn_wisp_broken");
            var tVeil = Resources.Load<Texture2D>("Atmosphere/mtn_valley_veil");
            var tScarf = Resources.Load<Texture2D>("Atmosphere/mtn_ridge_scarf");
            var tCirrus = Resources.Load<Texture2D>("Atmosphere/mtn_cirrus");
            var tFogBank = Resources.Load<Texture2D>("Atmosphere/mtn_fog_bank");

            // ---- 1. Behind the mountain crests (Plane L0, order -95: ahead of sky -100, behind mountains -90) ----
            // Towering sunlit cumulus banks giving the distant mountain peaks crisp 2.5D atmospheric separation
            AddCloud("Alpine cumulus (west)", l0, sh, tCumulus, -95, 2.8f, 6.86f, 11.4f, false, -0.022f, -9f, 25f, 0.58f, 0.011f, 0.62f, 0.28f, 1.1f, QualityTier.Eco);
            AddCloud("Alpine cumulus (citadel)", l0, sh, tCumulus, -95, 11.6f, 6.72f, 12.2f, true, -0.018f, -9f, 25f, 0.54f, 0.011f, 0.60f, 0.30f, 2.7f, QualityTier.LaptopCool);
            AddCloud("Alpine cumulus (east)", l0, sh, tCumulus, -95, 19.2f, 6.28f, 10.6f, false, -0.025f, -9f, 25f, 0.52f, 0.012f, 0.58f, 0.32f, 4.3f, QualityTier.Balanced);
            // High-altitude gossamer cirrus streaks
            AddCloud("High cirrus (west)", l0, sh, tCirrus, -94, 5.4f, 7.62f, 8.8f, false, -0.036f, -9f, 25f, 0.38f, 0.014f, 0.45f, 0.14f, 5.9f, QualityTier.Balanced);
            AddCloud("High cirrus (east)", l0, sh, tCirrus, -94, 15.8f, 7.48f, 9.2f, true, -0.032f, -9f, 25f, 0.36f, 0.014f, 0.45f, 0.14f, 7.4f, QualityTier.PainterlyHigh);

            // ---- 2. Orographic mountain clouds & ridge mist (Plane L1, order -86: ahead of mountains/Titans -90/-89, behind ArchView -84 & L2 -80) ----
            // Placed along the mountain flanks & valleys so silky alpine mist curls off the peaks, below the domed palace,
            // and along Ashkar-Dun's basalt shoulder while leaving both Orom-Bael's and Ashkar-Dun's faces 100% clear!
            AddCloud("Western alpine peak mist", l1, sh, tScarf, -86, 1.8f, 6.72f, 7.2f, false, -0.028f, -7f, 28f, 0.44f, 0.016f, 0.54f, 0.44f, 9.1f, QualityTier.Eco);
            AddCloud("Western valley flank veil", l1, sh, tVeil, -86, 4.4f, 6.14f, 8.6f, false, -0.024f, -7f, 28f, 0.44f, 0.015f, 0.42f, 0.48f, 9.8f, QualityTier.Balanced);
            AddCloud("Citadel ridge cloud scarf", l1, sh, tScarf, -86, 6.8f, 6.26f, 7.6f, true, -0.026f, -7f, 28f, 0.40f, 0.015f, 0.52f, 0.44f, 10.6f, QualityTier.LaptopCool);
            AddCloud("Central mountain pass fog", l1, sh, tFogBank, -86, 11.4f, 6.22f, 8.0f, true, -0.022f, -7f, 28f, 0.42f, 0.014f, 0.44f, 0.48f, 12.2f, QualityTier.LaptopCool);
            // Eastern mountain shoulder & Ashkar-Dun ridge (curls right below his chin/beard along y 5.88..6.10, face stays crisp!)
            AddCloud("Ashkar-Dun shoulder mist", l1, sh, tScarf, -86, 15.6f, 5.92f, 8.0f, true, -0.028f, -7f, 28f, 0.50f, 0.016f, 0.56f, 0.48f, 13.8f, QualityTier.Eco);
            AddCloud("Eastern ridge broken wisp", l1, sh, tBroken, -86, 18.8f, 6.08f, 7.0f, false, -0.036f, -7f, 28f, 0.42f, 0.015f, 0.54f, 0.38f, 15.3f, QualityTier.Balanced);
            AddCloud("Eastern basin valley veil", l1, sh, tVeil, -86, 20.6f, 5.38f, 9.2f, true, -0.024f, -7f, 28f, 0.48f, 0.015f, 0.38f, 0.52f, 16.9f, QualityTier.Balanced);
            AddCloud("Western peak crown wisp", l1, sh, tFogBank, -86, 2.8f, 6.98f, 6.4f, false, -0.030f, -7f, 28f, 0.34f, 0.014f, 0.48f, 0.34f, 18.4f, QualityTier.PainterlyHigh);

            // ---- 3. Distant alpine crepuscular sunbeams (Plane L1, order -85: slanting through mountain cloud gaps) ----
            AddBeam("Mountain sunbeam 0", l1, sh, -85, 3.6f, 6.62f, 6.2f, 4.4f, 0.22f, 1.3f);
            AddBeam("Mountain sunbeam 1", l1, sh, -85, 9.6f, 6.56f, 6.8f, 4.6f, 0.24f, 3.7f);
            AddBeam("Mountain sunbeam 2", l1, sh, -85, 15.2f, 6.38f, 6.4f, 4.5f, 0.22f, 6.1f);
            AddBeam("Mountain sunbeam 3", l1, sh, -85, 20.4f, 5.95f, 6.0f, 4.2f, 0.20f, 8.9f);

            // ---- 4. Distant silver rain virga curtain under a far eastern mountain cloud (Silver Overcast only) ----
            // From the cloud base (top 6.0, its fade ends under Ashkar-Dun's chin at 5.88..6.10: the giants' faces are never
            // veiled) down into the valley seen through the far aqueduct's arches (from the parapet a 3.2 m curtain hid its
            // dense band behind the upper deck, 2 Dec 2026).
            AddDistantRain("Mountain distant rain", l1, sh, -85, rainStartX, RainY, 5.6f, 4.8f, 2.9f);

            lastFronts = SeismicEmpowerment.Fronts;
            Debug.Log($"[Ochrebound] mountain atmosphere: {clouds.Count} cloud/mist layers, {beams.Count} alpine sunbeams, distant overcast rain");
        }

        void OnEnable()
        {
            PerformanceGovernor.Changed += ApplyTier;
            SettingsService.Changed += ApplyTier;
            ApplyTier();
        }

        void OnDisable()
        {
            PerformanceGovernor.Changed -= ApplyTier;
            SettingsService.Changed -= ApplyTier;
            Shader.SetGlobalFloat(AtmoScaleId, 0f);
            Shader.SetGlobalFloat(AtmoMotionId, 0f);
        }

        void OnDestroy()
        {
            for (int i = 0; i < clouds.Count; i++) if (clouds[i].Tf != null) Destroy(clouds[i].Tf.gameObject);
            for (int i = 0; i < beams.Count; i++) if (beams[i].Mr != null) Destroy(beams[i].Mr.gameObject);
            if (rainTf != null) Destroy(rainTf.gameObject);
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            clouds.Clear();
            beams.Clear();
            owned.Clear();
            if (Instance == this) Instance = null;
        }

        Mesh MakeQuad(string name, float w, float h, bool flipX)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            float hw = w * 0.5f, hh = h * 0.5f;
            m.vertices = new[] { new Vector3(-hw, -hh), new Vector3(hw, -hh), new Vector3(hw, hh), new Vector3(-hw, hh) };
            float u0 = flipX ? 1f : 0f, u1 = flipX ? 0f : 1f;
            m.uv = new[] { new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 1f), new Vector2(u0, 1f) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            owned.Add(m);
            return m;
        }

        void AddCloud(string name, Transform parent, Shader sh, Texture2D tex, int order, float x, float y, float widthM,
                      bool flipX, float speed, float minX, float maxX, float alpha, float warpAmp, float sunRim,
                      float baseHaze, float seed, QualityTier minTier)
        {
            if (tex == null) return;
            // Strictly preserve source aspect ratio (zero stretching!)
            float aspect = tex.width / (float)Mathf.Max(1, tex.height);
            float heightM = widthM / aspect;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = MakeQuad(name + " quad", widthM, heightM, flipX);
            var mat = new Material(sh) { name = name + " (live)", hideFlags = HideFlags.HideAndDontSave };
            mat.mainTexture = tex;
            mat.SetColor(TintId, Color.white);
            mat.SetFloat(AlphaId, alpha);
            mat.SetFloat(MotionId, 1f);
            mat.SetFloat(ModeId, 0f);
            mat.SetFloat(WarpAmpId, warpAmp);
            mat.SetFloat(SeedId, seed);
            mat.SetFloat(SunRimId, sunRim);
            mat.SetFloat(BaseHazeId, baseHaze);
            owned.Add(mat);

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            clouds.Add(new CloudBand
            {
                Tf = go.transform, Mr = mr, Mat = mat,
                StartX = x, BaseY = y, MinX = minX, MaxX = maxX, Speed = speed,
                BaseAlpha = alpha, BobAmp = 0.025f, BobPeriod = 22f + (seed % 7f) * 2.1f,
                Seed = seed, FadeEdge = 3.2f, MinTier = minTier,
            });
        }

        void AddBeam(string name, Transform parent, Shader sh, int order, float x, float y, float widthM, float heightM,
                     float alpha, float seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = MakeQuad(name + " quad", widthM, heightM, false);
            var mat = new Material(sh) { name = name + " (live)", hideFlags = HideFlags.HideAndDontSave };
            mat.SetColor(TintId, new Color(1f, 0.94f, 0.80f, 1f));
            mat.SetFloat(AlphaId, alpha);
            mat.SetFloat(MotionId, 1f);
            mat.SetFloat(ModeId, 1f);
            mat.SetFloat(SeedId, seed);
            mat.SetFloat(BeamAngleId, 0.56f);
            owned.Add(mat);

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            beams.Add(new Sunbeam { Mr = mr, Mat = mat, BaseAlpha = alpha });
        }

        void AddDistantRain(string name, Transform parent, Shader sh, int order, float x, float y, float widthM, float heightM, float seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = MakeQuad(name + " quad", widthM, heightM, false);
            rainMat = new Material(sh) { name = name + " (live)", hideFlags = HideFlags.HideAndDontSave };
            rainMat.SetColor(TintId, new Color(0.88f, 0.92f, 0.96f, 1f));
            rainMat.SetFloat(AlphaId, 0f);
            rainMat.SetFloat(MotionId, 1f);
            rainMat.SetFloat(ModeId, 2f);
            rainMat.SetFloat(SeedId, seed);
            owned.Add(rainMat);

            rainMr = go.AddComponent<MeshRenderer>();
            rainMr.sharedMaterial = rainMat;
            rainMr.sortingOrder = order;
            rainMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rainMr.receiveShadows = false;
            rainMr.enabled = false;
            rainTf = go.transform;
        }

        void ApplyTier()
        {
            var tier = PerformanceGovernor.StoodDown ? QualityTier.PainterlyHigh : PerformanceGovernor.ActiveTier;
            bool reduced = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            bool eco = tier == QualityTier.Eco;

            motionScale = (eco || reduced) ? 0f : 1f;
            beamTierScale = tier switch
            {
                QualityTier.Eco => 0f,
                QualityTier.LaptopCool => 0.55f,
                QualityTier.Balanced => 0.85f,
                _ => 1f,
            };

            baseArchMist = tier switch
            {
                QualityTier.Eco => 0.55f,
                QualityTier.LaptopCool => 0.78f,
                QualityTier.Balanced => 0.92f,
                _ => 1f,
            };
            Shader.SetGlobalFloat(AtmoScaleId, baseArchMist);
            Shader.SetGlobalFloat(AtmoMotionId, motionScale);
            if (rainMat != null) rainMat.SetFloat(MotionId, motionScale);

            for (int i = 0; i < clouds.Count; i++)
            {
                var c = clouds[i];
                if (c.Mr == null) continue;
                bool active = tier >= c.MinTier;
                c.Mr.enabled = active;
                if (c.Mat != null) c.Mat.SetFloat(MotionId, motionScale);
            }
            for (int i = 0; i < beams.Count; i++)
            {
                var b = beams[i];
                if (b.Mr != null) b.Mr.enabled = beamTierScale > 0.01f;
                if (b.Mat != null) b.Mat.SetFloat(MotionId, motionScale);
            }
        }

        void LateUpdate()
        {
            float now = LiveClock.Time;
            float dt = lastLiveTime < 0f ? 0f : Mathf.Clamp(now - lastLiveTime, 0f, 0.2f);
            lastLiveTime = now;

            // Subtle majestic air surge across the mountain clouds when a Giant laughs
            int fronts = SeismicEmpowerment.Fronts;
            if (fronts != lastFronts)
            {
                lastFronts = fronts;
                gustBoost = 1.6f;
            }
            if (gustBoost > 0f && dt > 0f) gustBoost = Mathf.Max(0f, gustBoost - dt * 0.55f);

            float windScale = GlobalWindField.Instance != null ? GlobalWindField.Instance.EffectiveCalm : 1f;
            // Even in "Still" mood keep ultra-gentle alpine thermal drift (0.2x) unless ReducedMotion or Eco
            float effDrift = motionScale * (Mathf.Max(0.22f, windScale) + gustBoost);
            driftClock += dt * effDrift;

            // Slight richness lift on High Parapet where the player looks out over the entire mountain basin
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            float vistaBoost = onParapet ? 1.12f : 1.0f;

            // Hour-of-the-Quarter atmospheric realism:
            //   * Early Morning (1): deeper valley fog pooling in the hollows (+32%), burning off by Golden Afternoon
            //   * Silver Overcast (3): fuller alpine cloud veil (+14%) + delicate distant silver rain curtain under far cloud
            var sl = SceneLighting.Instance;
            int hour = sl != null ? sl.CurrentHour : 0;
            float targetMorning = hour == Ochrebound.Core.Settings.GameSettings.SunMorning ? 1f : 0f;
            float targetOvercast = hour == Ochrebound.Core.Settings.GameSettings.SunOvercast ? 1f : 0f;
            float blend = dt > 0f ? 1f - Mathf.Exp(-dt * 2.2f) : 1f;
            morningFogBlend = Mathf.Lerp(morningFogBlend, targetMorning, blend);
            overcastRainBlend = Mathf.Lerp(overcastRainBlend, targetOvercast, blend);
            float hourCloudBoost = 1f + 0.16f * morningFogBlend + 0.14f * overcastRainBlend;
            Shader.SetGlobalFloat(AtmoScaleId, baseArchMist * (1f + 0.34f * morningFogBlend + 0.14f * overcastRainBlend));

            for (int i = 0; i < clouds.Count; i++)
            {
                var c = clouds[i];
                if (c.Tf == null || !c.Mr.enabled) continue;
                float span = Mathf.Max(1f, c.MaxX - c.MinX);
                float x = c.MinX + Mathf.Repeat(c.StartX - c.MinX + c.Speed * driftClock, span);
                float bob = motionScale > 0f ? c.BobAmp * Mathf.Sin(now * (2f * Mathf.PI / c.BobPeriod) + c.Seed) : 0f;
                c.Tf.localPosition = new Vector3(x, c.BaseY + bob, 0f);
                if (c.Mat != null)
                {
                    float edge = Mathf.Clamp01(Mathf.Min(x - c.MinX, c.MaxX - x) / c.FadeEdge);
                    float edgeSmooth = edge * edge * (3f - 2f * edge);
                    c.Mat.SetFloat(AlphaId, Mathf.Clamp01(c.BaseAlpha * vistaBoost * hourCloudBoost) * edgeSmooth);
                }
            }

            // Distant silver rain curtain (only visible in Silver Overcast, gated off on Eco)
            if (rainMr != null && rainMat != null && rainTf != null)
            {
                float rainAlpha = 0.55f * overcastRainBlend * beamTierScale * (onParapet ? 1.15f : 1f);
                bool showRain = rainAlpha > 0.004f;
                if (rainMr.enabled != showRain) rainMr.enabled = showRain;
                if (showRain)
                {
                    float rx = -7f + Mathf.Repeat(rainStartX + 7f - 0.026f * driftClock, 35f);
                    rainTf.localPosition = new Vector3(rx, RainY, 0f);
                    rainMat.SetFloat(AlphaId, rainAlpha);
                }
            }

            if (beamTierScale > 0.01f)
            {
                float shaftStr = sl != null ? sl.ShaftStrength : 1f;
                Color shaftTint = sl != null ? sl.ShaftTint : new Color(1f, 0.90f, 0.70f, 1f);
                float slant = 0.56f;
                if (sl != null)
                {
                    // Align alpine beam slant smoothly with the active Hour of the Quarter sun direction
                    Vector2 sd = sl.ShaftDirection;
                    slant = Mathf.Clamp(Mathf.Atan2(sd.x, -sd.y), -0.82f, 0.82f);
                }
                for (int i = 0; i < beams.Count; i++)
                {
                    var b = beams[i];
                    if (b.Mr == null || b.Mat == null) continue;
                    float a = b.BaseAlpha * beamTierScale * shaftStr * (onParapet ? 1.15f : 1.0f);
                    bool show = a > 0.005f;
                    if (b.Mr.enabled != show) b.Mr.enabled = show;
                    if (!show) continue;
                    b.Mat.SetColor(TintId, shaftTint);
                    b.Mat.SetFloat(AlphaId, a);
                    b.Mat.SetFloat(BeamAngleId, slant);
                }
            }
        }
    }
}
