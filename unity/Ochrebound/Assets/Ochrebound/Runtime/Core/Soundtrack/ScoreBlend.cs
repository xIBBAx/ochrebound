using System;

namespace Ochrebound.Core.Soundtrack
{
    /// <summary>Cross-fading two pieces of music at constant power: cos and sin of a quarter turn, whose squares always add to
    /// one, so the middle of the fade neither dips nor bulges.</summary>
    public static class EqualPower
    {
        public static void Gains(float t, out float from, out float to)
        {
            t = Math.Max(0f, Math.Min(1f, float.IsNaN(t) ? 0f : t));
            from = t >= 1f ? 0f : (float)Math.Cos(t * Math.PI * 0.5); to = (float)Math.Sin(t * Math.PI * 0.5);
        }
    }

    /// <summary>
    /// The score's sense of the hour, engine-free. The quarter's light says how dark it is (0 day, <see cref="Dusk"/> at
    /// dusk, 1 at night); this decides which theme that calls for, and how far across the two are.
    ///   * It never flickers: the night theme is called above <see cref="NightAbove"/> and let go below
    ///     <see cref="DayBelow"/>, and either has to hold for <see cref="Settle"/> seconds. H pressed through the hours
    ///     changes nothing until it stops.
    ///   * A change waits for the theme that is leaving to reach a bar line, up to one bar.
    ///   * Dusk draws a veil (a low-pass) over the day's theme before the night takes it, and every crossing passes through
    ///     one, so the daylight is heard to drain out of the stone first.
    /// </summary>
    public sealed class ScoreClimate
    {
        public const float Dusk = 0.30f, NightAbove = 0.66f, DayBelow = 0.40f, Settle = 0.9f, CrossSeconds = 5f, LightSeconds = 0.8f, VeilSeconds = 2.5f;
        public const float OpenHz = 22000f, DuskHz = 7000f, CrossHz = 2400f;

        float calm;            // seconds the light has asked for the other theme
        float barWait;         // seconds spent waiting for the bar line
        bool waiting;
        float dusky;           // the dusk's share of the veil, 0..1, drawn over VeilSeconds

        /// <summary>How dark it sounds (the light's own level, smoothed).</summary>
        public float Dark { get; private set; }
        /// <summary>The theme called for.</summary>
        public bool Night { get; private set; }
        /// <summary>0 the day's theme .. 1 the night's.</summary>
        public float Mix { get; private set; }
        /// <summary>A change of theme has been decided and is waiting for the bar.</summary>
        public bool Waiting => waiting;
        public bool Crossing => Night ? Mix < 1f : Mix > 0f;

        /// <summary>Start (or come back) with the hour as it is, nothing crossing.</summary>
        public void Snap(float dark)
        {
            Dark = Clamp01(dark); Night = Dark > 0.5f; Mix = Night ? 1f : 0f; dusky = Clamp01(Dark / Dusk); calm = 0f; waiting = false; barWait = 0f;
        }

        /// <param name="dark">how dark the quarter is now (0..1)</param>
        /// <param name="toBar">seconds until the theme now sounding reaches its next bar line (0 when nothing is sounding)</param>
        public void Tick(float dark, float dt, float toBar = 0f)
        {
            dt = Math.Max(0f, dt); dark = Clamp01(dark);
            Dark += (dark - Dark) * (1f - (float)Math.Exp(-dt / LightSeconds));
            if (Math.Abs(dark - Dark) < 1e-4f) Dark = dark;
            bool wants = Night ? Dark >= DayBelow : Dark > NightAbove;         // the theme the light asks for now
            if (waiting)
            {
                if (wants == Night) { waiting = false; calm = 0f; }            // the light changed its mind before the bar came
                else { barWait += dt; if (toBar <= Math.Max(dt, 0.03f) || barWait >= MaxBarWait) { Night = wants; waiting = false; calm = 0f; } }
            }
            else if (wants != Night)
            {
                calm += dt;
                if (calm >= Settle) { waiting = true; barWait = 0f; if (toBar <= 0f) { Night = wants; waiting = false; calm = 0f; } }
            }
            else calm = 0f;
            Mix = Toward(Mix, Night ? 1f : 0f, dt / CrossSeconds);
            dusky = Toward(dusky, Clamp01(Dark / Dusk), dt / VeilSeconds);
        }

        public const float MaxBarWait = 2.8f;                                  // one bar of either theme

        public void Gains(out float day, out float night) => EqualPower.Gains(Mix, out day, out night);

        /// <summary>The veil's low-pass, Hz: open by day and by full night, warm at dusk, darkest half-way across.</summary>
        public float VeilHz
        {
            get
            {
                float dusk = Smooth(dusky) * (1f - Mix);
                float cross = (float)Math.Sin(Mix * Math.PI);
                double hz = Math.Exp(Lerp(Math.Log(OpenHz), Math.Log(DuskHz), dusk));
                hz = Math.Exp(Lerp(Math.Log(hz), Math.Log(CrossHz), cross));
                return (float)hz;
            }
        }

        static float Clamp01(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));
        static double Lerp(double a, double b, double t) => a + (b - a) * t;
        static float Smooth(float x) { x = Clamp01(x); return x * x * (3f - 2f * x); }
        internal static float Toward(float v, float to, float step) => v < to ? Math.Min(to, v + step) : Math.Max(to, v - step);
    }

    /// <summary>
    /// The night theme's breathing, engine-free: in the street it plays through once from a bar line, fades under its own
    /// quiet last bar, leaves the crickets and the far water alone for a while, then comes back in at a different phrase.
    /// (In the Sound Folio it simply loops.)
    /// </summary>
    public sealed class NightCycle
    {
        public enum Step { None, Enter, Rest }

        /// <summary>The bars it may come in on: the whispered opening first, then the starts of later phrases.</summary>
        public static readonly int[] EntryBars = { 0, 16, 4, 32 };
        public const float FadeSeconds = 2.6f, RestLeast = 11f, RestMost = 19f;

        readonly float bar, length;
        float rest;
        public NightCycle(float barSeconds, float lengthSeconds) { bar = Math.Max(0.1f, barSeconds); length = Math.Max(bar, lengthSeconds); }

        public bool Resting { get; private set; }
        /// <summary>Full cycles played since the night fell.</summary>
        public int Rounds { get; private set; }
        /// <summary>Where the current cycle came in, seconds.</summary>
        public float EntryAt { get; private set; }
        /// <summary>The breath's own gain (1 sounding, 0 resting).</summary>
        public float Gain { get; private set; } = 1f;

        /// <summary>The night falls (again): back to the opening.</summary>
        public void Begin() { Resting = false; Rounds = 0; Gain = 1f; EntryAt = 0f; rest = 0f; }

        /// <summary>The bar a cycle comes in on. Never the same twice running.</summary>
        public float EntryFor(int round) => EntryBars[((round % EntryBars.Length) + EntryBars.Length) % EntryBars.Length] * bar;

        /// <summary>How long the quiet after a cycle lasts: between eleven and nineteen seconds, different each time.</summary>
        public static float RestFor(int round) => RestLeast + (RestMost - RestLeast) * (((round * 5) % 8 + 8) % 8) / 7f;

        /// <param name="position">where the theme is, seconds</param>
        public Step Tick(float position, float dt)
        {
            dt = Math.Max(0f, dt);
            if (Resting)
            {
                rest -= dt;
                if (rest > 0f) return Step.None;
                Resting = false; EntryAt = EntryFor(Rounds); Gain = 1f;
                return Step.Enter;
            }
            float left = length - position;
            Gain = Math.Max(0f, Math.Min(1f, left / FadeSeconds));
            if (left > 0.06f) return Step.None;
            rest = RestFor(Rounds); Rounds++; Resting = true; Gain = 0f;
            return Step.Rest;
        }
    }

    /// <summary>
    /// Who has the floor, engine-free. The street's music gives way to a page laid over it and stops for a room with music of
    /// its own, and comes back exactly as it was when the last of them has gone, whatever order they close in.
    /// </summary>
    public sealed class ScoreFloor
    {
        [Flags] public enum Ask { None = 0, Reading = 1, Title = 2, Folio = 4 }
        public const float ReadingDb = -4f, DuckSeconds = 0.6f;

        public Ask Asks { get; private set; }
        /// <summary>The street's duck now (1 full).</summary>
        public float Duck { get; private set; } = 1f;
        /// <summary>The street's sources are paused, holding their place (the title or the Sound Folio has the floor).</summary>
        public bool Paused => (Asks & (Ask.Title | Ask.Folio)) != 0;
        /// <summary>The title's own theme may sound (nothing louder has the floor).</summary>
        public bool TitleMaySound => (Asks & Ask.Folio) == 0;

        public void Set(Ask who, bool on) => Asks = on ? Asks | who : Asks & ~who;

        public float Target => Paused ? 0f : (Asks & Ask.Reading) != 0 ? (float)Math.Pow(10.0, ReadingDb / 20.0) : 1f;

        public void Tick(float dt) => Duck = ScoreClimate.Toward(Duck, Target, Math.Max(0f, dt) / DuckSeconds);
    }
}
