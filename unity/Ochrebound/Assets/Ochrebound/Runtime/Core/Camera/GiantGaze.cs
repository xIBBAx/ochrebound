using System;

namespace Ochrebound.Core.Camera
{
    /// <summary>
    /// The giant who closes the street is alive, and he has seen you. He breathes, he blinks, and when you have looked up at him
    /// for a while his lids come down and open again with his eyes on you; some seconds later he goes back to his horizon.
    /// His eyes never slide or fade from one place to the other: they only change while the lids are shut, so there is no
    /// in-between picture to be wrong. Seconds in, numbers out; the same seconds always give the same giant.
    /// </summary>
    public sealed class GiantGaze
    {
        public const float Closing = 0.19f, Shut = 0.08f, Opening = 0.34f, Breathing = 7.2f;
        /// <summary>How long you look up before he looks down, how long he does, and how long he then looks away (s).</summary>
        public const float Notices = 2.6f, Looks = 9.5f, Rests = 8f;

        /// <summary>0 open, 1 shut.</summary>
        public float Lid { get; private set; }
        /// <summary>His eyes are on you.</summary>
        public bool Down { get; private set; }
        /// <summary>-1 out, 1 in.</summary>
        public float Breath { get; private set; }

        float breath, seen, blink = -1f, next = 3.1f; bool turning; uint dice = 0x2F6E2B1u;

        public void Step(float dt, bool watched)
        {
            if (!(dt > 0f)) return;
            if (dt > 0.1f) dt = 0.1f;
            // in over two fifths of the time, out over three, still at both ends
            breath = (breath + dt / Breathing) % 1f;
            Breath = breath < 0.4f ? -(float)Math.Cos(Math.PI * breath / 0.4f) : (float)Math.Cos(Math.PI * (breath - 0.4f) / 0.6f);

            seen = watched ? seen + dt : 0f;
            bool want = seen > Notices && (seen - Notices) % (Looks + Rests) < Looks;
            if (blink < 0f)
            {
                next -= dt;
                if (want != Down || next <= 0f) { blink = 0f; turning = want != Down; }
                else return;
            }
            float shut = Closing + Shut * (turning ? 2f : 1f), whole = shut + Opening; blink += dt;
            if (blink >= Closing) Down = blink < shut ? want : Down;
            if (blink >= whole) { blink = -1f; Lid = 0f; turning = false; next = 2.6f + 4.2f * Roll(); return; }
            Lid = blink < Closing ? Ease(blink / Closing) : blink < shut ? 1f : 1f - Ease((blink - shut) / Opening);
        }

        /// <summary>Reduced Motion, and before anyone looks: the painting as it was painted.</summary>
        public void Still() { Lid = 0f; Down = false; Breath = 0f; breath = 0.2f; seen = 0f; blink = -1f; turning = false; next = 3.1f; }

        static float Ease(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);
        float Roll() { dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5; return (dice & 0xFFFFFF) / (float)0x1000000; }
    }
}
