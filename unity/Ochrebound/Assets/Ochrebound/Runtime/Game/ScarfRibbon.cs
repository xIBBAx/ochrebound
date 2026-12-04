using Ochrebound.Core;
using Ochrebound.Core.Cloth;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Ishia's two scarf tails: Verlet ropes rooted at the knot drawn in the current frame, pushed by the
    /// one WindField and by her own wake, kept out of her body, and drawn as painted ribbons behind her.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ScarfRibbon : MonoBehaviour
    {
        public CharacterAnimationDriver Driver;
        public PlatformerController Body;
        public float Width = 0.105f;   // the maquette's knit is broad; a thin ribbon read as a red line
        public float SecondTailLength = 0.82f;  // relative to the first
        public Vector2 SecondTailOffset = new Vector2(0.018f, -0.012f);
        VerletRope a, b;
        Mesh mesh;
        readonly BodyCircle[] circles = new BodyCircle[3];
        Vector3[] verts;
        Vector2[] uvs;
        int[] tris;
        // where the drawing stood, how large, and where the body was, at the last step (CarryWithDrawing)
        Vector2 lastDrawn, lastBody; float lastScale = -1f;

        void Start()
        {
            var root = Driver.ScarfAnchorWorld();
            var wool = ClothMaterial.Wool();
            a = new VerletRope(wool, new Vec2(root.x, root.y), new Vec2(-0.3f, -1f));
            var wool2 = ClothMaterial.Wool();
            wool2.Length *= SecondTailLength;
            wool2.MassPerPoint *= 0.9f;
            b = new VerletRope(wool2, new Vec2(root.x, root.y), new Vec2(-0.2f, -1f));
            mesh = new Mesh { name = "scarf" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            int n = a.P.Length + b.P.Length;
            verts = new Vector3[n * 2];
            uvs = new Vector2[n * 2];
            tris = new int[((a.P.Length - 1) + (b.P.Length - 1)) * 6];
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector2 root = Driver.ScarfAnchorWorld();
            // the scarf hangs from the drawing, wherever and however large it is drawn (on the street the drawing is the
            // body; up the dye-makers' stair and on the High Parapet it is drawn away from the body and smaller)
            float s = Body.DepthScale;
            Vector2 feet = Body.Visual != null ? (Vector2)Body.Visual.position : Body.Position;
            a.Scale = b.Scale = s;
            int f = Driver.VisualFacing;
            // keep the body-exclusion circles on her actual head, forward chest and lower torso so the neck knot never sits
            // inside an exclusion circle (1 Dec 2026: circles[0] at (0.01*f, 1.02) r 0.15 swallowed the knot at (-0.015*f, 1.037),
            // expelling P[1] forward like a stiff rod and kinking the ribbon on look-back gestures)
            float clear = a.SegmentLength * 0.6f;
            Vector2 headC = feet + new Vector2(0.04f * f, 1.38f) * s; float headR = 0.13f * s;
            Vector2 chestC = feet + new Vector2(0.14f * f, 0.94f) * s; float chestR = 0.10f * s;
            Vector2 waistC = feet + new Vector2(0.03f * f, 0.72f) * s; float waistR = 0.12f * s;
            // if a gesture or wall-push leans the knot forward toward chestC, ease the chest circle out of the knot's own collar
            Vector2 toChest = chestC - root;
            float minDist = chestR + clear;
            if (toChest.sqrMagnitude < minDist * minDist)
                chestC = root + (toChest.sqrMagnitude > 1e-6f ? toChest.normalized : new Vector2(f, -0.3f).normalized) * minDist;
            circles[0] = new BodyCircle { Centre = V(chestC), Radius = chestR };
            circles[1] = new BodyCircle { Centre = V(headC), Radius = headR };
            circles[2] = new BodyCircle { Centre = V(waistC), Radius = waistR };

            CarryWithDrawing(root, s);
            // after a scene teleport (Street(), HomeArch, DepthClimbPath) snap the tails cleanly behind the knot
            if ((V(root) - a.P[0]).Length > 1.2f * Mathf.Max(0.5f, s))
            {
                ResetRope(a, V(root), new Vec2(-0.35f * f, -1f));
                ResetRope(b, V(root + new Vector2(SecondTailOffset.x * f, SecondTailOffset.y) * s), new Vec2(-0.22f * f, -1f));
            }

            var vel = Body.Model.Velocity;
            var wind = WindService.Instance != null ? WindService.Instance.Field : null;
            // The scarf feels the still air her running cuts through. Her wake (air dragged along with her)
            // is added only after the scarf has stepped, for the plants and banners she passes.
            if (wind != null) wind.ClearWakes();
            airField = wind;
            if (airAt == null) airAt = AirAt;
            a.Step(V(root), dt, airAt, circles, 3);
            b.Step(V(root + new Vector2(SecondTailOffset.x * f, SecondTailOffset.y) * s), dt, airAt, circles, 3);
            if (wind != null)
                wind.AddWake(new Ochrebound.Core.Wind.WakeEmitter { Position = V(feet + new Vector2(0, 1f)), Velocity = vel, Radius = 0.6f });
        }

        /// <summary>
        /// A drawing moved by a scripted path or by the view, not by her own feet, carries its scarf with it. Up the
        /// dye-makers' stair she walks AWAY from us: her drawing rises 2.95 m up the picture in 3.6 s while she moves
        /// nowhere across it, and a scarf simulated in the picture's plane trailed below her as if she flew up, its tail
        /// at her boots; when the High Parapet's view rose the tails whipped out beside her head (climb capture, 2 Dec
        /// 2026). The part of the drawing's move that her body's own walk explains (on the parapet she walks, drawn at
        /// its scale) is left to the simulation, so the tails still trail when she runs; the rest, and any change of the
        /// size she is drawn at, moves every point of both tails with the knot. On the street (no scripted drawing)
        /// nothing changes.
        /// </summary>
        void CarryWithDrawing(Vector2 root, float s)
        {
            Vector2 drawn = Body.DrawOverride is Vector3 o ? new Vector2(o.x, o.y) : Body.RenderPosition + new Vector2(0f, Body.DepthY);
            Vector2 body = Body.Position;
            if (Body.DrawOverride != null && lastScale > 0f)
            {
                Vector2 carry = (drawn - lastDrawn) - (body - lastBody) * s;
                float k = s / lastScale;
                if (carry.sqrMagnitude > 1e-10f || Mathf.Abs(k - 1f) > 1e-5f)
                {
                    Vector2 pivot = new Vector2(a.P[0].X, a.P[0].Y);   // the knot where the last step left it
                    Carry(a, pivot, carry, k); Carry(b, pivot, carry, k);
                }
            }
            lastDrawn = drawn; lastBody = body; lastScale = s;
        }

        /// <summary>A stitch carries the scarf with the body (every point of both tails moves by d), so it lands as it
        /// flew instead of snapping straight down behind the knot.</summary>
        public void Shift(Vector2 d)
        {
            if (a == null || b == null) return;
            Vector2 pivot = new Vector2(a.P[0].X, a.P[0].Y);
            Carry(a, pivot, d, 1f); Carry(b, pivot, d, 1f);
            lastDrawn += d; lastBody += d;
        }

        /// <summary>A stitch yanks the scarf (World.StitchInk): both tails are given a velocity back the way she came,
        /// strongest at the tips (m/s at the tip); the ropes' own physics swings them home. Call after Shift.</summary>
        public void Whip(Vector2 travel, float tipSpeed)
        {
            if (a == null || b == null || !(travel.sqrMagnitude > 1e-6f) || !(tipSpeed > 0f)) return;
            Vector2 v = -travel.normalized * Mathf.Min(tipSpeed, 12f) * Time.fixedDeltaTime;
            Fling(a, v); Fling(b, v * 0.85f);
        }

        static void Fling(VerletRope r, Vector2 v)
        {
            int n = r.P.Length;
            for (int i = 1; i < n; i++)
            {
                float w = i / (float)Mathf.Max(1, n - 1);
                r.Prev[i] = new Vec2(r.Prev[i].X - v.x * w, r.Prev[i].Y - v.y * w);
            }
        }

        static void Carry(VerletRope r, Vector2 pivot, Vector2 move, float k)
        {
            for (int i = 0; i < r.P.Length; i++)
            {
                r.P[i] = new Vec2(pivot.x + (r.P[i].X - pivot.x) * k + move.x, pivot.y + (r.P[i].Y - pivot.y) * k + move.y);
                r.Prev[i] = new Vec2(pivot.x + (r.Prev[i].X - pivot.x) * k + move.x, pivot.y + (r.Prev[i].Y - pivot.y) * k + move.y);
            }
        }

        static void ResetRope(VerletRope r, Vec2 root, Vec2 hangDir)
        {
            Vec2 d = hangDir.Normalized;
            float seg = r.SegmentLength;
            for (int i = 0; i < r.P.Length; i++) { r.P[i] = root + d * (seg * i); r.Prev[i] = r.P[i]; }
        }

        static Vec2 V(Vector2 v) => new Vec2(v.x, v.y);

        // the still air her running cuts through; made once (a lambda per fixed step allocated a closure + delegate: GC)
        System.Func<Vec2, Vec2> airAt; Ochrebound.Core.Wind.WindField airField;
        Vec2 AirAt(Vec2 p) => airField != null ? airField.Sample(p, WindService.Instance.SimTime) : Vec2.Zero;

        void LateUpdate()
        {
            if (mesh == null) return;
            int vi = 0, ti = 0;
            // the ropes step at the physics rate, rooted where the knot was then; the drawing is chosen and placed later,
            // every rendered frame, and the next drawing's knot can sit 0.1-0.17 m from the last (a walk's bob, a jump's
            // tuck, a stitch's landing). The scarf is drawn from the knot drawn NOW (4 Dec 2026, StitchFrameTests: at
            // the physics root it stood 0.10-0.17 m off her collar on one frame in three while walking).
            Vector2 knot = Driver.ScarfAnchorWorld();
            float s = Body != null ? Body.DepthScale : 1f;
            Vector2 knotB = knot + new Vector2(SecondTailOffset.x * Driver.VisualFacing, SecondTailOffset.y) * s;
            Emit(a, knot, s, ref vi, ref ti, 0f);
            Emit(b, knotB, s, ref vi, ref ti, 0.5f);
            mesh.Clear();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
        }

        Vector2[] drawn;

        /// <summary>One tail as a ribbon. `root` is where its knot is drawn this frame: the rope is drawn moved onto it,
        /// fully at the knot and less and less down the first 40 % of its length (the wool is pulled at the knot, the tail
        /// keeps its own swing, so no tail ever jumps with the drawing); a move too large for a pull (a scene teleport
        /// before the next physics step resets the rope) carries the whole tail. The physics is never touched.</summary>
        void Emit(VerletRope r, Vector2 root, float s, ref int vi, ref int ti, float vOffset)
        {
            int n = r.P.Length;
            int start = vi;
            Vector3 origin = transform.position;
            if (drawn == null || drawn.Length < n) drawn = new Vector2[Mathf.Max(n, a.P.Length, b.P.Length)];
            Vector2 lag = root - new Vector2(r.P[0].X, r.P[0].Y);
            float pull = 0.2f * Mathf.Max(0.5f, s);
            float rigid = Mathf.Clamp01((lag.magnitude - pull) / pull);
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / (n - 1), k = Mathf.Clamp01(u / 0.4f);
                float w = Mathf.Lerp(1f - k * k * (3f - 2f * k), 1f, rigid);
                drawn[i] = new Vector2(r.P[i].X, r.P[i].Y) + lag * w;
            }
            // a stitch's arrival scales her whole drawing about her feet (CharacterAnimationDriver.StitchStretch): the scarf
            // is drawn with it, about the same point, so it stays on the drawn neck (4 Dec 2026, live: at 1.2 x 0.83 the
            // unscaled scarf stood 0.17 m above her collar, a red block for two frames). Its physics is never scaled.
            Vector2 st = Driver != null ? Driver.StitchStretch : Vector2.one;
            bool stretched = st != Vector2.one && Driver.Sprite != null;
            Vector2 pivot = stretched ? (Vector2)Driver.Sprite.transform.position : Vector2.zero;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = drawn[i];
                if (stretched) p = pivot + Vector2.Scale(p - pivot, st);
                // centered tangent on interior nodes so curved folds stay smooth instead of kinking at a vertex
                Vector2 dir = i == 0 ? drawn[1] - drawn[0] : i == n - 1 ? drawn[n - 1] - drawn[n - 2] : drawn[i + 1] - drawn[i - 1];
                if (stretched) dir = Vector2.Scale(dir, st);
                dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector2.down;
                Vector2 side = new Vector2(-dir.y, dir.x);
                float u = (float)i / (n - 1);
                float w = Width * (Body != null ? Body.DepthScale : 1f) * Mathf.Lerp(1.0f, 0.82f, u);
                verts[vi] = (Vector3)(p + side * (w * 0.5f)) - origin;
                verts[vi + 1] = (Vector3)(p - side * (w * 0.5f)) - origin;
                uvs[vi] = new Vector2(u, vOffset + 0.5f);
                uvs[vi + 1] = new Vector2(u, vOffset);
                vi += 2;
            }
            for (int i = 0; i < n - 1; i++)
            {
                int k = start + i * 2;
                tris[ti++] = k; tris[ti++] = k + 2; tris[ti++] = k + 1;
                tris[ti++] = k + 1; tris[ti++] = k + 2; tris[ti++] = k + 3;
            }
        }
    }
}
