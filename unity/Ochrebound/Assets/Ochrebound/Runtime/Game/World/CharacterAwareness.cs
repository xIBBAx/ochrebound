using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Where a child's head goes while they stroll (owner, 26 Nov 2026: "both actively look around at workshops,
    /// chimneys, airships and arches"). Every few seconds, as a place of interest comes up beside or just ahead, the head
    /// turns toward it for a second or two (the walk's gaze banks: "look" into the scene for the workshops, the Door and
    /// the aqueduct; "up" for the sky, the chimneys' smoke and the ships), then back to the road. Each place is glanced
    /// at once in a while, never stared at; Ishia looks about more often than her brother, who reads the high aqueduct
    /// now and then for no reason anyone else would see. A laugh from the giants overrides it (SiblingDirector).
    /// </summary>
    public sealed class CharacterAwareness : MonoBehaviour
    {
        public CharacterAnimationDriver Driver;
        public PlatformerController Body;
        [Tooltip("Places worth a glance")] public Transform[] Points;
        [Tooltip("Per point: 0 = into the scene (workshops, Door, kiln arch), 1 = up (sky, smoke, ships)")] public int[] Kinds;
        [Tooltip("Seconds between glances")] public Vector2 Every = new Vector2(3.5f, 7f);
        [Tooltip("How long a glance holds")] public Vector2 Hold = new Vector2(1.0f, 2.0f);
        [Tooltip("With nothing near, the chance of a glance at the aqueduct anyway (Kai)")] public float IdleLookChance;
        [Tooltip("Ahead of the walker, the window a place must be in (m): from, to")] public Vector2 Window = new Vector2(-0.8f, 4.5f);
        public int Seed = 3;

        System.Random rng;
        float nextGlance, glanceUntil, forcedFrom, forcedUntil;
        string glance = "", forced = "";
        float[] lastSeen;

        void Start()
        {
            rng = new System.Random(Seed);
            lastSeen = new float[Points != null ? Points.Length : 0];
            for (int i = 0; i < lastSeen.Length; i++) lastSeen[i] = -999f;
            nextGlance = Time.time + U(1.5f, Every.y);
        }

        float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        /// <summary>Hold the head this way from one time until another (a giant's laugh, after a human beat: SiblingDirector).</summary>
        public void Force(string kind, float from, float until) { forced = kind ?? ""; forcedFrom = from; forcedUntil = until; }

        void Update()
        {
            if (Driver == null || Body == null) return;
            float now = Time.time;
            if (now < forcedUntil && now >= forcedFrom) { Driver.Gaze = forced; return; }
            bool walking = Driver.Mode == "walk";
            if (!walking) { Driver.Gaze = ""; glanceUntil = 0f; return; }
            if (now < glanceUntil) { Driver.Gaze = glance; return; }
            Driver.Gaze = "";
            if (now < nextGlance) return;
            nextGlance = now + U(Every.x, Every.y);
            int facing = Driver.VisualFacing;
            // measured as the camera sees it: a place on a far plane slides with its parallax, so its world x is not where
            // it stands beside the walker on screen
            var cam = Camera.main;
            float viewW = cam != null ? cam.orthographicSize * 2f * cam.aspect : 14f;
            float kidV = cam != null ? cam.WorldToViewportPoint(Body.Position).x : 0.5f;
            int best = -1; float bestD = float.MaxValue;
            if (Points != null)
                for (int i = 0; i < Points.Length; i++)
                {
                    var p = Points[i];
                    if (p == null || !p.gameObject.activeInHierarchy || now - lastSeen[i] < 20f) continue;
                    float pv = cam != null ? cam.WorldToViewportPoint(p.position).x : 0.5f;
                    if (pv < 0.04f || pv > 0.96f) continue;                  // on screen only
                    float ahead = (pv - kidV) * viewW * facing;
                    bool high = Kinds != null && i < Kinds.Length && Kinds[i] == 1;
                    if (!high && (ahead < Window.x || ahead > Window.y)) continue;          // a workshop: beside or just ahead
                    if (high && (ahead < -2f || ahead > 7f)) continue;                       // the sky: anywhere ahead-ish
                    float d = Mathf.Abs(ahead - 1.2f);                   // what is coming up beside, a little ahead
                    if (d < bestD) { bestD = d; best = i; }
                }
            if (best >= 0)
            {
                lastSeen[best] = now;
                glance = Kinds != null && best < Kinds.Length && Kinds[best] == 1 ? "up" : "look";
                glanceUntil = now + U(Hold.x, Hold.y);
            }
            else if (rng.NextDouble() < IdleLookChance)
            {
                glance = "look"; glanceUntil = now + U(Hold.x, Hold.y);
            }
        }
    }
}
