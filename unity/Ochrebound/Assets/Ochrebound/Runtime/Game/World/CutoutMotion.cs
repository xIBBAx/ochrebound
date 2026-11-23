using System;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The work and the small life of a painted figure (Hero Frame): channels that turn a SkinnedCutout's bones. Sine for
    /// breath and sway; Stroke for a working cycle (the pressman's pull: lean in over a third, hold, ease back, rest);
    /// Gesture for the occasional head turn or hand raised while talking, at seeded, irregular intervals with an ease, a
    /// hold and a recovery; Strike for a hammer: a slow lift, a short hold, a fast fall onto the anvil, a rest (StrikeSparks
    /// throws the sparks on the blow). A follower (the press screw) can ride the stroke.
    /// </summary>
    [ExecuteAlways]
    public sealed class CutoutMotion : MonoBehaviour
    {
        public enum Kind { Sine, Stroke, Gesture, Strike }
        [Serializable] public struct Channel { public int Bone; public Kind Mode; public float Amp, Period, Phase, Hold; }
        public SkinnedCutout Cutout;
        public Channel[] Channels;
        public Transform Follower;                    // moved by the first Stroke channel's envelope
        public Vector2 FollowerMove;
        public int Seed = 1;
        [Range(0f, 1.5f)] public float FollowThrough = 0.55f;   // overlapping action: a child bone lags its parent and overshoots
        Vector3 followerRest;
        float[] lag, lagV, target; float lastT = -1f;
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

        /// <summary>Follow-through (game-feel: ease everything, nothing snaps): each bone with a parent also carries a damped
        /// spring on its parent's angle, and adds how far that spring lags behind it. When the torso leans into the
        /// pull the head and arms trail a beat and settle with a little overshoot; when the hammer stops on the anvil the
        /// forearm and the apron keep going a touch. Driven by the clock's own step, so a rendered sequence matches play;
        /// a jump in time (a single still) resets the springs instead of kicking them.</summary>
        void Secondary(float t)
        {
            var bones = Cutout.Bones; int n = Cutout.Angles.Length;
            if (lag == null || lag.Length != n) { lag = new float[n]; lagV = new float[n]; target = new float[n]; lastT = -1f; }
            float dt = lastT < 0f ? -1f : t - lastT; lastT = t;
            // a bone's world angle is its own plus its ancestors' (parents come first)
            for (int i = 0; i < n; i++) target[i] = Cutout.Angles[i] + (bones[i].Parent >= 0 ? target[bones[i].Parent] : 0f);
            bool jump = dt <= 0f || dt > 0.1f;
            const float w = 2f * Mathf.PI * 2.6f, z = 0.42f;
            for (int i = 0; i < n; i++)
            {
                int p = bones[i].Parent;
                if (p < 0) continue;
                if (jump) { lag[i] = target[p]; lagV[i] = 0f; continue; }
                int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.005f)); float h = dt / steps;
                for (int k = 0; k < steps; k++) { lagV[i] += (w * w * (target[p] - lag[i]) - 2f * z * w * lagV[i]) * h; lag[i] += lagV[i] * h; }
                Cutout.Angles[i] += (lag[i] - target[p]) * FollowThrough;
            }
        }

        public static float StrokeEnvelope(float u)
        {
            u -= Mathf.Floor(u);
            return u < 0.32f ? Mathf.SmoothStep(0, 1, u / 0.32f) : u < 0.5f ? 1f : u < 0.78f ? 1f - Mathf.SmoothStep(0, 1, (u - 0.5f) / 0.28f) : 0f;
        }

        /// <summary>The hammer's lift (0 at rest on the anvil, 1 raised): lift over half the beat, hold, fall in 0.08 of it
        /// (accelerating, as a hammer falls), lie on the work until the next lift. The blow lands at u = StrikeAt.</summary>
        public const float StrikeAt = 0.7f;
        public static float StrikeEnvelope(float u)
        {
            u -= Mathf.Floor(u);
            if (u < 0.5f) return Mathf.SmoothStep(0, 1, u / 0.5f);
            if (u < 0.62f) return 1f;
            if (u < StrikeAt) { float k = (u - 0.62f) / (StrikeAt - 0.62f); return 1f - k * k; }
            return 0f;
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
                    case Kind.Strike: v = c.Amp * StrikeEnvelope(t / Mathf.Max(0.1f, c.Period) + c.Phase); break;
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
            Secondary(t);
            if (Follower != null && stroke >= 0f) Follower.localPosition = followerRest + (Vector3)(FollowerMove * stroke);
        }
    }
}
