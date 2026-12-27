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
        static readonly int BandRectId = Shader.PropertyToID("_BandRect"), VaultId = Shader.PropertyToID("_VaultTex"), FloorId = Shader.PropertyToID("_FloorTex");
        /// <summary>How deep the street over the arcade is, for the menu's turned views (metres): the openings are the
        /// mouths of real passages then (OchreBridgeVault.shader), one mesh for each stretch of the arcade.</summary>
        public const float VaultDepth = 5f;

        /// <summary>The passages' floor (m): as high as the lane outside them. It reaches past their far end, where a high eye still sees it, and
        /// past their walls, for whoever looks out of that end at a slant.</summary>
        const float FloorAt = -0.8f, FloorPast = 1.25f, FloorBeside = 2.5f;

        [Serializable] class ChunkJ { public string file; public float[] quad, tex; public int[] px; }
        [Serializable] class ArchJ { public int chunk; public float[] p; }
        [Serializable] class VaultsJ { public ArchJ[] arches; }
        [Serializable] class BandJ { public float ppm; public float[] band_y; public ChunkJ[] chunks; }

        readonly List<MeshRenderer> renderers = new List<MeshRenderer>(3);
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>(8);
        ArchJ[] vaults;
        Shader passage; Texture2D paving;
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
            var band = JsonUtility.FromJson<BandJ>(json.text); var vault = Resources.Load<Texture2D>("Atmosphere/vault_stone");
            var traced = Resources.Load<TextAsset>("Atmosphere/bridge_vaults"); passage = Resources.Load<Shader>("Shaders/OchreBridgeVault"); paving = Resources.Load<Texture2D>("Atmosphere/vault_floor");
            if (traced != null && passage != null) vaults = JsonUtility.FromJson<VaultsJ>(traced.text).arches;
            // just behind every L4 panel (the first panel takes the plane's lowest order), in front of the canyon mist
            int order = int.MaxValue, layer = 0;
            foreach (var sr in host.GetComponentsInChildren<SpriteRenderer>(true))
                if (sr.sortingOrder < order) { order = sr.sortingOrder; layer = sr.sortingLayerID; }
            if (order == int.MaxValue) order = -33;
            float y0 = band.band_y[0], y1 = band.band_y[1];
            int chunk = 0;
            foreach (var c in band.chunks)
            {
                var tex = Resources.Load<Texture2D>("Atmosphere/" + c.file);
                if (tex == null) { Debug.LogWarning($"[Ochrebound] bridge depth: {c.file} missing"); chunk++; continue; }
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
                if (vaults != null) { Passages(c, chunk, tex, vault, layer, order - 1, float.MinValue, TerraceEnds); Passages(c, chunk, tex, vault, layer, order - 1, TerraceEnds, PlatesEnd); Passages(c, chunk, tex, vault, layer, PastOrder, PlatesEnd, float.MaxValue); }
                chunk++;
            }
            Debug.Log($"[Ochrebound] bridge depth: {renderers.Count} quads along the arcade, order {order - 1}, depth ratio {DepthRatio}");
        }

        /// <summary>Along the street (m): the arches from here on are still seen, past the terrace's end, from the High Parapet
        /// (Menu.World.TerraceEnd), so they are drawn as a piece of their own.</summary>
        const float TerraceEnds = 52.3f; internal const string PassageName = "Bridge passages";

        /// <summary>Past here (m) the plates end and the bridge is the menu's own ("The street's end", tools/art/menuworld/arcade.py).
        /// That one is drawn before the plates, so what lies in its arches comes before it.</summary>
        const float PlatesEnd = 61.92f; const int PastOrder = -41;

        /// <summary>The arches of one stretch of the arcade, each its own outline drawn back under the street, and the floor it stands on
        /// (its normal's z says so; first, so that the walls stand over it where nothing tests their depth).</summary>
        void Passages(ChunkJ c, int chunk, Texture band, Texture stone, int layer, int order, float from, float to)
        {
            var at = new List<Vector3>(2400); var normal = new List<Vector3>(2400); var along = new List<Vector2>(2400); var own = new List<Vector2>(2400); var tri = new List<int>(7200);
            for (int k = 0; k < vaults.Length; k++)
            {
                if (vaults[k].chunk != chunk || vaults[k].p[0] < from || vaults[k].p[0] >= to) continue;
                var p = vaults[k].p; int n = p.Length / 2, first = at.Count; float s = 0f; var open = new Vector2(float.MaxValue, float.MinValue); for (int i = 0; i < n; i++) { open.x = Mathf.Min(open.x, p[2 * i]); open.y = Mathf.Max(open.y, p[2 * i]); } Vector2 Point(int i) { i = Mathf.Clamp(i, 0, n - 1); return new Vector2(p[2 * i], p[2 * i + 1]); }
                foreach (var (x, z) in new[] { (open.x - FloorBeside, 0f), (open.y + FloorBeside, 0f), (open.y + FloorBeside, FloorPast), (open.x - FloorBeside, FloorPast) }) { at.Add(new Vector3(x, FloorAt, z)); normal.Add(new Vector3(0f, 1f, 1f)); along.Add(new Vector2(0f, k)); own.Add(open); }
                tri.Add(first); tri.Add(first + 1); tri.Add(first + 2); tri.Add(first); tri.Add(first + 2); tri.Add(first + 3); first = at.Count;
                for (int i = 0; i < n; i++)
                {
                    Vector2 here = Point(i), way = (Point(i + 1) - Point(i - 1)).normalized; if (i > 0) s += Vector2.Distance(here, Point(i - 1));
                    for (int b = 0; b < 2; b++) { at.Add(new Vector3(here.x, here.y, b)); normal.Add(new Vector3(way.y, -way.x, 0f)); along.Add(new Vector2(s, k)); own.Add(open); }
                    if (i > 0) { int a = first + 2 * i; tri.Add(a - 2); tri.Add(a - 1); tri.Add(a); tri.Add(a); tri.Add(a - 1); tri.Add(a + 1); }
                }
            }
            if (at.Count == 0) return;
            var mesh = new Mesh { name = c.file + " passages", hideFlags = HideFlags.HideAndDontSave }; mesh.SetVertices(at); mesh.SetNormals(normal); mesh.SetUVs(0, along); mesh.SetUVs(1, own); mesh.SetTriangles(tri, 0);
            var box = mesh.bounds; box.Encapsulate(new Vector3(box.center.x, box.center.y, VaultDepth * FloorPast)); mesh.bounds = box; mesh.UploadMeshData(true); owned.Add(mesh);
            Passage(c, mesh, band, stone, null, layer, order);
            var scraps = from < PlatesEnd ? Resources.Load<Texture2D>("Atmosphere/bridge_scraps_" + chunk) : null; if (scraps != null) Passage(c, mesh, band, stone, scraps, layer, order + 5);      // and over the last plate, where the old backdrop is still painted in the openings
        }

        void Passage(ChunkJ c, Mesh mesh, Texture band, Texture stone, Texture scraps, int layer, int order)
        {
            var go = new GameObject($"{PassageName} ({c.file}{(scraps != null ? ", mouths" : "")})"); go.transform.SetParent(plane, false); go.transform.localPosition = Vector3.zero; go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(passage) { name = go.name, hideFlags = HideFlags.HideAndDontSave }; mat.SetTexture(BandTexId, band); if (stone != null) mat.SetTexture(VaultId, stone); if (paving != null) mat.SetTexture(FloorId, paving);
            mat.SetVector(BandRectId, new Vector4(c.tex[0], c.tex[1], c.tex[2], c.tex[3])); if (scraps != null) { mat.SetTexture("_ScrapTex", scraps); mat.SetFloat("_Over", 1f); mat.SetFloat("_Test", (float)UnityEngine.Rendering.CompareFunction.Always); } owned.Add(mat);
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.sortingLayerID = layer; mr.sortingOrder = order; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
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
