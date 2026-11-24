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
        [Header("Play: single flights (owner, 24 Nov 2026: nothing may circle like a GIF loop)")]
        [Tooltip("Path metres one flight covers before it may leave (random each flight)")] public Vector2 FlightLength = new Vector2(4f, 11f);
        [Tooltip("Seconds the bird stays away between flights (random each time)")] public Vector2 Away = new Vector2(25f, 75f);
        bool flying = true; float flightFrom, flightLen, awayUntil, sPlay; int flight;
        SpriteRenderer sr;
        float s, len;
        System.Random rng;

        void Start()
        {
            sr = GetComponent<SpriteRenderer>();
            rng = new System.Random(Seed);
            len = 0f;
            for (int i = 0; i < Path.Length; i++) len += Vector2.Distance(Path[i], Path[(i + 1) % Path.Length]);
            sPlay = flightFrom = Offset * len; flightLen = Mathf.Lerp(FlightLength.x, FlightLength.y, R(3));   // first flight: where the painting put it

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

        float R(int k) { unchecked { uint h = (uint)(Seed * 374761393 + k * 668265263 + flight * 2246822519u); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f; } }

        bool OnScreen(Vector3 p)
        {
            var cam = Camera.main; if (cam == null) return true;
            var v = cam.WorldToViewportPoint(p); return v.x > -0.04f && v.x < 1.04f && v.y > -0.04f && v.y < 1.04f;
        }

        /// <summary>Play: the bird comes in from out of sight, threads the arches for a while, leaves the view and stays
        /// away (hidden) for a random spell; the next flight starts somewhere else on the path, out of sight.</summary>
        bool PlayFlight(float t, float dt)
        {
            if (!flying)
            {
                if (t < awayUntil) { if (sr.enabled) sr.enabled = false; return false; }
                for (int k = 0; k < 16; k++)
                {   // a start out of sight
                    float c = R(10 + k) * len;
                    var w = transform.parent != null ? transform.parent.TransformPoint(At(c)) : (Vector3)At(c);
                    if (!OnScreen(w)) { sPlay = c; flightFrom = c; flightLen = Mathf.Lerp(FlightLength.x, FlightLength.y, R(3)); flying = true; sr.enabled = true; return true; }
                }
                awayUntil = t + 2f; return false;                   // every point in sight right now: look again soon
            }
            sPlay += Speed * (0.85f + 0.3f * R(5)) * dt;
            if (sPlay - flightFrom > flightLen && !OnScreen(transform.position))
            {
                flying = false; flight++; awayUntil = t + Mathf.Lerp(Away.x, Away.y, R(7)); sr.enabled = false; return false;
            }
            return true;
        }

        void Update()
        {
            if (Frames == null || Frames.Length == 0 || Path == null || Path.Length < 3) return;
            float t = LiveClock.Time;
            if (Application.isPlaying)
            {
                if (sr == null) Start();
                if (!PlayFlight(t, Time.deltaTime)) return;
                s = sPlay;
            }
            else s = Offset * len + Speed * t;                 // a still at t (edit-mode stills keep the clock path)
            var p = At(s); var q = At(s + 0.05f);
            transform.localPosition = new Vector3(p.x, p.y + 0.04f * Mathf.Sin(t * 1.3f + Seed), 0f);
            var sc = transform.localScale; sc.x = Mathf.Abs(sc.x) * (q.x >= p.x ? 1f : -1f); transform.localScale = sc;
            float g = Mathf.Repeat(t + Seed * 1.7f + 0.37f * Mathf.Sin(t * 0.21f + Seed), 7f + 2.3f * Mathf.Sin(Seed * 3.1f));   // a glide now and then, never on a beat
            int f = g < 1.4f ? 0 : (int)(t * Fps + Seed) % Frames.Length;
            sr.sprite = Frames[f];
        }
    }
}
