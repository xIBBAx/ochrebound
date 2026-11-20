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
        public float DragCoefficient = 0.11f; // how strongly air drags it toward the wind velocity
        public float Damping = 0.985f;        // velocity kept per 120 Hz step
        public float BendStiffness = 0.35f;   // 0 = limp, 1 = stiff
        public int Iterations = 6;
        public float GravityScale = 1f;

        /// <summary>Ishia's scarf: light-to-medium knitted wool, lively, trails crisply at a sprint.</summary>
        public static ClothMaterial Wool() => new ClothMaterial();

        /// <summary>Kai's drafting coat tail: heavy structured cloth, slow swing, settles fast.</summary>
        public static ClothMaterial HeavyCoat() => new ClothMaterial
        {
            Name = "coat", Segments = 6, Length = 0.42f, MassPerPoint = 0.07f, DragCoefficient = 0.05f,
            Damping = 0.955f, BendStiffness = 0.7f, Iterations = 8
        };

        /// <summary>A brass plumb-bob on a short cord: a weighted pendulum with heavy damping.</summary>
        public static ClothMaterial PlumbBob() => new ClothMaterial
        {
            Name = "plumb-bob", Segments = 2, Length = 0.16f, MassPerPoint = 0.12f, DragCoefficient = 0.01f,
            Damping = 0.975f, BendStiffness = 0f, Iterations = 4
        };

        /// <summary>A thin vellum banner strip: very light, very free.</summary>
        public static ClothMaterial Banner() => new ClothMaterial
        {
            Name = "banner", Segments = 8, Length = 1.1f, MassPerPoint = 0.01f, DragCoefficient = 0.14f,
            Damping = 0.99f, BendStiffness = 0.15f, Iterations = 5
        };
    }
}
