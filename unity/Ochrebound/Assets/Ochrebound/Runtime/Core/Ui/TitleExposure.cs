using System;

namespace Ochrebound.Core.Ui
{
    public enum TitleState { Boot, Idle, Hover, Attract, Options, Folio, TransitionOut, Wander, Turned }
    /// Turn: a page is open and the menu's paper has lifted off. Browse: the menu is up, and the head turns behind its paper.
    public enum TitleIntent { Rest, Hover, Options, Folio, Wander, Turn, Browse }

    /// The engine owns the handoff. Smooth short scheduling errors over a few draws, without
    /// replaying a backlog when a background tab wakes. No clock runs between two rendered poses.
    public struct TitleClock
    {
        public const float MaxStep = 1f / 30f;
        public float Seconds { get; private set; }
        float cadence, debt;
        bool running;

        public float Advance(float elapsed, float sincePress)
        {
            float dt = Math.Max(0f, Math.Min(MaxStep, elapsed));
            if (!running)
            {
                cadence = dt;
                running = true;
                Seconds = Math.Max(0f, Math.Min(dt, sincePress));
            }
            else if (dt > 0f)
            {
                cadence += (dt - cadence) * 0.22f;
                debt += dt;
                float step = Math.Min(MaxStep, Math.Max(0f, cadence + (debt - cadence) * 0.24f));
                debt -= step;
                Seconds = Math.Min(TitleExposure.EntryTime, Seconds + step);
            }
            return Seconds;
        }
    }

    /// One camera path for the live street. The page supplies intent and receives the rendered phase.
    public struct TitleExposure
    {
        public const float AttractAt = 22f, EntryTime = 1.5f;
        public TitleState State { get; private set; }
        public float Offset { get; private set; }
        public float Rise { get; private set; }
        public float Veil { get; private set; }
        public float Mist { get; private set; }
        // Three visits in 39 seconds. Derive them from the same idle clock so
        // focus loss and modal pages cannot leave a timer running off screen.
        public float AttractTime { get; private set; }
        public float Breeze => AttractTime >= 1f && AttractTime < 6f ? AttractTime - 1f : -1f;
        public float Leaf => AttractTime >= 14f && AttractTime < 24f ? AttractTime - 14f : -1f;
        public float Window => AttractTime >= 27f && AttractTime < 34f ? AttractTime - 27f : -1f;
        public float Paper { get; private set; }
        float x, y, vx, vy, drift, pulse, driftRate, pulseRate;
        float startX, startY, startMist, speedX, speedY, speedMist;
        // 0 with the title page over its margin of the street, 1 once the camera has let go of the page to look round
        float away, awaySpeed;
        const float HomeAt = 0.85f;

        // Exact critically damped response to a fixed target over one frame. Both axes
        // share one decay. Even the largest permitted step is split into at most four samples.
        static void Follow(ref float position, ref float speed, float target, float dt, float decay)
        {
            float displacement = position - target;
            float c = speed + 12f * displacement;
            position = target + (displacement + c * dt) * decay;
            speed = (speed - 12f * c * dt) * decay;
        }

        /// <summary>The title as it opens. Over a street seen level it starts on its margin; with the camera turned the page
        /// has let go of the street already, so it starts there and nothing moves until the camera comes home.</summary>
        public static TitleExposure Opened(float home) => home < 1f ? new TitleExposure { away = 1f } : default;

        static float Unit(float n) => Math.Max(0f, Math.Min(1f, n));
        static float Ease(float t)
        {
            t = Unit(t);
            // Evaluate near the closer endpoint to avoid float cancellation at the last pixel.
            float u = t < 0.5f ? t : 1f - t;
            float s = u * u * u * (10f + u * (6f * u - 15f));
            return t < 0.5f ? s : 1f - s;
        }

        /// <param name="home">how much of the picture is the street's own view, 0..1 (below one while the camera is turned)</param>
        public void Sample(TitleIntent intent, float dt, float idle, float entry, float px, float py, int tier, bool calm, float home = 1f)
        {
            if (State == TitleState.Wander) return;
            AttractTime = -1f;
            Paper = 0f;
            if (State == TitleState.TransitionOut || intent == TitleIntent.Wander)
            {
                if (State != TitleState.TransitionOut)
                {
                    // Capture both the pose and its tangent, even on a pointer flick or during Attract.
                    startX = Offset; startY = Rise; startMist = Mist;
                    speedX = vx * 0.013f + driftRate * 0.031f;
                    speedY = vy * 0.008f + pulseRate * 0.009f;
                    speedMist = pulseRate;
                }
                State = entry >= EntryTime ? TitleState.Wander : TitleState.TransitionOut;
                // Integral of v0 * exp(-28t). The quintic envelope has zero slope at both ends.
                float coast = (1f - (float)Math.Exp(-28f * Math.Max(0f, entry))) / 28f;
                float left = 1f - Ease(entry / 1.26f);
                Veil = left * (1f - away);      // from a turned camera the page's soft edge is lifted already
                Paper = Ease((entry - (EntryTime - 0.35f)) / 0.35f);
                // A leftward flick points away from the street. Keep its tangent at
                // contact, but brake it by the first complete 240 Hz frame. Forward
                // motion and vertical parallax retain their full damping curves.
                float carry = speedX < 0f ? coast * (1f - Ease(entry * 240f)) : coast;
                Offset = (startX + speedX * carry) * left;
                Rise = (startY + speedY * coast) * left;
                Mist = (startMist + speedMist * coast) * left;
                return;
            }
            else
            {
                bool rest = (intent == TitleIntent.Rest || intent == TitleIntent.Hover) && home >= HomeAt;
                bool still = calm || tier < 1;
                bool attract = rest && !still && idle >= AttractAt;
                // Behind the menu's paper the street keeps its margin all the way round and back.
                bool browse = intent == TitleIntent.Browse, turn = !browse && (intent == TitleIntent.Turn || home < HomeAt);
                State = turn || browse ? TitleState.Turned : intent == TitleIntent.Options ? TitleState.Options :
                    intent == TitleIntent.Folio ? TitleState.Folio : attract ? TitleState.Attract :
                    intent == TitleIntent.Hover ? TitleState.Hover : TitleState.Idle;
                float weight = still ? 0f : tier == 1 ? 0.4f : 1f;
                dt = Math.Min(TitleClock.MaxStep, Math.Max(0f, dt));
                int steps = Math.Max(1, (int)Math.Ceiling(dt * 120f));
                float step = dt / steps, decay = (float)Math.Exp(-12f * step);
                float move = rest && !attract ? weight : 0f;
                float targetX = move * (2f * Unit(px) - 1f), targetY = move * (2f * Unit(py) - 1f);
                for (int i = 0; i < steps; i++)
                {
                    Follow(ref x, ref vx, targetX, step, decay);
                    Follow(ref y, ref vy, targetY, step, decay);
                    Follow(ref away, ref awaySpeed, turn ? 1f : 0f, step, decay);
                }
                if (!turn && Math.Abs(away) < 1e-4f && Math.Abs(awaySpeed) < 1e-3f) away = awaySpeed = 0f;
                float age = Math.Max(0f, idle - AttractAt);
                if (attract) AttractTime = age % 39f;
                float arc = attract ? Ease(age / 5f) * weight : 0f;
                float rate = attract ? 6.8f : 4.5f;
                float wake = 1f - (float)Math.Exp(-rate * dt);
                float dest = arc * (float)Math.Sin(age * 0.146f);
                float glow = arc * (0.55f + 0.45f * (float)Math.Cos(age * 0.26f));
                drift += (dest - drift) * wake;
                pulse += (glow - pulse) * wake;
                driftRate = rate * (dest - drift);
                pulseRate = rate * (glow - pulse);
                if (still) x = y = vx = vy = drift = pulse = driftRate = pulseRate = 0f;
                Veil = 1f - away;
            }
            // Fractions of the camera width. The entire exposed margin lies under opaque ink.
            Offset = (-0.158f + x * 0.013f + drift * 0.031f) * Veil;
            Rise = (y * 0.008f + pulse * 0.009f) * Veil;
            Mist = pulse * Veil;
        }
    }
}
