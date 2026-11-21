using System;

namespace Ochrebound.Core.Cinema
{
    /// <summary>
    /// Skipping a cinematic is deliberate but never a test of strength (Game Accessibility Guidelines: offer an
    /// alternative to holding): hold the skip control for 1.0 s, or press it twice within 3 s. Skip is never bound
    /// to jump or move, so a press meant for play cannot throw a scene away.
    /// </summary>
    public sealed class SkipGesture
    {
        public const double HoldSeconds = 1.0, DoublePressWindow = 3.0;
        double held, sinceFirstPress = double.PositiveInfinity;
        public bool Triggered { get; private set; }
        public double HoldProgress => Math.Min(1.0, held / HoldSeconds);
        public bool AwaitingSecondPress => sinceFirstPress <= DoublePressWindow;

        /// <summary>One step: held = the control is down now; pressed = it went down during this step.</summary>
        public void Step(double dt, bool held, bool pressed)
        {
            if (Triggered) return;
            this.held = held ? this.held + dt : 0;
            sinceFirstPress += dt;
            if (pressed)
            {
                if (sinceFirstPress <= DoublePressWindow && sinceFirstPress > 0) Triggered = true;
                else sinceFirstPress = 0;
            }
            if (this.held >= HoldSeconds) Triggered = true;
        }
    }
}
