using System;
using System.Collections.Generic;

namespace Ochrebound.Core.Wind
{
    [Serializable]
    public sealed class WindSettings
    {
        public float DirectionDeg = 0f;     // 0 = blowing toward +x (screen right)
        public float BaseStrength = 1.0f;   // m/s, a light breeze over the sunlit terraces
        public float GustStrength = 2.2f;   // m/s added at a gust's centre
        public float GustSpeed = 7.5f;      // m/s the gust front travels through the world
        public float GustWidth = 3.5f;      // m, half-width of a gust band
        public float GustInterval = 4.2f;   // s between gusts on average
        public float Turbulence = 0.55f;    // m/s of slow spatial variation
        public float TurbulenceScale = 6f;  // m between turbulence features
        public float TurbulenceRate = 0.35f;// how fast the turbulence pattern evolves
        public float Lift = 0.18f;          // fraction of gusts that lifts upward
        public int Seed = 1406;
    }

    /// <summary>A body moving through the air leaves a wake; cloth and plants near it react.</summary>
    public struct WakeEmitter
    {
        public Vec2 Position, Velocity;
        public float Radius;
    }

    /// <summary>
    /// The one wind of the world. Every scarf, coat, banner, leaf and page samples this field, so they
    /// all answer the same gusts in order as the gust travels past them: one coherent air, not many
    /// unrelated sine waves. Pure function of (position, time, wakes): deterministic at any frame rate.
    /// </summary>
    public sealed class WindField
    {
        public WindSettings S;
        readonly List<WakeEmitter> wakes = new List<WakeEmitter>();
        public float StrengthScale = 1f; // accessibility: reduce background motion

        public WindField(WindSettings settings) { S = settings ?? new WindSettings(); }

        public Vec2 Direction
        {
            get { float a = S.DirectionDeg * MathF.PI / 180f; return new Vec2(MathF.Cos(a), MathF.Sin(a)); }
        }

        public void ClearWakes() => wakes.Clear();
        public void AddWake(WakeEmitter w) => wakes.Add(w);

        /// <summary>Wind velocity (m/s) at a point and time, wakes included.</summary>
        public Vec2 Sample(Vec2 p, double time)
        {
            Vec2 w = SampleAir(p, time);
            foreach (var e in wakes)
            {
                Vec2 rel = p - e.Position;
                float behind = -Vec2.Dot(rel, e.Velocity.Normalized);
                float r2 = rel.LengthSq / (e.Radius * e.Radius);
                if (r2 > 9f) continue;
                float f = MathF.Exp(-r2) * (behind > 0 ? 1f : 0.35f);
                w = w + e.Velocity * (0.6f * f);
            }
            return w;
        }

        /// <summary>The open air at a point and time: gusts and turbulence, no wakes.</summary>
        public Vec2 SampleAir(Vec2 p, double time)
        {
            Vec2 dir = Direction;
            float along = Vec2.Dot(p, dir);
            float t = (float)time;
            float gust = 0f, lift = 0f;
            // gusts are spawned upwind and travel downwind; check the few that can be near this point
            float period = S.GustInterval;
            float travel = S.GustSpeed;
            // gust k's centre: c_k(t) = (t - t_k) * travel - 40, t_k = k * period + jitter
            int kNow = (int)MathF.Floor((t - (along + 40f) / travel) / period);
            for (int k = kNow - 2; k <= kNow + 2; k++)
            {
                float jitter = (Hash01(k, S.Seed) - 0.5f) * period * 0.8f;
                float tk = k * period + jitter;
                float centre = (t - tk) * travel - 40f;
                float d = (along - centre) / S.GustWidth;
                float env = MathF.Exp(-d * d);
                float strength = 0.55f + 0.9f * Hash01(k, S.Seed + 7);
                gust += env * strength;
                if (Hash01(k, S.Seed + 13) < S.Lift) lift += env * strength * 0.35f;
            }
            Vec2 perp = new Vec2(-dir.Y, dir.X);
            float n1 = ValueNoise(p.X / S.TurbulenceScale, p.Y / S.TurbulenceScale, t * S.TurbulenceRate, S.Seed);
            float n2 = ValueNoise(p.X / S.TurbulenceScale + 17.3f, p.Y / S.TurbulenceScale - 9.1f, t * S.TurbulenceRate, S.Seed + 3);
            Vec2 w = dir * (S.BaseStrength + S.GustStrength * gust + S.Turbulence * n1)
                   + perp * (S.Turbulence * 0.6f * n2 + S.GustStrength * lift);
            w = w * StrengthScale;
            return w;
        }

        public static float Hash01(int k, int seed)
        {
            unchecked
            {
                uint h = (uint)k * 374761393u + (uint)seed * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static float Lattice(int x, int y, int z, int seed)
        {
            unchecked { return Hash01(x * 73856093 ^ y * 19349663 ^ z * 83492791, seed) * 2f - 1f; }
        }

        /// <summary>Smooth value noise in [-1, 1].</summary>
        public static float ValueNoise(float x, float y, float z, int seed)
        {
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y), z0 = (int)MathF.Floor(z);
            float fx = x - x0, fy = y - y0, fz = z - z0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float r = 0f;
            for (int dz = 0; dz < 2; dz++)
            for (int dy = 0; dy < 2; dy++)
            for (int dx = 0; dx < 2; dx++)
            {
                float w = (dx == 1 ? fx : 1 - fx) * (dy == 1 ? fy : 1 - fy) * (dz == 1 ? fz : 1 - fz);
                r += w * Lattice(x0 + dx, y0 + dy, z0 + dz, seed);
            }
            return r;
        }
    }
}
