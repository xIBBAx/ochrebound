using System.Collections.Generic;
using Ochrebound.Game.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// When a Giant or a Titan acts heavily (a laugh, a roar), the town feels it (owner, 28 Nov 2026), in three beats:
    ///   1. Anticipation (the first 0.35 s): nature senses it before people do. The pigeons lift, the indigo vat's surface
    ///      rings outward, the well's bucket starts to swing on its rope and slops a few beads, the hanging cloths twitch
    ///      in a first breath of moving air.
    ///   2. The pressure front: a damped, low tremor runs through the human-scale town ONLY (the street plane and its props,
    ///      the near foreground, the mid-town a little less, the children's drawings with the paving under them); the camera,
    ///      the sky, the far planes, the ridges, the King, the Queen, Orom-Bael and Ashkar-Dun never move by a pixel. Ochre
    ///      dust and mortar sift off the eave lips in view (measured on the painting), dry fig leaves shake loose, and the air itself rolls outward
    ///      from where the Giant acts (GlobalWindField.Shockwave), so the dye-cloths, vines, banners and grass whip away from
    ///      him. On Balanced and High a faint ring of compressed air passes over the town (softer under Reduced Motion,
    ///      never on Eco or Laptop Cool). Kai and Ishia brace and look up (SiblingDirector's reaction drawings), never
    ///      taking the player's controls.
    ///   3. Aftermath (1.5-2.5 s): the dust hangs in the light, the leaves settle, the birds come back while no one watches.
    /// Everything runs on world time (LiveClock): a pause holds the tremor, the ring, the dust and the air exactly where
    /// they are, and play carries on from that instant. The two tremor frequencies are incommensurate (7.3 / 5.9 Hz) and the
    /// dust points golden-ratio staggered, so no two fronts look alike. Reduced Motion: no tremor; the ring is softer.
    /// </summary>
    [DefaultExecutionOrder(2000)]
    public sealed class SeismicEmpowerment : MonoBehaviour
    {
        public static SeismicEmpowerment Instance { get; private set; }
        public const float Anticipation = 0.35f, TremorSeconds = 1.3f, TremorMetres = 0.02f;
        public const float F1 = 7.3f, F2 = 5.9f, Decay = 3.1f, RingSeconds = 0.9f;
        /// <summary>How much of the tremor each human-scale plane carries: the farther, the less it moves on screen.</summary>
        public const float StreetWeight = 1f, NearWeight = 1f, MidTownWeight = 0.55f;

        /// <summary>The ground tremor at this frame (world metres; zero between fronts). ParallaxLayer adds it to the planes
        /// marked human-scale, PlatformerController to the street children's drawings. Nothing else reads it.</summary>
        public static Vector2 Tremor { get; private set; }
        /// <summary>Fired on Beat 2 when the pressure front rolls through the street (world x of the Giant).</summary>
        public static event System.Action<float> TremorRolled;
        /// <summary>QA: the planes the tremor moves (the Giants' planes are never listed).</summary>
        public static IReadOnlyList<ParallaxLayer> Shaken => Instance != null ? Instance.planes : (IReadOnlyList<ParallaxLayer>)System.Array.Empty<ParallaxLayer>();
        /// <summary>QA: fronts felt since the scene began, and the world time the last one began.</summary>
        public static int Fronts { get; private set; }
        public static float LastFrontAt => Instance != null ? Instance.t0 : -999f;

        readonly List<ParallaxLayer> planes = new List<ParallaxLayer>();
        readonly List<PigeonFlock> flocks = new List<PigeonFlock>();
        readonly List<KilnSwifts> swifts = new List<KilnSwifts>();
        readonly List<CommaCat> cats = new List<CommaCat>();
        readonly List<Vector2> inView = new List<Vector2>();
        // street-bound sprites placed at the scene root (not under a plane): the tremor is applied to them last, tracking
        // what it added so it never accumulates and never fights the script that places them
        readonly List<(Transform t, Vector3 expected, Vector2 added)> riders = new List<(Transform, Vector3, Vector2)>();
        static readonly string[] RiderNames = { "Potter's wheel glint", "Forge glow", "Oven glow", "The Door's breath of light", "High Parapet perch" };
        GroundFX fx; SpriteRenderer bucket, ring; readonly SpriteRenderer[] ripples = new SpriteRenderer[2];
        float t0 = -999f, strength, originX; int push; bool impacted, spilled;
        uint seed = 7919u;
        float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
        // the street's eave lips (tools/art/eave_points.py, measured on the L4 plates 28 Nov 2026: the underside of the tile
        // runs that cap a building's silhouette): the only places dust and mortar sift from, never the open air
        static readonly Vector2[] Eaves =
        {
            new Vector2(5.30f, 3.63f), new Vector2(20.82f, 6.48f), new Vector2(21.41f, 6.21f), new Vector2(22.09f, 6.06f), new Vector2(22.69f, 6.05f), new Vector2(23.78f, 5.26f),
            new Vector2(24.42f, 4.90f), new Vector2(26.43f, 4.88f), new Vector2(27.06f, 5.30f), new Vector2(27.98f, 6.39f), new Vector2(29.83f, 6.13f), new Vector2(30.65f, 6.10f),
            new Vector2(31.29f, 5.69f), new Vector2(31.89f, 5.16f), new Vector2(32.75f, 3.73f), new Vector2(33.48f, 4.79f), new Vector2(34.44f, 4.17f), new Vector2(37.04f, 5.25f),
            new Vector2(37.77f, 5.89f), new Vector2(38.36f, 5.90f), new Vector2(38.95f, 6.04f), new Vector2(39.55f, 6.10f), new Vector2(40.19f, 6.24f), new Vector2(47.93f, 6.31f),
            new Vector2(48.94f, 4.62f), new Vector2(49.89f, 4.85f), new Vector2(52.22f, 4.76f), new Vector2(53.08f, 4.80f), new Vector2(57.33f, 5.88f), new Vector2(58.06f, 6.04f),
            new Vector2(59.47f, 6.46f), new Vector2(60.11f, 6.43f)
        };
        // where dry leaves hang (world metres, measured on the painted planes): the fig over the Door, the bakery's tree
        static readonly Rect[] Canopies = { new Rect(10.4f, 5.3f, 4.6f, 2.0f), new Rect(42.4f, 5.1f, 3.9f, 1.9f) };
        // the indigo vat beside the dye rack: its open dark surface (measured on a 1080p still at camera x 35.3, 28 Nov
        // 2026: plate px 1743-1853 x 695-700 -> world x 40.82-41.60, y 2.70); the only liquid the side view shows
        static readonly Vector2 VatCentre = new Vector2(41.21f, 2.70f);
        const float VatWidth = 0.70f, VatDepth = 0.034f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Fronts = 0; Tremor = Vector2.zero; TremorRolled = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null) return;
            var go = new GameObject("Seismic empowerment");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<SeismicEmpowerment>();
        }

        void Awake() { Instance = this; }
        void OnEnable() { GiantDirector.LaughBegan += OnLaugh; }
        void OnDisable() { GiantDirector.LaughBegan -= OnLaugh; Settle(); }
        void OnDestroy() { if (Instance == this) Instance = null; Tremor = Vector2.zero; }

        /// <summary>Whatever was not awake yet when the street began (on the web the engine starts behind the opening film:
        /// measured live 8 Dec 2026, 0 of the 3 pigeon flocks and 3 of the 4 riders were found at Start, so the laugh never
        /// lifted the pigeons there), looked up again when a giant acts. Rare, so the search costs nothing that matters.</summary>
        void Rebind()
        {
            if (flocks.Count == 0) { flocks.AddRange(FindObjectsByType<PigeonFlock>()); if (flocks.Count > 0) Debug.Log($"[Ochrebound] seismic: {flocks.Count} pigeon flocks awake now, they lift with the laugh"); }
            if (swifts.Count == 0) swifts.AddRange(FindObjectsByType<KilnSwifts>());
            foreach (var c in FindObjectsByType<CommaCat>()) if (!cats.Contains(c)) cats.Add(c);
            if (riders.Count >= RiderNames.Length) return;
            foreach (var n in RiderNames)
            {
                bool have = false;
                for (int i = 0; i < riders.Count && !have; i++) have = riders[i].t != null && riders[i].t.name == n;
                if (have) continue;
                var go = GameObject.Find(n);
                if (go != null && go.transform.parent == null) riders.Add((go.transform, go.transform.position, Vector2.zero));
            }
        }

        void Start()
        {
            foreach (var pl in FindObjectsByType<ParallaxLayer>())
            {
                float w = pl.name == "Plane L4" ? StreetWeight : pl.name == "Plane L5" ? NearWeight : pl.name == "Plane L3" ? MidTownWeight : 0f;
                if (w <= 0f) continue;
                if (pl.GetComponentInChildren<Collider2D>(true) != null) { Debug.LogWarning($"[Ochrebound] seismic: {pl.name} carries colliders, it stays still"); continue; }
                if (pl.GetComponentInChildren<GiantActor>(true) != null) { Debug.LogWarning($"[Ochrebound] seismic: {pl.name} carries a Giant, it stays still"); continue; }
                pl.TremorWeight = w;
                planes.Add(pl);
            }
            foreach (var n in RiderNames) { var go = GameObject.Find(n); if (go != null && go.transform.parent == null) riders.Add((go.transform, go.transform.position, Vector2.zero)); }
            flocks.AddRange(FindObjectsByType<PigeonFlock>());
            swifts.AddRange(FindObjectsByType<KilnSwifts>());
            cats.AddRange(FindObjectsByType<CommaCat>());
            fx = FindAnyObjectByType<GroundFX>();
            var b = GameObject.Find("Plate bucket (panel 3)"); if (b != null) bucket = b.GetComponent<SpriteRenderer>();
            ring = BuildRing();
            BuildRipples();
            Debug.Log($"[Ochrebound] seismic: {planes.Count} human-scale planes, {riders.Count} riders, {flocks.Count} flocks, ground fx {(fx != null)}, bucket {(bucket != null)}, vat ripples {(ripples[0] != null)}");
        }

        static Sprite RingSprite(int w, int h, float r0, float width, float inner, string name)
        {   // a soft elliptical ring (made once in code: no material instancing, no render target)
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Exp(-Mathf.Pow((r - r0) / width, 2f)) * 0.9f + Mathf.Exp(-Mathf.Pow((r - r0 + width * 1.2f) / (width * 0.7f), 2f)) * inner;
                    // the ink colours' warm vellum, never pure white: blended at a few per cent it can only move a pixel
                    // towards 247/240/226, so nothing brighter than that is ever lifted and nothing reaches the clip band
                    px[y * w + x] = new Color32(247, 240, 226, (byte)(255 * Mathf.Clamp01(a)));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w / 2f);   // 2 x 2 units at scale 1
        }

        SpriteRenderer BuildRing()
        {
            var go = new GameObject("Air ring"); go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = RingSprite(256, 256, 0.86f, 0.07f, 0.35f, "Air ring");
            sr.sortingOrder = -62;                                               // over the far town, under the near planes
            sr.enabled = false;
            return sr;
        }

        void BuildRipples()
        {
            var street = planes.Find(p => p.name == "Plane L4");
            if (street == null) { Debug.LogWarning("[Ochrebound] seismic: no street plane, no vat ripples"); return; }
            // the painted plate under the vat: the ripple draws just over it (and under every prop standing in front)
            int order = int.MinValue;
            foreach (var r in street.GetComponentsInChildren<SpriteRenderer>(true))
                if (r.sprite != null && r.bounds.size.x > 4f && r.bounds.Contains(new Vector3(VatCentre.x, VatCentre.y, r.bounds.center.z)))
                    order = Mathf.Max(order, r.sortingOrder);
            if (order == int.MinValue) { Debug.LogWarning("[Ochrebound] seismic: no painted plate under the indigo vat, no ripples"); return; }
            var sp = RingSprite(192, 24, 0.82f, 0.10f, 0.25f, "Vat ripple");
            for (int i = 0; i < ripples.Length; i++)
            {
                var go = new GameObject($"Indigo vat ripple {i}"); go.transform.SetParent(street.transform, true);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order + 1; sr.enabled = false;
                ripples[i] = sr;
            }
        }

        void OnLaugh(GiantActor g, Transform target) => Feel(g);

        /// <summary>The town feels this Giant act (the laugh handler; PlayMode tests and live proofs call it directly).</summary>
        public void Feel(GiantActor g)
        {
            if (g == null) return;
            var cam = Camera.main; if (cam == null) return;
            var r = g.GetComponent<SpriteRenderer>();
            float gx = r != null ? r.bounds.center.x : g.transform.position.x;
            float camX = cam.transform.position.x, halfW = cam.orthographicSize * cam.aspect;
            // nearer the frame, the stronger; a Titan is far but huge
            float near = Mathf.Clamp01(1f - Mathf.Max(0f, Mathf.Abs(gx - camX) - halfW) / (halfW * 2.5f));
            strength = Mathf.Clamp01((g.Titan ? 0.8f : 0.65f) * Mathf.Lerp(0.45f, 1f, near));
            originX = gx; push = gx < camX ? 1 : -1;
            t0 = LiveClock.Time; impacted = false; spilled = false; Fronts++;
            Rebind();
            // beat 1: the birds and kiln-swifts first, Comma hears it, the water and cloths twitch a moment before the town
            foreach (var f in flocks) if (f != null) f.Startle();
            foreach (var sw in swifts) if (sw != null) sw.Startle();
            foreach (var cc in cats) if (cc != null) cc.Startle();
            FieldLedger.Witness("laugh");
            GlobalWindField.Shockwave(originX, t0, strength * 0.25f);          // the first breath: small
            Debug.Log($"[Ochrebound] seismic: {g.DisplayName} acts at x {gx:0.0}, strength {strength:0.00}");
        }

        void Update()
        {
            float t = LiveClock.Time, age = t - t0;
            if (age < 0f || age > 4f) { if (Tremor != Vector2.zero || (ring != null && ring.enabled)) Settle(); return; }
            bool still = SettingsService.Current.ReducedMotion;
            float share = Ochrebound.Core.Settings.GameSettings.ShakeShare(SettingsService.Current.Shake);   // Options: Shake
            if (!spilled && age >= 0.12f) Spill();
            if (!impacted && age >= Anticipation) Impact(t);
            // beat 2: the tremor (the human-scale planes and the children's drawings read it this frame)
            float ta = age - Anticipation;
            Vector2 off = Vector2.zero;
            if (!still && share > 0f && ta >= 0f && ta < TremorSeconds)
            {
                float env = Mathf.Exp(-ta * Decay) * Mathf.Clamp01(ta / 0.05f);
                off = new Vector2(Mathf.Sin(2f * Mathf.PI * F1 * ta + 0.7f), 0.6f * Mathf.Sin(2f * Mathf.PI * F2 * ta + 2.3f)) * (TremorMetres * strength * env * share);
            }
            Tremor = off;
            Ripples(age);
            // the ring of compressed air (Balanced / High only; softer under Reduced Motion)
            if (ring != null)
            {
                var cam = Camera.main;
                bool show = cam != null && ta >= 0f && ta < RingSeconds && Performance.PerformanceGovernor.ActiveTier >= Core.Performance.QualityTier.Balanced;
                ring.enabled = show;
                if (show)
                {
                    float u = ta / RingSeconds, scale = Mathf.Lerp(1.5f, 11f, 1f - (1f - u) * (1f - u));
                    ring.transform.position = new Vector3(Mathf.Clamp(originX, cam.transform.position.x - 9f, cam.transform.position.x + 9f), 4.6f, 0f);
                    ring.transform.localScale = new Vector3(scale, scale * 0.55f, 1f);
                    ring.color = new Color(1f, 1f, 1f, (still ? 0.03f : 0.06f) * strength * Mathf.Sin(u * Mathf.PI));
                }
            }
        }

        void LateUpdate()
        {   // the street's root-level sprites ride the tremor too (after the scripts that place them)
            for (int i = 0; i < riders.Count; i++)
            {
                var (tr, expected, added) = riders[i];
                if (tr == null) continue;
                var p = tr.position;
                // untouched since last frame: take our own offset back out; rewritten by its script: that is the new base
                var basePos = (p - expected).sqrMagnitude < 1e-12f ? p - (Vector3)added : p;
                var now = basePos + (Vector3)Tremor;
                // only a real change is written: a position set every frame dirties the whole hierarchy (the High Parapet
                // perch carries the terrace's painting and foliage) even when nothing moved (Stage B frame-cost audit)
                if ((now - p).sqrMagnitude >= 1e-12f) tr.position = now;
                riders[i] = (tr, now, Tremor);
            }
        }

        void Spill()
        {
            spilled = true;
            if (fx == null || bucket == null) return;
            var bb = bucket.bounds;
            // over the lip on the side the air pushes it, just outside the bucket's body (the beads draw behind the bucket
            // and the well's rim, as they are: spawned inside its outline they were hidden by it)
            fx.Spill(new Vector2(bb.center.x, bb.min.y + bb.size.y * 0.42f), bb.size.x * 0.5f + 0.012f, strength, push);
        }

        void Ripples(float age)
        {   // two rings spreading over the vat's surface from 0.05 s, the second 0.22 s behind, each ~1.1 s
            for (int i = 0; i < ripples.Length; i++)
            {
                var sr = ripples[i]; if (sr == null) continue;
                float u = (age - 0.05f - i * 0.22f) / 1.1f;
                bool on = u > 0f && u < 1f;
                sr.enabled = on;
                if (!on) continue;
                float e = 1f - (1f - u) * (1f - u);
                float w = Mathf.Lerp(0.08f, VatWidth, e);
                sr.transform.position = new Vector3(VatCentre.x + Tremor.x, VatCentre.y + Tremor.y, 0f);
                var size = sr.sprite.bounds.size;                                 // the ripple's sprite: 2 x 0.25 units
                sr.transform.localScale = new Vector3(w / size.x, Mathf.Lerp(0.3f, 1f, e) * VatDepth / size.y, 1f);
                sr.color = new Color(1f, 1f, 1f, 0.34f * Mathf.Lerp(0.5f, 1f, strength) * Mathf.Sin(u * Mathf.PI) * (i == 0 ? 1f : 0.7f));
            }
        }

        void Impact(float t)
        {
            impacted = true;
            GlobalWindField.Shockwave(originX, t, strength);                     // the front itself rolls outward
            TremorRolled?.Invoke(originX);
            Audio.WorldSoundscape.Quake(strength, new Vector3(originX, 3f, 26f));
            var cam = Camera.main;
            if (fx == null || cam == null) return;
            float camX = cam.transform.position.x, halfW = cam.orthographicSize * cam.aspect;
            // dust and mortar off the eave lips in view (each lip at most once per front; a few metres of tiles, a few sifts),
            // the strongest fronts shaking the most lips, picked golden-ratio staggered so no two fronts sift the same set
            inView.Clear();
            foreach (var e in Eaves) if (e.x > camX - halfW + 0.2f && e.x < camX + halfW - 0.2f) inView.Add(e);
            int n = Mathf.Min(inView.Count, Mathf.RoundToInt(Mathf.Lerp(4f, 9f, strength)));
            float start = R();
            for (int i = 0, picked = 0; picked < n && i < inView.Count * 3; i++)
            {
                int k = Mathf.FloorToInt(Mathf.Repeat(start + i * 0.6180339f, 1f) * inView.Count);
                var e = inView[k]; if (e.x > 1e5f) continue;                  // already sifted this front
                fx.Sift(e + new Vector2((R() - 0.5f) * 0.3f, -0.02f), strength);
                inView[k] = new Vector2(1e6f, 0f); picked++;
            }
            // dry leaves from any canopy in view
            foreach (var c in Canopies)
            {
                if (c.xMax < camX - halfW || c.xMin > camX + halfW) continue;
                int leaves = Mathf.RoundToInt(Mathf.Lerp(2f, 6f, strength));
                for (int i = 0; i < leaves; i++)
                    fx.LeafFall(new Vector2(c.xMin + c.width * Mathf.Repeat(0.17f + i * 0.6180339f, 1f), c.yMin + c.height * R()), strength, push);
            }
        }

        void Settle()
        {
            Tremor = Vector2.zero;
            if (ring != null) ring.enabled = false;
            foreach (var r in ripples) if (r != null) r.enabled = false;
        }
    }
}
