using System;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Painted cloth on a line (the laundry under the bridge's arches and down the alley, the dyer's red and blue lengths,
    /// a banner): the cut-out lies on a grid of Verlet particles. The top of the cloth (each column's first painted row: the
    /// line it hangs from, or the pole) is pinned; everything below is free, held to the drawing only by a soft pull toward
    /// its painted place that weakens with the depth it hangs below the pin, plus the grid's own distance constraints (so it
    /// never stretches or tears). The air is the street's WindField with the children's wakes: a gust band arriving from
    /// the left bellies the sheet out and lets it fall back; a child brushing past parts it. Position-based, 120 Hz fixed
    /// steps, deterministic for a given sequence. Drawn with the cut-out material (URP 2D lit, premultiplied).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class VerletCloth2D : MonoBehaviour, ILiveStep
    {
        public Vector3[] Rest;              // local metres (built by HeroFrameBuilder from the cut-out's opaque cells)
        public Vector2[] Uv;
        public int[] Triangles;
        public int Cols, Rows;              // grid vertices = (Cols + 1) x (Rows + 1)
        public float[] Hang;                // m each vertex hangs below its column's pin (0 = pinned)
        public Texture2D Texture;
        public float Stiffness = 60f;       // pull toward the drawing at the pin (1/s^2); falls off with hang depth
        public float HangSoft = 0.18f;      // m of hang over which the pull halves
        public float Drag = 1.3f;           // how strongly the cloth follows the air (1/s)
        public float Flutter = 0.06f;       // m/s^2 per m/s of air across: the ripple a sheet sheds
        public float WindGain = 1f, Damping = 0.985f;
        public int Iterations = 3;

        Mesh mesh;
        Vector3[] x, prev, work;
        Vector2[] airLat; MeshRenderer mr;
        float[] restLenH, restLenV;
        float acc, clock;
        // 60 Hz (owner, 24 Nov 2026: "butter-smooth, zero jitter"): at 120 Hz with the air sampled per vertex per step
        // the seven cloths (6,448 vertices) cost ~10 ms a step; two steps no longer fit a 60 fps frame, so the frame
        // stretched, the catch-up asked for more steps and the editor settled at ~290 ms a frame. Damping is rescaled
        // per step so the cloth loses the same share of its swing per second as before.
        const float Step = 1f / 60f;
        const int MaxStepsPerFrame = 3;     // a hitch never snowballs: time beyond this is let go

        void OnEnable()
        {
            if (Rest == null || Rest.Length == 0) return;
            mesh = new Mesh { name = name + " (verlet cloth)" };
            mesh.MarkDynamic();
            mesh.vertices = Rest; mesh.uv = Uv; mesh.triangles = Triangles;
            var cols = new Color[Rest.Length]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; mesh.colors = cols;
            mesh.RecalculateBounds(); var b = mesh.bounds; b.Expand(0.5f); mesh.bounds = b;
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>();
            var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb);
            if (Texture != null) mpb.SetTexture("_MainTex", Texture);
            r.SetPropertyBlock(mpb);
            LiveReset();
        }

        void OnDisable() { if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); } }

        int Id(int i, int j) => j * (Cols + 1) + i;

        public void LiveReset()
        {
            if (Rest == null || Rest.Length == 0) return;
            x = (Vector3[])Rest.Clone(); prev = (Vector3[])Rest.Clone(); work = new Vector3[Rest.Length];
            restLenH = new float[Rest.Length]; restLenV = new float[Rest.Length];
            for (int j = 0; j <= Rows; j++)
                for (int i = 0; i <= Cols; i++)
                {
                    int a = Id(i, j);
                    if (i < Cols) restLenH[a] = Vector3.Distance(Rest[a], Rest[Id(i + 1, j)]);
                    if (j < Rows) restLenV[a] = Vector3.Distance(Rest[a], Rest[Id(i, j + 1)]);
                }
            acc = 0f; clock = 0f; airLat = new Vector2[(Cols + 1) * 3];
            if (mesh != null) mesh.vertices = Rest;
        }

        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }

        public void LiveStep(float t, float dt)
        {
            if (x == null || mesh == null) { OnEnable(); if (x == null) return; }
            if (mr == null) mr = GetComponent<MeshRenderer>();
            // in play a cloth nobody can see holds still (it was simulated off screen at full cost)
            if (Application.isPlaying && mr != null && !mr.isVisible) { acc = 0f; return; }
            acc += Mathf.Clamp(dt, 0f, 0.25f);
            if (Application.isPlaying && acc > MaxStepsPerFrame * Step) acc = MaxStepsPerFrame * Step;
            if (acc < Step) return;
            var tr = transform;
            var bw = GlobalWindField.BaseAir * WindGain;
            var bl = tr.InverseTransformVector(new Vector3(bw.x, bw.y, 0f));
            Vector2 baseAir = new Vector2(bl.x, bl.y * 0.35f);
            // the air, once a frame, on a lattice: each column at its top, middle and hem (it varies over metres, not
            // centimetres); every vertex takes it interpolated down its column
            if (airLat == null || airLat.Length != (Cols + 1) * 3) airLat = new Vector2[(Cols + 1) * 3];
            int mid = Rows / 2;
            for (int i = 0; i <= Cols; i++)
            {
                airLat[i * 3 + 0] = AirLocal(tr, x[Id(i, 0)]) * WindGain;
                airLat[i * 3 + 1] = AirLocal(tr, x[Id(i, mid)]) * WindGain;
                airLat[i * 3 + 2] = AirLocal(tr, x[Id(i, Rows)]) * WindGain;
            }
            float damp = Mathf.Pow(Damping, Step * 120f);
            while (acc >= Step)
            {
                acc -= Step; clock += Step;
                for (int v = 0; v < x.Length; v++)
                {
                    float hang = Hang[v];
                    if (hang <= 0f) { x[v] = Rest[v]; prev[v] = Rest[v]; continue; }
                    Vector3 vel = (x[v] - prev[v]) / Step;
                    int ci = v % (Cols + 1), rj = v / (Cols + 1);
                    Vector2 air = rj <= mid
                        ? Vector2.Lerp(airLat[ci * 3], airLat[ci * 3 + 1], mid > 0 ? rj / (float)mid : 0f)
                        : Vector2.Lerp(airLat[ci * 3 + 1], airLat[ci * 3 + 2], (rj - mid) / (float)Mathf.Max(1, Rows - mid));
                    float expose = Mathf.Clamp01(hang / 0.25f);                          // the hem catches more than the hem's top
                    Vector2 rel = (air - baseAir) - (Vector2)vel;                        // the painting already hangs in the base breeze
                    Vector2 across = new Vector2(-rel.y, rel.x);
                    float ph = clock * 6.2831853f * 2.4f - (Rest[v].x * 9f + hang * 14f);
                    Vector2 a = rel * Drag * expose + across.normalized * (Flutter * rel.magnitude * Mathf.Sin(ph) * expose);
                    float k = Stiffness / (1f + hang / HangSoft);
                    a += (Vector2)(Rest[v] - x[v]) * k;
                    Vector3 next = x[v] + (x[v] - prev[v]) * damp + (Vector3)(a * (Step * Step));
                    prev[v] = x[v]; x[v] = next;
                }
                for (int it = 0; it < Iterations; it++)
                    for (int j = 0; j <= Rows; j++)
                        for (int i = 0; i <= Cols; i++)
                        {
                            int p = Id(i, j);
                            if (i < Cols) Satisfy(p, Id(i + 1, j), restLenH[p]);
                            if (j < Rows) Satisfy(p, Id(i, j + 1), restLenV[p]);
                        }
            }
            mesh.vertices = x; mesh.RecalculateBounds();   // the culling box follows the swinging cloth
        }

        void Satisfy(int a, int b, float rest)
        {
            bool fa = Hang[a] > 0f, fb = Hang[b] > 0f;
            if (!fa && !fb) return;
            Vector3 d = x[b] - x[a]; float l = d.magnitude;
            if (l < 1e-6f) return;
            float diff = (l - rest) / l;
            if (fa && fb) { x[a] += d * (0.5f * diff); x[b] -= d * (0.5f * diff); }
            else if (fa) x[a] += d * diff;
            else x[b] -= d * diff;
        }

        static Vector2 AirLocal(Transform tr, Vector3 local)
        {
            var w = tr.TransformPoint(local);
            var air = GlobalWindField.AirAt(w);
            var l = tr.InverseTransformVector(new Vector3(air.x, air.y, 0f));
            return new Vector2(l.x, l.y * 0.35f);
        }
    }
}
