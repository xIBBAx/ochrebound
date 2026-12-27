using System;

namespace Ochrebound.Core.Camera
{
    /// <summary>
    /// A view of the menu is a painting, seen from the spot it was painted from, and every painting ends somewhere. When the pointer
    /// turns the head towards an edge, or the screen is wider than the painting, the lens closes by just as much as it takes for the
    /// whole picture to stay on the paint: whoever leans towards a thing looks a little closer. Far things decide it. The things close
    /// by never ask for more, because the eye goes round them the other way (MenuWorldAsset, Lean).
    /// </summary>
    public static class PaintedFrame
    {
        /// <summary>
        /// How wide the lens may be, as a share of the one asked for (above 1: there is room to spare), so that all four corners of a
        /// picture of this aspect lie inside the painting, <paramref name="margin"/> of the painting's height from its edge. Both look
        /// from the same place. Nothing to see of the painting at all gives 0.
        /// </summary>
        public static float Widest(in OrbitView look, float aspect, in OrbitView painted, float paintedAspect, float margin)
        {
            const double rad = Math.PI / 180.0;
            double t = Math.Tan(look.Fov * 0.5 * rad), p = Math.Tan(painted.Fov * 0.5 * rad), ty = p * (1.0 - 2.0 * margin), tx = p * (paintedAspect - 2.0 * margin);
            Axes(look, out var r, out var u, out var f); Axes(painted, out var pr, out var pu, out var pf);
            double fx = Dot(f, pr), fy = Dot(f, pu), fz = Dot(f, pf), widest = double.MaxValue;
            for (int corner = 0; corner < 4; corner++)
            {
                double x = ((corner & 1) == 0 ? -1.0 : 1.0) * t * aspect, y = ((corner & 2) == 0 ? -1.0 : 1.0) * t;
                double sx = x * Dot(r, pr) + y * Dot(u, pr), sy = x * Dot(r, pu) + y * Dot(u, pu), sz = x * Dot(r, pf) + y * Dot(u, pf);
                Limit(sx, sz, fx, fz, tx, ref widest); Limit(-sx, sz, -fx, fz, tx, ref widest); Limit(sy, sz, fy, fz, ty, ref widest); Limit(-sy, sz, -fy, fz, ty, ref widest);
            }
            return (float)Math.Max(0.0, Math.Min(widest, 8.0));
        }

        // a + k s has to stay under t (z + k sz)
        static void Limit(double s, double sz, double a, double z, double t, ref double widest)
        {
            double per = s - t * sz, room = t * z - a;
            if (room <= 0.0) widest = 0.0; else if (per > 1e-9) widest = Math.Min(widest, room / per);
        }

        static void Axes(in OrbitView v, out (double x, double y, double z) right, out (double x, double y, double z) up, out (double x, double y, double z) forward)
        {
            const double rad = Math.PI / 180.0;
            double sy = Math.Sin(v.Yaw * rad), cy = Math.Cos(v.Yaw * rad), sp = Math.Sin(v.Pitch * rad), cp = Math.Cos(v.Pitch * rad);
            right = (cy, 0.0, -sy); up = (sy * sp, cp, cy * sp); forward = (sy * cp, -sp, cy * cp);
        }

        static double Dot((double x, double y, double z) a, (double x, double y, double z) b) => a.x * b.x + a.y * b.y + a.z * b.z;
    }
}
