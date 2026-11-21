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
            Vector2 feet = Body.Position;
            int f = Driver.VisualFacing;
            if (Body.Model.Crouching)
            {
                // tucked: the head is forward of and barely above the knot, the back is behind it. Standing-height
                // circles here hooked the tails up over an invisible head (seen in the 21 Nov capture review)
                circles[0] = new BodyCircle { Centre = V(root + new Vector2(0.03f * f, -0.10f)), Radius = 0.13f };
                circles[1] = new BodyCircle { Centre = V(root + new Vector2(0.20f * f, 0.09f)), Radius = 0.14f };
                circles[2] = new BodyCircle { Centre = V(root + new Vector2(-0.14f * f, -0.12f)), Radius = 0.13f };
            }
            else
            {
                circles[0] = new BodyCircle { Centre = V(feet + new Vector2(0.01f * f, 1.02f)), Radius = 0.15f };
                circles[1] = new BodyCircle { Centre = V(feet + new Vector2(0.03f * f, 1.36f)), Radius = 0.15f };
                circles[2] = new BodyCircle { Centre = V(feet + new Vector2(-0.01f * f, 0.78f)), Radius = 0.15f };
            }
            var vel = Body.Model.Velocity;
            var wind = WindService.Instance != null ? WindService.Instance.Field : null;
            // The scarf feels the still air her running cuts through. Her wake (air dragged along with her)
            // is added only after the scarf has stepped, for the plants and banners she passes.
            if (wind != null) wind.ClearWakes();
            System.Func<Vec2, Vec2> air = p => wind != null ? wind.Sample(p, WindService.Instance.SimTime) : Vec2.Zero;
            a.Step(V(root), dt, air, circles, 3);
            b.Step(V(root + new Vector2(SecondTailOffset.x * f, SecondTailOffset.y)), dt, air, circles, 3);
            if (wind != null)
                wind.AddWake(new Ochrebound.Core.Wind.WakeEmitter { Position = V(feet + new Vector2(0, 1f)), Velocity = vel, Radius = 0.6f });
        }

        static Vec2 V(Vector2 v) => new Vec2(v.x, v.y);

        void LateUpdate()
        {
            if (mesh == null) return;
            int vi = 0, ti = 0;
            Emit(a, ref vi, ref ti, 0f);
            Emit(b, ref vi, ref ti, 0.5f);
            mesh.Clear();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
        }

        void Emit(VerletRope r, ref int vi, ref int ti, float vOffset)
        {
            int n = r.P.Length;
            int start = vi;
            Vector3 origin = transform.position;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = new Vector2(r.P[i].X, r.P[i].Y);
                Vector2 dir = i < n - 1 ? new Vector2(r.P[i + 1].X - r.P[i].X, r.P[i + 1].Y - r.P[i].Y)
                                        : new Vector2(r.P[i].X - r.P[i - 1].X, r.P[i].Y - r.P[i - 1].Y);
                dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector2.down;
                Vector2 side = new Vector2(-dir.y, dir.x);
                float u = (float)i / (n - 1);
                float w = Width * Mathf.Lerp(1.0f, 0.82f, u);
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
