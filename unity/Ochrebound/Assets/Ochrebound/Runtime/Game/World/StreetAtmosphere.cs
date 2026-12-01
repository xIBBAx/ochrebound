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
    ///   1. True 2.5D Foreground Depth Framing (>1.0x parallax, Factor -0.22): three softly out-of-focus bokeh
    ///      silhouettes (hanging fig bough upper-right, weathered coping ivy lower-edge, draped ochre eave upper-left)
    ///      strictly framing district transitions in top/bottom outer margins so they NEVER obscure Ishia, Kai,
    ///      stair footing, or inked E prompts at 16:9 or 21:9.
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
        struct FgPiece
        {
            public SpriteRenderer Renderer;
            public Transform Transform;
            public float BaseLocalX;
            public bool PinTop;      // true = flush with top frame border, false = flush with bottom border
            public bool Painted;     // true = Resources/Atmosphere painted bokeh texture, false = procedural mask
            public float Alpha;
        }
        readonly Ripple[] ripples = new Ripple[2];
        int nextRipple;

        Material puddleMat, mistMat;
        Mesh puddleMesh, mistMesh;
        MeshRenderer puddleMr, mistMr;
        readonly List<FgPiece> fgPieces = new List<FgPiece>(3);
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>(14);
        GameObject fgRoot, mistRoot;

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
            }
            else Debug.LogWarning("[Ochrebound] Resources/Shaders/OchreMicroFX is missing: puddle and aqueduct mist skipped");
            BuildForegroundFraming();
        }

        void OnEnable()
        {
            FootstepSurfaceFX.Planted += OnFootPlanted;
            PerformanceGovernor.Changed += ApplyTier;
            SettingsService.Changed += ApplyTier;
            ApplyTier();
        }

        void OnDisable()
        {
            FootstepSurfaceFX.Planted -= OnFootPlanted;
            PerformanceGovernor.Changed -= ApplyTier;
            SettingsService.Changed -= ApplyTier;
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
            // One distant living atmospheric plate behind Old Kiln Square & the aqueduct arches (Factor 0.72)
            mistRoot = new GameObject("Aqueduct valley mist (L1.5)");
            mistRoot.transform.SetParent(transform, false);
            var pl = mistRoot.AddComponent<ParallaxLayer>();
            pl.Factor = 0.72f;
            pl.VerticalFactor = 0.72f;
            pl.Scale = 1f;
            pl.Offset = Vector2.zero;

            var quad = new GameObject("Valley mist ribbon");
            quad.transform.SetParent(mistRoot.transform, false);
            // ParallaxLayer world = 0.72 * cam + local -> at cam (28, 3.81), local (8.5, 1.95) sits cleanly at world (28.66, 4.69) along the aqueduct horizon
            quad.transform.localPosition = new Vector3(8.5f, 1.95f, 0f);
            mistMesh = MakeQuad("Aqueduct mist quad", 34f, 2.45f);
            quad.AddComponent<MeshFilter>().sharedMesh = mistMesh;
            mistMat = new Material(shader) { name = "Aqueduct mist (live)", hideFlags = HideFlags.HideAndDontSave };
            owned.Add(mistMat);
            mistMat.SetColor(TintId, new Color(0.96f, 0.89f, 0.79f, 1f));
            mistMat.SetFloat(AlphaId, 0.26f);
            mistMat.SetFloat(MotionId, 1f);
            mistMat.SetFloat(ModeId, 1f);

            mistMr = quad.AddComponent<MeshRenderer>();
            mistMr.sharedMaterial = mistMat;
            mistMr.sortingOrder = -74;     // behind L2 aqueduct & mid-town, in front of far valley L1
            mistMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mistMr.receiveShadows = false;
        }

        void BuildForegroundFraming()
        {
            // True >1.0x foreground parallax (Factor = -0.22 moves 1.22x faster than street plane L4 across the lens)
            fgRoot = new GameObject("Foreground bokeh framing (L5+)");
            fgRoot.transform.SetParent(transform, false);
            var pl = fgRoot.AddComponent<ParallaxLayer>();
            pl.Factor = -0.22f;
            pl.VerticalFactor = 0f;
            pl.Scale = 1f;
            pl.Offset = Vector2.zero;

            // ParallaxLayer: worldX = -0.22 * camX + localX. Vertical edge is pinned dynamically in LateUpdate so zoom never detaches them.
            // 1. Upper hanging fig bough framing Door -> Artisans transition (clear of opening frame camX=15.5, glides in across Artisans' Lane)
            AddForegroundPiece("FG bokeh fig bough", "Atmosphere/fg_bough", 4.10f, 26.8f, true, 0.58f, () => MakeBoughSprite(256, 160));
            // 2. Lower weathered stone coping & creeping ivy east of Old Kiln Square well (strictly below boots y=2.0 and clear of well puddle at 33.1)
            AddForegroundPiece("FG bokeh coping ivy", "Atmosphere/fg_coping", 3.45f, 48.8f, false, 0.50f, () => MakeCopingIvySprite(256, 128));
            // 3. Upper draped ochre awning/eave framing the far eastern Walled-Up Arch (clear of the Queen's silhouette!)
            AddForegroundPiece("FG bokeh ochre eave", "Atmosphere/fg_eave", 4.15f, 73.2f, true, 0.54f, () => MakeEaveFringeSprite(256, 150));
        }

        void AddForegroundPiece(string name, string resourcePath, float worldWidth, float localX, bool pinTop, float paintedAlpha, System.Func<Sprite> fallback)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            Sprite sp;
            bool painted = false;
            Vector3 scale = Vector3.one;
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                float ppu = tex.width / Mathf.Max(0.5f, worldWidth);
                sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, pinTop ? 1f : 0f), ppu);
                sp.hideFlags = HideFlags.HideAndDontSave;
                owned.Add(sp);
                painted = true;
            }
            else
            {
                sp = fallback();
                scale = new Vector3(worldWidth * 0.75f, pinTop ? 1.55f : 1.05f, 1f);
            }

            var go = new GameObject(name);
            go.transform.SetParent(fgRoot.transform, false);
            go.transform.localPosition = new Vector3(localX, pinTop ? 7.66f : -0.04f, 0f);
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = painted ? new Color(1f, 1f, 1f, paintedAlpha) : new Color(0.16f, 0.13f, 0.11f, 0.56f);
            sr.sortingOrder = 22;   // near foreground, strictly pinned to outer top/bottom borders away from children & E cues
            fgPieces.Add(new FgPiece { Renderer = sr, Transform = go.transform, BaseLocalX = localX, PinTop = pinTop, Painted = painted, Alpha = painted ? paintedAlpha : 0.54f });
        }

        Sprite MakeBoughSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "FG fig bough", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[w * h];
            // Softly defocussed hanging fig leaf clusters anchored to the top edge (feathered out-of-focus bokeh silhouette)
            Vector4[] blobs =
            {
                new Vector4(0.18f, 0.94f, 0.24f, 0.32f), new Vector4(0.36f, 0.82f, 0.22f, 0.34f),
                new Vector4(0.55f, 0.88f, 0.26f, 0.36f), new Vector4(0.74f, 0.78f, 0.22f, 0.34f),
                new Vector4(0.88f, 0.92f, 0.18f, 0.28f), new Vector4(0.46f, 0.64f, 0.14f, 0.24f),
                new Vector4(0.66f, 0.58f, 0.13f, 0.22f),
            };
            PaintBokehBlobs(px, w, h, blobs, true, false);
            tex.SetPixels32(px); tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Mathf.Max(w, h));
            sp.hideFlags = HideFlags.HideAndDontSave;
            owned.Add(tex); owned.Add(sp);
            return sp;
        }

        Sprite MakeCopingIvySprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "FG coping ivy", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[w * h];
            // Softly defocussed low stone parapet corner & trailing ivy rising gently along the bottom frame border
            Vector4[] blobs =
            {
                new Vector4(0.22f, 0.12f, 0.28f, 0.34f), new Vector4(0.42f, 0.18f, 0.24f, 0.38f),
                new Vector4(0.58f, 0.26f, 0.20f, 0.34f), new Vector4(0.74f, 0.16f, 0.24f, 0.32f),
                new Vector4(0.34f, 0.42f, 0.12f, 0.24f), new Vector4(0.52f, 0.48f, 0.11f, 0.22f),
            };
            PaintBokehBlobs(px, w, h, blobs, false, true);
            tex.SetPixels32(px); tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Mathf.Max(w, h));
            sp.hideFlags = HideFlags.HideAndDontSave;
            owned.Add(tex); owned.Add(sp);
            return sp;
        }

        Sprite MakeEaveFringeSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "FG ochre eave", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[w * h];
            // Draped terracotta/ochre awning corner & roof tile edge descending softly from the top border
            Vector4[] blobs =
            {
                new Vector4(0.20f, 0.96f, 0.28f, 0.28f), new Vector4(0.45f, 0.90f, 0.30f, 0.32f),
                new Vector4(0.68f, 0.84f, 0.26f, 0.36f), new Vector4(0.84f, 0.72f, 0.18f, 0.34f),
                new Vector4(0.30f, 0.76f, 0.16f, 0.22f),
            };
            PaintBokehBlobs(px, w, h, blobs, true, false);
            tex.SetPixels32(px); tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Mathf.Max(w, h));
            sp.hideFlags = HideFlags.HideAndDontSave;
            owned.Add(tex); owned.Add(sp);
            return sp;
        }

        static void PaintBokehBlobs(Color32[] px, int w, int h, Vector4[] blobs, bool pinTop, bool pinBottom)
        {
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float edgeV = pinTop ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, 0.38f, v))
                            : pinBottom ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.94f, 0.58f, v))
                            : 1f;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float edgeU = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.16f, u)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.98f, 0.84f, u));
                    float acc = 0f;
                    for (int i = 0; i < blobs.Length; i++)
                    {
                        var b = blobs[i];
                        float dx = (u - b.x) / b.z, dy = (v - b.y) / b.w;
                        float wobble = 0.08f * Mathf.Sin((u * 14f + i * 2.1f)) + 0.06f * Mathf.Cos((v * 11f - i * 1.7f));
                        float d = Mathf.Sqrt(dx * dx + dy * dy) + wobble;
                        acc += Mathf.Exp(-d * d * 2.1f);
                    }
                    // Smooth bokeh optical feathering (soft out-of-focus edge, never crisp cutout)
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.92f, acc)) * edgeU * edgeV;
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(a)));
                }
            }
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

        void ApplyTier()
        {
            bool eco = !PerformanceGovernor.StoodDown && PerformanceGovernor.ActiveTier == QualityTier.Eco;
            bool reduced = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            float motion = (eco || reduced) ? 0f : 1f;
            if (mistMat != null) mistMat.SetFloat(MotionId, motion);
            if (puddleMat != null) puddleMat.SetFloat(MotionId, reduced ? 0f : 1f);
        }

        void LateUpdate()
        {
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            if (puddleMr != null && puddleMr.enabled == onParapet) puddleMr.enabled = !onParapet;
            if (mistMr != null && mistMr.enabled == onParapet) mistMr.enabled = !onParapet;
            for (int i = 0; i < fgPieces.Count; i++)
                if (fgPieces[i].Renderer != null && fgPieces[i].Renderer.enabled == onParapet) fgPieces[i].Renderer.enabled = !onParapet;
            if (onParapet) return;

            float now = LiveClock.Time;
            var r0 = ripples[0];
            var r1 = ripples[1];
            Shader.SetGlobalVector(Ripple0Id, new Vector4(r0.U, r0.V, now - r0.StartTime, r0.Strength));
            Shader.SetGlobalVector(Ripple1Id, new Vector4(r1.U, r1.V, now - r1.StartTime, r1.Strength));

            // Harmonize foreground bokeh silhouettes with the active Hour of the Quarter, live camera border & gentle wind sway
            var sl = SceneLighting.Instance;
            var cam = Camera.main;
            float camTop = cam != null ? cam.transform.position.y + cam.orthographicSize + 0.04f : 7.66f;
            float camBot = cam != null ? cam.transform.position.y - cam.orthographicSize - 0.04f : -0.04f;
            float wind = GlobalWindField.Instance != null ? GlobalWindField.Instance.EffectiveCalm : 1f;
            bool reduced = SettingsService.Current != null && SettingsService.Current.ReducedMotion;

            // Painted textures already carry deep shaded olive/umber/terracotta pigments; tint gently so they harmonize with H moods without crushing to black
            Color paintedTint = sl != null
                ? Color.Lerp(Color.white, new Color(
                    Mathf.Clamp01(sl.ShadowCool.r * 1.15f + 0.28f),
                    Mathf.Clamp01(sl.ShadowCool.g * 1.15f + 0.25f),
                    Mathf.Clamp01(sl.ShadowCool.b * 1.15f + 0.20f)), 0.38f)
                : Color.white;
            Color fallbackDark = sl != null ? Color.Lerp(new Color(0.14f, 0.12f, 0.10f), sl.ShadowCool * 0.58f, 0.65f) : new Color(0.15f, 0.13f, 0.11f);

            for (int i = 0; i < fgPieces.Count; i++)
            {
                var p = fgPieces[i];
                if (p.Renderer == null) continue;
                var c = p.Painted ? paintedTint : fallbackDark;
                p.Renderer.color = new Color(c.r, c.g, c.b, p.Alpha);
                float sway = (!reduced && wind > 0.01f && p.PinTop) ? Mathf.Sin(now * (0.65f + i * 0.18f) + i * 2.1f) * 0.05f * Mathf.Min(wind, 1.6f) : 0f;
                float edgeY = p.PinTop ? camTop : camBot;
                p.Transform.localPosition = new Vector3(p.BaseLocalX + sway, edgeY, 0f);
            }
        }
    }
}
