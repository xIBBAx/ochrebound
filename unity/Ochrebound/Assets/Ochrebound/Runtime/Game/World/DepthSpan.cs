using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A painted thing that spans depth (owner, 24 Nov: "nothing should tear when the main characters walk ahead or
    /// back"): the market's red awning hangs from the pergola on the near plane and is tied to the post on the white
    /// house's roof in the mid-town. No flat plane can hold both ends, so it was torn between them on the walk. Here it
    /// is a grid mesh over its own painted pixels whose columns follow the camera by a share that runs from the near
    /// plane's (at the pergola) to the mid-town's (at the post): both ends stay where they are tied and the cloth
    /// foreshortens between them, as a real awning does when you walk past it. Its free hem breathes in the wind.
    /// Runs after the camera and the parallax planes (Cinemachine brain 0, ParallaxLayer 100).
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(150)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DepthSpan : MonoBehaviour
    {
        public Texture2D Texture;
        public Rect Uv = new Rect(0f, 0f, 1f, 1f);
        public Vector2 Min, Max;                 // the painted rect in the host plane's space, at the reference camera
        public float RefCamX;
        [Tooltip("Per column (Columns + 1): the share of the camera's travel it follows, beyond its host plane's own")]
        public float[] ColumnFactor;
        public int Rows = 6;
        [Tooltip("The free hem's breath in the wind: amplitude (m) and period (s)")]
        public float Ripple = 0.01f, RipplePeriod = 3.4f;
        MeshRenderer cloth; Mesh mesh; Vector3[] rest, work; ParallaxLayer hostLayer;
        static readonly List<DepthSpan> All = new List<DepthSpan>();

        /// <summary>Stills in the editor (LiveStills.Shoot) place every span for the camera they render from.</summary>
        public static void UpdateAll(float camX) { foreach (var d in All) if (d != null) d.Apply(camX); }

        void OnEnable()
        {
            if (ColumnFactor == null || ColumnFactor.Length < 2) return;
            int cols = ColumnFactor.Length - 1, rows = Mathf.Max(1, Rows);
            rest = new Vector3[(cols + 1) * (rows + 1)]; var uv = new Vector2[rest.Length]; var tris = new int[cols * rows * 6];
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols, v = r / (float)rows;
                    rest[r * (cols + 1) + c] = new Vector3(Mathf.Lerp(Min.x, Max.x, u), Mathf.Lerp(Min.y, Max.y, v), 0f);
                    uv[r * (cols + 1) + c] = new Vector2(Mathf.Lerp(Uv.xMin, Uv.xMax, u), Mathf.Lerp(Uv.yMin, Uv.yMax, v));
                }
            int k = 0;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int a = r * (cols + 1) + c, b = a + 1, d = a + cols + 1, e = d + 1;
                    tris[k++] = a; tris[k++] = d; tris[k++] = b; tris[k++] = b; tris[k++] = d; tris[k++] = e;
                }
            mesh = new Mesh { name = name + " (depth span)" };
            mesh.MarkDynamic();
            mesh.vertices = rest; mesh.uv = uv; mesh.triangles = tris;
            var colors = new Color[rest.Length]; for (int i = 0; i < colors.Length; i++) colors[i] = Color.white; mesh.colors = colors;
            mesh.RecalculateBounds(); var bb = mesh.bounds; bb.Expand(new Vector3(8f, 1f, 0f)); mesh.bounds = bb;
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = cloth = GetComponent<MeshRenderer>(); var mpb = new MaterialPropertyBlock(); mr.GetPropertyBlock(mpb);
            if (Texture != null) mpb.SetTexture("_MainTex", Texture);
            mr.SetPropertyBlock(mpb);
            work = new Vector3[rest.Length];
            if (!All.Contains(this)) All.Add(this);
            Apply(RefCamX);
        }

        void OnDisable()
        {
            All.Remove(this);
            if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null && Application.isPlaying) Apply(cam.transform.position.x, cam.transform.position.y);
        }

        public void Apply(float camX) => Apply(camX, float.NaN);

        /// <summary>The menu's turned view (MenuCameraRig). Each column follows the camera by its own share, so each has one true
        /// distance, D / (1 - share), and one place in the world that no walk can move: there the cloth really does run back
        /// from the pergola to the house. Called twice a frame, before and after its host plane is stood at its own depth.
        /// half: half the width of the street's own frame. A span that ends short of that frame was painted to be seen from in front of it: from
        /// far down the street its cloth would be drawn out into a board, so the turned view is without it there. Nobody sees it go.</summary>
        public static void StandAll(Vector3 eye, float D, float half, bool placed) { foreach (var d in All) if (d != null) d.Stand(eye, D, half, placed); }
        void Stand(Vector3 eye, float D, float half, bool placed)
        {
            if (mesh == null || work == null) return;
            int cols = ColumnFactor.Length - 1;
            if (placed)
            {
                for (int i = 0; i < work.Length; i++) work[i] = transform.InverseTransformPoint(work[i]);
                mesh.vertices = work; mesh.RecalculateBounds(); return;
            }
            Apply(eye.x, eye.y);
            float near = float.MaxValue; for (int i = 0; i < work.Length; i++) near = Mathf.Min(near, Mathf.Abs(transform.TransformPoint(work[i]).x - eye.x));
            cloth.forceRenderingOff = near > half + 0.4f;
            float fHost = hostLayer != null ? hostLayer.Factor : 0f;
            for (int i = 0; i < work.Length; i++)
            {
                float k = 1f / Mathf.Max(0.02f, 1f - fHost - ColumnFactor[i % (cols + 1)]); var p = transform.TransformPoint(work[i]);
                work[i] = new Vector3(eye.x + (p.x - eye.x) * k, eye.y + (p.y - eye.y) * k, D * (k - 1f) + p.z);
            }
        }

        /// <summary>camY given (play): the breathing camera's dolly (CameraBreath.PlaneShare) is taken per column too, each
        /// column at its own depth's share about the lens beyond the host plane's, so both tied ends stay on their planes
        /// while the frame breathes in.</summary>
        public void Apply(float camX, float camY)
        {
            if (mesh == null || rest == null) return;
            if (cloth.forceRenderingOff) cloth.forceRenderingOff = false;
            int cols = ColumnFactor.Length - 1, rows = Mathf.Max(1, Rows);
            float d = camX - RefCamX, t = LiveClock.Time;
            hostLayer ??= GetComponentInParent<ParallaxLayer>();
            float fHost = hostLayer != null ? hostLayer.Factor : 0f, shareHost = CameraBreath.PlaneShare(fHost);
            bool dolly = !float.IsNaN(camY) && CameraBreath.Dolly > 0f;
            Vector3 eye = dolly ? transform.InverseTransformPoint(new Vector3(camX, camY, 0f)) : Vector3.zero;
            for (int r = 0; r <= rows; r++)
            {
                float hem = Mathf.Clamp01(1f - r / (float)rows);       // row 0 is the bottom edge: the free hem
                for (int c = 0; c <= cols; c++)
                {
                    int i = r * (cols + 1) + c;
                    float u = c / (float)cols, tied = Mathf.Sin(Mathf.PI * u);     // both ends are tied
                    float breath = Ripple * hem * hem * tied * Mathf.Sin(t * Mathf.PI * 2f / RipplePeriod + u * 2.6f);
                    var v = new Vector3(rest[i].x + ColumnFactor[c] * d, rest[i].y + breath, 0f);
                    if (dolly)
                    {
                        float k = CameraBreath.PlaneShare(fHost + ColumnFactor[c]) / shareHost;
                        v.x = eye.x + (v.x - eye.x) * k; v.y = eye.y + (v.y - eye.y) * k;
                    }
                    work[i] = v;
                }
            }
            mesh.vertices = work;
            // the culling box must follow the cloth: Unity recomputes a mesh's bounds when triangles are assigned, not
            // vertices, so the box stayed where the awning was built while its far end walked away with the mid-town;
            // past camera x ~16.9 the box left the view with the cloth still on screen and the awning vanished, popping
            // back on the walk back (owner, 24 Nov 2026: "the net appears, then abruptly vanishes")
            mesh.RecalculateBounds();
        }
    }
}
