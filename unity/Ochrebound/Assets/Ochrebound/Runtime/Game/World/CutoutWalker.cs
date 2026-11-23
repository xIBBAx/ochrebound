using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A painted figure that walks (Panel 2's porter with his sack): a stride cycle on a SkinnedCutout's leg bones (two
    /// per leg: the thigh swings on a cosine, the knee folds through the swing phase), the pelvis rising twice a
    /// stride, the trunk leaning into the load, the head and sack following through (CutoutMotion's secondary springs);
    /// and it carries him along the road at the speed his stride covers, back and forth between two points with a
    /// pause and a turn at each end. The painting is mid-stride, so the cycle starts from its own pose.
    /// </summary>
    [ExecuteAlways]
    public sealed class CutoutWalker : MonoBehaviour, ILiveStep
    {
        public SkinnedCutout Cutout;
        public int FrontThigh = 4, FrontShin = 5, BackThigh = 6, BackShin = 7, Torso = 1, Load = 2, Head = 3;
        public float StrideLength = 1.45f;          // m covered per full cycle (two steps)
        public float Speed = 1.15f;                 // m/s
        public float ThighAmp = 24f, KneeAmp = 34f, Bob = 0.022f, Lean = 2.5f;
        public float XA, XB;                        // local x of the two ends of the walk
        public float Pause = 1.8f;
        public float Offset;
        Vector3 p0, s0; bool have;

        void OnEnable() { if (!have) { p0 = transform.localPosition; s0 = transform.localScale; have = true; } }
        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }
        void LateUpdate() { if (Application.isPlaying && Cutout != null) Cutout.Deform(); }
        public void LiveReset() { if (have) { transform.localPosition = p0; transform.localScale = s0; } }

        public void LiveStep(float t, float dt)
        {
            if (!have) OnEnable();
            if (Cutout == null || Cutout.Angles == null) return;
            float len = Mathf.Abs(XB - XA), leg = len / Mathf.Max(0.05f, Speed), cycle = 2f * (leg + Pause);
            // he starts where the painting put him, walking toward B
            float startU = Mathf.Clamp01((p0.x - XA) / Mathf.Max(0.01f, XB - XA)) * leg;
            float u = Mathf.Repeat(t + startU + Offset, cycle);
            float x, dir, walkT;
            if (u < leg) { x = Mathf.Lerp(XA, XB, u / leg); dir = 1f; walkT = u; }
            else if (u < leg + Pause) { x = XB; dir = 0f; walkT = leg; }
            else if (u < 2f * leg + Pause) { float k = (u - leg - Pause) / leg; x = Mathf.Lerp(XB, XA, k); dir = -1f; walkT = leg + (u - leg - Pause); }
            else { x = XA; dir = 0f; walkT = 0f; }
            float facing = dir != 0f ? dir : (u < leg + Pause ? 1f : -1f);
            // stride phase from distance walked (so the feet keep pace with the ground)
            float dist = dir == 0f ? 0f : walkT * Speed;
            float phi = dist / StrideLength * Mathf.PI * 2f;
            float elapsed = dir > 0f ? walkT : walkT - leg;                              // into this leg of the walk
            float w = dir == 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(elapsed, leg - elapsed) / 0.35f));
            // the painted pose is the front leg forward, the back leg behind: alpha = A cos(phi) per leg (forward +)
            float aF = ThighAmp * (Mathf.Cos(phi) - 1f), aB = -ThighAmp * (Mathf.Cos(phi) - 1f);
            float kF = -KneeAmp * Mathf.Max(0f, -Mathf.Sin(phi)), kB = -KneeAmp * Mathf.Max(0f, Mathf.Sin(phi));
            var A = Cutout.Angles;
            void Set(int b, float v) { if (b >= 0 && b < A.Length) A[b] = v; }
            for (int i = 0; i < A.Length; i++) A[i] = 0f;
            Set(FrontThigh, aF * w); Set(FrontShin, kF * w); Set(BackThigh, aB * w); Set(BackShin, kB * w);
            Set(Torso, -Lean * w + 0.8f * Mathf.Sin(phi * 2f) * w);
            Set(Load, 1.4f * Mathf.Sin(phi * 2f + 0.6f) * w);
            Set(Head, -0.9f * Mathf.Sin(phi * 2f + 1.1f) * w);
            float bob = Bob * (0.5f - 0.5f * Mathf.Cos(phi * 2f)) * w;
            transform.localPosition = new Vector3(x, p0.y + bob, p0.z);
            transform.localScale = new Vector3(Mathf.Abs(s0.x) * facing, s0.y, s0.z);
            Cutout.Deform();
        }
    }
}
