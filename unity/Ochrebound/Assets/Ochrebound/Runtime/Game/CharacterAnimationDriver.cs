using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Chooses drawings from what the body is doing. It never holds the body back: physics moves on the
    /// first step after input, and every animation can be interrupted.
    ///
    /// How each kind of clip is played (CharacterArt.AnimClip.Index):
    ///  * "distance" (run, walk, crouch_walk): the drawing is picked by how far the body has travelled, so the
    ///    cycle can never run faster or slower than the ground. Between drawings the sprite is nudged back by
    ///    the fraction of a drawing already travelled, which keeps the planted foot exactly where it touched
    ///    down (the cycles are drawn with feet that move backward at ground speed: tools/anim/locomotion.py).
    ///  * "air" (jump_stand, jump_run): picked by vertical speed: push-off, rise, tuck at the apex, legs
    ///    reaching for the ground as she falls. Standing or running jump is decided at takeoff.
    ///  * "time" (idle, land, skid, run_stop, crouch, crouch_idle): played by the clock at 24 fps.
    /// Runs after the body has interpolated its visual (order -50) and before the camera focus (-30).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class CharacterAnimationDriver : MonoBehaviour
    {
        public PlatformerController Body;
        public FrameAnimator Anim;
        public SpriteRenderer Sprite;
        public float FallReference = 12f;         // fall speed (m/s) that reaches the last air drawing
        public float RunningJumpFraction = 0.5f;  // faster takeoffs than this share of run speed use jump_run
        public float LandRunPhase = 0.52f;        // landing at speed: the leading (left) foot takes the ground

        public int VisualFacing { get; private set; } = 1;
        public string Mode { get; private set; } = "idle";
        public float CyclePhase => phase;
        public float FootLockOffset => offset;

        float phase, offset, moveSign = 1f;
        float lastX; bool hasLast;
        string airClip; bool airFromJump;
        float lastFast = -10f;
        bool stopping, landing, wasCrouching, exitingCrouch;
        float exitClock;
        float skidStartSpeed; int skidFrom; bool inSkid, turning; float turnClock;
        int seenJumps, seenLands;
        readonly WallContactModel wall = new WallContactModel();
        WallState lastWall;

        void Start()
        {
            seenJumps = Body.Model.JumpCount; seenLands = Body.Model.LandCount;
            if (Anim.Art != null && Anim.Art.Get("idle") != null) Anim.Play("idle", true);
        }

        void LateUpdate()
        {
            var m = Body.Model;
            var t = m.T;
            float dt = Time.deltaTime;
            Vector2 rp = Body.RenderPosition;
            float dx = hasLast ? rp.x - lastX : 0f;
            lastX = rp.x; hasLast = true;
            if (Mathf.Abs(dx) > 1e-5f) moveSign = Mathf.Sign(dx);
            float vx = m.Velocity.X, vy = m.Velocity.Y, speed = Mathf.Abs(vx);
            bool grounded = m.Phase == MovePhase.Grounded;
            bool jumped = m.JumpCount != seenJumps, landed = m.LandCount != seenLands;
            seenJumps = m.JumpCount; seenLands = m.LandCount;
            bool locomotion = false;
            if (grounded && speed > t.RunSpeed * 0.75f) lastFast = Time.time;

            if (!grounded)
            {
                inSkid = turning = stopping = landing = exitingCrouch = false;
                wall.Step(false, false, 0f, speed, dt);   // leaving a wall by jumping ends the wall pose
                if (jumped || airClip == null)
                {
                    airFromJump = jumped;
                    airClip = speed > t.RunSpeed * RunningJumpFraction ? "jump_run" : "jump_stand";
                }
                float s = vy > 0f ? 6f * (1f - Mathf.Clamp01(vy / t.JumpSpeed)) : 6f + 6f * Mathf.Clamp01(-vy / FallReference);
                if (!airFromJump) s = Mathf.Max(s, 7.2f);   // stepped off a ledge: no push-off or tuck
                ShowNearest(airClip, s);
                Mode = "air";
                if (Mathf.Abs(Body.LastInput.X) > 0.1f) VisualFacing = Body.LastInput.X > 0 ? 1 : -1;
                else if (speed > 0.3f) VisualFacing = vx > 0 ? 1 : -1;
            }
            else
            {
                airClip = null;
                if (landed)
                {
                    if (speed > t.RunSpeed * 0.5f && !m.Crouching) phase = LandRunPhase;     // land straight into the stride
                    else if (!m.Crouching) { landing = true; Anim.Play("land", true); }
                }

                int wallSide = Body.Contacts.WallRight ? 1 : Body.Contacts.WallLeft ? -1 : 0;
                bool chestHigh = wallSide != 0 && Physics2D.Raycast(Body.Position + new Vector2(0f, 1.0f), new Vector2(wallSide, 0f),
                                                                     Body.BoxSize.x * 0.5f + 0.08f, Body.WorldMask).collider != null;
                var ws = wall.Step(true, chestHigh && !m.Crouching, Body.LastInput.X * wallSide, speed, dt);
                if (ws != WallState.None && !(m.Skidding || turning))
                {
                    WallPose(ws, wallSide, dt);
                }
                else if (m.Skidding || turning)
                {
                    Skid(m, speed, dt);
                    Mode = "skid";
                }
                else if (inSkid)
                {
                    // speed has reversed: spin through the camera
                    turning = true; turnClock = 0f;
                    Skid(m, speed, dt);
                    Mode = "skid";
                }
                else if (m.Crouching || (wasCrouching && !m.Crouching && speed <= 0.08f) || exitingCrouch)
                {
                    Crouch(m, speed, dt, dx, ref locomotion);
                }
                else if (speed > 0.08f)
                {
                    stopping = landing = false;
                    Cycle(speed > t.WalkSpeed * 1.35f ? "run" : "walk", dx);
                    locomotion = true;
                    VisualFacing = vx > 0 ? 1 : -1;
                }
                else
                {
                    bool input = Mathf.Abs(Body.LastInput.X) > 0.1f;
                    if (!stopping && !landing && !input && Time.time - lastFast < 0.2f && Has("run_stop"))
                    {
                        stopping = true; Anim.Play("run_stop", true);
                    }
                    if (stopping && (Anim.Current != "run_stop" || Anim.Finished)) stopping = false;
                    if (landing && (Anim.Current != "land" || Anim.Finished)) landing = false;
                    if (stopping) Mode = "run_stop";
                    else if (landing) Mode = "land";
                    else { Mode = "idle"; Anim.Play("idle"); }
                    Anim.Rate = 1f;
                    Anim.Tick(dt);
                }
            }
            wasCrouching = m.Crouching;
            if (wall.State == WallState.None) lastWall = WallState.None;

            // foot lock: exact while a cycle is playing, eased out afterwards so nothing pops
            if (!locomotion) offset = Mathf.MoveTowards(offset, 0f, 2.5f * dt);
            var v = Anim.transform.position;
            Anim.transform.position = new Vector3(v.x + offset, v.y, v.z);
            Sprite.flipX = (inSkid ? skidFrom : VisualFacing) < 0;
        }

        bool Has(string clip) => Anim.Art != null && Anim.Art.Get(clip) != null;

        /// <summary>Against a wall: bump (contact, absorb, brace), a sustained push, the release. Feet stay planted.</summary>
        void WallPose(WallState ws, int side, float dt)
        {
            stopping = landing = false;
            string clip = ws == WallState.Bump ? "wall_bump" : ws == WallState.Push ? "wall_push" : "wall_release";
            if (!Has(clip)) clip = "idle";
            if (ws != lastWall || Anim.Current != clip) Anim.Play(clip, ws != lastWall);
            lastWall = ws;
            Anim.Rate = 1f; Anim.Tick(dt);
            if (side != 0) VisualFacing = side;
            Mode = clip;
        }

        /// <summary>Distance-indexed cycle with the planted foot held to the ground.</summary>
        void Cycle(string clip, float dx)
        {
            var c = Anim.Art.Get(clip);
            if (c == null || c.StrideM <= 0f) { Anim.Play(clip); Anim.Tick(Time.deltaTime); Mode = clip; return; }
            phase = Mathf.Repeat(phase + Mathf.Abs(dx) / c.StrideM, 1f);
            int n = c.Drawings.Count;
            float p = phase * n;
            int idx = Mathf.RoundToInt(p);
            float frac = p - idx;
            Anim.Show(clip, idx % n);
            offset = -frac * (c.StrideM / n) * moveSign;
            Mode = clip;
        }

        void Crouch(MovementModel m, float speed, float dt, float dx, ref bool locomotion)
        {
            stopping = landing = false;
            if (m.Crouching)
            {
                exitingCrouch = false;
                if (speed > 0.08f)
                {
                    Cycle(Has("crouch_walk") ? "crouch_walk" : "walk", dx);
                    locomotion = true;
                    VisualFacing = m.Velocity.X > 0 ? 1 : -1;
                    return;
                }
                if (!wasCrouching || Anim.Current == "crouch_walk" || Anim.Current == "idle" || Anim.Current == "land")
                {
                    if (Anim.Current == "crouch_walk") Anim.Play("crouch_idle", true);
                    else Anim.Play("crouch", true);
                }
                if (Anim.Current == "crouch" && Anim.Finished) Anim.Play("crouch_idle", true);
                Anim.Rate = 1f; Anim.Tick(dt);
                Mode = Anim.Current;
                return;
            }
            // standing back up: the tuck drawings in reverse, quickly
            if (!exitingCrouch) { exitingCrouch = true; exitClock = 0f; }
            var c = Anim.Art.Get("crouch");
            exitClock += dt;
            float dur = 0.12f;
            if (c == null || exitClock >= dur || speed > 0.08f) { exitingCrouch = false; Anim.Play("idle", true); Mode = "idle"; return; }
            int n = c.Drawings.Count;
            Anim.Show("crouch", Mathf.Clamp(n - 1 - Mathf.FloorToInt(exitClock / dur * n), 0, n - 1));
            Mode = "crouch_exit";
        }

        void ShowNearest(string clip, float s)
        {
            var c = Anim.Art.Get(clip);
            if (c == null) return;
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < c.Drawings.Count; i++)
            {
                float d = Mathf.Abs(c.Drawings[i].T - s);
                if (d < bd) { bd = d; best = i; }
            }
            Anim.Show(clip, best);
        }

        void Skid(MovementModel m, float speed, float dt)
        {
            if (!inSkid)
            {
                inSkid = true;
                skidStartSpeed = Mathf.Max(speed, 0.01f);
                skidFrom = VisualFacing;
                Anim.Play("skid", true);
            }
            // braking drawings (0-8) follow the speed lost; the spin (8-14) plays once speed has reversed
            if (m.Skidding && !turning) { Anim.Rate = 0f; SetSkidFrame(8f * (1f - speed / skidStartSpeed)); return; }
            turning = true;
            turnClock += dt;
            SetSkidFrame(8f + turnClock * 24f * 1.6f);
            if (turnClock * 24f * 1.6f >= 6f)
            {
                turning = false; inSkid = false; turnClock = 0f; VisualFacing = -skidFrom;
                phase = 0.02f;   // the run picks up from a right-foot contact
            }
        }

        void SetSkidFrame(float f)
        {
            var clip = Anim.Art.Get("skid");
            if (clip == null) return;
            Anim.Play("skid", true, Mathf.Clamp(f, 0f, clip.Length - 0.01f));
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
