using System;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The work and the small life of a painted figure (Hero Frame): channels that turn a SkinnedCutout's bones. Sine for
    /// breath and sway; Stroke for a working cycle (the pressman's pull: lean in over a third, hold, ease back, rest);
    /// Gesture for the occasional head turn or hand raised while talking, at seeded, irregular intervals with an ease, a
    /// hold and a recovery. A follower (the press screw) can ride the stroke.
    /// </summary>
    [ExecuteAlways]
    public sealed class CutoutMotion : MonoBehaviour
    {
        public enum Kind { Sine, Stroke, Gesture }
        [Serializable] public struct Channel { public int Bone; public Kind Mode; public float Amp, Period, Phase, Hold; }
        public SkinnedCutout Cutout;
        public Channel[] Channels;
        public Transform Follower;                    // moved by the first Stroke channel's envelope
        public Vector2 FollowerMove;
        public int Seed = 1;
        Vector3 followerRest;
        float[] next, start, sign;
        System.Random rng;

        void OnEnable() => Init();

        void Init()
        {
            rng = new System.Random(Seed);
            int n = Channels != null ? Channels.Length : 0;
            next = new float[n]; start = new float[n]; sign = new float[n];
            for (int i = 0; i < n; i++) { next[i] = (float)rng.NextDouble() * Channels[i].Period; start[i] = -99f; sign[i] = 1f; }
            if (Follower != null) followerRest = Follower.localPosition;
        }

        public static float StrokeEnvelope(float u)
        {
            u -= Mathf.Floor(u);
            return u < 0.32f ? Mathf.SmoothStep(0, 1, u / 0.32f) : u < 0.5f ? 1f : u < 0.78f ? 1f - Mathf.SmoothStep(0, 1, (u - 0.5f) / 0.28f) : 0f;
        }

        void Update()
        {
            if (Cutout == null || Cutout.Angles == null || Channels == null) return;
            if (next == null || next.Length != Channels.Length) Init();      // channels set after enable (scene builder)
            float t = LiveClock.Time;
            for (int i = 0; i < Cutout.Angles.Length; i++) Cutout.Angles[i] = 0f;
            float stroke = -1f;
            for (int i = 0; i < Channels.Length; i++)
            {
                var c = Channels[i];
                if (c.Bone < 0 || c.Bone >= Cutout.Angles.Length) continue;
                float v = 0f;
                switch (c.Mode)
                {
                    case Kind.Sine: v = c.Amp * Mathf.Sin((t / Mathf.Max(0.1f, c.Period) + c.Phase) * Mathf.PI * 2f); break;
                    case Kind.Stroke:
                    {
                        float e = StrokeEnvelope(t / Mathf.Max(0.1f, c.Period) + c.Phase);
                        if (stroke < 0f) stroke = e;
                        v = c.Amp * e; break;
                    }
                    case Kind.Gesture:
                    {
                        if (t >= next[i] && t - start[i] > 1.6f + c.Hold)
                        {
                            start[i] = t; sign[i] = rng.NextDouble() < 0.7 ? 1f : -0.6f;
                            next[i] = t + c.Period * (0.8f + (float)rng.NextDouble() * 1.2f);
                        }
                        float since = t - start[i], ease = 0.55f;
                        float k = since < 0f ? 0f : since < ease ? Mathf.SmoothStep(0, 1, since / ease)
                                : since < ease + c.Hold ? 1f : since < ease * 2 + c.Hold ? 1f - Mathf.SmoothStep(0, 1, (since - ease - c.Hold) / ease) : 0f;
                        v = c.Amp * sign[i] * k; break;
                    }
                }
                Cutout.Angles[c.Bone] += v;
            }
            if (Follower != null && stroke >= 0f) Follower.localPosition = followerRest + (Vector3)(FollowerMove * stroke);
        }
    }
}
