using Ochrebound.Core.Settings;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Night of the Basin, round 2 (5 Dec 2026, owner: "go all out with your creative freedom"): the small lives of the
    /// night street, nothing a player is told about.
    /// Cats: in the darkest nooks of the street (under a bench, a table, a stall's back), a pair of eyes catches the
    /// light, the way a cat's do in the dark. A cat comes, watches the children, blinks, turns its head (the eyes close
    /// together, or vanish as it looks away), and slips off when the children come near; never more than a few at once,
    /// each nook in its own time.
    /// Wardens: the night watch's lanterns walk the far aqueduct (canon: "the night the wardens locked the lower gate"),
    /// a step's sway in each lantern, pausing to look out, turning back at the end of their round.
    /// Night only (they come in once the night is well in), never on the High Parapet; Reduced Motion keeps them still
    /// (a cat watches without blinking, a warden stands at his post). Allocation-free per frame.
    /// </summary>
    public sealed class NightCreatures : MonoBehaviour
    {
        [Header("Cats: eyes in the dark (two renderers per nook, children of Plane L4)")]
        public SpriteRenderer[] CatEyes;
        [Tooltip("The point between each cat's eyes, local to the eyes' parent")]
        public Vector3[] CatNook;
        public float EyeSpacing = 0.055f, EyeAlpha = 0.9f;
        [Tooltip("A cat slips away when either child comes this close (m)")]
        public float NearChildren = 2.4f;
        public int MostAtOnce = 3;

        [Header("Wardens: lanterns walking the far aqueduct (children of its plane)")]
        public SpriteRenderer[] Wardens;
        [Tooltip("Each warden's round on the deck, plane-local: x from, x to, and the lantern's height at each end (the deck " +
                 "is seen in perspective: highest mid-span)")]
        public Vector4[] WardenRound;
        public float WardenSpeed = 0.2f, WardenAlpha = 0.85f;

        [Header("Fireflies in the greenery (children of Plane L4): the real flash, not a twinkle")]
        public SpriteRenderer[] Flies;
        [Tooltip("Where each firefly keeps to (local to its parent): the tree by the Door, the vines on the long walls")]
        public Vector3[] FlyHome;
        public float FlyAlpha = 0.9f;

        public static NightCreatures Instance { get; private set; }
        /// <summary>QA: cats whose eyes show now; wardens walking now.</summary>
        public int CatsShowing { get; private set; }
        public int WardensWalking { get; private set; }

        enum Cat : byte { Away, Coming, Watching, Leaving }
        Cat[] state; float[] t, until, blinkAt, lookAt, look, lookTo, fade;
        float[] wx, wDir, wPauseUntil, wStep;
        Transform[] children = new Transform[2];
        uint rng = 0x9E3779B9u;
        float Rand() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        void Start()
        {
            int n = CatNook != null ? CatNook.Length : 0;
            state = new Cat[n]; t = new float[n]; until = new float[n]; blinkAt = new float[n]; lookAt = new float[n];
            look = new float[n]; lookTo = new float[n]; fade = new float[n];
            for (int i = 0; i < n; i++) { until[i] = 4f + 30f * Rand(); look[i] = lookTo[i] = 1f; }
            int m = Wardens != null ? Wardens.Length : 0;
            wx = new float[m]; wDir = new float[m]; wPauseUntil = new float[m]; wStep = new float[m];
            for (int i = 0; i < m; i++)
            {
                var r = WardenRound != null && i < WardenRound.Length ? WardenRound[i] : Vector4.zero;
                wx[i] = Mathf.Lerp(r.x, r.y, 0.25f + 0.5f * Rand()); wDir[i] = Rand() < 0.5f ? -1f : 1f; wStep[i] = Rand() * 6f;
            }
            AllOff();
        }

        static void Alpha(SpriteRenderer sr, float a)
        {
            if (sr == null) return;
            var c = sr.color; if (Mathf.Abs(c.a - a) < 0.002f) return; c.a = a; sr.color = c;
            bool on = a > 0.002f; if (sr.enabled != on) sr.enabled = on;
        }

        bool allOff;
        void AllOff()
        {
            if (allOff) return;
            if (CatEyes != null) foreach (var e in CatEyes) Alpha(e, 0f);
            if (Flies != null) foreach (var f in Flies) Alpha(f, 0f);
            if (Wardens != null) foreach (var w in Wardens) Alpha(w, 0f);
            CatsShowing = 0; WardensWalking = 0; allOff = true;
        }

        bool FindChildren()
        {
            if (children[0] != null && children[1] != null) return true;
            var st = StitchStep.Instance;
            if (st == null || st.Ishia == null || st.Kai == null) return false;
            children[0] = st.Ishia.transform; children[1] = st.Kai.transform;
            return true;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            float w = SceneLighting.Night;
            bool parapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            float now = LiveClock.Time, dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (w < 0.6f || parapet || !FindChildren())
            {
                AllOff();
                if (state != null) for (int i = 0; i < state.Length; i++) if (state[i] != Cat.Away) { state[i] = Cat.Away; until[i] = now + 3f + 12f * Rand(); fade[i] = 0f; }
                return;
            }
            allOff = false;
            float come = Mathf.Clamp01((w - 0.6f) / 0.4f);
            bool calm = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            Cats(now, dt, come, calm);
            Watch(now, dt, come, calm);
            Fireflies(now, come, calm);
        }

        void Cats(float now, float dt, float come, bool calm)
        {
            if (CatEyes == null || CatNook == null) return;
            // a cat comes only where the player can see it (a nook in view), and one the view has left behind is gone
            var cam = Camera.main;
            float camX = cam != null ? cam.transform.position.x : children[0].position.x;
            float halfW = cam != null ? cam.orthographicSize * cam.aspect : 7f;
            int showing = 0;
            for (int i = 0; i < state.Length; i++) if (state[i] != Cat.Away) showing++;
            for (int i = 0; i < state.Length; i++)
            {
                var l = CatEyes.Length > i * 2 + 1 ? CatEyes[i * 2] : null; var r = CatEyes.Length > i * 2 + 1 ? CatEyes[i * 2 + 1] : null;
                if (l == null || r == null) continue;
                var parent = l.transform.parent;
                Vector3 nookW = parent != null ? parent.TransformPoint(CatNook[i]) : CatNook[i];
                float near = Mathf.Min(Mathf.Abs(children[0].position.x - nookW.x), Mathf.Abs(children[1].position.x - nookW.x));
                bool close = near < NearChildren;
                float off = Mathf.Abs(nookW.x - camX) - halfW;          // > 0: the nook is outside the view
                if (state[i] != Cat.Away && off > 3f) { state[i] = Cat.Away; until[i] = now + 6f + 20f * Rand(); fade[i] = 0f; showing--; }
                switch (state[i])
                {
                    case Cat.Away:
                        if (now >= until[i] && showing < MostAtOnce && near > NearChildren + 1.5f && off < -0.4f)
                        { state[i] = Cat.Coming; t[i] = 0f; until[i] = now + 22f + 38f * Rand(); blinkAt[i] = now + 1.5f + 3f * Rand(); lookAt[i] = now + 2f + 4f * Rand(); showing++; }
                        break;
                    case Cat.Coming:
                        t[i] += dt / 0.9f; fade[i] = Mathf.Clamp01(t[i]);
                        if (close) { state[i] = Cat.Leaving; t[i] = 0f; }
                        else if (t[i] >= 1f) state[i] = Cat.Watching;
                        break;
                    case Cat.Watching:
                        fade[i] = 1f;
                        if (close || now >= until[i]) { state[i] = Cat.Leaving; t[i] = 0f; }
                        break;
                    case Cat.Leaving:
                        // it goes quickly when the children come, slowly when it simply has somewhere else to be
                        t[i] += dt / (close ? 0.22f : 0.9f); fade[i] = Mathf.Min(fade[i], 1f - Mathf.Clamp01(t[i]));
                        if (fade[i] <= 0f) { state[i] = Cat.Away; until[i] = now + 25f + 45f * Rand(); showing--; }
                        break;
                }
                if (state[i] == Cat.Away) { Alpha(l, 0f); Alpha(r, 0f); continue; }
                // the head turns now and then: the eyes close together (seen from the side) or vanish (it looks away)
                float open = 1f;
                if (!calm)
                {
                    if (now >= lookAt[i]) { float u = Rand(); lookTo[i] = u < 0.18f ? 0f : 0.55f + 0.45f * Rand(); lookAt[i] = now + (lookTo[i] == 0f ? 1.2f + 2f * Rand() : 2.5f + 5f * Rand()); }
                    look[i] = Mathf.MoveTowards(look[i], lookTo[i], dt * 3.5f);
                    if (now >= blinkAt[i]) { if (now >= blinkAt[i] + 0.13f) blinkAt[i] = now + 2.5f + 4f * Rand(); else open = 0f; }
                }
                else look[i] = 1f;
                float sep = EyeSpacing * Mathf.Max(0.35f, look[i]);
                // the gaze: the eyes drift a few millimetres toward the nearer child
                float toward = Mathf.Clamp((children[0].position.x - nookW.x) * 0.004f, -0.012f, 0.012f);
                var c = CatNook[i];
                l.transform.localPosition = new Vector3(c.x - sep * 0.5f + toward, c.y, c.z);
                r.transform.localPosition = new Vector3(c.x + sep * 0.5f + toward, c.y, c.z);
                float a = EyeAlpha * come * fade[i] * open * Mathf.Clamp01(look[i] * 4f);
                Alpha(l, a); Alpha(r, a);
            }
            CatsShowing = showing;
        }

        /// <summary>Fireflies (round 3): each keeps to its patch of greenery on a slow wandering flight and flashes the way the
        /// common eastern firefly does, about half a second of light every five to seven seconds, climbing as it glows (the
        /// "J"), dark between. Under Reduced Motion they hold still with a faint steady glow.</summary>
        void Fireflies(float now, float come, bool calm)
        {
            if (Flies == null || FlyHome == null) return;
            for (int i = 0; i < Flies.Length && i < FlyHome.Length; i++)
            {
                var f = Flies[i]; if (f == null) continue;
                var h = FlyHome[i];
                if (calm) { f.transform.localPosition = h; Alpha(f, FlyAlpha * come * 0.3f); continue; }
                float ph = i * 1.37f, per = 5.2f + (i % 4) * 0.55f;
                float t = now * 0.23f + ph;
                var p = h + new Vector3(0.35f * Mathf.Sin(t * 1.1f) + 0.12f * Mathf.Sin(t * 2.7f + 1.3f), 0.22f * Mathf.Sin(t * 0.9f + 0.7f) + 0.06f * Mathf.Sin(t * 3.1f), 0f);
                float u = Mathf.Repeat(now + ph * 3.1f, per);
                float g = u < 0.55f ? Mathf.Sin(u / 0.55f * Mathf.PI) : 0f;
                if (u < 0.55f) p.y += 0.06f * (u / 0.55f);
                f.transform.localPosition = p;
                Alpha(f, FlyAlpha * come * (0.05f + 0.95f * g * g));
            }
        }

        void Watch(float now, float dt, float come, bool calm)
        {
            if (Wardens == null || WardenRound == null) return;
            int walking = 0;
            for (int i = 0; i < Wardens.Length && i < WardenRound.Length; i++)
            {
                var g = Wardens[i]; if (g == null) continue;
                var round = WardenRound[i];
                bool moving = false;
                if (!calm && now >= wPauseUntil[i])
                {
                    wx[i] += wDir[i] * WardenSpeed * dt; moving = true;
                    if (wx[i] <= Mathf.Min(round.x, round.y) || wx[i] >= Mathf.Max(round.x, round.y))
                    {   // the end of the round: he stops, looks out, and turns back
                        wx[i] = Mathf.Clamp(wx[i], Mathf.Min(round.x, round.y), Mathf.Max(round.x, round.y));
                        wDir[i] = -wDir[i]; wPauseUntil[i] = now + 4f + 5f * Rand();
                    }
                    else if (Rand() < dt * 0.05f) wPauseUntil[i] = now + 2.5f + 4f * Rand();   // a pause to look over the edge
                }
                if (moving) { wStep[i] += dt * 1.7f * Mathf.PI * 2f; walking++; }
                // a lantern carried by a walking man rises and falls a little with each step and swings a touch
                float bob = moving ? 0.010f * Mathf.Abs(Mathf.Sin(wStep[i] * 0.5f)) : 0f;
                float sway = moving ? 0.006f * Mathf.Sin(wStep[i] * 0.5f) : 0f;
                float along = Mathf.Abs(round.y - round.x) > 1e-3f ? (wx[i] - round.x) / (round.y - round.x) : 0f;
                g.transform.localPosition = new Vector3(wx[i] + sway, Mathf.Lerp(round.z, round.w, along) + bob, g.transform.localPosition.z);
                float flick = calm ? 1f : 0.9f + 0.1f * Mathf.Sin(now * 5.3f + i * 2.1f);
                Alpha(g, WardenAlpha * come * flick);
            }
            WardensWalking = walking;
        }
    }
}
