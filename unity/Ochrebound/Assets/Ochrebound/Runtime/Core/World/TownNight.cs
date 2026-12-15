using System;
using Ochrebound.Core.Story;

namespace Ochrebound.Core.World
{
    /// <summary>
    /// The quarter's night, house by house (10 Dec 2026; docs/STORY.md: "a better lamp in a window"). Every lit window in
    /// the street has a household behind it with its own hours: the bakers are first to bed and first up again long before
    /// the light, the potters close the shop and go upstairs, the scribe copies on into the small hours, and a lamp is
    /// always left burning behind the round house door. The people the siblings helped are up later than the rest, by a better
    /// lamp: Hesper with her loads once her crew has braced the bridge, Orrin with his index once it is pegged on the
    /// board, Saba with her readings once the dye beds have had their water.
    ///
    /// Clock times are minutes of the day. When the player's hour follows their own clock ("As outside") the street keeps
    /// the real hour; when they chose the Night themselves, the town's own night starts at nine and runs at
    /// <see cref="Rate"/> minutes a second, so the whole arc (every lamp lit, one going out after another, the deep night,
    /// the bakers' lamp) plays in about nine minutes, and then holds in the small hours. A night brought on again starts
    /// again at nine. Engine-free, so its promises are tested on their own (EditMode: TownNightTests): the street is never
    /// all dark, the lamps go out one at a time, nobody is in bed when the night falls on any day of the year, and someone
    /// glimpsed through the glass never appears or vanishes inside the lit window.
    /// </summary>
    public static class TownNight
    {
        /// <summary>A clock time as a minute of the day.</summary>
        public static int At(int hour, int minute) => hour * 60 + minute;

        /// <summary>No such hour: a lamp lit since dusk, one that burns all night, a household not up before morning.</summary>
        public const int Never = -1;

        /// <summary>The evening's own count, minutes after 15:00, so that one night (dusk to dawn, in any season) never
        /// wraps past midnight.</summary>
        public static int Evening(int minuteOfDay) => (((minuteOfDay - 900) % 1440) + 1440) % 1440;

        public sealed class Household
        {
            /// <summary>The lit window (StreetWindows' name for it).</summary>
            public readonly string Window;
            /// <summary>Who lives behind it, for the docs and the log.</summary>
            public readonly string Who;
            /// <summary>When the lamp is lit (<see cref="Never"/>: lit since dusk), put out (Never: burns all night) and lit
            /// again before the morning (Never: not before the light).</summary>
            public readonly int Up, Bed, Rise;
            /// <summary>The story beat after which this household reads by a better lamp, and is up until <see cref="LateBed"/>
            /// with it (null: the lamp they have always had).</summary>
            public readonly string Learned;
            public readonly int LateBed;
            /// <summary>Said once, the first night the better lamp is seen lit.</summary>
            public readonly string Lamp;

            public Household(string window, string who, int up, int bed, int rise, string learned = null, int lateBed = Never, string lamp = null)
            {
                Window = window; Who = who; Up = up; Bed = bed; Rise = rise; Learned = learned; LateBed = lateBed; Lamp = lamp;
            }

            /// <summary>When the lamp goes out tonight: later with the better lamp.</summary>
            public int BedTonight(bool learned) => learned && Learned != null ? LateBed : Bed;
        }

        /// <summary>Every lit window's household, the lane's first (Plane L4) and then the terrace's (L3). The banked oven
        /// is no one's lamp: its embers keep their own hours.</summary>
        public static readonly Household[] All =
        {
            new Household("printer's window", "Orrin, at the press", Never, At(23, 40), Never,
                          StoryBeats.Ch3Built, At(1, 40), "A better lamp in the Presshouse window  ·  Orrin is up late with his index"),
            new Household("smith's shutters", "the smith", Never, At(21, 45), At(5, 10)),
            new Household("round house door", "a lamp left burning behind the door", Never, Never, Never),
            new Household("round house window", "the round house", Never, At(23, 15), Never),
            new Household("bakery's upper window", "the bakers", Never, At(21, 25), At(3, 40)),
            new Household("scribe's slit", "the scribe", Never, At(4, 15), Never),
            new Household("arched window over the well's passage", "over the passage", Never, At(22, 35), Never),
            new Household("potter's shutters", "the potters' shop", Never, At(21, 55), Never),
            new Household("potter's upper window", "the potters, upstairs", At(21, 57), At(23, 5), Never),
            new Household("mid terrace arched window", "the mid terrace", Never, At(23, 25), Never),
            new Household("mid terrace twin arches", "the twin arches", Never, At(0, 15), Never),
            new Household("crane house upper window", "Hesper's crew", Never, At(22, 25), Never,
                          StoryBeats.Ch2Built, At(1, 10), "A better lamp in the crane house  ·  Hesper is up late with her loads"),
            new Household("courtyard shuttered window", "the courtyard", Never, At(21, 35), Never),
            new Household("hillside cottage window", "the hillside cottage", Never, At(22, 55), At(4, 50)),
            new Household("green-shuttered window, lower court", "the lower court", Never, At(23, 55), Never),
            new Household("small window by the steps", "by the steps", Never, At(22, 15), Never),
            new Household("small window over the steps", "Saba", Never, At(22, 45), Never,
                          StoryBeats.Ch4Built, At(0, 50), "A better lamp over the steps  ·  Saba is up late with her readings"),
            new Household("shuttered window, east court", "the east court", Never, At(22, 5), At(4, 30)),
            new Household("grilled window by the arch door", "by the arch door", Never, At(2, 30), Never),
        };

        /// <summary>The household behind a window (null: no one's lamp, or no such window).</summary>
        public static Household For(string window)
        {
            foreach (var h in All) if (h.Window == window) return h;
            return null;
        }

        /// <summary>Whether a household's lamp is lit at a minute of the day (learned: the better lamp is theirs).</summary>
        public static bool Lit(Household h, int minuteOfDay, bool learned)
        {
            int e = Evening(minuteOfDay);
            int up = h.Up == Never ? 0 : Evening(h.Up);
            int bed = h.BedTonight(learned);
            int bedE = bed == Never ? 1440 : Evening(bed);
            int riseE = h.Rise == Never ? 1440 : Evening(h.Rise);
            return (e >= up && e < bedE) || e >= riseE;
        }

        // ---- the town's own night, when the player brings it on ------------------------------------------------------

        /// <summary>The hour an Amber Dusk keeps: early evening, everyone up.</summary>
        public static readonly int Dusk = At(19, 30);
        /// <summary>The night the player brings on starts at nine...</summary>
        public static readonly int Nightfall = At(21, 0);
        /// <summary>...runs at this many minutes of the town's night for each second of play...</summary>
        public const float Rate = 0.75f;
        /// <summary>...and holds here: the dawn comes with the hour of the quarter, never with this clock.</summary>
        public static readonly int SmallHours = At(4, 40);

        /// <summary>The town's minute of the day a number of seconds after the player's night fell.</summary>
        public static int NightMinute(double seconds)
        {
            int from = Evening(Nightfall), to = Evening(SmallHours);
            double e = from + Math.Max(0.0, seconds) * Rate;
            int ev = e >= to ? to : (int)Math.Floor(e);
            return (ev + 900) % 1440;
        }

        // ---- someone in the room: a figure passing the lamp, seen through the glass ----------------------------------

        /// <summary>Someone seen through a lit window: where they are (plane units from the opening's centre), the bob of
        /// their step (plane units), whether they are there at all, and when they came in (seconds of play): a figure
        /// already in the room when the window was lit or came into the street's view is not shown, since it would
        /// appear in the middle of the glass.</summary>
        public struct Figure
        {
            public bool On;
            public float X, Bob;
            public double Since;
        }

        /// <summary>A walk indoors, in person heights a second (a little under a metre a second).</summary>
        public const float Speed = 0.55f;
        /// <summary>Half the shoulders and their soft edge, in person heights (OchreNightPane's figure: 0.145 and 0.025):
        /// a figure this far beyond the lit pane is wholly out of it.</summary>
        public const float HalfBody = 0.17f;

        /// <summary>Where someone's head is in a window (plane units above the opening's bottom; openingH and person in plane
        /// units): they stand on the room's floor, about 0.9 m under the sill of an ordinary window and less under a tall
        /// one, and a small window shows head and shoulders, never a head cut off by the lintel.</summary>
        public static float HeadY(float openingH, float person)
        {
            float t = (openingH / person - 0.6f) / 0.6f;
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            float sill = person * (0.53f + (0.2f - 0.53f) * t);
            return Math.Min(0.93f * person - sill, 0.72f * openingH);
        }
        /// <summary>Each window has at most one figure in each slot of this many seconds, and one in this share of them.</summary>
        public const float Slot = 45f, PassShare = 0.5f;
        /// <summary>A visit's pause at the window, seconds (someone stops to look out).</summary>
        public const float StandMin = 2.5f, StandMax = 5f;

        /// <summary>Where a figure enters and leaves: wholly outside the lit pane (quadHalf: half the pane's width, plane
        /// units), so no one ever appears or vanishes inside the glass.</summary>
        public static float Edge(float quadHalf, float person) => quadHalf + (HalfBody + 0.02f) * person;

        /// <summary>The figure in a window at a moment (t: seconds of play; seed: the window's own number). Most often
        /// someone crosses the room; sometimes they come to the window, stand a few seconds, and go. Deterministic: the
        /// same window at the same moment always shows the same.</summary>
        public static Figure FigureAt(int seed, double t, float openingW, float quadHalf, float person)
        {
            var f = new Figure();
            double off = U(Hash(seed, -7), 0) * Slot;
            double tt = t + off;
            long slot = (long)Math.Floor(tt / Slot);
            float ts = (float)(tt - slot * Slot);
            uint h = Hash(seed, slot);
            if (U(h, 0) >= PassShare) return f;
            float edge = Edge(quadHalf, person), v = Speed * person;
            bool fromLeft = U(h, 1) < 0.5f;
            float sideIn = fromLeft ? -edge : edge;
            if (U(h, 2) < 0.6f)
            {   // crossing the room
                float dur = 2f * edge / v;
                float start = U(h, 3) * (Slot - dur - 1f);
                float u = ts - start;
                if (u < 0f || u > dur) return f;
                f.On = true; f.X = sideIn + (fromLeft ? v : -v) * u; f.Bob = Step(u, person); f.Since = t - u;
                return f;
            }
            // a visit: in, a look out, and away (by the way they came, or on across)
            float stand = (U(h, 4) - 0.5f) * 0.5f * openingW;
            float hold = StandMin + (StandMax - StandMin) * U(h, 5);
            float sideOut = U(h, 6) < 0.5f ? sideIn : -sideIn;
            float tin = Math.Abs(stand - sideIn) / v, tout = Math.Abs(sideOut - stand) / v;
            float total = tin + hold + tout;
            float st = U(h, 3) * (Slot - total - 1f);
            float w = ts - st;
            if (w < 0f || w > total) return f;
            f.On = true; f.Since = t - w;
            if (w < tin) { f.X = Lerp(sideIn, stand, w / tin); f.Bob = Step(w, person); }
            else if (w < tin + hold) { f.X = stand; f.Bob = 0f; }
            else { float k = w - tin - hold; f.X = Lerp(stand, sideOut, k / tout); f.Bob = Step(k, person); }
            return f;
        }

        // ---- going to bed and getting up: someone comes to the lamp ---------------------------------------------------

        /// <summary>Going to bed: someone walks to the lamp, a breath at it, and the light goes down. Seconds.</summary>
        public const float BedWalk = 1.5f, BedHold = 0.7f, BedFade = 1.1f;
        /// <summary>The whole of it, and under Reduced Motion (no one walks: the light only goes down).</summary>
        public static float BedTime(bool calm) => calm ? BedFade : BedWalk + BedHold + BedFade;

        /// <summary>The lamp's share of its light u seconds after its hour to go out.</summary>
        public static float BedLight(float u, bool calm)
        {
            float fade = calm ? u : u - BedWalk - BedHold;
            return 1f - Smooth(fade / BedFade);
        }

        /// <summary>The one who puts the lamp out: in from a side to the lamp (lampX, plane units from the opening's
        /// centre), and still there as the light goes. None under Reduced Motion.</summary>
        public static Figure BedFigure(float u, bool calm, bool fromLeft, float lampX, float quadHalf, float person)
        {
            var f = new Figure();
            if (calm || u < 0f) return f;
            float side = fromLeft ? -Edge(quadHalf, person) : Edge(quadHalf, person);
            f.On = true;
            if (u < BedWalk) { f.X = Lerp(side, lampX, Smooth(u / BedWalk)); f.Bob = Step(u, person); }
            else f.X = lampX;
            return f;
        }

        /// <summary>Getting up: the wick takes (a third of a second, a flare a quarter brighter), someone stands at it a
        /// moment and walks off. Seconds.</summary>
        public const float RiseCatch = 1.2f, RiseHold = 0.8f, RiseWalk = 1.5f;
        public static float RiseTime(bool calm) => calm ? 1f : RiseCatch + RiseHold + RiseWalk;

        /// <summary>The lamp's share of its light u seconds after its hour to be lit.</summary>
        public static float RiseLight(float u, bool calm)
        {
            if (u <= 0f) return 0f;
            if (calm) return Smooth(u);
            if (u >= RiseCatch) return 1f;
            float taking = Smooth(u / 0.35f);
            float d = (u - 0.45f) / 0.25f;
            return taking * (1f + 0.25f * (float)Math.Exp(-d * d));
        }

        /// <summary>The one who lit it: at the lamp from the first moment, then off to a side, wholly out of the pane.</summary>
        public static Figure RiseFigure(float u, bool calm, bool toLeft, float lampX, float quadHalf, float person)
        {
            var f = new Figure();
            if (calm || u < 0f || u > RiseTime(false)) return f;
            float side = toLeft ? -Edge(quadHalf, person) : Edge(quadHalf, person);
            f.On = true;
            float k = u - RiseCatch - RiseHold;
            if (k <= 0f) f.X = lampX;
            else { f.X = Lerp(lampX, side, Smooth(k / RiseWalk)); f.Bob = Step(k, person); }
            return f;
        }

        /// <summary>Where a household's lamp stands in its room (plane units from the opening's centre): its own, always.</summary>
        public static float LampX(int seed, float openingW) => (U(Hash(seed, -3), 0) - 0.5f) * 0.3f * openingW;
        /// <summary>Which side of the room a household's bed is (its walk to the lamp comes from there, and goes back).</summary>
        public static bool BedOnLeft(int seed) => U(Hash(seed, -5), 0) < 0.5f;

        // ---- small sums ------------------------------------------------------------------------------------------------

        /// Orrin crosses the room between pulls of the press. Begin and end
        /// beyond the pane, keeping the household's own lamp schedule intact.
        public static Figure PressPass(float seconds, float quadHalf, float person)
        {
            if (seconds < 0f || person <= 0f) return default;
            float edge = Edge(quadHalf, person);
            float x = -edge + Speed * person * seconds;
            if (x >= edge) return default;
            return new Figure { On = true, X = x, Bob = Step(seconds, person) };
        }

        static float Step(float u, float person) => 0.012f * person * (Math.Abs((float)Math.Sin(Math.PI * 1.8 * u)) - 0.5f);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Smooth(float x) { x = x < 0f ? 0f : x > 1f ? 1f : x; return x * x * (3f - 2f * x); }

        static uint Hash(int seed, long slot)
        {
            unchecked
            {
                ulong x = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ (ulong)slot * 0xBF58476D1CE4E5B9UL;
                x ^= x >> 31; x *= 0x94D049BB133111EBUL; x ^= x >> 29;
                return (uint)(x ^ (x >> 32));
            }
        }

        /// <summary>The k-th uniform draw (0..1) of a hash.</summary>
        static float U(uint h, int k)
        {
            unchecked
            {
                uint x = h + (uint)k * 0x9E3779B9u;
                x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15; x *= 0x846CA68Bu; x ^= x >> 16;
                return (x & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
