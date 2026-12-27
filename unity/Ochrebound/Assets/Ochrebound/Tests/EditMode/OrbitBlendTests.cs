using System;
using NUnit.Framework;
using Ochrebound.Core.Camera;
using Is = UnityEngine.TestTools.Constraints.Is;
using UnityEngine.TestTools.Constraints;

namespace Ochrebound.Tests
{
    /// The menu camera: smooth, in bounds, the same at every frame rate, and clear of the masonry for any input.
    public class OrbitBlendTests
    {
        const int N = 5;
        static OrbitPath Path()
        {
            var p = new OrbitPath(new[] {
                new OrbitView(7.42f, 3.807f, -9.00f, 0f, 0f, 45.86f), new OrbitView(8.30f, 3.30f, -7.30f, 68f, -15f, 54f),
                new OrbitView(7.42f, 4.20f, -8.85f, -6f, 55f, 50f), new OrbitView(6.70f, 4.00f, -7.40f, -52f, -34f, 56f),
                new OrbitView(7.20f, 3.80f, -9.60f, -112f, -2f, 52f) });
            p.Bend(0, 1, 0f, -0.10f, 0.15f, 0f, -4f); p.Bend(1, 4, -0.2f, 0.1f, -0.3f, 0f, -6f);
            return p;
        }
        const float Weight = 10f, Cruise = 72f, Stride = 0.12f;
        static float Travel(OrbitPath p, OrbitBlend b, int to) => p.Seconds(p.At(b), to, Cruise, Stride);

        [Test] public void EveryWayBetweenTwoViewsArrivesAndRests()
        {
            var p = Path();
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++)
            {
                if (i == j) continue;
                var b = new OrbitBlend(N, i, Weight); b.Go(j, Travel(p, b, j));
                float t = 0f; while (!b.Settled && t < 12f) { b.Step(1f / 144f); t += 1f / 144f; }
                Assert.IsTrue(b.Settled, $"{i} to {j} never came to rest"); Assert.AreEqual(1f, b.Look(j)); Assert.AreEqual(1f, b.Eye(j));
                OrbitView at = p.At(b), v = p.View(j);
                Assert.AreEqual(v.X, at.X); Assert.AreEqual(v.Yaw, at.Yaw); Assert.AreEqual(v.Pitch, at.Pitch); Assert.AreEqual(v.Fov, at.Fov, 1e-4f);
            }
        }

        [Test] public void TwoHalfStepsLandWhereOneStepDoes()
        {
            var p = Path(); var one = new OrbitBlend(N, 0, Weight); var many = new OrbitBlend(N, 0, Weight);
            foreach (int to in new[] { 1, 4, 2, 0, 3 })
            {
                float travel = Travel(p, one, to); one.Go(to, travel); many.Go(to, travel);
                for (int f = 0; f < 9; f++) { one.Step(1f / 30f); for (int k = 0; k < 8; k++) many.Step(1f / 240f); }
                for (int i = 0; i < N; i++) { Assert.AreEqual(one.Look(i), many.Look(i), 2e-6f); Assert.AreEqual(one.Eye(i), many.Eye(i), 2e-6f); }
            }
        }

        [Test] public void AnyMashingOfTheKeysKeepsTheWeightsAnAverage()
        {
            var r = new Random(1789); var p = Path(); var b = new OrbitBlend(N, 0, Weight);
            for (int f = 0; f < 60000; f++)
            {
                if (r.NextDouble() < 0.12) { int to = r.Next(N); b.Go(to, Travel(p, b, to)); }
                b.Step((float)(0.002 + r.NextDouble() * 0.05));
                double e = 0, l = 0;
                for (int i = 0; i < N; i++)
                {
                    Assert.That(b.Eye(i), Is.InRange(0f, 1f)); Assert.That(b.Look(i), Is.InRange(0f, 1f)); e += b.Eye(i); l += b.Look(i);
                }
                Assert.AreEqual(1.0, e, 1e-6); Assert.AreEqual(1.0, l, 1e-6);
            }
        }

        /// Position, speed and acceleration of the eye and the look have no step in them, in a run full of reversals.
        /// A jump keeps its size when the time step shrinks; a smooth curve's largest change shrinks with it.
        [Test] public void ReversalsInMidFlightHaveNoKinkUpToTheAcceleration()
        {
            float coarse = LargestAccelerationChange(1f / 240f), fine = LargestAccelerationChange(1f / 960f);
            Assert.Less(fine, coarse * 0.45f, $"the acceleration changes by {coarse:0.0} then {fine:0.0} deg/s2 per step: a jump");
        }

        static float LargestAccelerationChange(float dt)
        {
            var p = Path(); var b = new OrbitBlend(N, 0, Weight); int[] order = { 1, 4, 0, 3, 2, 1, 3, 4, 2, 0 }; int every = (int)Math.Round(0.23f / dt);
            double y1 = 0, y2 = 0, y3 = 0; float worst = 0f; int seen = 0;
            for (int f = 0; f < every * order.Length * 2; f++)
            {
                if (f % every == 0) { int to = order[f / every % order.Length]; b.Go(to, Travel(p, b, to)); }
                b.Step(dt); double y = YawOf(p, b);
                if (++seen > 4) worst = Math.Max(worst, (float)Math.Abs((y - 3 * y1 + 3 * y2 - y3) / (dt * dt)));
                y3 = y2; y2 = y1; y1 = y;
            }
            return worst;
        }

        // the yaw at full precision: a float in degrees is too coarse for a third difference
        static double YawOf(OrbitPath p, OrbitBlend b)
        {
            double y = 0;
            for (int i = 0; i < N; i++)
            {
                double l = b.LookExact(i); y += l * l * p.View(i).Yaw;
                for (int j = i + 1; j < N; j++) y += 2 * l * b.LookExact(j) * p.Way(i, j).Yaw;
            }
            return y;
        }

        /// The one check that covers every path: the hull of all points stays clear of every wall of the loggia.
        [Test] public void TheHullOfEveryPathIsClearOfTheMasonry()
        {
            var p = Path(); const float NearPlane = 0.10f;
            foreach (var w in LoggiaWalls.Boxes)
                Assert.Greater(p.Clearance(w[0], w[1], w[2], w[3], w[4], w[5]), NearPlane, $"box {string.Join(" ", w)}");
            Assert.LessOrEqual(p.Clearance(7f, 8f, 3.5f, 4.2f, -8.6f, -8.2f), 0f, "a wall across the opening must be reported");
        }

        [Test] public void AMashedCameraIsNeverNearerAWallThanTheProof()
        {
            var r = new Random(7); var p = Path(); var b = new OrbitBlend(N, 0, Weight); float proof = float.MaxValue, seen = float.MaxValue;
            foreach (var w in LoggiaWalls.Boxes) proof = Math.Min(proof, p.Clearance(w[0], w[1], w[2], w[3], w[4], w[5]));
            for (int f = 0; f < 40000; f++)
            {
                if (r.NextDouble() < 0.05) { int to = r.Next(N); b.Go(to, Travel(p, b, to)); }
                b.Step(1f / 60f); OrbitView v = p.At(b);
                foreach (var w in LoggiaWalls.Boxes)
                {
                    float x = Math.Max(0, Math.Max(w[0] - v.X, v.X - w[1])), y = Math.Max(0, Math.Max(w[2] - v.Y, v.Y - w[3])), z = Math.Max(0, Math.Max(w[4] - v.Z, v.Z - w[5]));
                    seen = Math.Min(seen, (float)Math.Sqrt(x * x + y * y + z * z));
                }
            }
            Assert.GreaterOrEqual(seen, proof - 1e-4f);
        }

        // the length of a turn (until the look is within a degree of its view) and its fastest moment
        static (float Seconds, float Fastest) Feel(OrbitPath p, int from, int to)
        {
            var b = new OrbitBlend(N, from, Weight); b.Go(to, Travel(p, b, to)); OrbitView was = p.At(b), end = p.View(to); float top = 0f, last = 0f;
            for (int f = 1; f < 2400 && !b.Settled; f++)
            {
                b.Step(1f / 240f); OrbitView v = p.At(b); top = Math.Max(top, Apart(v, was) * 240f); was = v; if (Apart(v, end) > 1f) last = f / 240f;
            }
            return (last, top);
        }
        static float Apart(in OrbitView a, in OrbitView b) { float dy = a.Yaw - b.Yaw, dp = a.Pitch - b.Pitch; return (float)Math.Sqrt(dy * dy + dp * dp); }

        /// A longer turn lasts a little longer. None rushes and none drags.
        [Test] public void EveryTurnHasTheSamePace()
        {
            var p = Path(); float shortest = float.MaxValue, longest = 0f, slowest = float.MaxValue, fastest = 0f;
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++)
            {
                if (i == j) continue;
                var (seconds, top) = Feel(p, i, j); shortest = Math.Min(shortest, seconds); longest = Math.Max(longest, seconds); slowest = Math.Min(slowest, top); fastest = Math.Max(fastest, top);
                Assert.Less(top, (Cruise + Stride * Apart(p.View(i), p.View(j))) * 1.12f, $"{i} to {j}");   // never faster than the wish it follows (a bent way is a little longer than the straight turn)
            }
            Assert.That(shortest, Is.InRange(1.2f, 1.6f), "the shortest turn, s"); Assert.That(longest, Is.InRange(2.3f, 3.0f), "the longest turn, s");
            Assert.Less(fastest / slowest, 1.5f, $"the fastest moment goes from {slowest:0} to {fastest:0} deg/s");
        }

        /// Half way through a turn another view is asked for: the head keeps the speed it has on that frame, and is on its way to the new view soon after.
        [Test] public void AChangeOfMindBendsTheTurnAndNeverStopsIt()
        {
            var p = Path(); const float dt = 1f / 240f;
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) for (int k = 0; k < N; k++)
            {
                if (i == j || j == k) continue;
                var b = new OrbitBlend(N, i, Weight); b.Go(j, Travel(p, b, j)); while (b.Look(j) < 0.5f) b.Step(dt);
                double before = Rate(b, j, dt); b.Go(k, Travel(p, b, k)); double after = Rate(b, j, dt);
                Assert.AreEqual(before, after, Math.Abs(before) * 0.06, $"{i} to {j}, then {k}: the speed jumps");
                float t = 0f; while (Rate(b, k, dt) <= 0.0 && t < 1f) t += dt;
                Assert.Less(t, 0.3f, $"{i} to {j}, then {k}: seconds until it is on its way");
            }
        }
        static double Rate(OrbitBlend b, int i, float dt) { double was = b.LookExact(i); b.Step(dt); return (b.LookExact(i) - was) / dt; }

        [Test] public void AStepAllocatesNothing()
        {
            var p = Path(); var b = new OrbitBlend(N, 0, Weight); b.Go(3, 6f); b.Step(0.01f); p.At(b); float sink = 0f;
            Assert.That(() => { b.Go(1, 5f); for (int i = 0; i < 100; i++) { b.Step(0.01f); sink += p.At(b).Yaw; } }, Is.Not.AllocatingGCMemory());
            Assert.AreNotEqual(0f, sink);
        }
    }
}
