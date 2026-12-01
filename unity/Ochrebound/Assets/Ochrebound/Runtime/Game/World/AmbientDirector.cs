using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Pacing for the street's life (owner, 24 Nov 2026: "do not remove motion, but never overwhelm first-time players
    /// with everything moving equally at once ... the player's eye immediately locks onto Kai, Ishia and the playable
    /// path while discovering background life naturally").
    ///
    /// The artisans (FlipbookActor books: smith, carpenter, baker, printer, scribe, potter) no longer work in one
    /// unbroken loop each, all at once. Between passes they rest in the painting's own pose (every loop starts and ends
    /// on that drawing, so a rest is seamless), and this director decides who works next:
    ///  - a budget of performers at once inside the view: none in the first seconds of a visit (the children and the
    ///    path first), then one, then two; three once the children have stood still a moment, two while they move;
    ///  - while the children move, the artisans nearest them on screen wait their turn and the ones out at the edges
    ///    of the frame go first, so motion stays in the corner of the eye;
    ///  - never two starting together (a stagger), rests of a few seconds, the longest-resting artisan first;
    ///  - while a giant laughs no artisan starts: one big moment at a time.
    /// Reduced motion keeps one performer. Edit-mode stills are untouched: the books keep their clock schedule there.
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public sealed class AmbientDirector : MonoBehaviour
    {
        public static AmbientDirector Instance { get; private set; }

        [Tooltip("Seconds of a visit before any artisan performs: the children and the path first")] public float CalmOpening = 4f;
        [Tooltip("By now the full budget is open")] public float RampEnd = 24f;
        public int BudgetMoving = 2, BudgetStill = 3;
        [Tooltip("Seconds the children must stand before the street opens up to the still budget")] public float StillAfter = 1.2f;
        [Tooltip("Seconds between two artisans starting")] public float Stagger = 1.1f;
        [Tooltip("Rest between two passes of one artisan (s): no action may come round like a GIF loop (owner, 24 Nov 2026)")] public Vector2 Rest = new Vector2(12f, 40f);
        [Tooltip("While the children move, artisans closer than this to them on screen (fraction of the view's width) wait")] public float NearWait = 0.22f;

        readonly List<FlipbookActor> cast = new List<FlipbookActor>();
        Transform[] heroes; Vector3[] heroLast;
        float visitStart = -1f, lastStart = -99f, still; Camera cam;
        GiantActor[] giants;
        int seed = 1;

        public static AmbientDirector Ensure()
        {
            if (Instance != null || !Application.isPlaying) return Instance;
            var go = new GameObject("Ambient director (street pacing)");
            return Instance = go.AddComponent<AmbientDirector>();
        }

        public static void Register(FlipbookActor a) { if (Ensure() is AmbientDirector d && !d.cast.Contains(a)) d.cast.Add(a); }
        public static void Unregister(FlipbookActor a) { if (Instance != null) Instance.cast.Remove(a); }

        void Awake() { if (Instance != null && Instance != this) { Destroy(gameObject); return; } Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            cam = Camera.main;
            var hs = new List<Transform>();
            foreach (var pc in FindObjectsByType<PlatformerController>(FindObjectsInactive.Exclude))
                hs.Add(pc.Visual != null ? pc.Visual : pc.transform);
            heroes = hs.ToArray(); heroLast = new Vector3[heroes.Length];
            for (int i = 0; i < heroes.Length; i++) heroLast[i] = heroes[i].position;
            giants = FindObjectsByType<GiantActor>(FindObjectsInactive.Exclude);
            visitStart = LiveClock.Time;
            Ochrebound.Game.Performance.PerformanceGovernor.RefreshScene();
        }

        /// <summary>A rest for this artisan's next pause, seeded so it never repeats in step with another.</summary>
        public float RestFor(FlipbookActor a, int pass)
        {
            float h = Mathf.Repeat(Mathf.Sin((a.Seed * 12.9898f + pass * 78.233f + seed) * 0.5f) * 43758.5453f, 1f);
            return Mathf.Lerp(Rest.x, Rest.y, h);
        }

        int Budget(float now)
        {
            float since = now - visitStart;
            if (since < CalmOpening) return 0;
            int full = still >= StillAfter ? BudgetStill : BudgetMoving;
            if (SettingsService.Current != null && SettingsService.Current.ReducedMotion) full = 1;
            if (since < RampEnd) full = Mathf.Min(full, since < (CalmOpening + RampEnd) * 0.5f ? 1 : 2);
            return full;
        }

        bool InView(Vector3 p, out float sx)
        {
            sx = 0.5f;
            if (cam == null) return true;
            var v = cam.WorldToViewportPoint(p);
            sx = v.x;
            return v.x > -0.08f && v.x < 1.08f && v.y > -0.1f && v.y < 1.1f;
        }

        void Update()
        {
            if (cam == null) cam = Camera.main;
            float now = LiveClock.Time, dt = Time.deltaTime;
            // are the children moving?
            bool moving = false;
            if (heroes != null)
                for (int i = 0; i < heroes.Length; i++)
                {
                    if (heroes[i] == null) continue;
                    var p = heroes[i].position;
                    if ((p - heroLast[i]).sqrMagnitude > (0.4f * dt) * (0.4f * dt)) moving = true;
                    heroLast[i] = p;
                }
            still = moving ? 0f : still + dt;

            // one big moment at a time: a laughing giant holds the street
            if (giants != null)
                foreach (var g in giants)
                    if (g != null && g.isActiveAndEnabled && g.State == GiantActor.Phase.Laugh) return;

            int busy = 0;
            foreach (var a in cast) if (a != null && a.Performing && InView(a.transform.position, out _)) busy++;
            if (busy >= Budget(now) || now - lastStart < Stagger) return;

            // the next performer: in view, rested enough, longest-resting first; while the children move, the edges of
            // the frame before the artisans right beside them
            float heroX = 0.5f;
            if (heroes != null && heroes.Length > 0 && heroes[0] != null && cam != null) heroX = cam.WorldToViewportPoint(heroes[0].position).x;
            FlipbookActor pick = null; float best = float.MinValue;
            foreach (var a in cast)
            {
                if (a == null || a.Performing || now < a.RestUntil || !InView(a.transform.position, out float sx)) continue;
                float near = Mathf.Abs(sx - heroX);
                if (!(still >= StillAfter) && near < NearWait) continue;
                float score = (now - a.RestUntil) + (still >= StillAfter ? 0f : 4f * near);
                if (score > best) { best = score; pick = a; }
            }
            if (pick != null) { pick.Perform(now); lastStart = now; }
        }
    }
}
