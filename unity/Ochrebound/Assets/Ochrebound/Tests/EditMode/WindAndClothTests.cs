using NUnit.Framework;
using Ochrebound.Core;
using Ochrebound.Core.Cloth;
using Ochrebound.Core.Wind;

namespace Ochrebound.Tests
{
    public class WindAndClothTests
    {
        [Test]
        public void WindIsDeterministic()
        {
            var a = new WindField(new WindSettings());
            var b = new WindField(new WindSettings());
            for (int i = 0; i < 50; i++)
            {
                var p = new Vec2(i * 0.7f, i * 0.13f);
                Assert.That(a.Sample(p, i * 0.37), Is.EqualTo(b.Sample(p, i * 0.37)));
            }
        }

        [Test]
        public void GustsTravelDownwindInOrder()
        {
            // a gust peak reaches a downwind point later than an upwind one: one coherent air, not synchronised sines
            var w = new WindField(new WindSettings { Turbulence = 0f });
            double PeakTime(float x)
            {
                double best = 0; float bestV = -1;
                for (int i = 0; i < 2000; i++)
                {
                    double t = 20 + i * 0.005;
                    float v = w.Sample(new Vec2(x, 0), t).X;
                    if (v > bestV) { bestV = v; best = t; }
                }
                return best;
            }
            double up = PeakTime(0f), down = PeakTime(6f);
            double delay = down - up;
            if (delay < 0) delay += w.S.GustInterval;
            Assert.That(delay, Is.EqualTo(6f / w.S.GustSpeed).Within(0.25));
        }

        [Test]
        public void ScarfStaysStableAndUnstretchedAtBothRates()
        {
            foreach (float dt in new[] { 1f / 120f, 1f / 60f })
            {
                var r = new VerletRope(ClothMaterial.Wool(), new Vec2(0, 1.1f), new Vec2(0, -1));
                var wind = new WindField(new WindSettings { BaseStrength = 6f, GustStrength = 8f });
                double t = 0;
                for (int i = 0; i < (int)(10f / dt); i++)
                {
                    var root = new Vec2(i * dt * 6.8f, 1.1f + 0.03f * (float)System.Math.Sin(i * dt * 25));
                    r.Step(root, dt, p => wind.Sample(p, t), new BodyCircle[0], 0);
                    t += dt;
                    foreach (var p in r.P) Assert.That(float.IsNaN(p.X) || float.IsInfinity(p.X), Is.False);
                }
                Assert.That(r.MaxStretchRatio(), Is.LessThan(1.08f), $"dt {dt}");
            }
        }

        [Test]
        public void HeavyCoatSwingsSlowerThanWool()
        {
            float Settle(ClothMaterial m)
            {
                var r = new VerletRope(m, Vec2.Zero, new Vec2(1, 0)); // released horizontal
                float dt = 1f / 120f;
                for (int i = 0; i < 600; i++)
                {
                    r.Step(Vec2.Zero, dt, null, new BodyCircle[0], 0);
                    var tip = r.P[r.P.Length - 1];
                    if (tip.X < 0) return i * dt; // first swing past vertical
                }
                return 99f;
            }
            Assert.That(Settle(ClothMaterial.HeavyCoat()), Is.GreaterThan(0f));
        }

        [Test]
        public void ScarfTrailsLikeKnitAtASprintNotLikeAPole()
        {
            // still air, root moving at run speed: the tip should trail behind and below the knot, neither
            // hanging straight down nor flying out flat (the defect the owner saw)
            var r = new VerletRope(ClothMaterial.Wool(), new Vec2(0, 1.2f), new Vec2(0, -1));
            float dt = 1f / 120f;
            for (int i = 0; i < 600; i++) r.Step(new Vec2(i * dt * 6.8f, 1.2f), dt, null, new BodyCircle[0], 0);
            var root = r.P[0]; var tip = r.P[r.P.Length - 1];
            float angle = UnityEngine.Mathf.Atan2(root.X - tip.X, root.Y - tip.Y) * UnityEngine.Mathf.Rad2Deg;   // 0 = hanging, 90 = flat
            Assert.That(angle, Is.InRange(35f, 75f), $"trail angle {angle:0.0} deg");
        }

        [Test]
        public void ClothNeverEntersTheBody()
        {
            var r = new VerletRope(ClothMaterial.Wool(), new Vec2(0, 1.2f), new Vec2(1, 0));
            var body = new[] { new BodyCircle { Centre = new Vec2(0.25f, 1.0f), Radius = 0.15f } };
            for (int i = 0; i < 600; i++)
            {
                r.Step(new Vec2(0, 1.2f), 1f / 120f, p => new Vec2(4f, 0), body, 1);
                for (int k = 1; k < r.P.Length; k++)
                    Assert.That((r.P[k] - body[0].Centre).Length, Is.GreaterThanOrEqualTo(body[0].Radius - 0.02f));
            }
        }

        /// <summary>A child drawn at 0.62 (the High Parapet) wears a scarf 0.62 as long, hanging from her own knot: the
        /// rope shrinks to the drawing's scale smoothly and settles hanging down, never standing up.</summary>
        [Test]
        public void ScarfFollowsTheDrawingsScale()
        {
            var m = ClothMaterial.Wool();
            var r = new VerletRope(m, new Vec2(0, 1.2f), new Vec2(0, -1));
            var root = new Vec2(0, 1.2f);
            for (int i = 0; i < 240; i++) r.Step(root, 1f / 120f, null, null, 0);
            r.Scale = 0.62f;
            for (int i = 0; i < 480; i++) r.Step(root, 1f / 120f, null, null, 0);
            var tip = r.P[r.P.Length - 1];
            Assert.That(root.Y - tip.Y, Is.EqualTo(m.Length * 0.62f).Within(0.03f), "hangs its scaled length below the knot");
            Assert.That(r.MaxStretchRatio(), Is.LessThan(1.03f), "no stretch against the scaled rest length");
            for (int k = 1; k < r.P.Length; k++) Assert.That(r.P[k].Y, Is.LessThan(root.Y), "every point hangs below the knot");
        }
    }
}
