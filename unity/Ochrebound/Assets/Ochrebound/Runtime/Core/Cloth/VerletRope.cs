using System;

namespace Ochrebound.Core.Cloth
{
    public struct BodyCircle
    {
        public Vec2 Centre;
        public float Radius;
    }

    /// <summary>
    /// A chain of points pinned at its root: scarf tails, coat tails, cords. Verlet integration at a fixed
    /// step, distance and bend constraints, wind drag relative to the air, and body-exclusion circles so
    /// the cloth can never pass through the character.
    /// </summary>
    public sealed class VerletRope
    {
        public readonly ClothMaterial M;
        public readonly Vec2[] P, Prev;
        public Vec2 Gravity = new Vec2(0f, -9.81f);
        /// <summary>The drawing's scale (a child drawn smaller up the dye-makers' stair or deeper in the street wears a
        /// scarf of the same proportion): every rest length is the material's times this.</summary>
        public float Scale = 1f;
        readonly float seg;

        public VerletRope(ClothMaterial m, Vec2 root, Vec2 hangDir)
        {
            M = m;
            int n = m.Segments + 1;
            P = new Vec2[n];
            Prev = new Vec2[n];
            seg = m.Length / m.Segments;
            Vec2 d = hangDir.Normalized;
            for (int i = 0; i < n; i++) { P[i] = root + d * (seg * i); Prev[i] = P[i]; }
        }

        public float SegmentLength => seg * Scale;

        /// <summary>Advance one fixed step. windAt returns the air velocity at a point.</summary>
        double clock;   // flutter phase only; the simulation stays deterministic

        public void Step(Vec2 root, float dt, Func<Vec2, Vec2> windAt, BodyCircle[] body, int bodyCount)
        {
            int n = P.Length;
            clock += dt;
            Vec2 rootVel = (root - P[0]) / dt;
            P[0] = root;
            Prev[0] = root - rootVel * dt;
            for (int i = 1; i < n; i++)
            {
                Vec2 v = (P[i] - Prev[i]) / dt;
                Vec2 air = windAt != null ? windAt(P[i]) : Vec2.Zero;
                Vec2 rel = air - v;
                // quadratic drag toward the air velocity, scaled by how light the fabric is
                Vec2 drag = rel * (M.DragCoefficient * rel.Length / M.MassPerPoint);
                float dl = drag.Length;
                if (dl > M.MaxDragAccel) drag = drag * (M.MaxDragAccel / dl);
                Vec2 a = Gravity * M.GravityScale + drag;
                // flutter: fast airflow sheds vortices, so a trailing strip ripples. A cross-flow push that
                // travels down the strip as a wave, proportional to the relative air speed (none at rest).
                float speed = rel.Length;
                if (M.Flutter > 0f && speed > 0.5f)
                {
                    Vec2 across = new Vec2(-rel.Y, rel.X) * (1f / speed);
                    float phase = (float)(clock * M.FlutterHz * 6.2831853) - i * M.FlutterWave;
                    a = a + across * (M.Flutter * speed * (float)Math.Sin(phase) * (i / (float)(n - 1)));
                }
                Vec2 next = P[i] + (P[i] - Prev[i]) * M.Damping + a * (dt * dt);
                Prev[i] = P[i];
                P[i] = next;
            }
            float s = seg * Scale;
            for (int it = 0; it < M.Iterations; it++)
            {
                P[0] = root;
                for (int i = 0; i < n - 1; i++) Satisfy(i, i + 1, s, i == 0 ? 0f : 0.5f);
                if (M.BendStiffness > 0f)
                    for (int i = 0; i < n - 2; i++) Satisfy(i, i + 2, s * 2f * (1f - 0.12f * (1f - M.BendStiffness)), i == 0 ? 0f : 0.5f, M.BendStiffness * 0.5f);
                for (int b = 0; b < bodyCount; b++)
                {
                    var c = body[b];
                    for (int i = 1; i < n; i++)
                    {
                        Vec2 d = P[i] - c.Centre;
                        float l = d.Length;
                        if (l < c.Radius && l > 1e-6f) P[i] = c.Centre + d * (c.Radius / l);
                    }
                }
            }
        }

        void Satisfy(int a, int b, float rest, float wa, float k = 1f)
        {
            Vec2 d = P[b] - P[a];
            float l = d.Length;
            if (l < 1e-7f) return;
            if (rest < seg * Scale * 2f * 0.999f && b - a == 2 && l > rest) return; // bend only resists folding
            float diff = (l - rest) / l * k;
            if (wa <= 0f) P[b] = P[b] - d * diff;
            else { P[a] = P[a] + d * (diff * wa); P[b] = P[b] - d * (diff * (1f - wa)); }
        }

        public float MaxStretchRatio()
        {
            float worst = 0f;
            for (int i = 0; i < P.Length - 1; i++) worst = MathF.Max(worst, (P[i + 1] - P[i]).Length / (seg * Scale));
            return worst;
        }
    }
}
