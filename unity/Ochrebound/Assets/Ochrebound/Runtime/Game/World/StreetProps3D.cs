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
    /// Hand-crafted Blender 3D architectural & artisan props integrated into Ochrebound's painterly 2.5D Old Quarter:
    ///   - Sculpted terracotta & ochre-teal glazed amphora clusters (turned 3D pottery with twin handles)
    ///   - Swinging wrought-iron & honey-amber glass street lanterns (live 3D wind pendulum + seismic tremor swing + dusk glow)
    ///   - Rotating antique brass & wrought-iron roofline weathervanes (turns smoothly into live Basin Wind gusts)
    ///   - Carved Ochre Basin limestone kiln-seal milestones (beveled 3D stonework catching raking H sunlight)
    ///   - Forged iron tripod kiln braziers with pulsing glowing coals (brightening warmly at Amber Dusk)
    ///   - Hanging terracotta & brass wind-chimes (gentle 3D breeze sway & twirl)
    /// All 3D props render with OchrePainterly3D.shader (real 3D normals, ZWrite On, live H sun + Forge/Oven hearth lighting,
    /// hand-inked contours, grounded warm-umber contact shadows), sit strictly at z = +1.55 (sortingOrder 6: cleanly over Plane L4
    /// paving and strictly behind Ishia/Kai at z = 0 / order 9-10), sync strictly to LiveClock.Time, and hide on the High Parapet.
    /// </summary>
    [DefaultExecutionOrder(124)]
    public sealed class StreetProps3D : MonoBehaviour
    {
        public static StreetProps3D Instance { get; private set; }

        const float PropZ = 1.55f;
        const int PropOrder = 6;

        static readonly int DuskBoostId = Shader.PropertyToID("_DuskBoost");
        static readonly int ReliefBoostId = Shader.PropertyToID("_ReliefBoost");

        enum MotionKind { Static, LanternPendulum, WeathervaneSpin, WindChimeSway }

        struct KineticProp
        {
            public Transform Target;
            public MotionKind Kind;
            public float BaseYaw;
            public float Phase;
            public float Amp;
            public float TremorVel;
            public float TremorAngle;
        }

        Material propMat;
        Sprite shadowSprite;
        readonly List<Renderer> allRenderers = new List<Renderer>(32);
        readonly List<KineticProp> kinetics = new List<KineticProp>(8);
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>(16);
        bool hiddenForParapet;
        float lastTremorX;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null) return;
            var go = new GameObject("Street 3D props");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<StreetProps3D>();
        }

        void Awake()
        {
            Instance = this;
            var shader = Resources.Load<Shader>("Shaders/OchrePainterly3D");
            var atlas = Resources.Load<Texture2D>("Models3D/ochre_props3d_atlas");
            if (shader == null || atlas == null)
            {
                Debug.LogWarning("[Ochrebound] StreetProps3D skipped: missing OchrePainterly3D shader or atlas");
                return;
            }
            atlas.wrapMode = TextureWrapMode.Clamp;
            atlas.filterMode = FilterMode.Bilinear;

            propMat = new Material(shader) { name = "OchrePainterly3D (live)", hideFlags = HideFlags.HideAndDontSave };
            propMat.SetTexture("_MainTex", atlas);
            owned.Add(propMat);

            shadowSprite = MakeContactShadowSprite(64, 24);

            var street = GameObject.Find("Plane L4");
            int layerId = 0;
            if (street != null)
            {
                var refSr = street.GetComponentInChildren<SpriteRenderer>();
                if (refSr != null) layerId = refSr.sortingLayerID;
            }
            Transform parent = street != null ? street.transform : transform;

            Mesh mAmphora = LoadMesh("Models3D/amphora_cluster");
            Mesh mLantern = LoadMesh("Models3D/hanging_lantern");
            Mesh mVaneBase = LoadMesh("Models3D/brass_weathervane_base");
            Mesh mVaneTop = LoadMesh("Models3D/brass_weathervane_vane");
            Mesh mMilestone = LoadMesh("Models3D/limestone_milestone");
            Mesh mBrazier = LoadMesh("Models3D/kiln_brazier");
            Mesh mChime = LoadMesh("Models3D/clay_windchime");

            // 1. Sculpted 3D Amphora & Glazed Jug Clusters (snapped via Physics2D ground raycast; 180 deg faces front flask toward camera)
            PlaceGrounded("3D Amphora (Presshouse)", mAmphora, parent, layerId, 5.65f, 1.48f, 162f, 0.88f, 0.76f);
            PlaceGrounded("3D Amphora (Carpenter)",  mAmphora, parent, layerId, 26.25f, 1.98f, 204f, 0.86f, 0.74f);
            PlaceGrounded("3D Amphora (Kiln West)",  mAmphora, parent, layerId, 30.15f, 1.98f, 166f, 0.88f, 0.76f);
            PlaceGrounded("3D Amphora (Bakery)",     mAmphora, parent, layerId, 46.25f, 1.98f, 199f, 0.85f, 0.72f);

            // 2. Carved Ochre Basin Limestone Kiln-Seal Milestones (snapped to exact ground floor; carved arch & brass medallion face camera)
            PlaceGrounded("3D Milestone (West)",     mMilestone, parent, layerId, 10.15f, 1.50f, 192f, 0.88f, 0.62f);
            PlaceGrounded("3D Milestone (Square)",   mMilestone, parent, layerId, 36.25f, 1.98f, 165f, 0.86f, 0.60f);
            PlaceGrounded("3D Milestone (Arch)",     mMilestone, parent, layerId, 57.55f, 1.98f, 162f, 0.92f, 0.64f);

            // 3. Forged Iron Tripod Ember Braziers (open cobbled niches beside Forge archway & Walled-Up Arch; zero table overlap)
            PlaceGrounded("3D Brazier (Forge)",      mBrazier, parent, layerId, 17.05f, 1.98f, 16f, 0.94f, 0.68f);
            PlaceGrounded("3D Brazier (Arch)",       mBrazier, parent, layerId, 56.15f, 1.98f, -20f, 0.90f, 0.66f);

            // 4. Swinging 3D Wrought-Iron & Honey-Amber Glass Lanterns (anchored directly under eaves/timbers; live wind + tremor swing)
            PlaceKinetic("3D Lantern (Presshouse)", mLantern, parent, layerId, new Vector3(4.55f, 4.18f, PropZ - 0.15f), 14f, 0.84f, MotionKind.LanternPendulum, 0.4f, 1.0f);
            PlaceKinetic("3D Lantern (Carpenter)",  mLantern, parent, layerId, new Vector3(25.35f, 4.46f, PropZ - 0.15f), -12f, 0.82f, MotionKind.LanternPendulum, 2.1f, 0.92f);
            PlaceKinetic("3D Lantern (Scar Wall)",  mLantern, parent, layerId, new Vector3(51.45f, 4.48f, PropZ - 0.15f), 18f, 0.84f, MotionKind.LanternPendulum, 4.0f, 0.96f);

            // 5. Rotating 3D Antique Brass Roofline Weathervanes (mounted squarely atop terracotta roof peaks, 100% clear of Giants!)
            PlaceWeathervane("3D Weathervane (Artisans)", mVaneBase, mVaneTop, parent, layerId, new Vector3(21.85f, 6.26f, PropZ + 0.15f), 0.88f, 0.8f);
            PlaceWeathervane("3D Weathervane (Bakery)",   mVaneBase, mVaneTop, parent, layerId, new Vector3(29.85f, 6.42f, PropZ + 0.15f), 0.86f, 3.2f);

            // 6. Hanging 3D Terracotta & Brass Kiln Wind-Chimes (anchored cleanly to striped awning eaves)
            PlaceKinetic("3D Windchime (Scribe)",     mChime, parent, layerId, new Vector3(31.25f, 4.26f, PropZ - 0.10f), 10f, 0.86f, MotionKind.WindChimeSway, 1.2f, 1.0f);
            PlaceKinetic("3D Windchime (Bookbinder)", mChime, parent, layerId, new Vector3(50.85f, 4.35f, PropZ - 0.10f), -16f, 0.84f, MotionKind.WindChimeSway, 3.5f, 0.95f);

            Debug.Log($"[Ochrebound] 3d props: {allRenderers.Count} renderers ({kinetics.Count} wind-kinetic) placed along the Old Quarter");
        }

        void OnEnable()
        {
            PerformanceGovernor.Changed += ApplyBudgets;
            SettingsService.Changed += ApplyBudgets;
            ApplyBudgets();
        }

        void OnDisable()
        {
            PerformanceGovernor.Changed -= ApplyBudgets;
            SettingsService.Changed -= ApplyBudgets;
        }

        void OnDestroy()
        {
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
            if (Instance == this) Instance = null;
        }

        static Mesh LoadMesh(string resourcePath)
        {
            var m = Resources.Load<Mesh>(resourcePath);
            if (m != null) return m;
            var go = Resources.Load<GameObject>(resourcePath);
            if (go != null)
            {
                var mf = go.GetComponentInChildren<MeshFilter>();
                if (mf != null) return mf.sharedMesh;
            }
            Debug.LogWarning($"[Ochrebound] StreetProps3D: could not load 3D mesh at Resources/{resourcePath}");
            return null;
        }

        GameObject CreateMeshGo(string name, Mesh mesh, Transform parent, int sortingLayerId, Vector3 worldPos, float yawDeg, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(4f, yawDeg, 0f); // gentle 4-deg painterly downward camera-angle tilt
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = propMat;
            mr.sortingLayerID = sortingLayerId;
            mr.sortingOrder = PropOrder;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            allRenderers.Add(mr);
            return go;
        }

        void PlaceGrounded(string name, Mesh mesh, Transform parent, int layerId, float x, float fallbackY, float yawDeg, float scale, float shadowWidth)
        {
            if (mesh == null) return;
            float gy = SampleStreetGroundY(x, fallbackY) - 0.015f;
            var worldPos = new Vector3(x, gy, PropZ);
            CreateMeshGo(name, mesh, parent, layerId, worldPos, yawDeg, scale);
            if (shadowSprite != null) AddContactShadow(name + " shadow", parent, layerId, worldPos, shadowWidth * scale);
        }

        static float SampleStreetGroundY(float x, float fallbackY)
        {
            var hits = Physics2D.RaycastAll(new Vector2(x, 3.4f), Vector2.down, 4.0f);
            float best = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.collider.GetComponentInParent<PlatformerController>() != null) continue;
                if (h.normal.y < 0.5f) continue;
                if (h.point.y > best && h.point.y < 2.6f) best = h.point.y;
            }
            return best > 0.5f ? best : fallbackY;
        }

        void PlaceKinetic(string name, Mesh mesh, Transform parent, int layerId, Vector3 worldPos, float yawDeg, float scale, MotionKind kind, float phase, float amp)
        {
            if (mesh == null) return;
            var go = CreateMeshGo(name, mesh, parent, layerId, worldPos, yawDeg, scale);
            kinetics.Add(new KineticProp { Target = go.transform, Kind = kind, BaseYaw = yawDeg, Phase = phase, Amp = amp });
        }

        void PlaceWeathervane(string name, Mesh baseMesh, Mesh vaneMesh, Transform parent, int layerId, Vector3 worldPos, float scale, float phase)
        {
            if (baseMesh != null) CreateMeshGo(name + " base", baseMesh, parent, layerId, worldPos, 8f, scale);
            if (vaneMesh != null)
            {
                var topPos = worldPos + new Vector3(0f, 0.78f * scale, 0f);
                var go = CreateMeshGo(name + " arrow", vaneMesh, parent, layerId, topPos, 18f, scale);
                kinetics.Add(new KineticProp { Target = go.transform, Kind = MotionKind.WeathervaneSpin, BaseYaw = 18f, Phase = phase, Amp = 1f });
            }
        }

        void AddContactShadow(string name, Transform parent, int layerId, Vector3 baseWorldPos, float width)
        {
            var sgo = new GameObject(name);
            sgo.transform.SetParent(parent, true);
            sgo.transform.position = new Vector3(baseWorldPos.x + 0.02f, baseWorldPos.y + 0.01f, PropZ + 0.30f);
            sgo.transform.localScale = new Vector3(width, width * 0.56f, 1f);
            var sr = sgo.AddComponent<SpriteRenderer>();
            sr.sprite = shadowSprite;
            sr.color = new Color(0.20f, 0.14f, 0.10f, 0.48f);
            sr.sortingLayerID = layerId;
            sr.sortingOrder = PropOrder;
            allRenderers.Add(sr);
        }

        Sprite MakeContactShadowSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "3D prop shadow", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = ((y + 0.5f) / h) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w) * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(d));
                    a = a * a;
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
            sp.hideFlags = HideFlags.HideAndDontSave;
            owned.Add(tex); owned.Add(sp);
            return sp;
        }

        void ApplyBudgets()
        {
            if (propMat == null) return;
            bool eco = !PerformanceGovernor.StoodDown && PerformanceGovernor.ActiveTier == QualityTier.Eco;
            propMat.SetFloat(ReliefBoostId, eco ? 0.45f : 1.0f);
        }

        void LateUpdate()
        {
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            if (onParapet != hiddenForParapet)
            {
                hiddenForParapet = onParapet;
                for (int i = 0; i < allRenderers.Count; i++)
                    if (allRenderers[i] != null) allRenderers[i].enabled = !onParapet;
            }
            if (onParapet || propMat == null) return;

            // Warm lantern glass & kiln ember bloom tracks active Hour of the Quarter (H)
            int hour = SettingsService.Current != null ? SettingsService.Current.SunHour : GameSettings.SunAfternoon;
            float targetDusk = hour == GameSettings.SunDusk ? 1.05f : hour == GameSettings.SunOvercast ? 0.65f : hour == GameSettings.SunMorning ? 0.18f : 0.30f;
            float curDusk = propMat.GetFloat(DuskBoostId);
            propMat.SetFloat(DuskBoostId, Mathf.MoveTowards(curDusk, targetDusk, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 1.4f));

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float now = LiveClock.Time;
            bool reduced = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            float wind = GlobalWindField.Instance != null ? GlobalWindField.Instance.EffectiveCalm : 1f;
            float tremorX = SeismicEmpowerment.Tremor.x;
            float tremorKick = dt > 0.0001f ? Mathf.Clamp((tremorX - lastTremorX) / dt, -2.5f, 2.5f) : 0f;
            lastTremorX = tremorX;

            for (int i = 0; i < kinetics.Count; i++)
            {
                var k = kinetics[i];
                if (k.Target == null) continue;
                if (reduced)
                {
                    k.Target.rotation = Quaternion.Euler(4f, k.BaseYaw, 0f);
                    continue;
                }

                // Damped spring impulse when a Giant's laugh rolls through the bridge
                if (dt > 0f && k.Kind != MotionKind.WeathervaneSpin)
                {
                    k.TremorVel += (-k.TremorAngle * 18f - k.TremorVel * 2.4f + tremorKick * 28f) * dt;
                    k.TremorAngle = Mathf.Clamp(k.TremorAngle + k.TremorVel * dt, -14f, 14f);
                }

                if (k.Kind == MotionKind.LanternPendulum)
                {
                    float gust = Mathf.Min(wind, 2.0f);
                    float swingZ = (Mathf.Sin(now * 1.55f + k.Phase) * 3.8f + Mathf.Sin(now * 2.7f + k.Phase * 1.7f) * 1.6f) * gust * k.Amp + k.TremorAngle;
                    float pitchX = 4f + Mathf.Cos(now * 1.15f + k.Phase) * 1.8f * gust;
                    float yawY = k.BaseYaw + Mathf.Sin(now * 0.72f + k.Phase) * 9f * gust;
                    k.Target.rotation = Quaternion.Euler(pitchX, yawY, swingZ);
                }
                else if (k.Kind == MotionKind.WeathervaneSpin)
                {
                    float gust = Mathf.Min(wind, 2.2f);
                    // Turns smoothly into the mountain basin breeze, hunting gently around the wind heading
                    float heading = k.BaseYaw + Mathf.Sin(now * 0.36f + k.Phase) * (16f + 26f * gust) + Mathf.Sin(now * 0.92f + k.Phase * 1.4f) * (6f + 12f * gust);
                    k.Target.rotation = Quaternion.Euler(3f, heading, 0f);
                }
                else if (k.Kind == MotionKind.WindChimeSway)
                {
                    float gust = Mathf.Min(wind, 2.0f);
                    float swayZ = (Mathf.Sin(now * 2.05f + k.Phase) * 5.0f + Mathf.Cos(now * 3.4f + k.Phase) * 2.0f) * gust * k.Amp + k.TremorAngle * 1.15f;
                    float twirlY = k.BaseYaw + Mathf.Sin(now * 0.55f + k.Phase) * (24f * gust + 6f);
                    k.Target.rotation = Quaternion.Euler(4f + Mathf.Sin(now * 1.3f + k.Phase) * 2.2f * gust, twirlY, swayZ);
                }
                kinetics[i] = k;
            }
        }
    }
}
