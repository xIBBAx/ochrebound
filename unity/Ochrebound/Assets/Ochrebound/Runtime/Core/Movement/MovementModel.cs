using System;

namespace Ochrebound.Core.Movement
{
    public struct MoveInput
    {
        public float X;            // -1..1
        public bool JumpPressed;   // went down since the last step
        public bool JumpHeld;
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
        public bool JumpedThisStep { get; private set; }
        public bool LandedThisStep { get; private set; }
        public float LandingImpact { get; private set; }  // fall speed at touchdown, for the landing drawing
        public float TimeSinceGrounded { get; private set; } = 1000f; // never grounded yet: no coyote jump on spawn
        /// <summary>Turning round on the spot (TurnTime): the body stands still while its drawings turn; Facing flips at
        /// the middle. TurnProgress runs 0..1.</summary>
        public bool Turning { get; private set; }
        public float TurnProgress { get; private set; }
        /// <summary>Optional: brake to a stop over exactly this many metres (the drawings ask for it so the stop ends on
        /// a footfall: CharacterAnimationDriver). Negative: none. Read each step; the caller keeps it current.</summary>
        public float BrakeTo = -1f;
        float turnClock; int turnTo;
        public int JumpCount { get; private set; }
        public int LandCount { get; private set; }
        public float JumpBufferLeft { get; private set; }
        bool jumpCut;
        bool airFromJump;          // airborne by a jump (true) or by walking off a step (false)
        bool wasGrounded = true;

        /// <summary>Arrive at a stand in exactly the distance the drawings asked for (BrakeTo: the last step lands on a
        /// footfall, then the weight settles): the speed follows sqrt(2 a d) for the distance left, braking at BrakeMin,
        /// never above the stroll and never braking harder than BrakeMax. Turning back (noFaster) the stopping step keeps the
        /// pace it began at and only brakes (27 Nov: it sped up the old way, against the stick, to reach its footfall).</summary>
        /// <summary>The slowest a stopping step is walked (m/s): a body barely moving still finishes its last step.</summary>
        public const float ArriveFloor = 0.5f;

        float Arrive(float vx, float dt, bool noFaster = false)
        {
            int dir = MathF.Abs(vx) > 0.01f ? MathF.Sign(vx) : Facing;
            float vArrive = MathF.Sqrt(2f * T.BrakeMin * MathF.Max(0f, BrakeTo));
            // letting go never speeds a walker up: at most the pace it had (a slow one finishes at ArriveFloor). 2 Dec 2026,
            // Play mode: Kai, slowed to 0.36 m/s beside her stop, let go and sped up to 1.09 m/s to reach his footfall
            float vt = dir * MathF.Min(MathF.Min(vArrive, T.RunSpeed), MathF.Max(MathF.Abs(vx), ArriveFloor));
            vx = MathF.Abs(vt) < MathF.Abs(vx) ? Mathx.MoveTowards(vx, vt, T.BrakeMax * dt)
                 : noFaster ? vx : Mathx.MoveTowards(vx, vt, T.GroundAccel * dt);
            return BrakeTo <= 0.0006f ? 0f : vx;
        }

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

            // horizontal
            float target = ix * T.RunSpeed;
            float vx = Velocity.X;
            Skidding = false;
            int want = ix > 0f ? 1 : ix < 0f ? -1 : 0;
            if (c.Grounded)
            {
                bool reversing = want != 0 && want != MathF.Sign(vx) && MathF.Abs(vx) > 0.01f;
                if (Turning)
                {
                    // turning round: the body stands while its drawings turn; the stick may still change its mind before
                    // the middle (back the way it faced: the turn unwinds)
                    vx = 0f;
                    if (want == -turnTo && TurnProgress < 0.5f) { Turning = false; TurnProgress = 0f; }
                    else
                    {
                        turnClock += dt; TurnProgress = MathF.Min(1f, turnClock / MathF.Max(0.01f, T.TurnTime));
                        if (TurnProgress >= 0.5f) Facing = turnTo;
                        if (TurnProgress >= 1f) { Turning = false; TurnProgress = 0f; }
                    }
                }
                else if (reversing && BrakeTo > 0f) vx = Arrive(vx, dt, true);               // the stopping step first, then the turn
                else if (reversing) vx = Mathx.MoveTowards(vx, 0f, T.SkidDecel * dt);      // slow to a stand first
                else if (want != 0 && want != Facing && MathF.Abs(vx) <= 0.01f && T.TurnTime > 0f)
                {   // standing and asked to go the other way: turn round first, unhurried
                    Turning = true; turnClock = 0f; TurnProgress = 0f; turnTo = want; vx = 0f;
                }
                else if (want != 0) vx = Mathx.MoveTowards(vx, target, T.GroundAccel * dt);
                else if (BrakeTo > 0f && (MathF.Abs(vx) > 0.01f || BrakeTo > 0.002f)) vx = Arrive(vx, dt);
                else vx = Mathx.MoveTowards(vx, 0f, T.GroundDecel * dt);
            }
            else
            {
                Turning = false; TurnProgress = 0f;
                // walked off a step (a stair, a kerb) with the stick let go and a stopping step in hand: the stop runs on
                // through the drop as it would on the ground (2 Dec 2026: the air brake, 14 m/s2, stopped a child dead on
                // the stairs, 1.75 m/s to a stand in 0.1 s); a jump keeps its own air control
                if (ix == 0f && !airFromJump && BrakeTo > 0f && (MathF.Abs(vx) > 0.01f || BrakeTo > 0.002f)) vx = Arrive(vx, dt);
                else vx = ix != 0f ? Mathx.MoveTowards(vx, target, T.AirAccel * dt) : Mathx.MoveTowards(vx, 0f, T.AirDecel * dt);
            }
            if ((c.WallLeft && vx < 0f) || (c.WallRight && vx > 0f)) vx = 0f;
            if (!c.Grounded && want != 0) Facing = want;                 // in the air the body faces the stick at once
            else if (c.Grounded && want != 0 && !Turning && MathF.Abs(vx) > 0.01f && MathF.Sign(vx) == want) Facing = want;

            // vertical
            float vy = Velocity.Y;
            bool canJump = c.Grounded || TimeSinceGrounded <= T.CoyoteTime;
            if (JumpBufferLeft > 0f && canJump && Phase != MovePhase.Rising)
            {
                vy = T.JumpSpeed;
                JumpBufferLeft = 0f;
                TimeSinceGrounded = T.CoyoteTime + 1f; // spend the coyote window
                jumpCut = false;
                JumpedThisStep = true;
                JumpCount++;
                airFromJump = true;
                Phase = MovePhase.Rising;
                if (Turning)
                {
                    Turning = false; TurnProgress = 0f;
                    if (want != 0)
                    {
                        Facing = want;
                        vx = Mathx.MoveTowards(vx, target, T.AirAccel * dt);
                        if ((c.WallLeft && vx < 0f) || (c.WallRight && vx > 0f)) vx = 0f;
                    }
                }
            }
            else if (c.Grounded && vy <= 0f)
            {
                vy = 0f;
                Phase = MovePhase.Grounded;
                airFromJump = false;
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
