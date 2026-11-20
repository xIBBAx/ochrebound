using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Chooses drawings from what the body is doing. It never holds the body back: physics moves on the
    /// first step after input, and every animation can be interrupted. Travelling clips are played at the
    /// rate that keeps the planted foot locked to the ground (rate = speed / clip speed).
    /// </summary>
    public sealed class CharacterAnimationDriver : MonoBehaviour
    {
        public PlatformerController Body;
        public FrameAnimator Anim;
        public SpriteRenderer Sprite;
        public int VisualFacing { get; private set; } = 1;
        float landTimer;
        float skidStartSpeed;
        int skidFrom;
        bool inSkid, turning;
        float turnClock;
        int seenJumps, seenLands;

        void Update()
        {
            var m = Body.Model;
            var t = m.T;
            float vx = m.Velocity.X, vy = m.Velocity.Y, speed = Mathf.Abs(vx);
            float dt = Time.deltaTime;
            bool grounded = m.Phase == MovePhase.Grounded;

            bool jumped = m.JumpCount != seenJumps, landed = m.LandCount != seenLands;
            seenJumps = m.JumpCount; seenLands = m.LandCount;
            string want = Anim.Current;
            float rate = 1f;

            if (!grounded)
            {
                inSkid = turning = false;
                if (jumped) { want = "jump_takeoff"; Anim.Play(want, true); }
                else if (Anim.Current == "jump_takeoff" && !Anim.Finished) want = "jump_takeoff";
                else if (vy > t.ApexHangSpeed) want = "jump_rise";
                else if (vy > -t.ApexHangSpeed * 1.5f) want = "jump_apex";
                else want = "fall";
                if (Mathf.Abs(Body.LastInput.X) > 0.1f) VisualFacing = Body.LastInput.X > 0 ? 1 : -1;
            }
            else if (m.Skidding || turning)
            {
                if (!inSkid)
                {
                    inSkid = true;
                    skidStartSpeed = Mathf.Max(speed, 0.01f);
                    skidFrom = VisualFacing;
                    Anim.Play("skid", true);
                }
                want = "skid";
                // braking drawings (0-8) follow the speed lost; the spin (8-14) plays once speed has reversed
                if (m.Skidding) { Anim.Rate = 0f; SetSkidFrame(8f * (1f - speed / skidStartSpeed)); }
                else
                {
                    turning = true;
                    turnClock += dt;
                    SetSkidFrame(8f + turnClock * 24f * 1.6f);
                    if (turnClock * 24f * 1.6f >= 6f) { turning = false; inSkid = false; turnClock = 0f; VisualFacing = -skidFrom; want = "run"; Anim.Play("run", true, 1f); }
                }
                ApplyFacing(inSkid ? skidFrom : VisualFacing);
                Anim.Tick(0f);
                return;
            }
            else
            {
                if (inSkid && !m.Skidding)
                {
                    // speed reversed: spin through the camera
                    turning = true;
                    turnClock = 0f;
                    ApplyFacing(skidFrom);
                    return;
                }
                inSkid = false;
                if (landed) { landTimer = 0.42f; Anim.Play("land", true); }
                landTimer -= dt;
                if (speed > 0.08f)
                {
                    bool fast = speed > t.WalkSpeed * 1.35f;
                    if (fast)
                    {
                        want = (Anim.Current == "idle" || Anim.Current == "land" || Anim.Current == "walk" || (Anim.Current == "run_start" && !Anim.Finished)) && speed < t.RunSpeed * 0.92f
                            ? "run_start" : "run";
                        rate = want == "run" ? Mathf.Clamp(speed / t.RunSpeed, 0.55f, 1.25f) : 1.8f;
                    }
                    else { want = "walk"; rate = Mathf.Clamp(speed / t.WalkSpeed, 0.5f, 1.4f); }
                    if (Mathf.Abs(vx) > 0.05f) VisualFacing = vx > 0 ? 1 : -1;
                }
                else if (landTimer > 0f && (Anim.Current == "land" || Anim.Current == "fall" || Anim.Current == "jump_apex")) want = "land";
                else want = Anim.Current == "land" && !Anim.Finished ? "land" : "idle";
            }

            if (want != Anim.Current)
            {
                float start = want == "run" && Anim.Current == "run_start" ? 0f : 0f;
                Anim.Play(want, true, start);
            }
            Anim.Rate = rate;
            Anim.Tick(dt);
            ApplyFacing(VisualFacing);
        }

        void SetSkidFrame(float f)
        {
            var clip = Anim.Art.Get("skid");
            if (clip == null) return;
            Anim.Play("skid", true, Mathf.Clamp(f, 0f, clip.Length - 0.01f));
        }

        void ApplyFacing(int facing)
        {
            Sprite.flipX = facing < 0;
        }

        public Vector2 ScarfAnchorWorld()
        {
            var d = Anim.CurrentDrawing;
            if (d == null) return Sprite.transform.position;
            var a = d.ScarfKnot;
            if (Sprite.flipX) a.x = -a.x;
            return (Vector2)Sprite.transform.position + a;
        }
    }
}
