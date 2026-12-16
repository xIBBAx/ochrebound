using System;

namespace Ochrebound.Core.World
{
    /// <summary>
    /// Displacement in texture repeats. Integrate the breeze at each step so a gust
    /// changes velocity without moving the fog already on the page.
    /// </summary>
    public struct MistFlow
    {
        double far, near;
        public float Aqueduct => (float)far;
        public float Roofs => (float)near;

        public static float Step(float seconds, bool still)
            => still ? 0f : Math.Min(1f / 30f, Math.Max(0f, seconds));

        public void Advance(float seconds, float wind)
        {
            double travel = Step(seconds, false) * (0.67 + 0.33 * Math.Min(2f, Math.Max(0f, wind)));
            far += 0.0085 * travel;
            near += 0.0145 * travel;
            // Each octave in the shader moves by a whole number of repeats.
            if (far >= 1d) far -= 1d;
            if (near >= 1d) near -= 1d;
        }
    }
}
