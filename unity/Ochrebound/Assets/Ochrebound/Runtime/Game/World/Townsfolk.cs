using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A townsperson on the Back-Active plane behind the traveller (Painterly revamp, tier 1 living NPCs): one
    /// CutoutRig, one calm routine per role, every phrase eased with an anticipation, a hold and a recovery, and pauses
    /// of their own length (seeded), so no two loop in step and nothing reads as a frantic cycle. They never collide,
    /// never speak and never stand on an inspect point; they are the town going about its afternoon.
    /// </summary>
    public sealed class Townsfolk : MonoBehaviour
    {
        public enum Role { Merchant, Shopper, Talker, Carrier }
        public Role Kind;
        public CutoutRig Rig;
        public float MinX, MaxX;                 // where a walker may go (world x)
        public Transform Partner;                // who a talker faces
        public int Seed = 1;
        public float WalkCycle = 1.1f;           // seconds per two steps: an unhurried stroll

        System.Random rng;
        CutoutRig.Pose from, to, cur;
        float t, dur, hold;
        bool walking;
        float walkTo, phase;
        int step;

        static CutoutRig.Pose Rest => new CutoutRig.Pose { ArmNL = 8f, ArmFL = 8f, LegNL = -2f, LegFL = -2f };

        void Start()
        {
            rng = new System.Random(Seed);
            cur = from = to = Rest;
            hold = (float)rng.NextDouble() * 2f;
            if (Kind == Role.Talker && Partner != null) Rig.FacingRight = Partner.position.x > transform.position.x;
        }

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Go(CutoutRig.Pose target, float d, float h) { from = cur; to = target; t = 0f; dur = Mathf.Max(0.05f, d); hold = h; }

        void Next()
        {
            step++;
            switch (Kind)
            {
                case Role.Merchant:
                    switch (rng.Next(5))
                    {
                        case 0: Go(new CutoutRig.Pose { ArmNU = 62f, ArmNL = 28f, Torso = 3f, Head = 4f, ArmFL = 10f }, 0.7f, R(1.0f, 1.8f)); break;   // offering the goods
                        case 1: Go(new CutoutRig.Pose { Head = -9f, Torso = -2f, ArmNL = 10f, ArmFL = 10f }, 0.9f, R(1.2f, 2.4f)); break;            // looking down the street
                        case 2: Go(new CutoutRig.Pose { ArmNU = 18f, ArmNL = 95f, ArmFU = 14f, ArmFL = 90f, Head = 3f }, 0.8f, R(1.5f, 3.0f)); break; // hands folded
                        case 3: Rig.FacingRight = !Rig.FacingRight; Go(Rest, 0.4f, R(0.8f, 1.6f)); break;                                           // turning to the stall
                        default: Go(Rest, 0.8f, R(1.6f, 3.5f)); break;
                    }
                    break;
                case Role.Talker:
                    switch (rng.Next(4))
                    {
                        case 0: Go(new CutoutRig.Pose { ArmNU = 38f, ArmNL = 52f, Head = 5f, Torso = 2f }, 0.5f, R(0.6f, 1.2f)); break;   // a point made with the hand
                        case 1: Go(new CutoutRig.Pose { Head = -7f, ArmNL = 10f, ArmFL = 10f }, 0.35f, 0.25f); break;                     // a nod
                        case 2: Go(new CutoutRig.Pose { ArmNU = 22f, ArmNL = 70f, ArmFU = 20f, ArmFL = 70f, Head = 2f }, 0.6f, R(0.8f, 1.6f)); break;
                        default: Go(Rest, 0.6f, R(1.2f, 2.6f)); break;                                                                    // listening
                    }
                    break;
                default:   // Shopper and Carrier walk, stop, look or set down, walk on
                    if (rng.Next(3) > 0)
                    {
                        float target = R(MinX, MaxX);
                        if (Mathf.Abs(target - transform.position.x) < 1.2f) target = transform.position.x < (MinX + MaxX) / 2 ? MaxX : MinX;
                        walkTo = target; walking = true;
                        Rig.FacingRight = walkTo > transform.position.x;
                        from = cur;
                    }
                    else if (Kind == Role.Carrier)
                        Go(new CutoutRig.Pose { Torso = -24f, Head = -10f, ArmNU = 34f, ArmNL = 20f, ArmFU = 30f, ArmFL = 18f, HipsY = -0.05f, LegNL = -14f, LegFL = -12f, LegNU = 10f, LegFU = 8f }, 0.9f, R(1.0f, 1.8f));
                    else
                        Go(new CutoutRig.Pose { Head = -11f, Torso = -5f, ArmNU = 30f, ArmNL = 35f }, 0.8f, R(1.4f, 2.8f));          // browsing a stall
                    break;
            }
        }

        void Update()
        {
            if (Rig == null) return;
            float dt = Time.deltaTime;
            CutoutRig.Pose pose;
            if (walking)
            {
                float stride = CutoutRig.StrideLength(14f);        // short steps under a long robe
                float speed = stride / WalkCycle;
                float dx = walkTo - transform.position.x;
                float mv = Mathf.Sign(dx) * Mathf.Min(Mathf.Abs(dx), speed * dt);
                transform.position += new Vector3(mv, 0f, 0f);
                phase = (phase + Mathf.Abs(mv) / stride) % 1f;          // feet locked to the ground: phase follows distance
                pose = CutoutRig.Walk(phase, 14f, 26f, 11f, 0.014f);
                if (Kind == Role.Carrier) { pose.ArmNU = 16f; pose.ArmNL = 78f; }   // the sheets held under the arm
                if (Kind == Role.Shopper) { pose.ArmNU = 10f; pose.ArmNL = 64f; }   // the basket held before her
                if (Mathf.Abs(dx) < 0.01f)
                {
                    walking = false; cur = pose; Go(Rest, 0.45f, R(0.6f, 1.6f));
                }
                else cur = pose;
            }
            else
            {
                if (t < dur) { t += dt; float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur)); cur = CutoutRig.Pose.Lerp(from, to, k); }
                else if ((hold -= dt) <= 0f) Next();
                pose = cur;
            }
            // breathing and the small drift of a living body, out of step with every other figure
            float tm = Time.time + Seed * 1.7f;
            pose.Torso += 0.9f * Mathf.Sin(tm * 1.25f);
            pose.HipsY += 0.004f * Mathf.Sin(tm * 1.25f);
            pose.Head += 1.4f * Mathf.Sin(tm * 0.53f);
            Rig.Apply(pose);
        }
    }
}
