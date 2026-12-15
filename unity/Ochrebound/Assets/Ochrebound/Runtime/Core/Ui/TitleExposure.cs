using System;

namespace Ochrebound.Core.Ui
{
    public enum TitleState { Boot, Idle, Hover, Attract, Options, Folio, TransitionOut, Wander }
    public enum TitleIntent { Rest, Hover, Options, Folio, Wander }

    /// The page owns focus and the clock. Sample that clock, even after dropped frames or a hidden tab.
    public struct TitleExposure
    {
        public const float AttractAt = 22f, EntryTime = 1.5f;
        public TitleState State { get; private set; }
        public float Offset { get; private set; }
        public float Rise { get; private set; }
        public float Veil { get; private set; }
        public float Mist { get; private set; }
        float x, y, drift, pulse;

        static float Unit(float n) => Math.Max(0f, Math.Min(1f, n));
        static float Ease(float t)
        {
            t = Unit(t);
            return t * t * t * (10f + t * (6f * t - 15f));
        }

        public void Sample(TitleIntent intent, float dt, float idle, float entry, float px, float py, int tier, bool calm)
        {
            if (State == TitleState.Wander) return;
            if (State == TitleState.TransitionOut || intent == TitleIntent.Wander)
            {
                State = entry >= EntryTime ? TitleState.Wander : TitleState.TransitionOut;
                // The lens comes to rest before the ink lifts off the left edge of the print.
                Veil = 1f - Ease(entry / 1.26f);
            }
            else
            {
                bool rest = intent == TitleIntent.Rest || intent == TitleIntent.Hover;
                bool still = calm || tier < 1;
                bool attract = rest && !still && idle >= AttractAt;
                State = intent == TitleIntent.Options ? TitleState.Options :
                    intent == TitleIntent.Folio ? TitleState.Folio : attract ? TitleState.Attract :
                    intent == TitleIntent.Hover ? TitleState.Hover : TitleState.Idle;
                float weight = still ? 0f : tier == 1 ? 0.4f : 1f;
                float follow = 1f - (float)Math.Exp(-6.8f * Unit(dt));
                float move = rest && !attract ? weight : 0f;
                x += (move * (2f * Unit(px) - 1f) - x) * follow;
                y += (move * (2f * Unit(py) - 1f) - y) * follow;
                float age = Math.Max(0f, idle - AttractAt);
                float arc = attract ? Ease(age / 5f) * weight : 0f;
                float wake = attract ? follow : 1f - (float)Math.Exp(-4.5f * Unit(dt));
                drift += (arc * (float)Math.Sin(age * 0.146f) - drift) * wake;
                pulse += (arc * (0.55f + 0.45f * (float)Math.Cos(age * 0.26f)) - pulse) * wake;
                if (still) x = y = drift = pulse = 0f;
                Veil = 1f;
            }
            // Fractions of the camera width. The entire exposed margin lies under opaque ink.
            Offset = (-0.158f + x * 0.013f + drift * 0.031f) * Veil;
            Rise = (y * 0.008f + pulse * 0.009f) * Veil;
            Mist = pulse * Veil;
        }
    }
}
