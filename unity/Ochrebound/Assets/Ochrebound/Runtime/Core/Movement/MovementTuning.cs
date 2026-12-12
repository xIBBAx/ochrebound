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
        // owner, 26 Nov 2026: the children NEVER run. A calm, weighty stroll with an eased start, a settled stop on both
        // feet and an unhurried turn. RunSpeed (the name kept for the serialized asset and older readers) is the stroll's
        // top speed: 1.3 m/s is a Froude number of ~0.31 on Ishia's 0.55 m legs, the dynamics of a ~1.55 m/s adult stroll
        // (tools/anim/acting.py; measured on real captures by tools/anim/mocap/bvh_study.py).
        public float RunSpeed = 1.5f;           // m/s: the walk's top speed (owner, 26 Nov 2026: "~1.5-1.85 m/s", walk only)
        public float WalkSpeed = 1.5f;          // m/s: the same (there is no faster gait)
        public float GroundAccel = 3.4f;        // m/s^2: ~0.38 s from standing to the stroll (the first step leans in)
        public float GroundDecel = 4.5f;        // m/s^2 with no input, unless the drawings ask for a stop on a footfall
        public float SkidDecel = 6f;            // m/s^2 braking against the direction of travel (before the turn)
        public float SkidMinSpeed = 99f;        // never: a stroll has no skid
        public float TurnTime = 0.36f;          // s standing still while the body turns round (drawings: "turn")
        public float BrakeMin = 2.6f;           // m/s^2: the stopping step's own deceleration (arrive profile)
        public float BrakeMax = 9f;             // m/s^2: never brakes harder than this
        public float AirAccel = 38f;
        public float AirDecel = 14f;
        public float JumpHeight = 1.0f;         // m, apex of a full jump: a human jump (owner, 26 Nov 2026: ~0.85-1.15 m, not 2.4)
        public float TimeToApex = 0.36f;        // s
        public float JumpCutGravity = 2.6f;     // gravity multiplier after an early release (variable height)
        public float FallGravity = 1.55f;       // heavier on the way down: lands with weight
        // 13 Dec 2026 (owner's yes to the feel audit): 1.6 -> 1.2. At 1.6 m/s (29 % of the launch) the hang held a full jump
        // at the top for 0.458 s, past the 0.25-0.45 s a grounded platformer reads as weighty; at 1.2 (22 %) a held jump peaks
        // at 1.022 m at 0.433 s with 0.833 s of air (was 1.057 m, 0.883 s), inside the owner's 0.85-1.15 m human jump
        public float ApexHangSpeed = 1.2f;      // |vy| below this near the apex...
        public float ApexHangGravity = 0.5f;    // ...gravity is halved while jump is held
        public float MaxFallSpeed = 17f;
        public float CoyoteTime = 0.10f;        // s after walking off a ledge that a jump still works
        public float JumpBuffer = 0.12f;        // s a jump press waits for the ground
        public float LandingRecovery = 0.06f;   // s of visual weight only: never blocks input

        /// <summary>A separate copy (one body's own pace without changing the shared asset's values).</summary>
        public MovementTuning Copy() => (MovementTuning)MemberwiseClone();

        public float Gravity => 2f * JumpHeight / (TimeToApex * TimeToApex);
        public float JumpSpeed => 2f * JumpHeight / TimeToApex;

        public MovementTuning Clone() => (MovementTuning)MemberwiseClone();
    }
}
