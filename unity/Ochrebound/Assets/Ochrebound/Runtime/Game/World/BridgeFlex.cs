using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>Hesper's Qanṭara gives a little under weight: deck segments sag toward the player between the
    /// posts (zero at a post), dip on landing and settle with a damped spring. Collision stays flat; the
    /// deflection is a few centimetres. The drawn traveller rides the same sag (OB-09: the boots stood a sag's depth
    /// above the bowed plank); the collider, the physics and the camera stay on the flat deck.</summary>
    public sealed class BridgeFlex : MonoBehaviour
    {
        public Transform[] Segments;
        public float[] Posts = { 30f, 38f, 46f };
        public float Deck = 1.6f, SagMax = 0.05f, LandingKick = 0.6f;
        public PlatformerController Body;
        Vector3[] rest; float[] off, vel, centre;
        bool wasOn;

        void Start()
        {
            rest = new Vector3[Segments.Length]; off = new float[Segments.Length]; vel = new float[Segments.Length]; centre = new float[Segments.Length];
            for (int i = 0; i < Segments.Length; i++)
            {
                rest[i] = Segments[i].localPosition;
                // each deck sprite pivots on the world origin, so its centre is where its painting is, not its transform
                // (the flex never ran before this: every segment read x = 1 m, outside the bridge)
                var sr = Segments[i].GetComponent<SpriteRenderer>();
                centre[i] = sr != null ? sr.bounds.center.x : Segments[i].position.x + 1.0f;
            }
        }

        float SpanShape(float x)   // 0 at posts, 1 mid-span
        {
            for (int k = 0; k < Posts.Length - 1; k++)
                if (x >= Posts[k] && x <= Posts[k + 1]) return Mathf.Sin(Mathf.PI * (x - Posts[k]) / (Posts[k + 1] - Posts[k]));
            return 0f;
        }

        void FixedUpdate()
        {
            if (Body == null || Segments == null) return;
            var p = Body.Position;
            bool on = Body.Contacts.Grounded && p.x > Posts[0] && p.x < Posts[Posts.Length - 1] && Mathf.Abs(p.y - Deck) < 0.1f;
            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < Segments.Length; i++)
            {
                float sx = centre[i];
                float target = 0f;
                if (on)
                {
                    float near = Mathf.Exp(-Mathf.Pow((sx - p.x) / 3.5f, 2));
                    target = -SagMax * SpanShape(sx) * Mathf.Max(near, SpanShape(p.x) * 0.5f);
                }
                if (on && !wasOn) vel[i] -= LandingKick * SpanShape(sx) * Mathf.Exp(-Mathf.Pow((sx - p.x) / 4f, 2));
                vel[i] += ((target - off[i]) * 180f - vel[i] * 14f) * dt;
                off[i] += vel[i] * dt;
                Segments[i].localPosition = rest[i] + new Vector3(0, off[i], 0);
            }
            wasOn = on;
        }

        /// <summary>The deck's visual deflection at x (metres, <= 0), from the two nearest segments.</summary>
        public float SagAt(float x)
        {
            if (Segments == null || off == null || Segments.Length == 0) return 0f;
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < Segments.Length; i++) { float d = Mathf.Abs(centre[i] - x); if (d < bd) { bd = d; best = i; } }
            int other = best + (centre[best] < x ? 1 : -1);
            if (other < 0 || other >= Segments.Length) return off[best];
            float xa = centre[best], xb = centre[other];
            float u = Mathf.Clamp01((x - xa) / Mathf.Max(0.01f, xb - xa));
            return Mathf.Lerp(off[best], off[other], u);
        }

        void LateUpdate()
        {
            if (Body == null || Body.Visual == null || off == null) return;
            var p = Body.RenderPosition;
            bool on = Body.Contacts.Grounded && p.x > Posts[0] && p.x < Posts[Posts.Length - 1] && Mathf.Abs(p.y - Deck) < 0.1f;
            if (!on) return;
            var v = Body.Visual.position;
            Body.Visual.position = new Vector3(v.x, v.y + SagAt(p.x), v.z);
        }
    }
}
