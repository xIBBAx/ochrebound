using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>Hesper's Qanṭara gives a little under weight: deck segments sag toward the player between the
    /// posts (zero at a post), dip on landing and settle with a damped spring. Collision stays flat; the
    /// deflection is a few centimetres, so feet never visibly float or sink.</summary>
    public sealed class BridgeFlex : MonoBehaviour
    {
        public Transform[] Segments;
        public float[] Posts = { 30f, 38f, 46f };
        public float Deck = 1.6f, SagMax = 0.05f, LandingKick = 0.6f;
        public PlatformerController Body;
        Vector3[] rest; float[] off, vel;
        bool wasOn;

        void Start()
        {
            rest = new Vector3[Segments.Length]; off = new float[Segments.Length]; vel = new float[Segments.Length];
            for (int i = 0; i < Segments.Length; i++) rest[i] = Segments[i].localPosition;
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
                float sx = Segments[i].position.x + 1.0f;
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
    }
}
