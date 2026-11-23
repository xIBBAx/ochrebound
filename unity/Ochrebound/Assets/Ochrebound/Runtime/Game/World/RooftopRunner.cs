using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A hooded runner on the mid plane's roofline and aqueduct (Painterly revamp, tier 2): a hazed silhouette with a low-
    /// fps flipbook cadence (CutoutRig.Stepped), snappy bursts of running punctuated by perched freezes, and leaps across
    /// the gaps between the aqueduct's channel and the rooftops. It lives in the mid layer's own coordinates, so it moves
    /// with that plane's parallax and is read as far away.
    /// </summary>
    public sealed class RooftopRunner : MonoBehaviour
    {
        public CutoutRig Rig;
        public Vector3[] Ledges;                 // (x0, x1, y) per run, in the parent layer's local metres, left to right
        public float Speed = 3.2f;               // local metres per second
        public int Seed = 3;

        enum State { Run, Perch, Leap, Turn }
        State state;
        int ledge, dir = 1;
        float timer, phase;
        Vector3 leapFrom, leapTo;
        float leapT, leapDur;
        System.Random rng;

        void Start()
        {
            rng = new System.Random(Seed);
            if (Ledges == null || Ledges.Length == 0) { enabled = false; return; }
            ledge = rng.Next(Ledges.Length);
            var L = Ledges[ledge];
            transform.localPosition = new Vector3(Mathf.Lerp(L.x, L.y, (float)rng.NextDouble()), L.z, 0f);
            Perch(R(1.5f, 4f));
        }

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Perch(float t)
        {
            state = State.Perch; timer = t;
            Rig.Apply(new CutoutRig.Pose { HipsY = -0.32f, Torso = -28f, Head = 14f, LegNU = 62f, LegNL = -110f, LegFU = 48f, LegFL = -118f, ArmNU = 40f, ArmNL = 30f, ArmFU = 20f, ArmFL = 40f });
        }

        void Update()
        {
            if (Rig == null || Ledges == null) return;
            float dt = Time.deltaTime;
            var L = Ledges[ledge];
            var p = transform.localPosition;
            switch (state)
            {
                case State.Perch:
                    if ((timer -= dt) <= 0f) { state = State.Run; timer = R(2f, 6f); if (rng.Next(3) == 0) dir = -dir; Rig.FacingRight = dir > 0; }
                    break;
                case State.Run:
                    p.x += dir * Speed * dt;
                    phase = (phase + Speed * dt / 1.5f) % 1f;
                    var run = CutoutRig.Walk(phase, 38f, 80f, 34f, 0.04f); run.Torso = -14f;
                    Rig.Apply(run);
                    timer -= dt;
                    bool atEnd = dir > 0 ? p.x >= L.y : p.x <= L.x;
                    if (atEnd)
                    {
                        int next = ledge + dir;
                        if (next >= 0 && next < Ledges.Length && Mathf.Abs((dir > 0 ? Ledges[next].x : Ledges[next].y) - p.x) < 4.5f
                            && Mathf.Abs(Ledges[next].z - L.z) < 1.6f)
                        {
                            state = State.Leap; leapFrom = p; leapT = 0f;
                            var N = Ledges[next];
                            leapTo = new Vector3(dir > 0 ? N.x + 0.4f : N.y - 0.4f, N.z, 0f);
                            leapDur = 0.45f + 0.12f * Mathf.Abs(leapTo.x - p.x);
                            ledge = next;
                        }
                        else { p.x = dir > 0 ? L.y : L.x; dir = -dir; Perch(R(2f, 5f)); }
                    }
                    else if (timer <= 0f) Perch(R(2.5f, 6f));
                    transform.localPosition = p;
                    break;
                case State.Leap:
                    leapT += dt;
                    float k = Mathf.Clamp01(leapT / leapDur);
                    var q = Vector3.Lerp(leapFrom, leapTo, k);
                    q.y += Mathf.Sin(k * Mathf.PI) * (0.9f + 0.15f * Mathf.Abs(leapTo.x - leapFrom.x));
                    transform.localPosition = q;
                    Rig.Apply(new CutoutRig.Pose { Torso = -20f, Head = 8f, LegNU = 70f, LegNL = -95f, LegFU = -25f, LegFL = -40f, ArmNU = -60f, ArmNL = 20f, ArmFU = 70f, ArmFL = 30f });
                    if (k >= 1f) Perch(R(0.6f, 1.6f));
                    break;
            }
        }
    }
}
