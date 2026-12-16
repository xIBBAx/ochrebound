using System;

namespace Ochrebound.Core.World
{
    /// <summary>
    /// A boot pushes a hollow in the air and lifts the mist on either side. Each
    /// impression stays on the stone that took the step, drifting a little with
    /// the stride. Rasterise only the affected part of the street wind row.
    /// </summary>
    public sealed class MistWake
    {
        struct Contact
        {
            public float X, Speed, Strength, Age, Duration;
        }

        // Enough for both walkers, takeoffs and landings during the longest fade.
        const int Capacity = 24;
        readonly Contact[] contacts = new Contact[Capacity];
        int next;
        public readonly float[] Hollow, Lip;
        public bool Active { get; private set; }

        public MistWake(int cells)
        {
            Hollow = new float[cells];
            Lip = new float[cells];
        }

        public void Clear()
        {
            if (!Active) return;
            Array.Clear(contacts, 0, contacts.Length);
            ClearRow();
            next = 0;
            Active = false;
        }

        public void Plant(float x, float height, float strength, float vx, float delay = 0f)
        {
            // A high landing on an awning cannot reach the low mist on the road.
            float impact = Unit(strength) * Unit((1.1f - Math.Abs(height)) / 0.82f);
            if (impact < 0.025f) return;
            contacts[next] = new Contact
            {
                X = x, Speed = Math.Max(-4f, Math.Min(4f, vx)),
                Strength = impact, Age = -Math.Max(0f, delay), Duration = 1.24f + 0.86f * impact
            };
            next = (next + 1) % Capacity;
            Active = true;
        }

        static float Unit(float x) => Math.Min(1f, Math.Max(0f, x));

        void ClearRow()
        {
            Array.Clear(Hollow, 0, Hollow.Length);
            Array.Clear(Lip, 0, Lip.Length);
        }

        public void Project(float seconds, float left, float width)
        {
            if (!Active || seconds <= 0f || width <= 0f) return;
            float dt = MistFlow.Step(seconds, false);
            float spacing = width / (Hollow.Length - 1);
            ClearRow();
            Active = false;
            for (int i = 0; i < contacts.Length; i++)
            {
                ref var c = ref contacts[i];
                if (c.Duration == 0f) continue;
                c.Age += dt;
                if (c.Age >= c.Duration)
                {
                    c = default;
                    continue;
                }
                Active = true;
                if (c.Age <= 0f) continue;
                float t = c.Age / c.Duration;
                float attack = Unit(c.Age / 0.085f);
                float swell = 1f - (1f - t) * (1f - t);
                float pressure = attack * (1f - t) * (1f - t) * (0.48f + 0.75f * c.Strength);
                float centre = c.X + c.Speed * 0.13f * swell;
                float radius = 0.43f + 0.29f * c.Strength + 0.67f * swell;
                int lo = Math.Max(0, (int)((centre - radius - left) / spacing));
                int hi = Math.Min(Hollow.Length - 1, (int)((centre + radius - left) / spacing));
                for (int k = lo; k <= hi; k++)
                {
                    float d = (left + k * spacing - centre) / radius;
                    float core = Unit(1f - 2.15f * d * d);
                    float side = (Math.Abs(d) - 0.61f) * 2.5f;
                    float rim = Unit(1f - side * side);
                    // Combine overlapping footprints without a discontinuous clip.
                    Hollow[k] += (1f - Hollow[k]) * Unit(pressure * core * core * 1.42f);
                    Lip[k] += (1f - Lip[k]) * Unit(pressure * rim * rim * (1f + 0.12f * d * c.Speed));
                }
            }
        }
    }
}
