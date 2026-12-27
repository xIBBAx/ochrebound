using System;

namespace Ochrebound.Core.Camera
{
    /// <summary>
    /// Where the menu camera is, as weights on its views (engine-free, unit-tested).
    ///
    /// A view is asked for by name. The wish travels to it in a straight line, for as long as there is far to turn, and every
    /// weight follows the wish through four equal first-order lags in a row, solved exactly for the frame. So every turn has
    /// the same weight: it leaves as gently and stops as softly whether it is short or long, and a long one only lasts longer.
    /// For any order and any timing of requests:
    ///  - smooth: the eye (third lag) never jumps in position, speed or acceleration, and the look (fourth lag)
    ///    not even in the rate of its acceleration. A critically damped spring has only two lags, so its
    ///    acceleration jumps each time the target changes;
    ///  - safe: every lag is an average of what it held and what it is fed, with no weight below zero, so the
    ///    weights always sum to one and stay inside 0..1. The eye can then never leave the hull of the authored
    ///    points (see <see cref="OrbitPath"/>);
    ///  - at once: a new wish sets out from where the head is, not from where the last wish had got to, so turning
    ///    back half way begins on that frame;
    ///  - frame-rate free: two steps of 8 ms land where one of 16 ms does.
    /// The body leads and the head follows: the eye is one lag ahead of the look.
    /// </summary>
    public sealed class OrbitBlend
    {
        /// Below this the last thousandth is taken in one step (0.002 degrees on the widest turn).
        public const float Rest = 1e-5f;

        public readonly int Count;
        /// The lags' rate, 1/s: how heavy the head is.
        public readonly float Weight;
        readonly double[] wish, slope, a, b, eye, look;
        double left;                             // how long the wish is still on its way (s)
        public int Target { get; private set; }
        public bool Settled { get; private set; }
        /// Largest rate of change of any look weight, 1/s.
        public float Speed { get; private set; }

        public OrbitBlend(int count, int start, float weight)
        {
            if (count < 2) throw new ArgumentOutOfRangeException(nameof(count));
            if (!(weight > 0f)) throw new ArgumentOutOfRangeException(nameof(weight));
            Count = count; Weight = weight; wish = new double[count]; slope = new double[count]; a = new double[count]; b = new double[count]; eye = new double[count]; look = new double[count];
            Snap(start);
        }

        public float Eye(int i) => (float)eye[i];
        public float Look(int i) => (float)look[i];
        public double LookExact(int i) => look[i];

        /// Stand at a view at once (a cut: Reduced Motion, a test, the first frame).
        public void Snap(int view)
        {
            Check(view);
            for (int i = 0; i < Count; i++) { wish[i] = a[i] = b[i] = eye[i] = look[i] = i == view ? 1.0 : 0.0; slope[i] = 0.0; }
            Target = view; left = 0.0; Settled = true; Speed = 0f;
        }

        /// Ask for a view. Any time, any number of times; seconds is how long the wish travels (0: it is there at once).
        public void Go(int view, float seconds)
        {
            Check(view);
            if (!(seconds >= 0f) || float.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (view == Target) return;
            Target = view; Settled = false; left = seconds;
            for (int i = 0; i < Count; i++)
            {
                double t = i == view ? 1.0 : 0.0; wish[i] = left > 0.0 ? look[i] : t; slope[i] = left > 0.0 ? (t - look[i]) / left : 0.0;
            }
        }

        public void Step(float dt)
        {
            if (Settled || !(dt > 0f)) { Speed = 0f; return; }
            double rest = dt;
            if (left > 0.0)
            {
                double on = Math.Min(rest, left); Run(on); left -= on; rest -= on;
                if (left <= 1e-9) { left = 0.0; for (int i = 0; i < Count; i++) { wish[i] = i == Target ? 1.0 : 0.0; slope[i] = 0.0; } }
            }
            if (rest > 0.0) Run(rest);
            double far = left > 0.0 ? 1.0 : 0.0, fast = 0;
            for (int i = 0; i < Count; i++)
            {
                double t = wish[i]; fast = Math.Max(fast, Math.Abs(eye[i] - look[i]) * Weight);
                far = Math.Max(far, Math.Max(Math.Abs(a[i] - t), Math.Max(Math.Abs(b[i] - t), Math.Max(Math.Abs(eye[i] - t), Math.Abs(look[i] - t)))));
            }
            Speed = (float)fast;
            if (far < Rest) Snap(Target);
        }

        // Behind a wish that moves at an even pace each lag settles one lag's length further back; what it is off that place dies away as it
        // does behind one that stands still.
        void Run(double dt)
        {
            double H = Weight * dt, E = Math.Exp(-H), H2 = H * H / 2, H3 = H2 * H / 3;
            for (int i = 0; i < Count; i++)
            {
                double u = wish[i], s = slope[i] / Weight, v = u + slope[i] * dt, d1 = a[i] - u + s, d2 = b[i] - u + 2 * s, d3 = eye[i] - u + 3 * s, d4 = look[i] - u + 4 * s;
                a[i] = v - s + E * d1;
                b[i] = v - 2 * s + E * (d2 + H * d1);
                eye[i] = v - 3 * s + E * (d3 + H * d2 + H2 * d1);
                look[i] = v - 4 * s + E * (d4 + H * d3 + H2 * d2 + H3 * d1);
                wish[i] = v;
            }
        }

        void Check(int view) { if (view < 0 || view >= Count) throw new ArgumentOutOfRangeException(nameof(view)); }
    }

    /// <summary>One view: where the eye stands, where it looks (unwound degrees, never wrapped) and how wide.</summary>
    [Serializable]
    public struct OrbitView
    {
        public float X, Y, Z, Yaw, Pitch, Fov;
        public OrbitView(float x, float y, float z, float yaw, float pitch, float fov) { X = x; Y = y; Z = z; Yaw = yaw; Pitch = pitch; Fov = fov; }
    }

    /// <summary>
    /// The authored ways between the views: a quadratic Bezier over the weights,
    ///   P(w) = sum w_i^2 P_i + sum 2 w_i w_j C_ij .
    /// The factors are never negative and sum to (sum w)^2 = 1, so P is always inside the hull of the views and
    /// the way points, and P is the view itself at a weight of one. Angles are plain numbers with no roll, so
    /// there is no gimbal to lock and no short way round to flip to. The lens is blended as the log of its size.
    /// </summary>
    public sealed class OrbitPath
    {
        public readonly int Count;
        readonly OrbitView[] views;
        readonly OrbitView[] ways;               // upper triangle, row by row; Fov unused

        public OrbitPath(OrbitView[] at)
        {
            views = (OrbitView[])at.Clone(); Count = at.Length; ways = new OrbitView[Count * (Count - 1) / 2];
            for (int i = 0; i < Count; i++) for (int j = i + 1; j < Count; j++) ways[Index(i, j)] = Middle(views[i], views[j]);
        }

        int Index(int i, int j) { if (i > j) { int t = i; i = j; j = t; } return i * Count - i * (i + 1) / 2 + (j - i - 1); }
        static OrbitView Middle(in OrbitView a, in OrbitView b) =>
            new OrbitView((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2, (a.Yaw + b.Yaw) / 2, (a.Pitch + b.Pitch) / 2, 0f);

        public OrbitView View(int i) => views[i];
        public OrbitView Way(int i, int j) => ways[Index(i, j)];
        /// The live view (Wander is wherever the street camera is): its ways keep their bend.
        public void Move(int i, in OrbitView v)
        {
            OrbitView was = views[i];
            for (int j = 0; j < Count; j++)
            {
                if (j == i) continue;
                ref OrbitView c = ref ways[Index(i, j)];
                c.X += (v.X - was.X) / 2; c.Y += (v.Y - was.Y) / 2; c.Z += (v.Z - was.Z) / 2; c.Yaw += (v.Yaw - was.Yaw) / 2; c.Pitch += (v.Pitch - was.Pitch) / 2;
            }
            views[i] = v;
        }
        /// Bend a way: the offset is from the middle of its two views.
        public void Bend(int i, int j, float x, float y, float z, float yaw, float pitch)
        {
            OrbitView m = Middle(views[i], views[j]); m.X += x; m.Y += y; m.Z += z; m.Yaw += yaw; m.Pitch += pitch; ways[Index(i, j)] = m;
        }

        public OrbitView At(OrbitBlend w)
        {
            double x = 0, y = 0, z = 0, yaw = 0, pitch = 0, lens = 0;
            for (int i = 0; i < Count; i++)
            {
                double e = w.Eye(i), l = w.Look(i), ee = e * e, ll = l * l; OrbitView v = views[i];
                x += ee * v.X; y += ee * v.Y; z += ee * v.Z; yaw += ll * v.Yaw; pitch += ll * v.Pitch;
                lens += l * Math.Log(Math.Tan(v.Fov * Math.PI / 360.0));
                for (int j = i + 1; j < Count; j++)
                {
                    double q = 2 * e * w.Eye(j), r = 2 * l * w.Look(j); OrbitView c = ways[Index(i, j)];
                    x += q * c.X; y += q * c.Y; z += q * c.Z; yaw += r * c.Yaw; pitch += r * c.Pitch;
                }
            }
            return new OrbitView((float)x, (float)y, (float)z, (float)yaw, (float)pitch, (float)(Math.Atan(Math.Exp(lens)) * 360.0 / Math.PI));
        }

        /// What a metre to walk counts for beside the degrees there are to turn (deg).
        const double Metre = 10.0;

        /// <summary>
        /// How long the wish travels for a turn: at <paramref name="cruise"/> degrees a second, and <paramref name="stride"/> more for every
        /// degree there is to turn, as a neck does it. The turn is at its fastest a little below that. A metre to walk counts for ten degrees:
        /// in the street the views stand close together and it hardly tells, but whoever steps back from a wall by six metres takes his time.
        /// </summary>
        public float Seconds(in OrbitView from, int to, float cruise, float stride)
        {
            OrbitView v = views[to]; double dy = v.Yaw - from.Yaw, dp = v.Pitch - from.Pitch, x = v.X - from.X, y = v.Y - from.Y, z = v.Z - from.Z, turn = Math.Sqrt(dy * dy + dp * dp + Metre * Metre * (x * x + y * y + z * z));
            return (float)(turn / (cruise + stride * turn));
        }

        /// <summary>
        /// How far the hull of every eye position is from a box, as a proven lower bound (metres; negative or zero
        /// means not proven clear). Frank-Wolfe closes in on the nearest pair, and each direction it tries is a
        /// plane: the gap measured along that plane is a certificate, whatever the search did to find it.
        /// </summary>
        public float Clearance(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            int n = Count + ways.Length; double px = views[0].X, py = views[0].Y, pz = views[0].Z, best = double.NegativeInfinity;
            for (int k = 0; k < 256; k++)
            {
                double qx = Math.Min(x1, Math.Max(x0, px)), qy = Math.Min(y1, Math.Max(y0, py)), qz = Math.Min(z1, Math.Max(z0, pz));
                double dx = px - qx, dy = py - qy, dz = pz - qz, d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (d < 1e-9) return (float)Math.Min(0, best);
                dx /= d; dy /= d; dz /= d;
                double low = double.PositiveInfinity; OrbitView s = default;
                for (int i = 0; i < n; i++)
                {
                    OrbitView v = i < Count ? views[i] : ways[i - Count]; double t = v.X * dx + v.Y * dy + v.Z * dz;
                    if (t < low) { low = t; s = v; }
                }
                double box = (dx > 0 ? x1 : x0) * dx + (dy > 0 ? y1 : y0) * dy + (dz > 0 ? z1 : z0) * dz;
                best = Math.Max(best, low - box);
                double gx = s.X - px, gy = s.Y - py, gz = s.Z - pz, len = gx * gx + gy * gy + gz * gz;
                double down = -(gx * dx + gy * dy + gz * dz) * d;
                if (down < 1e-12 || len < 1e-18) break;
                double step = Math.Min(1, down / len); px += step * gx; py += step * gy; pz += step * gz;
            }
            return (float)best;
        }
    }

    /// <summary>The masonry round the menu's eye, as boxes (x0 x1 y0 y1 z0 z1, metres): the blockout's own numbers.</summary>
    public static class LoggiaWalls
    {
        public static readonly float[][] Boxes =
        {
            new[] { 5.62f, 6.07f, 2.15f, 7.40f, -8.41f, -7.79f },   // the pier on the left of the opening
            new[] { 8.77f, 9.22f, 2.15f, 7.40f, -8.41f, -7.79f },   // and on its right
            new[] { 6.07f, 8.77f, 2.15f, 3.05f, -8.62f, -7.79f },   // the sill
            new[] { 6.07f, 8.77f, 5.90f, 7.40f, -8.35f, -7.85f },   // the crown of the arch
            new[] { -0.68f, 12.37f, 6.45f, 6.80f, -16.0f, -8.35f }, // the beams
            new[] { 4.44f, 5.44f, 2.15f, 3.90f, -12.08f, -11.08f }, // the magic lantern on its table
            new[] { -0.68f, 12.37f, 1.85f, 2.15f, -16.0f, -7.85f }, // the floor
        };
    }
}
