using System;
using System.Collections.Generic;

namespace Ochrebound.Core.Cinema
{
    /// <summary>
    /// Engine-free heart of the CinematicDirector (docs/CINEMATIC_DIRECTION.md, section 3.3). Both modes
    /// (fully animated in-engine scenes and 2.5D parallax tableaux) run through this one session: a single
    /// deterministic clock, input locked while playing, hold-to-skip, captions, reduced motion, and a
    /// clean handback to gameplay. The Unity side (Timeline, Cinemachine, audio) only reads it.
    /// </summary>
    public enum SessionPhase { Idle, Playing, Skipping, HandingBack, Done }

    public sealed class Caption
    {
        public double Start, End;
        public string Text;
    }

    public sealed class CinematicSession
    {
        public const double HoldToSkipSeconds = 1.0;
        public const double HandbackSeconds = 0.35;   // input returns after the transition settles, never mid-fade

        public SessionPhase Phase { get; private set; } = SessionPhase.Idle;
        public double Time { get; private set; }
        public double Length { get; }
        public bool InputLocked => Phase == SessionPhase.Playing || Phase == SessionPhase.Skipping || Phase == SessionPhase.HandingBack;
        public double SkipProgress => Math.Min(1.0, held / HoldToSkipSeconds);
        public bool WasSkipped { get; private set; }
        readonly List<Caption> captions;
        double held, handback;

        public CinematicSession(double lengthSeconds, IEnumerable<Caption> captions = null)
        {
            Length = lengthSeconds;
            this.captions = captions != null ? new List<Caption>(captions) : new List<Caption>();
        }

        public void Play() { if (Phase == SessionPhase.Idle) { Phase = SessionPhase.Playing; Time = 0; } }

        /// <summary>Advance by dt. skipHeld: the skip control is held this step (keyboard, pad or pointer).</summary>
        public void Tick(double dt, bool skipHeld)
        {
            switch (Phase)
            {
                case SessionPhase.Playing:
                    Time += dt;
                    held = skipHeld ? held + dt : 0;
                    if (held >= HoldToSkipSeconds) { Phase = SessionPhase.Skipping; WasSkipped = true; }
                    else if (Time >= Length) { Time = Length; Phase = SessionPhase.HandingBack; handback = 0; }
                    break;
                case SessionPhase.Skipping:   // jump to the end state in one step: no fast-forward smear
                    Time = Length; Phase = SessionPhase.HandingBack; handback = 0;
                    break;
                case SessionPhase.HandingBack:
                    handback += dt;
                    if (handback >= HandbackSeconds) Phase = SessionPhase.Done;
                    break;
            }
        }

        public string CaptionAt(double t)
        {
            foreach (var c in captions) if (t >= c.Start && t < c.End) return c.Text;
            return null;
        }

        /// <summary>Reduced motion keeps the composition (start and end framing) but damps travel and pushes.
        /// k = 1 full motion, 0 still; the default reduced setting keeps 35% of the travel.</summary>
        public static double DampMotion(double offset, double k) => offset * Math.Max(0, Math.Min(1, k));

        /// <summary>One parallax formula for gameplay layers and painted tableaux: screen offset of a layer
        /// at depth factor p (0 = play plane, 1 = fixed to the camera) for a camera offset c.</summary>
        public static double ParallaxOffset(double cameraOffset, double p) => -cameraOffset * (1 - p);
    }
}
