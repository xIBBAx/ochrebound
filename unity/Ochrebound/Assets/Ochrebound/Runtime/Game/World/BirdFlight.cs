using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A distant bird threading the aqueduct (Hero Frame): the painting's own ink birds, cut from the plate, used as the
    /// wing poses of one flap cycle; the bird flies a closed Catmull-Rom path through the arches at its own speed, with a
    /// glide (wings held) now and then, and a faint rise and fall. Lives in its plane's coordinates, so it is far away.
    /// </summary>
    public sealed class BirdFlight : MonoBehaviour
    {
        public Sprite[] Frames;
        public Vector2[] Path;                  // control points, plane-local metres (closed loop)
        public float Speed = 0.6f, Fps = 9f, Offset;
        public int Seed = 1;
        SpriteRenderer sr;
        float s, len;
        System.Random rng;

        void Start()
        {
            sr = GetComponent<SpriteRenderer>();
            rng = new System.Random(Seed);
            for (int i = 0; i < Path.Length; i++) len += Vector2.Distance(Path[i], Path[(i + 1) % Path.Length]);

        }

        static Vector2 CR(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * b) + (-a + c) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (-a + 3f * b - 3f * c + d) * t3);
        }

        Vector2 At(float dist)
        {
            int n = Path.Length;
            float d = Mathf.Repeat(dist, len);
            for (int i = 0; i < n; i++)
            {
                float seg = Vector2.Distance(Path[i], Path[(i + 1) % n]);
                if (d <= seg) return CR(Path[(i - 1 + n) % n], Path[i], Path[(i + 1) % n], Path[(i + 2) % n], d / Mathf.Max(1e-4f, seg));
                d -= seg;
            }
            return Path[0];
        }

        void Update()
        {
            if (Frames == null || Frames.Length == 0 || Path == null || Path.Length < 3) return;
            float t = LiveClock.Time;
            s = Offset * len + Speed * t;                 // a function of time: a still at t shows what play shows
            var p = At(s); var q = At(s + 0.05f);
            transform.localPosition = new Vector3(p.x, p.y + 0.04f * Mathf.Sin(t * 1.3f + Seed), 0f);
            var sc = transform.localScale; sc.x = Mathf.Abs(sc.x) * (q.x >= p.x ? 1f : -1f); transform.localScale = sc;
            float g = Mathf.Repeat(t + Seed * 1.7f, 7f);           // glide for ~1.4 s in every 7, wings held
            int f = g < 1.4f ? 0 : (int)(t * Fps + Seed) % Frames.Length;
            sr.sprite = Frames[f];
        }
    }
}
