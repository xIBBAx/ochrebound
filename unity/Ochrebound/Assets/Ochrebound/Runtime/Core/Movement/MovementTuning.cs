using System;

namespace Ochrebound.Core.Movement
{
    /// <summary>
    /// Every number that decides how a protagonist moves. Ishia and Kai share ONE instance: personality
    /// lives in their drawings, never in their physics (enforced by tests).
    /// Jump shape follows Kyle Pittman's "Building a Better Jump" (GDC 2016): pick the apex height and
    /// the time to reach it, derive gravity and launch speed (g = 2h / t^2, v0 = 2h / t).
    /// Forgiveness values are in the range Celeste's published Player.cs uses (coyote time 0.1 s).
    /// </summary>
    [Serializable]
    public sealed class MovementTuning
    {
        public float RunSpeed = 6.8f;           // m/s, matches the run cycle's ground speed
        public float WalkSpeed = 1.25f;          // m/s at light stick pressure
        public float GroundAccel = 60f;         // m/s^2 toward the target speed
        public float GroundDecel = 70f;         // m/s^2 when there is no input
        public float SkidDecel = 46f;           // m/s^2 while braking against the direction of travel
        public float SkidMinSpeed = 4.2f;       // reversing faster than this plays the skid
        public float AirAccel = 38f;
        public float AirDecel = 14f;
        public float JumpHeight = 2.35f;        // m, apex of a full-height jump (about 1.6 body heights)
        public float TimeToApex = 0.36f;        // s
        public float JumpCutGravity = 2.6f;     // gravity multiplier after an early release (variable height)
        public float FallGravity = 1.55f;       // heavier on the way down: lands with weight
        public float ApexHangSpeed = 1.6f;      // |vy| below this near the apex...
        public float ApexHangGravity = 0.5f;    // ...gravity is halved while jump is held
        public float MaxFallSpeed = 17f;
        public float CoyoteTime = 0.10f;        // s after walking off a ledge that a jump still works
        public float JumpBuffer = 0.12f;        // s a jump press waits for the ground
        public float LandingRecovery = 0.06f;   // s of visual weight only: never blocks input
        public float CrouchSpeed = 1.6f;        // m/s tucked down (owner request, 21 Nov)
        public float CrouchHeight = 0.86f;      // m, collision box height while tucked (standing box: controller)

        public float Gravity => 2f * JumpHeight / (TimeToApex * TimeToApex);
        public float JumpSpeed => 2f * JumpHeight / TimeToApex;

        public MovementTuning Clone() => (MovementTuning)MemberwiseClone();
    }
}
