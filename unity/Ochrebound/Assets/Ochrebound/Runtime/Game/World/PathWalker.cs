using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A tiny far figure (a walker, a handcart) going about its day along a painted deck: back and forth between two
    /// points with a pause at each end, a step bob, and facing its way. Pure function of the clock.
    /// </summary>
    [ExecuteAlways]
    public sealed class PathWalker : MonoBehaviour, ILiveStep
    {
        public Vector2 A, B;                        // plane-local
        public float Speed = 0.35f, Pause = 2.5f, BobHeight = 0.006f, StepHz = 2.2f, Offset;
        Vector3 scale0; bool have;
        void OnEnable() { if (!have) { scale0 = transform.localScale; have = true; } }
        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }
        public void LiveReset() { }
        public void LiveStep(float t, float dt)
        {
            if (!have) OnEnable();
            float len = Vector2.Distance(A, B), leg = len / Mathf.Max(0.01f, Speed), cycle = 2f * (leg + Pause);
            float u = Mathf.Repeat(t + Offset * cycle, cycle);
            float s; float dir;
            if (u < leg) { s = u / leg; dir = 1f; }
            else if (u < leg + Pause) { s = 1f; dir = 0f; }
            else if (u < 2f * leg + Pause) { s = 1f - (u - leg - Pause) / leg; dir = -1f; }
            else { s = 0f; dir = 0f; }
            var p = Vector2.Lerp(A, B, Mathf.SmoothStep(0f, 1f, s) * 0.15f + s * 0.85f);
            float bob = dir != 0f ? BobHeight * Mathf.Abs(Mathf.Sin(t * StepHz * Mathf.PI)) : 0f;
            transform.localPosition = new Vector3(p.x, p.y + bob, transform.localPosition.z);
            float face = dir != 0f ? dir * Mathf.Sign(B.x - A.x) : (s > 0.5f ? -1f : 1f) * Mathf.Sign(B.x - A.x);
            transform.localScale = new Vector3(Mathf.Abs(scale0.x) * face, scale0.y, scale0.z);
        }
    }
}
