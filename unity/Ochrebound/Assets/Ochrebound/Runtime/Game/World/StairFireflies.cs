using Ochrebound.Core.Performance;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The fireflies of the dye-makers' stair (owner, 2 Dec 2026: where the children can go up, "some kind of subtle premium
    /// atmosphere ... some night fly roaming around there"). A handful of glow-flies live in the ivy and the jasmine at the
    /// foot of the steps. Each keeps its own slow, meandering flight and its own firefly rhythm (a quick soft rise, a long
    /// fade, a faint ember between flashes); a little cooler in colour at their core, a yellow-green halo around it.
    /// When Ishia comes within reach of the stair (DepthClimbPath.Invite, the same ground where W works) they gather and
    /// drift a little way up the lower treads, a touch brighter, as if showing the way; they go up with the children while
    /// they climb and fade as the crane lifts the camera to the parapet. Faint glints in the golden afternoon, at their
    /// fullest at amber dusk; a giant's laugh startles them for a moment; the pause holds them still.
    /// No interface, no outline, no sound: light in the air only. One mesh, one draw, allocation-free per frame.
    /// Tiers: Eco 4, Laptop Cool 6, Balanced 8, Painterly High 10; Reduced Motion flies them slower and steadier.
    /// </summary>
    [DefaultExecutionOrder(820)]
    public sealed class StairFireflies : MonoBehaviour
    {
        public static StairFireflies Instance { get; private set; }
        /// <summary>QA: how many fly now, and how gathered they are (0 at home in the greenery, 1 up the treads).</summary>
        public static int Count => Instance != null ? Instance.count : 0;
        public static float Gathered => Instance != null ? Instance.gather : 0f;

        const int Max = 10;
        struct Fly
        {
            public Vector2 Home, Up;                  // where it lives at the foot; where it waits up the treads when gathered
            public Vector3 Fx, Fy, Px, Py;            // three wander frequencies and phases per axis
            public float Ax, Ay, Period, Offset, Size, Depth;
        }
        readonly Fly[] flies = new Fly[Max];
        readonly Vector3[] verts = new Vector3[Max * 4];
        readonly Color32[] cols = new Color32[Max * 4];
        Mesh mesh; Material mat; Texture2D tex; MeshRenderer mr;
        DepthClimbPath path;
        int count, lastFronts;
        float clock, gather, shown, startle, hourGain = 1f, slow = 1f;
        bool steady;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            if (FindAnyObjectByType<DepthClimbPath>() == null) return;
            var go = new GameObject("Fireflies of the dye-makers' stair");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<StairFireflies>();
        }

        void Awake()
        {
            Instance = this;
            path = DepthClimbPath.Instance != null ? DepthClimbPath.Instance : FindAnyObjectByType<DepthClimbPath>();
            var sh = Shader.Find("Ochrebound/SpriteAdditive");
            if (path == null || sh == null) { Debug.LogError("[Ochrebound] fireflies: no stair or no additive shader"); enabled = false; return; }
            tex = Glow();
            mat = new Material(sh) { name = "Stair fireflies (live)", mainTexture = tex, hideFlags = HideFlags.HideAndDontSave };
            mat.SetFloat("_Intensity", 1.7f);
            mesh = new Mesh { name = "Stair fireflies", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            var uv = new Vector2[Max * 4]; var tri = new int[Max * 6];
            for (int i = 0; i < Max; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                tri[i * 6] = i * 4; tri[i * 6 + 1] = i * 4 + 2; tri[i * 6 + 2] = i * 4 + 1; tri[i * 6 + 3] = i * 4; tri[i * 6 + 4] = i * 4 + 3; tri[i * 6 + 5] = i * 4 + 2;
            }
            mesh.vertices = verts; mesh.uv = uv; mesh.colors32 = cols; mesh.triangles = tri;
            // world-space quads around the stair: the bounds cover the foot, the treads and their wander
            var mid = (path.Bottom + path.Top) * 0.5f;
            mesh.bounds = new Bounds(new Vector3(mid.x, mid.y, 0f), new Vector3(5f, (path.Top.y - path.Bottom.y) + 3f, 1f));
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = 10;                                         // in the air in front of the children (9) and the W (8)
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            Seed();
            lastFronts = SeismicEmpowerment.Fronts;
            PerformanceGovernor.Changed += Apply;
            SettingsService.Changed += OnSettingsDomains;
            Apply();
            Debug.Log($"[Ochrebound] fireflies: {count} at the dye-makers' stair (foot {path.FootX:0.00}, reach {path.ReachHalf:0.00})");
        }

        void OnDestroy()
        {
            PerformanceGovernor.Changed -= Apply;
            SettingsService.Changed -= OnSettingsDomains;
            if (mesh != null) Destroy(mesh);
            if (mat != null) Destroy(mat);
            if (tex != null) Destroy(tex);
            if (Instance == this) Instance = null;
        }

        /// <summary>A firefly's light: a small warm core inside a soft yellow-green halo (rgb carries the colour, alpha the light).</summary>
        static Texture2D Glow()
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false, false) { name = "Firefly glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[N * N];
            var core = new Color(1f, 0.97f, 0.80f); var halo = new Color(0.80f, 0.94f, 0.42f);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                // sized for the street's ~130 px a metre at 1080p (first cut, 2 Dec: a 2 px core vanished on the sunlit stone)
                float edge = Mathf.Clamp01((1f - r) * 4f);
                float c = Mathf.Exp(-(r * r) / (2f * 0.08f * 0.08f));
                float h = (0.55f * Mathf.Exp(-(r * r) / (2f * 0.22f * 0.22f)) + 0.10f * Mathf.Exp(-(r * r) / (2f * 0.45f * 0.45f))) * edge;
                float a = Mathf.Clamp01(c + h);
                var col = a > 1e-4f ? (core * c + halo * h) / (c + h) : halo;
                px[y * N + x] = new Color32((byte)(255 * col.r), (byte)(255 * col.g), (byte)(255 * col.b), (byte)(255 * a));
            }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        void Seed()
        {
            var rnd = new System.Random(4307);                            // the same flight every visit
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            float g = path.Bottom.y;
            for (int i = 0; i < Max; i++)
            {
                var f = new Fly();
                // at home: low in the greenery either side of the foot (the ivy on the bakery wall, the jasmine by the balustrade),
                // a few at shoulder height; the even ones are the ones the tiers keep first, so every tier is spread out
                float side = (i % 2 == 0) ? -1f : 1f;
                f.Home = new Vector2(path.FootX + side * R(0.25f, 1.05f), g + R(0.22f, 1.25f));
                // gathered: strung loosely up the lower treads, the nearest just above the bottom step
                float u = 0.04f + 0.55f * ((i * 0.618034f) % 1f);
                var on = Vector2.Lerp(path.Bottom, path.Top, u);
                f.Up = new Vector2(on.x + R(-0.35f, 0.35f) * (1f - 0.5f * u), on.y + R(0.12f, 0.55f));
                f.Fx = new Vector3(R(0.09f, 0.16f), R(0.21f, 0.34f), R(0.5f, 0.8f)); f.Px = new Vector3(R(0, 6.28f), R(0, 6.28f), R(0, 6.28f));
                f.Fy = new Vector3(R(0.11f, 0.19f), R(0.27f, 0.41f), R(0.6f, 0.95f)); f.Py = new Vector3(R(0, 6.28f), R(0, 6.28f), R(0, 6.28f));
                f.Ax = R(0.22f, 0.42f); f.Ay = R(0.12f, 0.24f);
                f.Period = R(2.6f, 5.4f); f.Offset = R(0f, 5f);
                f.Size = R(0.44f, 0.56f); f.Depth = R(0.7f, 1f);
                flies[i] = f;
            }
        }

        /// <summary>Settings changed: acts only when its own domains did (the tier, Reduced Motion and the hour).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.Graphics | Ochrebound.Core.Settings.SettingsDomain.Accessibility | Ochrebound.Core.Settings.SettingsDomain.World)) != 0) Apply(); }

        void Apply()
        {
            var tier = PerformanceGovernor.ActiveTier;
            var s = SettingsService.Current;
            int n = tier == QualityTier.Eco ? 4 : tier == QualityTier.LaptopCool ? 6 : tier == QualityTier.Balanced ? 8 : 10;
            if (s != null && s.Motion == 0) n = Mathf.Max(3, n / 2);
            count = Mathf.Clamp(n, 0, Max);
            steady = s != null && s.ReducedMotion;
            slow = steady ? 0.5f : 1f;
            int hour = s != null ? s.SunHour : GameSettings.SunAfternoon;
            hourGain = hour == GameSettings.SunDusk ? 1.3f : hour == GameSettings.SunOvercast ? 1.1f : hour == GameSettings.SunMorning ? 1.05f : 1f;
        }

        /// <summary>One firefly's light, 0..1: a quick soft rise (0.2 s), a long fade (0.9 s), a faint ember between flashes.</summary>
        static float Flash(float time, float period, float offset, bool steady)
        {
            if (steady) return 0.45f + 0.15f * Mathf.Sin((time + offset) * 0.9f);
            float u = Mathf.Repeat(time + offset, period);
            float f = u < 0.2f ? Mathf.SmoothStep(0f, 1f, u / 0.2f) : Mathf.Exp(-(u - 0.2f) / 0.32f);
            return 0.14f + 0.86f * f;
        }

        void LateUpdate()
        {
            if (path == null || mesh == null) return;
            float dt = Time.deltaTime;                                   // scaled: the pause holds them where they are
            clock += dt * slow;
            // where the eye is: nothing to move when the stair is far off screen
            var cam = Camera.main;
            bool near = cam == null || Mathf.Abs(cam.transform.position.x - path.FootX) < 16f;
            bool street = path.State == DepthClimbPath.Stage.Street || path.State == DepthClimbPath.Stage.Up;
            bool craning = path.Vista != null && path.Vista.K > 0.01f;
            float wantShown = street && !craning ? 1f : 0f;
            shown = Mathf.MoveTowards(shown, wantShown, dt / (wantShown > shown ? 1.6f : 0.5f));
            float wantGather = path.State == DepthClimbPath.Stage.Up ? 1f : path.Invite;
            gather = Mathf.MoveTowards(gather, wantGather, dt / (wantGather > gather ? 1.4f : 2.2f));
            int fronts = SeismicEmpowerment.Fronts;
            if (fronts != lastFronts) { lastFronts = fronts; startle = 1f; }
            startle = Mathf.MoveTowards(startle, 0f, dt / 2.2f);
            if (!near || shown <= 0.001f) { if (mr.enabled) mr.enabled = false; return; }
            if (!mr.enabled) mr.enabled = true;

            float ge = gather * gather * (3f - 2f * gather);
            float climbLift = path.State == DepthClimbPath.Stage.Up ? 0.35f : 0f;
            float wander = 1f + 1.2f * startle;
            // at night CinemaPrint lowers its halation threshold, so tighten quad size and warm the tint slightly
            // to keep the stair fireflies reading as delicate painted glow-flies rather than oversized neon orbs (0 by day = identity)
            float nw = SceneLighting.Night;
            float nightSize = Mathf.Lerp(1f, 0.58f, nw);
            float nightAlpha = Mathf.Lerp(1f, 0.78f, nw);
            byte cr = 255;
            byte cg = (byte)Mathf.RoundToInt(Mathf.Lerp(246f, 224f, nw));
            byte cb = (byte)Mathf.RoundToInt(Mathf.Lerp(214f, 152f, nw));
            for (int i = 0; i < Max; i++)
            {
                int v = i * 4;
                if (i >= count) { verts[v] = verts[v + 1] = verts[v + 2] = verts[v + 3] = Vector3.zero; continue; }
                var f = flies[i];
                float t = clock;
                float wx = (Mathf.Sin(t * f.Fx.x * 6.2832f + f.Px.x) * 0.6f + Mathf.Sin(t * f.Fx.y * 6.2832f + f.Px.y) * 0.3f + Mathf.Sin(t * f.Fx.z * 6.2832f + f.Px.z) * 0.1f) * f.Ax;
                float wy = (Mathf.Sin(t * f.Fy.x * 6.2832f + f.Py.x) * 0.6f + Mathf.Sin(t * f.Fy.y * 6.2832f + f.Py.y) * 0.3f + Mathf.Sin(t * f.Fy.z * 6.2832f + f.Py.z) * 0.1f) * f.Ay;
                var baseP = Vector2.Lerp(f.Home, f.Up + new Vector2(0f, climbLift), ge);
                var p = baseP + new Vector2(wx, wy) * wander * (1f - 0.35f * ge);
                var air = GlobalWindField.Instance != null ? GlobalWindField.AirAt(p) : Vector2.zero;
                p += air * 0.12f;
                float light = Flash(clock, f.Period * (1f - 0.18f * ge), f.Offset, steady) * (1f + 0.35f * ge) * (1f + 0.6f * startle);
                float a = Mathf.Clamp01(light * hourGain * f.Depth * shown * nightAlpha);
                float hs = f.Size * nightSize * (0.82f + 0.18f * light) * 0.5f;
                verts[v] = new Vector3(p.x - hs, p.y - hs, 0f); verts[v + 1] = new Vector3(p.x + hs, p.y - hs, 0f);
                verts[v + 2] = new Vector3(p.x + hs, p.y + hs, 0f); verts[v + 3] = new Vector3(p.x - hs, p.y + hs, 0f);
                var c = new Color32(cr, cg, cb, (byte)(255 * a));
                cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = c;
            }
            mesh.vertices = verts;
            mesh.colors32 = cols;
        }
    }
}
