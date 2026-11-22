using System;

namespace Ochrebound.Core.Cinema
{
    public enum MotionProfile { Full, Reduced }

    /// <summary>
    /// "The Unchecked Page", the opening (docs/research/cinematic-direction-research.md 3.7.1). Morning on the Margin: the frame rests
    /// high on the cliffs and the Copyhouse's one dark window; a smooth page, the kind with no thumbprint, slips out on
    /// a gust and drifts toward the market; the camera comes down to the street without a cut and arrives, with zero
    /// velocity, exactly where play begins. Everything is a pure function of cinematic time, so it is the same every
    /// time, skippable to its end state, and testable without rendering a frame.
    /// </summary>
    public static class UncheckedPage
    {
        public const double Length = 10.0;          // handback (input unlocks) at the end
        // the title has left before the page does (OB-13): the page alone leads the eye down
        public const double TitleIn = 0.8, TitleOut = 2.3, PageRelease = 2.4, TravelStart = 3.4, Arrive = 8.8;
        public const double EaseIn = 1.2, EaseOut = 1.6;
        public const double Rise = 9.0, Drift = 1.2, StartZoom = 0.94;     // start: 9 m up, 1.2 m left, slightly wider
        public const double ReducedWashIn = 3.4, ReducedCut = 4.0, ReducedWashOut = 4.6;

        public struct Pose { public double X, Y, Ortho; }

        static double Smooth(double u) { u = Math.Max(0, Math.Min(1, u)); return u * u * (3 - 2 * u); }

        /// <summary>Share of the travel covered at time t (0 before TravelStart, 1 from Arrive): an eased trapezoid
        /// whose speed rises and falls smoothly (smoothstep ramps), so velocity is zero at both ends.</summary>
        public static double Travel(double t)
        {
            double T = Arrive - TravelStart, ta = EaseIn, td = EaseOut, cruise = T - ta - td;
            double total = ta / 2 + cruise + td / 2;     // distance in units of peak speed
            double s = t - TravelStart;
            if (s <= 0) return 0;
            if (s >= T) return 1;
            double d;
            if (s < ta) { double u = s / ta; d = ta * (u * u * u - u * u * u * u / 2); }
            else if (s < ta + cruise) d = ta / 2 + (s - ta);
            else { double u = (s - ta - cruise) / td; d = ta / 2 + cruise + td * (u - (u * u * u - u * u * u * u / 2)); }
            return d / total;
        }

        /// <summary>Peak camera speed in m/s for a travel of the given length.</summary>
        public static double PeakSpeed(double distance) => distance / (Arrive - TravelStart - EaseIn / 2 - EaseOut / 2);

        /// <summary>Camera pose at t, arriving at the gameplay pose (x0, y0, baseOrtho). Reduced: no travel at all; the
        /// frame holds high, an ink-wash covers the move (Wash) and the camera is placed at the street under it.</summary>
        public static Pose Camera(double t, MotionProfile p, double x0, double y0, double baseOrtho)
        {
            double k = p == MotionProfile.Full ? Travel(t) : (t >= ReducedCut ? 1 : 0);
            return new Pose
            {
                X = x0 - Drift * (1 - k),
                Y = y0 + Rise * (1 - k),
                Ortho = baseOrtho / (StartZoom + (1 - StartZoom) * k),
            };
        }

        /// <summary>Paper wash over the frame (1 = all paper): the scene inks in from the select screen's paper, and in
        /// Reduced motion a wash covers the place where the camera would have travelled.</summary>
        public static double Wash(double t, MotionProfile p)
        {
            double w = 1 - Smooth(t / 0.7);
            if (p == MotionProfile.Reduced)
            {
                if (t >= ReducedWashIn && t < ReducedCut) w = Math.Max(w, Smooth((t - ReducedWashIn) / (ReducedCut - ReducedWashIn)));
                else if (t >= ReducedCut && t < ReducedWashOut) w = Math.Max(w, 1 - Smooth((t - ReducedCut) / (ReducedWashOut - ReducedCut)));
            }
            return w;
        }

        /// <summary>Opacity of the title, "The Unchecked Page", set quietly over the still opening frame.</summary>
        public static double Title(double t) => Math.Min(Smooth((t - TitleIn) / 0.5), 1 - Smooth((t - (TitleOut - 0.6)) / 0.6));

        /// <summary>The page relative to its release point (metres, play plane): falls with a paper's slow sway and
        /// tumble, carried downwind (+x). Visible from release until it has left toward the market.</summary>
        public static (double dx, double dy, double tumble, bool visible) Page(double t)
        {
            double s = t - PageRelease;
            if (s < 0) return (0, 0, 0, false);
            double dx = 0.95 * s + 0.18 * Math.Sin(s * 2.1);              // downwind drift with a side-slip
            double dy = -(0.55 * s + 0.12 * s * s) + 0.06 * Math.Sin(s * 4.2); // slow, settling fall with flutter
            double tumble = Math.Cos(Math.Floor(s * 12) / 12 * 3.3);        // turns over on twos (12 drawings a second)
            return (dx, dy, tumble, s <= Arrive - PageRelease - 1.0);
        }

        /// <summary>Global light as a share of the gameplay value: morning comes up as the frame settles.</summary>
        public static double Light(double t) => 0.91 + 0.09 * Smooth((t - TravelStart) / (Arrive - TravelStart));

        /// <summary>Master audio: 0.3 s of silence, then the morning comes in; a held breath (-3 dB) before the gust.</summary>
        public static double Ambience(double t)
        {
            double a = Smooth((t - 0.3) / 1.4);
            if (t >= 2.2 && t < 2.4) a *= 1 - 0.29 * Smooth((t - 2.2) / 0.2);
            else if (t >= 2.4 && t < 3.0) a *= 0.71 + 0.29 * Smooth((t - 2.4) / 0.6);
            return a;
        }

        public static readonly Caption[] SoundCaptions = { new Caption { Start = 2.4, End = 4.4, Text = "[wind rises]" } };
    }
}
