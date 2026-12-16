using System.Collections.Generic;
using Ochrebound.Core.Settings;
using Ochrebound.Core.Ui;
using Ochrebound.Core.World;
using Ochrebound.Game.Menu;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Night fog (9 Dec 2026, owner: "realistic layered night fog, never flat grey smog"). Layered, patchy and low, so it
    /// separates the planes instead of veiling them:
    ///   1. low mist curling over the paving, two sheets drifting against each other, behind the children;
    ///   2. a haze among the far roofs, on their own plane, so the street stands forward of the town;
    ///   3. valley mist hugging the aqueduct's piers and the giants' robes, on the aqueduct's plane, so it rides the High
    ///      Parapet's crane with them instead of sliding;
    ///   4. warm halos where the hanging lanterns bleed into the mist, following each flame's flicker (hearths, the Door and
    ///      the windows warm the lit mist around them by themselves).
    /// Only the low mist reads the children's footprints. It shares the street's wind row
    /// and has no second lighting or screen pass. Reduced Motion holds all layers still.
    /// </summary>
    public sealed class NightFog : MonoBehaviour
    {
        public static NightFog Instance { get; private set; }
        /// <summary>QA: the fog's current strength (0 by day), how many sheets are live, how many light halos exist.</summary>
        public static float Density => Instance != null ? Instance.density : 0f;
        public static int LiveSheets => Instance != null ? Instance.liveSheets : 0;
        public static int Halos => Instance != null ? Instance.halos.Count : 0;

        sealed class Sheet
        {
            public string Name;
            public Transform[] Tiles;
            public SpriteRenderer[] Srs;
            public float Width, Speed, Alpha;
            public double Travel;
            public int MinTier;                 // 0 Eco .. 3 Painterly High
            public bool Street;                 // fades out on the High Parapet (the street is far below the frame there)
            public bool On;
            public float Shown = -1f;
        }

        sealed class Halo
        {
            public Light2D Light;
            public SpriteRenderer Sr;
            public float Base;
            public Color Tint;
        }

        readonly List<Sheet> sheets = new List<Sheet>(6);
        readonly List<Halo> halos = new List<Halo>(48);
        readonly List<Object> owned = new List<Object>(8);
        float density, dusk, extraSheets = 1f;
        int tier = 2, liveSheets;
        bool halosLooked;
        Material additive, groundMist;
        readonly MistWake wake = new MistWake(GlobalWindField.Samples);
        float road;
        Sprite haloSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            var go = new GameObject("Night fog");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<NightFog>();
        }

        void Awake() { Instance = this; }

        void Start()
        {
            var mistShader = Resources.Load<Shader>("Shaders/OchreFootMist");
            if (mistShader != null && mistShader.isSupported)
            {
                groundMist = new Material(mistShader) { name = "Night fog (footprints)", hideFlags = HideFlags.HideAndDontSave };
                owned.Add(groundMist);
            }
            else Debug.LogError("[Ochrebound] night fog: missing paving mist shader");
            var wisps = MakeSprite(Wisps(512, 128, 7), 512f / 40f, "Night mist");
            var wisps2 = MakeSprite(Wisps(512, 128, 11), 512f / 40f, "Night mist (second sheet)");
            var haze = MakeSprite(Haze(512, 96, 23), 512f / 40f, "Night haze");
            var street = GameObject.Find("Plane L4");
            var far = GameObject.Find("Plane L3");
            var aqueduct = GameObject.Find("Plane L2");

            // the street's mist lies on the paving: from just under the lowest stone up a man's height, densest at the bottom
            float paving = LowestPaving();
            if (!float.IsInfinity(paving))
            {
                road = paving;
                FootstepSurfaceFX.Planted += OnPlant;
                AddSheet("low mist A", wisps, transform, -12f, 96f, paving - 0.10f, 1.45f, 0.055f, 0.62f, -18, 0, true);
                AddSheet("low mist B", wisps2, transform, -12f, 96f, paving - 0.02f, 1.15f, -0.032f, 0.46f, -18, 1, true);
            }
            else Debug.LogWarning("[Ochrebound] night fog: no paving found, the street mist is left out");
            // the haze among the far roofs and the valley mist at the piers ride their own planes (the parallax moves them)
            if (far != null && Bounds(far, out var fb))
                AddSheet("roof haze", haze, far.transform, fb.min.x, fb.size.x, fb.min.y + fb.size.y * 0.10f, fb.size.y * 0.34f, 0.022f, 0.30f, -59, 2, true);
            if (aqueduct != null && Bounds(aqueduct, out var ab))
                AddSheet("valley mist", wisps2, aqueduct.transform, ab.min.x, ab.size.x, ab.min.y + ab.size.y * 0.04f, ab.size.y * 0.30f, 0.018f, 0.36f, -79, 2, false);
            if (street == null) Debug.LogWarning("[Ochrebound] night fog: the street plane is missing; halos are found by light colour alone");

            // the night's own additive shader, which reads a batched sprite's tint (unity_SpriteColor). SpriteAdditive does not,
            // so wherever sprites are batched (the editor, the desktop) these 9 % halos drew at full white over the lanterns
            var sh = Shader.Find("Ochrebound/NightGlow");
            if (sh != null)
            {
                additive = new Material(sh) { name = "Night fog halos (live)", hideFlags = HideFlags.HideAndDontSave };
                additive.SetFloat("_Intensity", 1f);
                owned.Add(additive);
                haloSprite = MakeSprite(Glow(64), 64f, "Night fog halo", true);
            }
            else Debug.LogError("[Ochrebound] night fog: no additive shader, the light halos are left out");
            SettingsService.Changed += OnSettings;
            ReadTier();
        }

        void OnDestroy()
        {
            FootstepSurfaceFX.Planted -= OnPlant;
            SettingsService.Changed -= OnSettings;
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
            if (Instance == this) Instance = null;
        }

        void OnPlant(PlatformerController body, Vector2 at, FootstepSurfaceFX.Surface surface, float strength, float speed)
        {
            if (density <= 0.002f || TitleWindow.Active || SettingsService.Current.ReducedMotion) return;
            wake.Plant(at.x, at.y - road, strength, speed);
        }

        internal void Stitch(Vector2 from, Vector2 to, float delay)
        {
            if (density <= 0.002f || TitleWindow.Active || SettingsService.Current.ReducedMotion) return;
            // Two ends of the same stitch. Air pulls into the departing heel,
            // then rolls out past the arriving toe on that child's arrival beat.
            float speed = Mathf.Sign(to.x - from.x) * 3.6f;
            wake.Plant(from.x, from.y - road, 0.48f, -0.45f * speed);
            wake.Plant(to.x, to.y - road, 0.86f, speed, delay);
        }

        internal bool WriteWakes(Color[] row, float dt, float left, float width)
        {
            if (!wake.Active) return false;
            if (density <= 0.002f || TitleWindow.Active || SettingsService.Current.ReducedMotion)
            {
                wake.Clear();
                return false;
            }
            wake.Project(dt, left, width);
            for (int i = 0; i < row.Length; i++)
            {
                row[i].b = wake.Hollow[i];
                row[i].a = 1f - wake.Lip[i];
            }
            return wake.Active;
        }

        void OnSettings(SettingsDomain d) => ReadTier();

        void ReadTier()
        {
            int q = SettingsService.Current.Quality;
            tier = q < 0 ? 2 : Mathf.Clamp(q, 0, 3);
        }

        /// <summary>The lowest stone top under the street (its walkway, stair, landing and road boxes have nothing below them).</summary>
        static float LowestPaving()
        {
            float y = float.PositiveInfinity;
            for (float x = 2f; x < 62f; x += 6f)
            {
                var hits = Physics2D.RaycastAll(new Vector2(x, 18f), Vector2.down, 36f, 1 << 8);
                float lo = float.PositiveInfinity;
                for (int i = 0; i < hits.Length; i++) if (!hits[i].collider.isTrigger && hits[i].point.y < lo) lo = hits[i].point.y;
                if (!float.IsPositiveInfinity(lo) && lo < y) y = lo;
            }
            return y;
        }

        static bool Bounds(GameObject plane, out Bounds b)
        {
            b = default; bool any = false;
            foreach (var r in plane.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (r.sprite == null) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }

        /// <summary>One sheet of mist: as many tiles as cover its span plus one, in its parent's own units (a plane may be scaled),
        /// drifting and wrapping so the seam-free texture never shows an edge.</summary>
        void AddSheet(string name, Sprite sp, Transform parent, float x0, float span, float y, float height, float speed, float alpha,
                      int order, int minTier, bool street)
        {
            var root = new GameObject($"Night fog ({name})").transform;
            root.SetParent(parent, true);
            root.position = new Vector3(x0, y, parent.position.z);
            root.localScale = Vector3.one;
            var ls = root.lossyScale;
            float worldW = sp.bounds.size.x * Mathf.Abs(ls.x);
            int n = Mathf.Max(2, Mathf.CeilToInt(span / Mathf.Max(0.01f, worldW)) + 1);
            float w = sp.bounds.size.x;
            float sy = height / Mathf.Max(0.01f, sp.bounds.size.y * Mathf.Abs(ls.y));
            var s = new Sheet { Name = name, Tiles = new Transform[n], Srs = new SpriteRenderer[n], Width = w, Speed = speed / Mathf.Max(0.01f, Mathf.Abs(ls.x)),
                                Alpha = alpha, MinTier = minTier, Street = street };
            for (int i = 0; i < n; i++)
            {
                var t = new GameObject($"tile {i}").transform; t.SetParent(root, false);
                t.localPosition = new Vector3((i - 0.5f) * w, 0f, 0f);
                t.localScale = new Vector3(1f, sy, 1f);
                var sr = t.gameObject.AddComponent<SpriteRenderer>();
                if (street && parent == transform && groundMist != null) sr.sharedMaterial = groundMist;
                sr.sprite = sp; sr.sortingOrder = order; sr.color = new Color(1f, 1f, 1f, 0f); sr.enabled = false;
                s.Tiles[i] = t; s.Srs[i] = sr;
            }
            sheets.Add(s);
        }

        internal static float TravelSeconds(bool still)
        {
            if (!TitleWindow.Active) return MistFlow.Step(Time.deltaTime, still);
            bool reading = TitleWindow.State == TitleState.Options || TitleWindow.State == TitleState.Folio;
            return MistFlow.Step(Time.unscaledDeltaTime, still || reading || !TitleWindow.Drifting);
        }

        void Update()
        {
            float dt = MistFlow.Step(TitleWindow.Active ? Time.unscaledDeltaTime : Time.deltaTime, false);
            float travel = TravelSeconds(SettingsService.Current.ReducedMotion);
            var sl = SceneLighting.Instance;
            dusk = Mathf.MoveTowards(dusk, sl != null && sl.CurrentHour == GameSettings.SunDusk ? 1f : 0f, dt / 4f);
            density = Mathf.Max(SceneLighting.Night, 0.3f * dusk) * (1f + 0.09f * TitleWindow.Mist);
            bool parapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            float wind = 0f;
            if (travel > 0f)
            {
                var cam = Camera.main;
                if (cam != null) wind = Mathf.Clamp(WindService.At(new Vector2(cam.transform.position.x, cam.transform.position.y)).x * 0.05f, -0.06f, 0.06f);
                if (GlobalWindField.Instance != null) wind *= GlobalWindField.Instance.EffectiveCalm;
            }
            // At a 4K backing size keep one ground ribbon and the distant
            // valley, then ease the remaining sheets back as play resumes.
            bool wideTitle = TitleWindow.Active && (Screen.width >= 3600 || Screen.height >= 2100);
            extraSheets = wideTitle ? 0f : Mathf.MoveTowards(extraSheets, 1f, dt / 0.55f);
            liveSheets = 0;
            for (int i = 0; i < sheets.Count; i++)
            {
                var s = sheets[i];
                float a = density * s.Alpha * (tier >= s.MinTier ? 1f : 0f) * (s.Street && parapet ? 0f : 1f);
                if (s.Street && s.MinTier > 0) a *= extraSheets;
                bool on = a > 0.002f;
                if (on) liveSheets++;
                if (on != s.On) { s.On = on; for (int k = 0; k < s.Srs.Length; k++) s.Srs[k].enabled = on; }
                if (!on) continue;
                if (Mathf.Abs(a - s.Shown) > 0.002f)
                {
                    s.Shown = a;
                    var c = new Color(1f, 1f, 1f, a);
                    for (int k = 0; k < s.Srs.Length; k++) s.Srs[k].color = c;
                }
                if (travel <= 0f) continue;
                // One offset for all tiles. Accumulating floats per transform can
                // pull neighbouring edges apart after several minutes of play.
                s.Travel += (s.Speed + wind) * travel;
                if (s.Travel > 0.5 * s.Width) s.Travel -= s.Width;
                if (s.Travel < -0.5 * s.Width) s.Travel += s.Width;
                for (int k = 0; k < s.Tiles.Length; k++)
                    s.Tiles[k].localPosition = new Vector3((k - 0.5f) * s.Width + (float)s.Travel, 0f, 0f);
            }
            TickHalos(parapet);
        }

        void TickHalos(bool parapet)
        {
            if (additive == null) return;
            if (!halosLooked && density > 0.01f) FindHalos();
            float k = parapet ? 0f : density;
            for (int i = 0; i < halos.Count; i++)
            {
                var h = halos[i];
                if (h.Light == null || h.Sr == null) continue;
                float a = k * 0.06f * Mathf.Clamp(h.Light.intensity / Mathf.Max(0.05f, h.Base), 0.4f, 1.6f) * (h.Light.isActiveAndEnabled ? 1f : 0f);
                bool on = a > 0.003f;
                if (h.Sr.enabled != on) h.Sr.enabled = on;
                if (on) h.Sr.color = new Color(h.Tint.r, h.Tint.g, h.Tint.b, a);
            }
        }

        /// <summary>The warm lights in the street (lanterns, hearths, the Door, lit windows): point lights whose colour is warm.
        /// Looked up when the night first falls, not at boot (the web's boot behind the film can leave some not yet awake).</summary>
        void FindHalos()
        {
            halosLooked = true;
            var street = GameObject.Find("Plane L4");
            foreach (var l in FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.lightType != Light2D.LightType.Point || l.color.r < l.color.b + 0.15f) continue;
                // only the hanging lanterns get a halo of their own. The window
                // "pools" light the painted wall around a window that already glows in the paint; a halo there reads as a ball
                string n = l.name;
                // (measured 9 Dec: on the oven, the forge and the Door, which already glow in their own paint, a halo blew out to
                // white; the lit mist around them carries their warmth by itself. The hanging lanterns' painted flames are small.)
                if (!n.Contains("Lantern flame")) continue;
                var go = new GameObject("fog halo"); go.transform.SetParent(l.transform, false);
                float d = Mathf.Clamp(l.pointLightOuterRadius * 1.7f, 1.2f, 5.0f);
                go.transform.localScale = new Vector3(d / haloSprite.bounds.size.x, d / haloSprite.bounds.size.y, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = haloSprite; sr.sharedMaterial = additive; sr.sortingOrder = -17; sr.enabled = false;
                halos.Add(new Halo { Light = l, Sr = sr, Base = Mathf.Max(0.05f, l.intensity), Tint = l.color });
            }
            Debug.Log($"[Ochrebound] night fog: {sheets.Count} mist sheets, {halos.Count} flame halos");
        }

        Sprite MakeSprite(Texture2D tex, float ppu, string name, bool centred = false)
        {
            // mist sheets hang from their bottom-left corner (they tile along x); a halo is centred on its light
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), centred ? new Vector2(0.5f, 0.5f) : Vector2.zero, ppu, 0, SpriteMeshType.FullRect);
            sp.name = name; sp.hideFlags = HideFlags.HideAndDontSave;
            owned.Add(tex); owned.Add(sp);
            return sp;
        }

        // ---- the mist's own paper: periodic value noise, so tiles meet without a seam ----

        static float[] Lattice(int cells, int rows, System.Random r)
        {
            var v = new float[cells * rows];
            for (int i = 0; i < v.Length; i++) v[i] = (float)r.NextDouble();
            return v;
        }

        static float Noise(float[] lat, int cells, int rows, float x, float y)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % cells) + cells) % cells, xb = (xa + 1) % cells;
            int ya = Mathf.Clamp(y0, 0, rows - 1), yb = Mathf.Clamp(y0 + 1, 0, rows - 1);
            float a = Mathf.Lerp(lat[ya * cells + xa], lat[ya * cells + xb], fx);
            float b = Mathf.Lerp(lat[yb * cells + xa], lat[yb * cells + xb], fx);
            return Mathf.Lerp(a, b, fy);
        }

        static float Fbm(float[][] lats, int[] cells, int rows, float u, float v)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < lats.Length; o++)
            {
                sum += amp * Noise(lats[o], cells[o], rows, u * cells[o], v * (rows - 1) + o * 0.37f);
                norm += amp; amp *= 0.5f;
            }
            return sum / norm;
        }

        /// <summary>Draw once at load. The crown rolls back into the bank in smaller folds.
        /// First and last columns share a sample so adjacent clamped sprites meet exactly.</summary>
        static Texture2D Wisps(int w, int h, int seed)
        {
            var r = new System.Random(seed);
            int[] cells = { 9, 18, 36, 72, 144 };
            const int rows = 11;
            var lats = new float[cells.Length][];
            for (int o = 0; o < cells.Length; o++) lats[o] = Lattice(cells[o], rows, r);
            float Band(int o, float u, float v)
                => Noise(lats[o], cells[o], rows, u * cells[o], v * (rows - 1)) - 0.5f;
            var px = new Color32[w * h];
            for (int x = 0; x < w; x++)
            {
                float u = x == w - 1 ? 0f : x / (float)(w - 1);
                float wave = Band(0, u, 0.87f), toe = Band(1, u, 0.62f), crest = Band(2, u, 0.17f);
                float height = 0.34f + 0.55f * wave + 0.36f * toe + 0.12f * crest;
                float pocket = Ease(0.45f + 1.73f * Band(0, u, 0.24f) - 0.56f * toe + 0.73f * crest);
                for (int y = 0; y < h; y++)
                {
                    float v = y / (float)(h - 1);
                    float wide = Band(1, u + 0.009f * toe, 0.12f + v * 0.51f + 0.14f * wave);
                    float roll = Band(2, u + 0.014f * wide, 0.47f + v * 0.38f + 0.26f * wide);
                    float fold = Band(3, u + 0.018f * roll, v * 0.8f + 0.25f * wide + 0.27f * roll);
                    float thread = Band(4, u + 0.012f * fold, v + 0.5f * wide + 0.47f * roll);
                    float edge = v - height - 0.42f * wide - 0.28f * roll - 0.23f * fold - 0.14f * thread;
                    float dry = Ease(0.5f + 1.15f * wide + 0.92f * roll + 0.58f * fold + 0.29f * thread);
                    float lip = Ease(1f - Mathf.Abs(edge + 0.07f + 0.20f * roll - 0.21f * fold + 0.18f * thread) * 4.8f);
                    float a = Ease(v * 7f) * Ease((1f - v) * 5f) * Ease(0.85f - edge * 1.92f)
                              * (0.5f + 0.58f * dry + 0.11f * lip) * (0.35f + 0.72f * pocket);
                    float l = Mathf.Clamp01(0.04f + 0.38f * dry + 0.33f * lip + 0.53f * edge + 0.24f * fold - 0.35f * thread);
                    px[y * w + x] = new Color32((byte)(28 + 157 * l), (byte)(39 + 165 * l),
                                                  (byte)(74 + 156 * l), (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            return Upload(px, w, h, "Night mist");
        }

        static float Ease(float x) => Mathf.SmoothStep(0f, 1f, x);

        /// <summary>A haze band: soft, broad, thickest a little above its foot.</summary>
        static Texture2D Haze(int w, int h, int seed)
        {
            var r = new System.Random(seed);
            int[] cells = { 4, 8, 16 };
            var lats = new float[cells.Length][];
            for (int o = 0; o < cells.Length; o++) lats[o] = Lattice(cells[o], 6, r);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float band = Mathf.Exp(-Mathf.Pow((v - 0.32f) / 0.26f, 2f));
                for (int x = 0; x < w; x++)
                {
                    float n = Fbm(lats, cells, 5, x / (float)w, v);
                    float a = Mathf.Clamp01(0.35f + (n - 0.5f) * 1.6f) * band;
                    px[y * w + x] = new Color32(236, 238, 246, (byte)(a * 255f));
                }
            }
            return Upload(px, w, h, "Night haze");
        }

        static Texture2D Glow(int n)
        {
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Exp(-(dx * dx + dy * dy) * 3.4f) * Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            return Upload(px, n, n, "Night fog halo");
        }

        static Texture2D Upload(Color32[] px, int w, int h, string name)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }
    }
}
