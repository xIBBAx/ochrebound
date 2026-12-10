using System;

namespace Ochrebound.Core.Soundtrack
{
    /// <summary>A heavy wheel: it gathers speed when it is driven, runs down when it is not, and a push on the rim (a scrub)
    /// is felt and forgotten. Turns and turns a second.</summary>
    public struct Flywheel
    {
        public float Turns, Speed;
        /// <summary>The fastest a push may leave it going, turns a second.</summary>
        public const float MaxSpeed = 3f;

        public void Tick(float driven, float dt, float spinUp, float coastDown)
        {
            if (dt <= 0f) return;
            float tau = Math.Max(0.02f, Math.Abs(driven) > Math.Abs(Speed) ? spinUp : coastDown);
            float was = Speed, k = 1f - (float)Math.Exp(-dt / tau);
            Speed += (driven - Speed) * k;
            Turns += (was + Speed) * 0.5f * dt;
            if (Turns > 4096f || Turns < -4096f) Turns -= (float)Math.Truncate(Turns);       // whole turns are not kept for ever
        }

        public void Push(float turnsPerSecond) => Speed = Math.Max(-MaxSpeed, Math.Min(MaxSpeed, Speed + turnsPerSecond));
        public float Degrees => (Turns - (float)Math.Floor(Turns)) * 360f;
    }

    /// <summary>A hinged thing settling: a reading arm coming down on its wheel, a pendulum let go. A damped spring, stepped
    /// finely enough to stay steady at any frame rate.</summary>
    public struct Hinge
    {
        public float At, Velocity;

        public void Tick(float to, float dt, float stiffness, float damping)
        {
            for (float left = Math.Min(Math.Max(0f, dt), 0.25f); left > 0f;)
            {
                float h = Math.Min(left, 1f / 240f); left -= h;
                Velocity += ((to - At) * stiffness - Velocity * damping) * h;
                At += Velocity * h;
            }
        }
    }

    public static class FolioMotion
    {
        /// <summary>A band's level to a deflection: nothing below the floor, a soft knee, full at 1.</summary>
        public static float Deflect(float level, float rest, float full, float floor = 0.06f)
        {
            float x = (Math.Max(0f, Math.Min(1f, float.IsNaN(level) ? 0f : level)) - floor) / (1f - floor);
            x = Math.Max(0f, x);
            return rest + (full - rest) * (x * (2f - x));
        }

        /// <summary>The main wheel's speed for a piece, turns a second.</summary>
        public static float Drive(SoundtrackTrack t) => t.Mechanism.TurnsPerBar / t.BarSeconds;

        /// <summary>Where in the beat a moment falls (0 on it, just under 1 before the next).</summary>
        public static float BeatPhase(SoundtrackTrack t, float seconds)
        {
            float b = seconds * t.Bpm / 60f;
            return b - (float)Math.Floor(b);
        }

        /// <summary>An escapement's step: still, then a quick tick over in the first fifth of the beat with a hair of recoil.
        /// Whole beats since the start, plus the tick.</summary>
        public static float Escape(SoundtrackTrack t, float seconds)
        {
            float b = seconds * t.Bpm / 60f, whole = (float)Math.Floor(b), p = (b - whole) / 0.2f;
            if (p >= 1f) return whole + 1f;
            float e = p * p * (3f - 2f * p);
            return whole + e + 0.12f * (float)Math.Sin(p * Math.PI) * p;
        }
    }
}
