using System;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Pigeons that move like pigeons (owner, 24 Nov 2026: "the pigeons too should fly; none of them should have stupid
    /// motions; actual real motions only"). Every motion on screen is a real one, from Google Flow clips of the birds' own
    /// corner of the painting (tools/art/pigeons.py):
    ///   - Perched: the idle loop (head bobs, jerky head turns, pecks, preening, a step), as long as it likes;
    ///   - Take-off: the take-off clip, from the idle loop's own first frame (only ever started on a loop boundary, so there
    ///     is never a jump in pose); a sprinting child close below sends them off at the next boundary;
    ///   - In the air: a few frames before a bird would reach the clip's edge it is handed over to a flight sprite, its own
    ///     last wingbeats from the clip, carried on at the speed the clip measured (with a little climb) until it leaves
    ///     the screen;
    ///   - Away: the clip's empty perch stays; the birds come back to it only while it is off screen (nobody sees a
    ///     made-up landing), at least AwayMin seconds later.
    /// </summary>
    [ExecuteAlways]
    public sealed class PigeonFlock : MonoBehaviour, ILiveStep
    {
        [Serializable]
        public sealed class Flight
        {
            public int Handover;                 // take-off frame at which this bird leaves the clip for its own sprite
            public Sprite[] Wings;               // its last wingbeats from the clip (pivoted on the bird's centre)
            public Vector2 Start;                // its centre at the hand-over (local metres)
            public Vector2 Velocity;             // m/s, as the clip measured it
            public SpriteRenderer R;
            [NonSerialized] public bool Out; [NonSerialized] public float At; [NonSerialized] public Vector2 P, V;
        }

        public Sprite[] Idle, TakeOff;
        public float Fps = 24f;
        public SpriteRenderer Body;
        public Flight[] Flights;
        public Transform[] Watch;                // Ishia, Kai
        public float ScareRadius = 3.2f, ScareSpeed = 2.4f;
        [Tooltip("Once they have flown they stay away this long (s, random each time), and come back only unseen")] public Vector2 AwaySeconds = new Vector2(45f, 140f);
        public Vector2 PerchedSeconds = new Vector2(25f, 80f);
        float awayFor;
        public int Seed = 1;

        enum State { Perched, TakeOff, Away }
        State state = State.Perched;
        float stateAt, nextGo = -1f, lastT = -1f; int cycle; bool scared;
        Vector3 lastW0, lastW1; bool haveLast;

        float Rand(int k) { unchecked { uint h = (uint)(Seed * 374761393 + k * 668265263 + cycle * 2246822519u); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f; } }

        void OnEnable() { if (Body == null) Body = GetComponent<SpriteRenderer>(); }
        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }

        /// <summary>A Giant is about to act (SeismicEmpowerment's first beat): the flock lifts at its next loop boundary,
        /// before the town feels anything (never a jump in pose).</summary>
        public void Startle() { if (state == State.Perched) scared = true; }
        /// <summary>QA: the flock sits on its cornice (not lifting off, not away).</summary>
        public bool Perched => state == State.Perched && !scared;

        public void LiveReset()
        {
            state = State.Perched; stateAt = 0f; nextGo = -1f; lastT = -1f; cycle = 0; scared = false; haveLast = false;
            if (Flights != null) foreach (var f in Flights) { f.Out = false; if (f.R != null) f.R.enabled = false; }
            if (Body != null && Idle != null && Idle.Length > 0) Body.sprite = Idle[0];
        }

        bool PerchOnScreen(float margin)
        {
            var cam = Camera.main;
            if (cam == null || !cam.orthographic || Body == null) return true;
            var b = Body.bounds; float h = cam.orthographicSize, w = h * cam.aspect; var c = cam.transform.position;
            return b.max.x > c.x - w - margin && b.min.x < c.x + w + margin && b.max.y > c.y - h - margin && b.min.y < c.y + h + margin;
        }

        bool ScreenHas(Vector3 p, float margin)
        {
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return true;
            float h = cam.orthographicSize, w = h * cam.aspect; var c = cam.transform.position;
            return p.x > c.x - w - margin && p.x < c.x + w + margin && p.y > c.y - h - margin && p.y < c.y + h + margin;
        }

        public void LiveStep(float t, float dt)
        {
            if (Body == null || Idle == null || Idle.Length == 0 || TakeOff == null || TakeOff.Length == 0) return;
            if (Application.isPlaying && dt <= 0f && lastT >= 0f) return;  // paused: hold exact pose and never trip loop boundary
            if (lastT >= 0f && t < lastT) LiveReset();                   // the clock went back (a still sequence restarting)
            if (nextGo < 0f) nextGo = t + Mathf.Lerp(PerchedSeconds.x, PerchedSeconds.y, Rand(1)) * 0.5f;
            // a child sprinting close below: off they go (at the next loop boundary: never a jump in pose)
            if (Watch != null && haveLast && lastT >= 0f && t > lastT && state == State.Perched)
            {
                float step = t - lastT;
                for (int k = 0; k < Watch.Length && k < 2; k++)
                {
                    if (Watch[k] == null) continue;
                    var w = Watch[k].position; var last = k == 0 ? lastW0 : lastW1;
                    if (Mathf.Abs(w.x - last.x) / Mathf.Max(1e-3f, step) > ScareSpeed && Mathf.Abs(w.x - Body.bounds.center.x) < ScareRadius) scared = true;
                }
            }
            if (Watch != null && Watch.Length > 0 && Watch[0] != null) lastW0 = Watch[0].position;
            if (Watch != null && Watch.Length > 1 && Watch[1] != null) lastW1 = Watch[1].position;
            haveLast = true; lastT = t;

            float loopLen = Idle.Length / Fps;
            switch (state)
            {
                case State.Perched:
                {
                    float u = t - stateAt; int n = Mathf.FloorToInt(u / loopLen);
                    int i = Mathf.Clamp(Mathf.FloorToInt((u - n * loopLen) * Fps), 0, Idle.Length - 1);
                    bool boundary = n > 0 && (u - n * loopLen) < dt + 1e-4f;
                    if (boundary && (scared || t >= nextGo) && PerchOnScreen(1.5f))
                    {
                        state = State.TakeOff; stateAt = t; scared = false;
                        if (Application.isPlaying) Audio.WorldSoundscape.Wings(transform.position);
                        goto case State.TakeOff;
                    }
                    Body.sprite = Idle[i];
                    break;
                }
                case State.TakeOff:
                {
                    int i = Mathf.FloorToInt((t - stateAt) * Fps);
                    if (i >= TakeOff.Length - 1) { state = State.Away; stateAt = t; awayFor = Mathf.Lerp(AwaySeconds.x, AwaySeconds.y, Rand(3)); Body.sprite = TakeOff[TakeOff.Length - 1]; break; }
                    Body.sprite = TakeOff[Mathf.Max(0, i)];
                    if (Flights != null)
                        foreach (var f in Flights)
                            if (!f.Out && i >= f.Handover && f.R != null && f.Wings != null && f.Wings.Length > 0)
                            { f.Out = true; f.At = t; f.P = f.Start; f.V = f.Velocity; f.R.enabled = true; }
                    break;
                }
                case State.Away:
                    Body.sprite = TakeOff[TakeOff.Length - 1];
                    if (t - stateAt > awayFor && !PerchOnScreen(2.5f))
                    {   // back while nobody is looking, on the idle loop's first frame (the painting's own pose)
                        cycle++; state = State.Perched; stateAt = t; Body.sprite = Idle[0];
                        nextGo = t + Mathf.Lerp(PerchedSeconds.x, PerchedSeconds.y, Rand(2));
                    }
                    break;
            }
            // the birds in the air: their own wingbeats, the clip's speed, a gentle climb, until the screen lets them go
            if (Flights == null) return;
            foreach (var f in Flights)
            {
                if (!f.Out || f.R == null) continue;
                float a = t - f.At;
                f.V += new Vector2(0f, 0.9f) * dt;                                        // they keep climbing a little
                f.V *= 1f + 0.05f * dt;                                                   // and gather speed
                f.P += f.V * dt;
                f.R.transform.localPosition = new Vector3(f.P.x, f.P.y, 0f);
                f.R.sprite = f.Wings[Mathf.FloorToInt(a * Fps) % f.Wings.Length];
                if (a > 0.5f && !ScreenHas(f.R.bounds.center, 1.0f) || a > 12f) { f.Out = false; f.R.enabled = false; }
            }
            // a bird that is not in the air is never drawn, in any state: the High Parapet's crane hides the street and
            // restores what it hid, so a flight that was out when they climbed and landed while they stood up there came
            // back on with the street as a pigeon frozen in the sky (2 Dec 2026, LiveStreetTests at real frame pacing)
            foreach (var f in Flights) if (f.R != null && !f.Out && f.R.enabled) f.R.enabled = false;
        }
    }
}
