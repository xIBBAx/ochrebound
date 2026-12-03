using System;
using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The painted recesses have depth (3 Dec 2026, owner: "giving 2D platformer games a 3D REALISTIC feeling"). The Door
    /// stands back in its stone pillar, the bakery's fire burns inside its brick arch, two mid-town arches open onto
    /// passages; on the plates all of them were paint on one flat sheet. tools/art/facade_relief.py gives each opening one
    /// rigid back plane at its own depth (and, where the painter drew a reveal, the ramp of that reveal), as a small RGBA
    /// crop per plate (Resources/Atmosphere/relief_*.png + facade_relief.json). This binds each crop to its plate (a
    /// property block: the plates share one material) and tells Shaders/FacadeRelief.hlsl, inside WorldLit, how the eye
    /// stands: the same lens as the walkway bridge's thickness (BridgeDepth.DepthRatio, with the breathing dolly). As the
    /// camera passes, what is inside an opening slides behind its frame and the frame's inner face turns into view
    /// (Shaders/RevealedFace.hlsl draws that face). Walls never move: a pixel outside every opening is one compare and out.
    /// Steps by tier (the street's own): 12 Painterly High, 10 Balanced, 8 Laptop Cool, 6 Eco. Eased out on the High
    /// Parapet (the street is hidden there) and back in on the way down.
    /// </summary>
    [DefaultExecutionOrder(127)]   // after ParallaxLayer (120) and BridgeDepth (126) have placed the planes and the eye
    public sealed class FacadeDepth : MonoBehaviour
    {
        /// <summary>Metres of screen offset per metre of recess per metre from the eye: the street's lens (BridgeDepth).</summary>
        public static float DepthRatio => BridgeDepth.DepthRatio;
        /// <summary>Seconds to ease the recesses in or out (the parapet climb hides the street over a longer span).</summary>
        public const float EaseSeconds = 0.6f;

        public static FacadeDepth Instance { get; private set; }
        /// <summary>Plates carrying a crop (tests: every listed plate was found and bound).</summary>
        public int PlatesBound => bound.Count;
        /// <summary>Each plate's crop as bound (tests: where the shader may move paint at all).</summary>
        public IReadOnlyList<Binding> Bindings => bound;
        public int PlatesListed { get; private set; }
        public int Pockets { get; private set; }
        public int Steps => steps;
        public float Strength => strength;
        /// <summary>The eye the shaders were last given (x depth ratio, y steps, z strength).</summary>
        public Vector4 Eye { get; private set; }

        public static readonly int EyeId = Shader.PropertyToID("_OchreFacadeEye");
        public static readonly int ReliefTexId = Shader.PropertyToID("_ReliefTex");
        public static readonly int ReliefRectId = Shader.PropertyToID("_ReliefRect");
        public static readonly int ReliefUvPerMId = Shader.PropertyToID("_ReliefUvPerM");
        public static readonly int ReliefStoneId = Shader.PropertyToID("_ReliefStone");

        [Serializable] public sealed class PlateJ { public string texture, file, renderer, plane; public float[] rect, stone; public int[] px; }
        [Serializable] public sealed class PocketJ { public string name, plane; public float[] centre, stone; public float depth; }
        [Serializable] public sealed class ReliefJ { public float rmax; public PlateJ[] plates; public PocketJ[] pockets; }

        public struct Binding { public SpriteRenderer Renderer; public Texture2D Relief; public Vector4 Rect, UvPerM, Stone; public string Plate; }

        readonly List<Binding> bound = new List<Binding>(8);
        int steps = 12;
        float strength, target = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null) return;
            var go = new GameObject("Facade depth (the painted recesses)");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<FacadeDepth>();
        }

        /// <summary>Read facade_relief.json and bind every listed crop to its plate in the open scene (also used by the
        /// editor's stills, outside Play mode). Returns the bindings; problems are logged as warnings, never swallowed.</summary>
        public static List<Binding> Bind(out ReliefJ data)
        {
            var list = new List<Binding>(8);
            data = null;
            var json = Resources.Load<TextAsset>("Atmosphere/facade_relief");
            if (json == null) { Debug.LogWarning("[Ochrebound] facade depth: Resources/Atmosphere/facade_relief.json is missing"); return list; }
            data = JsonUtility.FromJson<ReliefJ>(json.text);
            if (data == null || data.plates == null || data.rmax <= 0f) { Debug.LogWarning("[Ochrebound] facade depth: facade_relief.json has no plates"); return list; }
            var mpb = new MaterialPropertyBlock();
            foreach (var p in data.plates)
            {
                var tex = Resources.Load<Texture2D>("Atmosphere/" + p.file);
                var host = string.IsNullOrEmpty(p.plane) ? null : GameObject.Find(p.plane);
                if (tex == null || host == null) { Debug.LogWarning($"[Ochrebound] facade depth: {p.file} (texture {tex != null}, plane '{p.plane}' {host != null})"); continue; }
                SpriteRenderer sr = null;
                foreach (var r in host.GetComponentsInChildren<SpriteRenderer>(true))
                    if (r.name == p.renderer && r.sprite != null && r.sprite.texture != null) { sr = r; break; }
                if (sr == null) { Debug.LogWarning($"[Ochrebound] facade depth: no plate '{p.renderer}' under '{p.plane}'"); continue; }
                var sp = sr.sprite;
                if (p.px == null || p.px.Length < 4 || p.rect == null || p.rect.Length < 4) { Debug.LogWarning($"[Ochrebound] facade depth: {p.file} has no crop"); continue; }
                // the plate's uv per metre as drawn: the sprite's share of its texture over its size in the world
                var size = Vector2.Scale(sp.bounds.size, new Vector2(Mathf.Abs(sr.transform.lossyScale.x), Mathf.Abs(sr.transform.lossyScale.y)));
                if (size.x < 1e-3f || size.y < 1e-3f) { Debug.LogWarning($"[Ochrebound] facade depth: plate '{p.renderer}' has no size"); continue; }
                var uvPerM = new Vector2(sp.rect.width / sp.texture.width / size.x, sp.rect.height / sp.texture.height / size.y);
                var layer = sr.GetComponentInParent<ParallaxLayer>();
                float share = Mathf.Clamp01(1f - (layer != null ? layer.Factor : 0f));
                var b = new Binding
                {
                    Renderer = sr, Relief = tex, Plate = p.renderer,
                    Rect = new Vector4(p.rect[0], p.rect[1], p.rect[2], p.rect[3]),
                    UvPerM = new Vector4(uvPerM.x, uvPerM.y, data.rmax, share),
                    // the frames' measured stone, already linear (a vector, so no colour-space conversion touches it)
                    Stone = p.stone != null && p.stone.Length >= 3 ? new Vector4(p.stone[0], p.stone[1], p.stone[2], 0f) : new Vector4(0.6f, 0.5f, 0.4f, 0f),
                };
                sr.GetPropertyBlock(mpb);
                mpb.SetTexture(ReliefTexId, tex);
                mpb.SetVector(ReliefRectId, b.Rect);
                mpb.SetVector(ReliefUvPerMId, b.UvPerM);
                mpb.SetVector(ReliefStoneId, b.Stone);
                sr.SetPropertyBlock(mpb);
                list.Add(b);
            }
            return list;
        }

        /// <summary>Take the bindings off again (the editor's stills restore the scene as they found it).</summary>
        public static void Unbind(List<Binding> list)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var b in list)
            {
                if (b.Renderer == null) continue;
                b.Renderer.GetPropertyBlock(mpb);
                mpb.SetVector(ReliefRectId, Vector4.zero);
                b.Renderer.SetPropertyBlock(mpb);
            }
            Shader.SetGlobalVector(EyeId, Vector4.zero);
        }

        /// <summary>March steps for a tier.</summary>
        public static int StepsFor(QualityTier t) => t switch
        {
            QualityTier.Eco => 6,
            QualityTier.LaptopCool => 8,
            QualityTier.Balanced => 10,
            _ => 12,
        };

        /// <summary>The eye for the shaders: the street's lens brought nearer by the breathing dolly.</summary>
        public static Vector4 EyeFor(int steps, float strength, float dolly) =>
            new Vector4(DepthRatio / Mathf.Max(0.5f, 1f - dolly), steps, Mathf.Clamp01(strength), 0f);

        void Awake()
        {
            Instance = this;
            Shader.SetGlobalVector(EyeId, Vector4.zero);
            bound.AddRange(Bind(out var data));
            PlatesListed = data != null && data.plates != null ? data.plates.Length : 0;
            Pockets = data != null && data.pockets != null ? data.pockets.Length : 0;
            if (bound.Count < PlatesListed) Debug.LogWarning($"[Ochrebound] facade depth: {bound.Count} of {PlatesListed} plates bound");
            strength = 0f;
            Debug.Log($"[Ochrebound] facade depth: {Pockets} recesses on {bound.Count} plates, depth ratio {DepthRatio}");
        }

        void OnEnable()
        {
            PerformanceGovernor.Changed += ApplyTier;
            ApplyTier();
        }

        void OnDisable()
        {
            PerformanceGovernor.Changed -= ApplyTier;
            Shader.SetGlobalVector(EyeId, Vector4.zero);
            Eye = Vector4.zero;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void ApplyTier()
        {
            var tier = PerformanceGovernor.StoodDown ? QualityTier.PainterlyHigh : PerformanceGovernor.ActiveTier;
            steps = StepsFor(tier);
        }

        void LateUpdate()
        {
            if (bound.Count == 0) return;
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            target = onParapet ? 0f : 1f;
            // scaled time: the pause holds the street exactly as it is (the eye does not move in the pause either)
            strength = Mathf.MoveTowards(strength, target, Time.deltaTime / EaseSeconds);
            Eye = EyeFor(steps, strength, CameraBreath.Dolly);
            Shader.SetGlobalVector(EyeId, Eye);
        }
    }
}
