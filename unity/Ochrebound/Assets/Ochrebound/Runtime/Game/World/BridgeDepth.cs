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
    /// The walkway bridge has thickness (2 Dec 2026, owner: "giving 2D platformer games a 3D REALISTIC feeling ... the
    /// bridge especially"). The arcade under the street is painted flat on the four street plates, its arches holes in
    /// them, so from any place on the street every opening looked straight through, the way a cardboard cut-out does.
    /// A stone bridge seen from its side shows the inner faces of its piers turning into view as you pass: an arch to
    /// your right shows its far pier's face, square in front of you it shows none, to your left the other one. This
    /// lays the joined bridge band (tools/art/bridge_depth.py: the four plates composited end to end, no seams) on
    /// quads just behind the plates, in the street plane's own metres, and each frame tells OchreBridgeDepth.shader
    /// where the eye is; the shader marches every opening's pixel through the bridge's depth and draws the stone it
    /// meets, lit by the same lights as the plates. One bridge from end to end, the same depth everywhere.
    /// Hidden on the High Parapet with the street; 12 taps a pixel, 6 on Eco (the street's own tiers).
    /// </summary>
    [DefaultExecutionOrder(126)]   // after ParallaxLayer (120) has placed the street plane this frame
    public sealed class BridgeDepth : MonoBehaviour
    {
        /// <summary>Bridge thickness over the eye's distance from the street plane: about 1 m of stone seen from about
        /// 18 m (the street's lens). At the edge of a 1080p frame an opening shows ~0.4 m of its far pier.</summary>
        public const float DepthRatio = 0.055f;

        public static BridgeDepth Instance { get; private set; }
        public int Quads => renderers.Count;
        public bool Shown => renderers.Count > 0 && renderers[0] != null && renderers[0].enabled;

        static readonly int EyeId = Shader.PropertyToID("_OchreBridgeEye");
        static readonly int BandTexId = Shader.PropertyToID("_BandTex");
        static readonly int BandRectId = Shader.PropertyToID("_BandRect");

        [Serializable] class ChunkJ { public string file; public float[] quad, tex; public int[] px; }
        [Serializable] class BandJ { public float ppm; public float[] band_y; public ChunkJ[] chunks; }

        readonly List<MeshRenderer> renderers = new List<MeshRenderer>(3);
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>(8);
        Transform plane;
        Transform cam;
        int steps = 12;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null) return;
            var go = new GameObject("Bridge depth");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<BridgeDepth>();
        }

        void Awake()
        {
            Instance = this;
            Shader.SetGlobalVector(EyeId, Vector4.zero);
            var host = GameObject.Find("Plane L4");
            var shader = Resources.Load<Shader>("Shaders/OchreBridgeDepth");
            var json = Resources.Load<TextAsset>("Atmosphere/bridge_depth");
            if (host == null || shader == null || json == null)
            {
                Debug.LogWarning($"[Ochrebound] bridge depth skipped (street plane {host != null}, shader {shader != null}, band {json != null})");
                return;
            }
            plane = host.transform;
            var band = JsonUtility.FromJson<BandJ>(json.text);
            // just behind every L4 panel (the first panel takes the plane's lowest order), in front of the canyon mist
            int order = int.MaxValue, layer = 0;
            foreach (var sr in host.GetComponentsInChildren<SpriteRenderer>(true))
                if (sr.sortingOrder < order) { order = sr.sortingOrder; layer = sr.sortingLayerID; }
            if (order == int.MaxValue) order = -33;
            float y0 = band.band_y[0], y1 = band.band_y[1];
            foreach (var c in band.chunks)
            {
                var tex = Resources.Load<Texture2D>("Atmosphere/" + c.file);
                if (tex == null) { Debug.LogWarning($"[Ochrebound] bridge depth: {c.file} missing"); continue; }
                var go = new GameObject($"Bridge depth ({c.file})");
                go.transform.SetParent(plane, false);
                go.transform.localPosition = Vector3.zero;
                var mesh = new Mesh { name = c.file, hideFlags = HideFlags.HideAndDontSave };
                float qa = c.quad[0], qb = c.quad[1];
                mesh.vertices = new[] { new Vector3(qa, y0), new Vector3(qb, y0), new Vector3(qb, y1), new Vector3(qa, y1) };
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mesh.RecalculateBounds();
                owned.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mat = new Material(shader) { name = $"Bridge depth ({c.file})", hideFlags = HideFlags.HideAndDontSave };
                mat.SetTexture(BandTexId, tex);
                mat.SetVector(BandRectId, new Vector4(c.tex[0], c.tex[1], c.tex[2], c.tex[3]));
                owned.Add(mat);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.sortingLayerID = layer;
                mr.sortingOrder = order - 1;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                renderers.Add(mr);
            }
            Debug.Log($"[Ochrebound] bridge depth: {renderers.Count} quads along the arcade, order {order - 1}, depth ratio {DepthRatio}");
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
        }

        void OnDestroy()
        {
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
            if (Instance == this) Instance = null;
        }

        void ApplyTier()
        {
            var tier = PerformanceGovernor.StoodDown ? QualityTier.PainterlyHigh : PerformanceGovernor.ActiveTier;
            steps = tier == QualityTier.Eco ? 6 : 12;
        }

        void LateUpdate()
        {
            if (plane == null || renderers.Count == 0) return;
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null && renderers[i].enabled == onParapet) renderers[i].enabled = !onParapet;
            if (onParapet) return;
            if (cam == null) { var m = Camera.main; if (m == null) return; cam = m.transform; }
            // the eye in the street plane's own metres (the plane shakes with a tremor and cranes on the climb); the
            // breathing camera's dolly brings the eye nearer, so the same stone shows a little more of its depth
            Vector3 eye = plane.InverseTransformPoint(cam.position);
            float k = DepthRatio / Mathf.Max(0.5f, 1f - CameraBreath.Dolly);
            Shader.SetGlobalVector(EyeId, new Vector4(eye.x, eye.y, k, steps));
        }
    }
}
