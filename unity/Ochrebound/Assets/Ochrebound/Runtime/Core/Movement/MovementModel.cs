using System;

namespace Ochrebound.Core.Movement
{
    public struct MoveInput
    {
        public float X;            // -1..1
        public bool JumpPressed;   // went down since the last step
        public bool JumpHeld;
        public bool Crouch;        // held: tuck down (ground only)
    }

    public struct Contacts
    {
        public bool Grounded;
        public bool Ceiling;
        public bool WallLeft, WallRight;
        public bool Headroom;      // the standing box fits here (false under a low ceiling)
    }

    public enum MovePhase { Grounded, Rising, Falling }

    /// <summary>
    /// Fixed-step character motion with no engine in it: velocities and timers only. The Unity side
    /// sweeps the collider and reports contacts. Running the same inputs always gives the same result.
    /// </summary>
    public sealed class MovementModel
    {
        public readonly MovementTuning T;
        public Vec2 Velocity;
        public int Facing = 1;
        public MovePhase Phase = MovePhase.Grounded;
        public bool Skidding { get; private set; }
        /// <summary>Tucked down: slower, lower box. Held while the button is held on the ground, and kept
        /// under a low ceiling until there is room to stand.</summary>
        public bool Crouching { get; private set; }
        public bool JumpedThisStep { get; private set; }
        public bool LandedThisStep { get; private set; }
        public float LandingImpact { get; private set; }  // fall speed at touchdown, for the landing drawing
        public float TimeSinceGrounded { get; private set; } = 1000f; // never grounded yet: no coyote jump on spawn
        public int JumpCount { get; private set; }
        public int LandCount { get; private set; }
        public float JumpBufferLeft { get; private set; }
        bool jumpCut;
        bool wasGrounded = true;

        public MovementModel(MovementTuning tuning) { T = tuning ?? throw new ArgumentNullException(nameof(tuning)); }

        public void Step(MoveInput input, Contacts c, float dt)
        {
            JumpedThisStep = false;
            LandedThisStep = false;
            float ix = Mathx.Clamp(input.X, -1f, 1f);

            if (c.Grounded) TimeSinceGrounded = 0f; else TimeSinceGrounded += dt;
            if (input.JumpPressed) JumpBufferLeft = T.JumpBuffer; else JumpBufferLeft = MathF.Max(0f, JumpBufferLeft - dt);

            if (c.Grounded && !wasGrounded && Velocity.Y <= 0f)
            {
                LandedThisStep = true;
                LandCount++;
                LandingImpact = -Velocity.Y;
            }

            // crouch: only from the ground; standing up needs headroom
            if (input.Crouch && c.Grounded) Crouching = true;
            else if (Crouching && (c.Headroom || !c.Grounded)) Crouching = false;

            // horizontal
            float target = ix * (Crouching ? T.CrouchSpeed : T.RunSpeed);
            float vx = Velocity.X;
            Skidding = false;
            if (c.Grounded)
            {
                bool reversing = !Crouching && ix != 0f && MathF.Sign(ix) != MathF.Sign(vx) && MathF.Abs(vx) > 0.01f;
                if (reversing && MathF.Abs(vx) >= T.SkidMinSpeed) { vx = Mathx.MoveTowards(vx, 0f, T.SkidDecel * dt); Skidding = true; }
                else if (ix != 0f) vx = Mathx.MoveTowards(vx, target, T.GroundAccel * dt);
                else vx = Mathx.MoveTowards(vx, 0f, T.GroundDecel * dt);
            }
            else
            {
                vx = ix != 0f ? Mathx.MoveTowards(vx, target, T.AirAccel * dt) : Mathx.MoveTowards(vx, 0f, T.AirDecel * dt);
            }
            if ((c.WallLeft && vx < 0f) || (c.WallRight && vx > 0f)) vx = 0f;
            if (ix != 0f && !Skidding) Facing = ix > 0 ? 1 : -1;
            else if (Skidding && MathF.Abs(vx) < 0.05f) Facing = ix > 0 ? 1 : -1;

            // vertical
            float vy = Velocity.Y;
            bool canJump = (c.Grounded || TimeSinceGrounded <= T.CoyoteTime) && (!Crouching || c.Headroom);
            if (JumpBufferLeft > 0f && canJump && Phase != MovePhase.Rising)
            {
                vy = T.JumpSpeed;
                JumpBufferLeft = 0f;
                TimeSinceGrounded = T.CoyoteTime + 1f; // spend the coyote window
                jumpCut = false;
                JumpedThisStep = true;
                JumpCount++;
                Phase = MovePhase.Rising;
                Crouching = false;
            }
            else if (c.Grounded && vy <= 0f)
            {
                vy = 0f;
                Phase = MovePhase.Grounded;
            }
            else
            {
                float g = T.Gravity;
                if (vy > 0f)
                {
                    if (!input.JumpHeld) jumpCut = true;
                    if (jumpCut) g *= T.JumpCutGravity;
                    else if (vy < T.ApexHangSpeed) g *= T.ApexHangGravity;
                }
                else
                {
                    g *= (input.JumpHeld && -vy < T.ApexHangSpeed) ? T.ApexHangGravity : T.FallGravity;
                }
                vy -= g * dt;
                if (c.Ceiling && vy > 0f) vy = 0f;
                if (vy < -T.MaxFallSpeed) vy = -T.MaxFallSpeed;
                Phase = vy > 0f ? MovePhase.Rising : MovePhase.Falling;
            }

            Velocity = new Vec2(vx, vy);
            wasGrounded = c.Grounded && !JumpedThisStep;
        }
    }
}
