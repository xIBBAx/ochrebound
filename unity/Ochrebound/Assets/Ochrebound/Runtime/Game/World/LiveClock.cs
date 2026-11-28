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
        static void ResetStatics() { frame = -1; clock = -1.0; avgDt = -1.0; }

        static float Smooth()
        {
            if (!UnityEngine.Application.isPlaying) return UnityEngine.Time.time;
            int f = UnityEngine.Time.frameCount;
            if (f == frame) return (float)clock;
            frame = f;
            double raw = UnityEngine.Time.timeAsDouble, dt = UnityEngine.Time.deltaTime;
            // paused (time scale 0): the world holds exactly where it was. Snapping to the raw time here sent the whole world
            // back by the smoothing's lead (measured live 28 Nov 2026: 29.0475 -> 28.9384 s, a 0.11 s jump back on Esc right
            // after a hitch); held, play carries on from the same instant and the smoothing eases the lead out, never back
            if (clock >= 0.0 && dt <= 0.0) return (float)clock;
            if (clock < 0.0 || dt <= 0.0 || System.Math.Abs(raw - clock) > 0.12)
            {   // the first frame or a hitch: the real time as it is
                clock = raw; avgDt = dt > 0.0 ? dt : avgDt;
                return (float)clock;
            }
            avgDt = avgDt <= 0.0 ? dt : avgDt + (dt - avgDt) * 0.05;               // the frames' average length
            double next = clock + avgDt;
            next += (raw - next) * 0.05;                                         // pulled towards the real time
            if (next > clock) clock = next;                                      // never backwards
            return (float)clock;
        }
    }
}
