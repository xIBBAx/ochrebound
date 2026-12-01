namespace Ochrebound.Game.World
{
    /// <summary>The one clock the living background reads (Hero Frame actors, ships, birds, flames): game time, or a pinned
    /// time for editor stills, so a capture at t = 0 s and t = 2 s shows exactly what play shows at those moments.
    /// In play it is game time with the jitter of each frame's timestamp taken out (27 Nov 2026, the owner: "the background
    /// characters, giants and titans jitter when they move"): a 24 fps drawing at 144 Hz should hold exactly 6 display
    /// frames, but the raw frame time wobbles across the drawing's boundary and the holds came out 5 or 7 (+-7 ms of 41.7,
    /// a visible stutter on slow movements). The clock advances by the frames' average length and is pulled gently towards
    /// the real time (no drift); after a hitch it snaps; a pause holds it (WorldPauseClock).</summary>
    public static class LiveClock
    {
        public static float Override = -1f;
        public static float Time => Override >= 0f ? Override : Smooth();

        static int frame = -1;
        static double clock = -1.0, avgDt = -1.0;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Override = -1f; frame = -1; clock = -1.0; avgDt = -1.0; }

        static float Smooth()
        {
            if (!UnityEngine.Application.isPlaying) return UnityEngine.Time.time;
            int f = UnityEngine.Time.frameCount;
            if (f == frame) return (float)clock;
            frame = f;
            double raw = UnityEngine.Time.timeAsDouble, dt = UnityEngine.Time.deltaTime;
            // paused (time scale 0): the world holds exactly where it was (never snaps back on Esc)
            if (clock >= 0.0 && dt <= 0.0) return (float)clock;
            if (clock < 0.0)
            {
                clock = raw; avgDt = dt > 0.0 && dt <= 0.05 ? dt : 1.0 / 60.0;
                return (float)clock;
            }
            if (dt <= 0.0) return (float)clock;
            // After a hitch or waking from SleepFps (8 fps -> 60/144 Hz): catch up forward to real time, never snap
            // backwards, and never let an outlier dt (> 50 ms) poison avgDt into running ahead of raw time.
            if (System.Math.Abs(raw - clock) > 0.12)
            {
                if (raw > clock) clock = raw;
                if (dt <= 0.05) avgDt = dt;
                return (float)clock;
            }
            if (dt <= 0.05)
            {
                if (avgDt <= 0.0 || dt < avgDt * 0.5) avgDt = dt;   // immediate drop on focus return from SleepFps
                else avgDt += (dt - avgDt) * 0.05;
            }
            double step = avgDt > 0.0 ? System.Math.Min(avgDt, 0.05) : System.Math.Min(dt, 0.05);
            double next = clock + step;
            next += (raw - next) * 0.05;                             // pulled gently towards real time
            if (next > clock) clock = next;                          // strictly monotonic: never backwards
            return (float)clock;
        }
    }
}
