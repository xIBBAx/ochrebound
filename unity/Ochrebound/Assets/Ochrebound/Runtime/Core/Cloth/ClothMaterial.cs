using System;

namespace Ochrebound.Core.Cloth
{
    /// <summary>How a piece of fabric (or a weight on a cord) answers gravity, wind and motion.</summary>
    [Serializable]
    public sealed class ClothMaterial
    {
        public string Name = "wool";
        public int Segments = 9;
        public float Length = 0.62f;          // m
        public float MassPerPoint = 0.018f;   // kg: wind pushes light fabric more
        public float DragCoefficient = 0.03f; // air drag; wool's terminal speed is ~2.5 m/s, so a 1.4 m/s breeze
                                              // deflects it ~17 deg, a gust ~70 deg, a sprint trails it ~80 deg
        public float Damping = 0.985f;        // velocity kept per 120 Hz step
        public float BendStiffness = 0.35f;   // 0 = limp, 1 = stiff
        public int Iterations = 6;
        public float GravityScale = 1f;
        public float Flutter = 1.6f;          // m/s^2 of cross-flow push per m/s of relative air (0 = none)
        public float FlutterHz = 3.2f;        // ripples per second at the tip
        public float FlutterWave = 0.9f;      // radians of phase per point down the strip
        public float MaxDragAccel = 1e9f;     // m/s^2 cap on air drag: knit folds and flutters even in a fast fall

        /// <summary>Ishia's scarf: knitted wool, heavier than a ribbon. At a sprint it trails at roughly 55-60 deg
        /// with a sag and a travelling ripple instead of the straight horizontal bar the first tuning produced
        /// (drag ~77 m/s^2 against gravity 9.8 pinned it flat; owner review 21 Nov). Wind still lifts it.</summary>
        public static ClothMaterial Wool() => new ClothMaterial
        {
            Segments = 12, MassPerPoint = 0.014f, DragCoefficient = 0.0045f, BendStiffness = 0.2f,
            Flutter = 1.6f, FlutterHz = 2.8f, FlutterWave = 0.75f, Iterations = 8, MaxDragAccel = 16f,
        };

        /// <summary>Kai's drafting coat tail: heavy structured cloth, slow swing, settles fast.</summary>
        public static ClothMaterial HeavyCoat() => new ClothMaterial
        {
            Name = "coat", Segments = 6, Length = 0.42f, MassPerPoint = 0.07f, DragCoefficient = 0.05f,
            Damping = 0.955f, BendStiffness = 0.7f, Iterations = 8, Flutter = 0.45f
        };

        /// <summary>A brass plumb-bob on a short cord: a weighted pendulum with heavy damping.</summary>
        public static ClothMaterial PlumbBob() => new ClothMaterial
        {
            Name = "plumb-bob", Segments = 2, Length = 0.16f, MassPerPoint = 0.12f, DragCoefficient = 0.01f,
            Damping = 0.975f, BendStiffness = 0f, Iterations = 4, Flutter = 0f
        };

        /// <summary>A thin vellum banner strip: very light, very free.</summary>
        public static ClothMaterial Banner() => new ClothMaterial
        {
            Name = "banner", Segments = 8, Length = 1.1f, MassPerPoint = 0.01f, DragCoefficient = 0.14f,
            Damping = 0.99f, BendStiffness = 0.15f, Iterations = 5
        };
    }
}
