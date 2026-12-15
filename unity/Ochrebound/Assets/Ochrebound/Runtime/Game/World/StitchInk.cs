using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// What a stitch looks like (4 Dec 2026). The owner on the cells that came before: "a cheap PowerPoint transition";
    /// wanted: "a visceral, physical teleport that belongs inside Ochrebound's painted ochre/ink world ... stitching
    /// space". Noor's thimbles pull the children through the page as a needle pulls thread. The body is where the stitch
    /// put it on the press frame and its drawing is NEVER hidden; everything here happens around it:
    ///   The husk: where the child stood, the very drawing the player saw last frame (bound to its own sheet page), drained
    ///   to a lifeless ink-and-ochre shell. It slumps for a frame or two, then is yanked toward where the child landed: it leans
    ///   (its top leads), is drawn out along the stitch and squeezed into one line at its chest while its back is eaten
    ///   away, until nothing is left of it (~0.13 s). It never fades: it gets thinner and shorter until it is gone. A few
    ///   ink threads run out of it toward the landing and are pulled through after it.
    ///   The seam: a lightning-jagged ink filament edged in burnt gold, chest to chest (midpoint displacement, forked),
    ///   re-drawn every other frame (it crackles), snapping shut toward the child in ~0.1 s. On the press frame alone it
    ///   is a broad jagged slash of ink edged in vellum with dark ink spikes behind her: the one impact frame. While it is
    ///   open the print parts the picture along it (CinemaPrint: a tear in the air snapping shut).
    ///   The arrival: her drawing lands stretched along the stitch and settles through one squash (~0.1 s, scaled about
    ///   her feet: nothing is cut or reshaped), her scarf whips back the way she came (StitchStep), the dust of the ground
    ///   under her kicks back.
    ///   Kai: his own husk and threads at once; his seam (finer, no impact frame), his arrival and his dust a beat later.
    /// Pooled at boot (a press allocates nothing), capped (3 husks, 2 seams a child; the oldest gives way), an impact frame
    /// at most every PopEvery frames: a flood of presses is a chain of husks and seams, never a strobe, never a block.
    /// Scaled time throughout (Esc holds a stitch mid-air like everything else). Silent: no sound is added.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after every drawing, scarf and body has placed itself this frame
    public sealed class StitchInk : MonoBehaviour
    {
        /// <summary>The husk's life: from the press until it has been pulled away (~9 frames at 60 fps; gone by 85 % of it).</summary>
        public const float HuskLife = 0.15f;
        /// <summary>The seam's life: from its first frame until it has snapped shut against the child (~6 frames).</summary>
        public const float SeamLife = 0.1f;
        /// <summary>The arrival's stretch and squash (~6 frames).</summary>
        public const float ArriveLife = 0.1f;
        /// <summary>The tear in the air closes in this long.</summary>
        public const float WarpLife = 0.09f;
        /// <summary>Frames between two impact frames.</summary>
        public const int PopEvery = 4;
        public const int Husks = 3, Seams = 2;

        public PlatformerController Body;
        public SpriteRenderer Sprite;
        public CharacterAnimationDriver Driver;
        public FootDust Dust;
        /// <summary>Ishia leads: the impact frame and the tear in the air are hers; Kai's stitch echoes it.</summary>
        public bool Lead;
        /// <summary>The other child's stitch: the seams are drawn behind both of them.</summary>
        public StitchInk Partner;

        /// <summary>Anything of a stitch is still being drawn (a husk, a seam or the arrival).</summary>
        public bool Active { get; private set; }
        /// <summary>Stitches begun (tests, the trace).</summary>
        public int Begun { get; private set; }
        /// <summary>Frames an impact frame was drawn on (tests: one per stitch, never on consecutive frames).</summary>
        public int PopFrames { get; private set; }
        /// <summary>The impact frame is drawn this frame.</summary>
        public bool PopShown => pop != null && pop.Mr.enabled;
        /// <summary>Seams drawn this frame.</summary>
        public int SeamsShown { get { int n = 0; foreach (var s in seams) if (s != null && s.On) n++; return n; } }
        /// <summary>Husks drawn this frame.</summary>
        public int HusksShown { get { int n = 0; foreach (var h in husks) if (h != null && h.On) n++; return n; } }
        /// <summary>The arrival's scale on the drawing now (1,1 at rest).</summary>
        public Vector2 Stretch => Driver != null ? Driver.StitchStretch : Vector2.one;
        /// <summary>The tear in the air is open this frame (the print parts the picture along the newest seam).</summary>
        public bool WarpOpen => warpOn;

        /// <summary>Tests: for every husk drawn now, the sheet page it samples and the page of the drawing it was made of.</summary>
        public IEnumerable<(Texture bound, Texture built)> DrawnCopies()
        {
            foreach (var h in husks)
                if (h != null && h.On && h.Mr.enabled) yield return (h.Mpb.GetTexture(MainTexId), h.Built != null ? h.Built.texture : null);
        }

        // ------------------------------------------------------------------------------------------------ shared
        static Material huskMat, inkMat;
        static readonly int MainTexId = Shader.PropertyToID("_MainTex"),
            HuskU = Shader.PropertyToID("_HuskU"), HuskV = Shader.PropertyToID("_HuskV"), HuskRect = Shader.PropertyToID("_HuskRect"),
            HuskDir = Shader.PropertyToID("_HuskDir"), HuskC = Shader.PropertyToID("_HuskC"), HuskP = Shader.PropertyToID("_HuskP"),
            HuskInk = Shader.PropertyToID("_HuskInk"), HuskPaper = Shader.PropertyToID("_HuskPaper"),
            InkCore = Shader.PropertyToID("_InkCore"), InkRim = Shader.PropertyToID("_InkRim"), InkShape = Shader.PropertyToID("_InkShape"),
            RiftA = Shader.PropertyToID("_PrintRiftA"), RiftB = Shader.PropertyToID("_PrintRiftB");

        // Ochrebound's ink and paper (sRGB): the street's warm near-black ink, a lifeless ochre for the husk, the thimbles'
        // burnt gold, a dark umber for Kai's finer seam, and the page's vellum
        static readonly Color Ink = new Color(0.125f, 0.078f, 0.051f), Paper = new Color(0.769f, 0.690f, 0.553f),
            Gold = new Color(0.800f, 0.584f, 0.196f), Umber = new Color(0.361f, 0.231f, 0.137f), Vellum = new Color(0.957f, 0.906f, 0.800f);

        /// <summary>A drawing, measured once: its local -> uv map on its sheet page (exact for any packing without warping),
        /// the rectangle of its own pixels on that page (half a texel in: never a neighbour's), its mesh's extent.</summary>
        public sealed class Measure { public Vector3 U, V; public Rect Uv, Box; }
        static readonly Dictionary<Sprite, Measure> measures = new Dictionary<Sprite, Measure>(2048);   // both children: 1287 (13 Dec 2026), never regrown
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { measures.Clear(); }

        /// <summary>Measure a drawing (tests read it: every drawing of both children must map exactly onto its own pixels).</summary>
        public static Measure MeasureOf(Sprite sp)
        {
            if (sp == null) return null;
            if (measures.TryGetValue(sp, out var m)) return m;
            var tex = sp.texture;
            // read in place (13 Dec 2026): sp.vertices and sp.uv each return a new copy, and measuring every drawing of both
            // children that way left about 0.6 MB of garbage in the first seconds of every walk (the web player's own
            // Profiler); the same numbers, read where they are
            Vector3 U, V; Vector2 lo, hi;
            if (sp.HasVertexAttribute(VertexAttribute.Position) && sp.HasVertexAttribute(VertexAttribute.TexCoord0))
            {
                // the positions copied into a buffer kept for every drawing (a second attribute read releases the first's slice)
                var pos = sp.GetVertexAttribute<Vector3>(VertexAttribute.Position);
                int count = pos.Length;
                if (posBuf.Length < count) posBuf = new Vector2[Mathf.NextPowerOfTwo(count)];
                for (int i = 0; i < count; i++) posBuf[i] = new Vector2(pos[i].x, pos[i].y);
                var tc = sp.GetVertexAttribute<Vector2>(VertexAttribute.TexCoord0);
                if (count < 3 || tc.Length != count || tex == null || !Fit(posBuf, count, tc, 0, out U) || !Fit(posBuf, count, tc, 1, out V)) { measures[sp] = null; return null; }
                lo = hi = posBuf[0];
                for (int i = 1; i < count; i++) { lo = Vector2.Min(lo, posBuf[i]); hi = Vector2.Max(hi, posBuf[i]); }
            }
            else
            {
                var v = sp.vertices; var uv = sp.uv;
                if (v == null || v.Length < 3 || tex == null || !Fit(v, uv, 0, out U) || !Fit(v, uv, 1, out V)) { measures[sp] = null; return null; }
                lo = v[0]; hi = v[0];
                for (int i = 1; i < v.Length; i++) { lo = Vector2.Min(lo, v[i]); hi = Vector2.Max(hi, v[i]); }
            }
            var r = sp.packed ? sp.textureRect : sp.rect;
            float tw = tex.width, th = tex.height;
            var uvRect = Rect.MinMaxRect((r.xMin + 0.5f) / tw, (r.yMin + 0.5f) / th, (r.xMax - 0.5f) / tw, (r.yMax - 0.5f) / th);
            m = new Measure { U = U, V = V, Uv = uvRect, Box = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y) };
            measures[sp] = m;
            return m;
        }

        // ------------------------------------------------------------------------------------------------ pools
        /// <summary>Ink geometry: a seam, the impact frame's burst, or a husk's threads (one mesh each).</summary>
        sealed class Strokes
        {
            public GameObject Go; public Mesh Mesh; public MeshRenderer Mr; public MaterialPropertyBlock Mpb;
            public float StartAt; public Vector2 A, B; public int Seed, Frame0, BuiltFor = -1; public bool On, Pop;
            public readonly List<Vector3> V = new List<Vector3>(256); public readonly List<Vector2> Uv = new List<Vector2>(256);
            public readonly List<Vector2> Delay = new List<Vector2>(256); public readonly List<int> T = new List<int>(720);
        }

        sealed class Husk
        {
            public GameObject Go; public Mesh Mesh; public MeshRenderer Mr; public MaterialPropertyBlock Mpb;
            public float StartAt; public Sprite Built; public bool On; public Strokes Threads;
            public readonly List<Vector3> V = new List<Vector3>(4); public readonly List<Vector2> L = new List<Vector2>(4);
        }

        readonly Husk[] husks = new Husk[Husks];
        readonly Strokes[] seams = new Strokes[Seams];
        Strokes pop;                                // the impact frame's burst
        int nextHusk, nextSeam, lastPopFrame = -100;
        // the drawing as the player saw it last frame (recorded each LateUpdate): the husk is made of exactly that
        Sprite shownSprite; bool shownFlip, shownValid; Matrix4x4 shownMatrix; int shownLayer, shownOrder; float shownAlpha = 1f;
        // the arrival, a beat after the press for Kai
        float arriveAt = -10f, travelX; bool kicked = true; Vector2 lastTravel; float pendingSeamAt = -10f; Vector2 pendingA, pendingB;
        bool warpOn;
        readonly List<Sprite> toMeasure = new List<Sprite>(2048); int measureAt;                       // sized for both children's drawings
        int SeamOrder => Partner != null && Partner.shownValid ? Mathf.Min(shownOrder, Partner.shownOrder) - 1 : shownOrder - 1;

        void Awake()
        {
            if (huskMat == null) { var s = Resources.Load<Shader>("Shaders/OchreStitchHusk"); if (s != null) huskMat = new Material(s) { name = "Stitch husk", hideFlags = HideFlags.DontSave }; }
            if (inkMat == null) { var s = Resources.Load<Shader>("Shaders/OchreStitchInk"); if (s != null) inkMat = new Material(s) { name = "Stitch ink", hideFlags = HideFlags.DontSave }; }
            if (huskMat == null || inkMat == null) Debug.LogWarning("[Ochrebound] stitch: its shaders are missing from Resources/Shaders");
        }

        void OnDisable()
        {
            foreach (var h in husks) HideHusk(h);
            foreach (var s in seams) Hide(s);
            Hide(pop);
            if (Driver != null) Driver.StitchStretch = Vector2.one;
            if (Lead && warpOn) { Shader.SetGlobalVector(RiftB, Vector4.zero); warpOn = false; }
            Active = false;
        }

        void OnDestroy()
        {
            foreach (var h in husks) if (h != null) { Kill(h.Mesh, h.Go); if (h.Threads != null) Kill(h.Threads.Mesh, h.Threads.Go); }
            foreach (var s in seams) if (s != null) Kill(s.Mesh, s.Go);
            if (pop != null) Kill(pop.Mesh, pop.Go);
        }

        static void Kill(Mesh m, GameObject go) { if (m != null) Destroy(m); if (go != null) Destroy(go); }

        GameObject Holder(string label, Material mat, out Mesh mesh, out MeshRenderer mr)
        {
            var go = new GameObject($"{name} {label}");
            go.transform.SetParent(transform.parent, false);   // a sibling of the body: never moved by it
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave }; mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; mr.enabled = false;
            return go;
        }

        Strokes MakeStrokes(string label) { var s = new Strokes { Mpb = new MaterialPropertyBlock() }; s.Go = Holder(label, inkMat, out s.Mesh, out s.Mr); return s; }
        Husk MakeHusk(int i)
        {
            var h = new Husk { Mpb = new MaterialPropertyBlock() };
            h.Go = Holder($"stitch husk {i}", huskMat, out h.Mesh, out h.Mr);
            h.Threads = MakeStrokes($"stitch threads {i}");
            return h;
        }
        static void Hide(Strokes s) { if (s != null) { s.On = false; if (s.Mr != null) s.Mr.enabled = false; } }
        static void HideHusk(Husk h) { if (h != null) { h.On = false; if (h.Mr != null) h.Mr.enabled = false; Hide(h.Threads); } }

        /// <summary>Ready every press's work at boot (StitchStep calls it): the pools made, both shaders drawn once unseen (so
        /// they are compiled before the first press). The web player measures drawings under the loading paper.
        /// Other players spread that work over the opening frames.</summary>
        public void Prewarm(CharacterArt art)
        {
            if (huskMat == null || inkMat == null || Sprite == null) return;
            for (int i = 0; i < Husks; i++) husks[i] ??= MakeHusk(i);
            for (int i = 0; i < Seams; i++) seams[i] ??= MakeStrokes("stitch seam " + i);
            pop ??= MakeStrokes("stitch impact");
            toMeasure.Clear(); measureAt = 0;
            if (art != null)
                foreach (var c in art.Clips)
                    if (c != null)
                        foreach (var d in c.Drawings)
                        {
                            if (d == null || d.Sprite == null) continue;
                            // The measurement dictionary already deduplicates shared poses. On web this also
                            // avoids a linear search through both children's clips for each drawing.
                            if (LaunchArgs.Web) MeasureOf(d.Sprite);
                            else if (!toMeasure.Contains(d.Sprite)) toMeasure.Add(d.Sprite);
                        }
            // the shaders' first draw compiles them (a hitch on the web): a husk all but pulled away and a seam all but
            // closed, drawn for a frame or two where the child stands (under the loading cover)
            Record();
            if (shownValid && BuildHusk(husks[0], Vector2.right, 1f))
            {
                husks[0].StartAt = Time.time - HuskLife * 0.99f; husks[0].On = true; husks[0].Mr.enabled = true; Age(husks[0], 0.99f);
                var s = seams[0]; s.A = Chest(); s.B = s.A + Vector2.right; s.Seed = 1; s.StartAt = Time.time - SeamLife * 0.99f; s.Frame0 = -100;
                s.On = true; BuildSeam(s, 0.001f, false, 9); InkProps(s, Ink, Gold, 1f, 0.4f, 0f, false); s.Mr.enabled = true;
            }
        }

        // ------------------------------------------------------------------------------------------------ the press
        /// <summary>The press (StitchStep, BEFORE the body is moved): travel = from where the body stood to where it will
        /// stand; delay = this child's beat after the other (Kai's seam, arrival and dust come a moment after hers).</summary>
        public bool Begin(Vector2 travel, float delay)
        {
            if (huskMat == null || inkMat == null || Sprite == null) return false;
            if (!(travel.sqrMagnitude > 1e-6f) || float.IsNaN(travel.x) || float.IsNaN(travel.y) || float.IsInfinity(travel.x) || float.IsInfinity(travel.y)) return false;
            if (!shownValid) Record();
            float now = Time.time;
            Vector2 dir = travel.normalized;
            Begun++;
            // the husk: where the child stood, at once (the body is gone from there this very frame)
            var h = husks[nextHusk] ??= MakeHusk(nextHusk);
            nextHusk = (nextHusk + 1) % Husks;
            if (BuildHusk(h, dir, Mathf.Clamp(travel.magnitude * 0.5f, 0.4f, 1.4f)))
            {
                h.StartAt = now; h.On = true; h.Mr.enabled = true;
                BuildThreads(h, travel);
                Age(h, 0f);
            }
            else HideHusk(h);
            // the seam: chest to chest, from just in front of the husk to just behind the landed body
            Vector2 a = Chest() + dir * 0.12f, b = Chest() + travel - dir * 0.26f;
            // a seam still open snaps shut now (a chain of presses: the newest seam is the one that stays)
            foreach (var s in seams) if (s != null && s.On) s.StartAt = Mathf.Min(s.StartAt, now - SeamLife * 0.7f);
            if (delay <= 0f) OpenSeam(a, b, now); else { pendingSeamAt = now + delay; pendingA = a; pendingB = b; }
            arriveAt = now + Mathf.Max(0f, delay); kicked = false; travelX = travel.x; lastTravel = travel;
            Active = true;
            Arrival(now);                                       // this frame's stretch, before the drawing is placed
            return true;
        }

        void OpenSeam(Vector2 a, Vector2 b, float now)
        {
            if ((b - a).sqrMagnitude < 0.09f) return;           // a stitch shorter than the bodies: no seam to draw
            var s = seams[nextSeam] ??= MakeStrokes("stitch seam " + nextSeam);
            nextSeam = (nextSeam + 1) % Seams;
            s.A = a; s.B = b; s.StartAt = now; s.Frame0 = Time.frameCount; s.Seed = (Begun * 7919 + (Lead ? 13 : 71)) & 0xffff; s.BuiltFor = -1;
            s.Pop = Lead && Time.frameCount - lastPopFrame >= PopEvery;
            if (s.Pop) lastPopFrame = Time.frameCount;
            s.On = true;
        }

        Vector2 Chest() => shownMatrix.MultiplyPoint3x4(new Vector3(0f, ChestLocal(MeasureOf(shownSprite)), 0f));
        static float ChestLocal(Measure m) => m != null ? Mathf.Lerp(m.Box.yMin, m.Box.yMax, 0.58f) : 0.8f;

        // ------------------------------------------------------------------------------------------------ the frame
        void Update()
        {
            // boot: every drawing of this child measured a few a frame, so a press never measures (allocates) one
            for (int n = 0; n < 6 && measureAt < toMeasure.Count; n++, measureAt++) MeasureOf(toMeasure[measureAt]);
            if (!Active) return;
            float now = Time.time;
            if (pendingSeamAt > 0f && now >= pendingSeamAt) { OpenSeam(pendingA, pendingB, now); pendingSeamAt = -10f; }
            Arrival(now);
            // the dust kicks when the body is down where the stitch set it (Kai: on his beat)
            if (!kicked && now >= arriveAt && Body != null) { kicked = true; if (Dust != null) Dust.Kick(Lead ? 0.75f : 0.5f, travelX >= 0f ? 1 : -1); }
        }

        /// <summary>The arrival's scale this frame: stretched along the stitch as it lands, one squash, settled; area kept
        /// (x * y = 1), about the feet (the drawing's pivot). A scripted path taking the body ends it.</summary>
        void Arrival(float now)
        {
            if (Driver == null) return;
            float t = now - arriveAt;
            if (t < 0f || t >= ArriveLife || (Body != null && Body.DrawOverride != null)) { Driver.StitchStretch = Vector2.one; return; }
            float s = StretchAt(t) * (Lead ? 1f : 0.8f);
            bool across = Mathf.Abs(lastTravel.x) >= Mathf.Abs(lastTravel.y);
            float a = 1f + s, b = 1f / (1f + s);
            Driver.StitchStretch = across ? new Vector2(a, b) : new Vector2(b, a);
        }

        /// <summary>Stretch along the stitch over the arrival (s): +0.20 as it lands, -0.10 (the squash) at 2 frames,
        /// +0.035 at 4, at rest at 6; a smooth curve through those keys (Catmull-Rom).</summary>
        public static float StretchAt(float t)
        {
            float u = Mathf.Clamp01(t / ArriveLife) * 3f;
            int i = Mathf.Min(2, (int)u); float f = u - i;
            float p0 = Key(i - 1), p1 = Key(i), p2 = Key(i + 1), p3 = Key(i + 2);
            float f2 = f * f, f3 = f2 * f;
            return 0.5f * ((2f * p1) + (-p0 + p2) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f2 + (-p0 + 3f * p1 - 3f * p2 + p3) * f3);
        }
        static float Key(int i) => i <= 0 ? 0.20f : i == 1 ? -0.10f : i == 2 ? 0.035f : 0f;

        void LateUpdate()
        {
            float now = Time.time;
            bool any = false;
            foreach (var h in husks)
            {
                if (h == null || !h.On) continue;
                float t = (now - h.StartAt) / HuskLife;
                if (t >= 1f || t < 0f) { HideHusk(h); continue; }
                Age(h, t); any = true;
            }
            Strokes newest = null;
            foreach (var s in seams)
            {
                if (s == null || !s.On) continue;
                float t = (now - s.StartAt) / SeamLife;
                if (t >= 1f || t < 0f) { Hide(s); continue; }
                bool popFrame = s.Pop && Time.frameCount == s.Frame0;
                // re-drawn every other frame: the filament crackles (the impact frame is drawn once, broad)
                int stamp = popFrame ? -2 : (Time.frameCount - s.Frame0) / 2;
                if (stamp != s.BuiltFor) { BuildSeam(s, popFrame ? 0.021f : (Lead ? 0.0105f : 0.0075f) * (1f - 0.35f * t), popFrame, stamp); s.BuiltFor = stamp; }
                float close = popFrame ? 0f : t * t * (3f - 2f * t) * Mathf.Min(1f, t * 1.15f);
                if (popFrame) InkProps(s, Ink, Vellum, 0f, 0.7f, 0f, false);
                else InkProps(s, Ink, Lead ? Gold : Umber, close, 0.36f, 0f, false);
                s.Mr.enabled = true; any = true;
                if (newest == null || s.StartAt > newest.StartAt) newest = s;
            }
            // the impact frame's burst: exactly one rendered frame
            if (pop != null)
            {
                bool want = newest != null && newest.Pop && Time.frameCount == newest.Frame0;
                if (want) { BuildBurst(pop, newest); InkProps(pop, Ink, Vellum, 0f, 0.72f, 0f, false); pop.Mr.enabled = true; pop.On = true; PopFrames++; }
                else Hide(pop);
            }
            if (Lead) Warp(newest, now);
            if (!any && now - arriveAt >= ArriveLife && pendingSeamAt < 0f) Active = false;
            Record();
        }

        /// <summary>The drawing as it is drawn this frame: what a press on the next frame leaves behind as the husk.</summary>
        void Record()
        {
            if (Sprite == null || Sprite.sprite == null) return;
            shownSprite = Sprite.sprite; shownFlip = Sprite.flipX; shownMatrix = Sprite.transform.localToWorldMatrix;
            shownLayer = Sprite.sortingLayerID; shownOrder = Sprite.sortingOrder; shownAlpha = Sprite.color.a; shownValid = true;
        }

        /// <summary>The tear in the air along the newest seam: parted at once, snapping shut (a little past closed) in WarpLife.</summary>
        void Warp(Strokes s, float now)
        {
            var cam = Camera.main;
            float e = s != null ? (now - s.StartAt) / WarpLife : 2f;
            if (s == null || cam == null || e >= 1f || e < 0f)
            {
                if (warpOn) { Shader.SetGlobalVector(RiftB, Vector4.zero); warpOn = false; }
                return;
            }
            Vector3 a = cam.WorldToViewportPoint(s.A), b = cam.WorldToViewportPoint(s.B);
            float open = 8f * ((1f - e) * (1f - e) - 0.22f * Mathf.Sin(Mathf.PI * e));
            if (Mathf.Abs(open) < 1e-3f) open = 1e-3f;
            Shader.SetGlobalVector(RiftA, new Vector4(a.x, a.y, b.x, b.y));
            Shader.SetGlobalVector(RiftB, new Vector4(open, 12f, 0f, 0f));
            warpOn = true;
        }

        // ------------------------------------------------------------------------------------------------ the husk
        /// <summary>One quad over the drawing where it was drawn, reaching `reach` metres along the stitch.</summary>
        bool BuildHusk(Husk h, Vector2 dir, float reach)
        {
            var sp = shownSprite; var m = MeasureOf(sp);
            if (m == null) return false;
            float fx = shownFlip ? -1f : 1f;
            var mat = shownMatrix;
            var inv = mat.inverse;
            // the stitch's direction in the drawing's own (unflipped) units
            Vector3 dl = inv.MultiplyVector(new Vector3(dir.x, dir.y, 0f)); dl.x *= fx;
            Vector2 d = new Vector2(dl.x, dl.y);
            if (!(d.sqrMagnitude > 1e-8f)) return false;
            d.Normalize();
            Vector2 perp = new Vector2(-d.y, d.x);
            float reachL = inv.MultiplyVector(new Vector3(dir.x, dir.y, 0f) * reach).magnitude;
            var box = m.Box;
            const float pad = 0.03f;
            float x0 = box.xMin - pad, x1 = box.xMax + pad, y0 = box.yMin - pad, y1 = box.yMax + pad;
            if (d.x > 0f) x1 += d.x * reachL; else x0 += d.x * reachL;
            if (d.y > 0f) y1 += d.y * reachL; else y0 += d.y * reachL;
            h.V.Clear(); h.L.Clear();
            Corner(h, mat, fx, x0, y0); Corner(h, mat, fx, x1, y0); Corner(h, mat, fx, x1, y1); Corner(h, mat, fx, x0, y1);
            var mesh = h.Mesh;
            mesh.Clear();
            mesh.SetVertices(h.V); mesh.SetUVs(0, h.L);
            mesh.SetTriangles(Quad, 0, false);
            Vector3 lo = Vector3.Min(Vector3.Min(h.V[0], h.V[1]), Vector3.Min(h.V[2], h.V[3])), hi = Vector3.Max(Vector3.Max(h.V[0], h.V[1]), Vector3.Max(h.V[2], h.V[3]));
            mesh.bounds = new Bounds((lo + hi) * 0.5f, hi - lo + Vector3.one * 0.01f);
            // the pull is measured from the chest line: along the stitch (back .. front of the drawing) and across it
            var c = new Vector2((box.xMin + box.xMax) * 0.5f, ChestLocal(m));
            float a00 = Vector2.Dot(new Vector2(box.xMin, box.yMin) - c, d), a10 = Vector2.Dot(new Vector2(box.xMax, box.yMin) - c, d);
            float a01 = Vector2.Dot(new Vector2(box.xMin, box.yMax) - c, d), a11 = Vector2.Dot(new Vector2(box.xMax, box.yMax) - c, d);
            float back = Mathf.Min(Mathf.Min(a00, a10), Mathf.Min(a01, a11)), front = Mathf.Max(Mathf.Max(a00, a10), Mathf.Max(a01, a11));
            float len = Mathf.Max(0.05f, front - back);
            float cap = Mathf.Max(0f, 0.9f * (front + reachL - back) / len - 1f);   // the farthest pull still ends inside the quad: never cut
            h.Built = sp;
            var mpb = h.Mpb; mpb.Clear();
            mpb.SetTexture(MainTexId, sp.texture);
            int n = sp.GetSecondaryTextureCount();
            if (n > 0)
            {
                if (secondary == null || secondary.Length < n) secondary = new SecondarySpriteTexture[n];
                sp.GetSecondaryTextures(secondary);
                for (int i = 0; i < n; i++) if (secondary[i].texture != null) mpb.SetTexture(secondary[i].name, secondary[i].texture);
            }
            mpb.SetVector(HuskU, m.U); mpb.SetVector(HuskV, m.V);
            mpb.SetVector(HuskRect, new Vector4(m.Uv.xMin, m.Uv.yMin, m.Uv.xMax, m.Uv.yMax));
            mpb.SetVector(HuskDir, new Vector4(d.x, d.y, (Begun % 97) * 1.618f + (Lead ? 0f : 0.37f), cap));
            mpb.SetVector(HuskC, new Vector4(c.x, c.y, back, front));
            mpb.SetVector(HuskInk, Ink.linear); mpb.SetVector(HuskPaper, Paper.linear);
            h.Mr.sortingLayerID = shownLayer; h.Mr.sortingOrder = shownOrder;
            return true;
        }

        static readonly int[] Quad = { 0, 2, 1, 0, 3, 2 };
        static SecondarySpriteTexture[] secondary;

        static void Corner(Husk h, Matrix4x4 m, float fx, float x, float y)
        {
            h.V.Add(m.MultiplyPoint3x4(new Vector3(x * fx, y, 0f)));
            h.L.Add(new Vector2(x, y));
        }

        void Age(Husk h, float t)
        {
            // x: the husk's age 0..1, y: its opacity (a shell: a little lighter than the body)
            h.Mpb.SetVector(HuskP, new Vector4(t, 0.9f * Mathf.Clamp01(shownAlpha), 0f, 0f));
            h.Mr.SetPropertyBlock(h.Mpb);
            if (h.Threads != null && h.Threads.On) InkProps(h.Threads, Ink, Lead ? Gold : Umber, 0f, 0.5f, t, true);
        }

        /// <summary>A few ink threads out of the husk toward the landing (they run out, then are pulled through after it):
        /// from the drawing's back half at heights between its hips and shoulders, each with its own beat.</summary>
        void BuildThreads(Husk h, Vector2 travel)
        {
            var s = h.Threads; var m = MeasureOf(shownSprite);
            if (s == null || m == null) return;
            s.V.Clear(); s.Uv.Clear(); s.Delay.Clear(); s.T.Clear();
            Vector2 dir = travel.normalized, perp = new Vector2(-dir.y, dir.x);
            float fx = shownFlip ? -1f : 1f;
            int seed = Begun * 977 + (Lead ? 3 : 29);
            int count = Lead ? 3 : 2;
            for (int k = 0; k < count; k++)
            {
                float hy = Mathf.Lerp(m.Box.yMin, m.Box.yMax, Mathf.Lerp(0.3f, 0.86f, (k + Hash(k, seed)) / count));
                float lx = Mathf.Lerp(m.Box.xMin, m.Box.xMax, 0.35f + 0.3f * Hash(k + 7, seed));
                Vector2 start = shownMatrix.MultiplyPoint3x4(new Vector3(lx * fx, hy, 0f));
                Vector2 end = start + travel * Mathf.Lerp(0.4f, 0.7f, Hash(k + 13, seed)) + perp * (Hash(k + 19, seed) - 0.5f) * 0.16f;
                int n = Bolt(start, end, 0.055f, 3, seed + k * 31);
                Ribbon(s, n, 0.0058f, 1f, 0.1f, 0.15f * Hash(k + 23, seed));
            }
            Upload(s);
            s.Mr.sortingLayerID = shownLayer; s.Mr.sortingOrder = shownOrder;
            s.On = true; s.Mr.enabled = true;
        }

        // ------------------------------------------------------------------------------------------------ the seam
        /// <summary>The ink's colours and shape: close = cut away up to this u, core = the core's share of the half-width;
        /// threads: t = the husk's age (each thread runs out, then is pulled through on its own beat).</summary>
        void InkProps(Strokes s, Color core, Color rim, float close, float coreShare, float t, bool threads)
        {
            s.Mpb.SetVector(InkCore, core.linear); s.Mpb.SetVector(InkRim, rim.linear);
            s.Mpb.SetVector(InkShape, new Vector4(close, coreShare, t, threads ? 1f : 0f));
            s.Mr.SetPropertyBlock(s.Mpb);
            if (!threads) { s.Mr.sortingLayerID = shownLayer; s.Mr.sortingOrder = SeamOrder; }   // at the children's depth, behind both
        }

        static float Hash(int i, int seed) { uint h = (uint)(i * 747796405 + seed * 2891336453u); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16; return (h & 0xffffu) / 65535f; }

        static readonly Vector2[] Pts = new Vector2[72], Tmp = new Vector2[72];
        static readonly float[] Us = new float[72];

        /// <summary>A lightning path from a to b by midpoint displacement (each level halves the segments' length and
        /// displaces the new midpoints across by up to amp, amp shrinking by 0.55 a level). Into Pts / Us (u by arc length).</summary>
        static int Bolt(Vector2 a, Vector2 b, float amp, int levels, int seed)
        {
            int n = 2; Pts[0] = a; Pts[1] = b;
            Vector2 dir = b - a; float len = dir.magnitude;
            Vector2 perp = len > 1e-6f ? new Vector2(-dir.y, dir.x) / len : Vector2.up;
            for (int lv = 0; lv < levels && n * 2 - 1 <= Pts.Length; lv++)
            {
                int m = 0;
                for (int i = 0; i < n - 1; i++)
                {
                    Tmp[m++] = Pts[i];
                    Vector2 mid = (Pts[i] + Pts[i + 1]) * 0.5f;
                    float off = (Hash(lv * 97 + i, seed) * 2f - 1f) * amp;
                    Tmp[m++] = mid + perp * off;
                }
                Tmp[m++] = Pts[n - 1];
                for (int i = 0; i < m; i++) Pts[i] = Tmp[i];
                n = m; amp *= 0.55f;
            }
            float total = 0f; Us[0] = 0f;
            for (int i = 1; i < n; i++) { total += (Pts[i] - Pts[i - 1]).magnitude; Us[i] = total; }
            for (int i = 1; i < n; i++) Us[i] /= Mathf.Max(total, 1e-6f);
            return n;
        }

        /// <summary>The seam: a lightning bolt from A to B (u 0..1 from where the child left) and, on its first frames, two
        /// short forks that close with it (their u is their root's).</summary>
        void BuildSeam(Strokes s, float halfWidth, bool popFrame, int stamp)
        {
            s.V.Clear(); s.Uv.Clear(); s.Delay.Clear(); s.T.Clear();
            Vector2 a = s.A, b = s.B, ab = b - a;
            float len = ab.magnitude;
            if (len < 0.05f) { s.Mesh.Clear(); return; }
            int seed = s.Seed + (popFrame ? 0 : (stamp + 1) * 131);
            float amp = Mathf.Min(0.11f * len, popFrame ? 0.1f : 0.15f);
            int n = Bolt(a, b, amp, 5, seed);
            Ribbon(s, n, halfWidth, 0.25f, 0.35f, 0f);
            if (!popFrame && stamp <= 0)
                for (int f = 0; f < 2; f++)
                {
                    n = Bolt(a, b, amp, 5, seed);                        // the same bolt (same seed): a fork off one of its kinks
                    int k = Mathf.Clamp(Mathf.RoundToInt((n - 1) * (0.3f + 0.4f * Hash(f + 40, seed))), 1, n - 2);
                    Vector2 root = Pts[k]; float ru = Us[k];
                    Vector2 dir = ab / len;
                    float ang = (f == 0 ? 1f : -1f) * Mathf.Lerp(28f, 50f, Hash(f + 50, seed)) * Mathf.Deg2Rad;
                    Vector2 fd = new Vector2(dir.x * Mathf.Cos(ang) - dir.y * Mathf.Sin(ang), dir.x * Mathf.Sin(ang) + dir.y * Mathf.Cos(ang));
                    int fn = Bolt(root, root + fd * Mathf.Lerp(0.09f, 0.2f, Hash(f + 60, seed)), 0.02f, 3, seed + 77 * (f + 1));
                    for (int i = 0; i < fn; i++) Us[i] = ru;
                    Ribbon(s, fn, halfWidth * 0.75f, 1f, 0.1f, 0f);
                }
            Upload(s);
        }

        /// <summary>A ribbon through Pts[0..n) with mitred joints (a sharp kink keeps its width: never a chain of diamonds):
        /// half-width w, keeping taperA / taperB of it at its two ends; every vertex carries `delay` (a thread's beat).</summary>
        static void Ribbon(Strokes s, int n, float w, float taperA, float taperB, float delay)
        {
            if (n < 2) return;
            int b0 = s.V.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 dPrev = i > 0 ? (Pts[i] - Pts[i - 1]) : (Pts[1] - Pts[0]);
                Vector2 dNext = i < n - 1 ? (Pts[i + 1] - Pts[i]) : dPrev;
                dPrev = dPrev.sqrMagnitude > 1e-12f ? dPrev.normalized : Vector2.right;
                dNext = dNext.sqrMagnitude > 1e-12f ? dNext.normalized : dPrev;
                Vector2 nPrev = new Vector2(-dPrev.y, dPrev.x), nNext = new Vector2(-dNext.y, dNext.x);
                Vector2 miter = nPrev + nNext;
                miter = miter.sqrMagnitude > 1e-8f ? miter.normalized : nNext;
                float k = i / (float)(n - 1);
                float hw = w * Mathf.Lerp(Mathf.Lerp(taperA, 1f, Mathf.Clamp01(k * 5f)), taperB, Mathf.Clamp01((k - 0.8f) * 5f));
                float ml = hw / Mathf.Max(0.35f, Vector2.Dot(miter, nNext));   // the joint's width held, capped at sharp kinks
                s.V.Add(Pts[i] + miter * ml); s.Uv.Add(new Vector2(Us[i], 1f)); s.Delay.Add(new Vector2(delay, 0f));
                s.V.Add(Pts[i] - miter * ml); s.Uv.Add(new Vector2(Us[i], -1f)); s.Delay.Add(new Vector2(delay, 0f));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int q = b0 + i * 2;
                s.T.Add(q); s.T.Add(q + 2); s.T.Add(q + 1); s.T.Add(q + 1); s.T.Add(q + 2); s.T.Add(q + 3);
            }
        }

        static void Upload(Strokes s)
        {
            var mesh = s.Mesh;
            mesh.Clear();
            mesh.SetVertices(s.V); mesh.SetUVs(0, s.Uv); mesh.SetUVs(1, s.Delay); mesh.SetTriangles(s.T, 0, false);
            if (s.V.Count == 0) return;
            Vector3 lo = s.V[0], hi = s.V[0];
            for (int i = 1; i < s.V.Count; i++) { lo = Vector3.Min(lo, s.V[i]); hi = Vector3.Max(hi, s.V[i]); }
            mesh.bounds = new Bounds((lo + hi) * 0.5f, hi - lo + Vector3.one * 0.02f);
        }

        /// <summary>The impact frame's burst behind the landed child: eight jagged ink spikes of uneven length, edged in vellum.</summary>
        void BuildBurst(Strokes burst, Strokes from)
        {
            burst.V.Clear(); burst.Uv.Clear(); burst.Delay.Clear(); burst.T.Clear();
            Vector2 c = from.B;
            int seed = from.Seed * 3 + 5;
            for (int k = 0; k < 8; k++)
            {
                float ang = (k / 8f + 0.06f * (Hash(k, seed) - 0.5f)) * Mathf.PI * 2f;
                Vector2 dr = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                float r1 = Mathf.Lerp(0.12f, 0.34f, Hash(k + 9, seed));
                int n = Bolt(c + dr * 0.02f, c + dr * r1, 0.03f, 2, seed + k * 11);
                for (int i = 0; i < n; i++) Us[i] = 1f;
                Ribbon(burst, n, 0.026f, 1f, 0.05f, 0f);
            }
            burst.A = from.A; burst.B = from.B;
            Upload(burst);
            burst.Mr.sortingLayerID = shownLayer; burst.Mr.sortingOrder = SeamOrder;
        }

        // ------------------------------------------------------------------------------------------------ measuring
        /// <summary>uv[axis] = r.x * x + r.y * y + r.z over the sprite's vertices (normal equations, 3x3; exact for any
        /// packing without warping).</summary>
        static Vector2[] posBuf = new Vector2[256];

        // the same least-squares fit, on the sprite's own uv data (no copy) and its positions in the kept buffer
        static bool Fit(Vector2[] v, int count, NativeSlice<Vector2> uv, int axis, out Vector3 r)
        {
            double sxx = 0, sxy = 0, syy = 0, sx = 0, sy = 0, n = count, tx = 0, ty = 0, t1 = 0;
            for (int i = 0; i < count; i++)
            {
                double x = v[i].x, y = v[i].y, u = axis == 0 ? uv[i].x : uv[i].y;
                sxx += x * x; sxy += x * y; syy += y * y; sx += x; sy += y; tx += x * u; ty += y * u; t1 += u;
            }
            return Solve(sxx, sxy, syy, sx, sy, n, tx, ty, t1, out r);
        }

        static bool Fit(Vector2[] v, Vector2[] uv, int axis, out Vector3 r)
        {
            double sxx = 0, sxy = 0, syy = 0, sx = 0, sy = 0, n = v.Length, tx = 0, ty = 0, t1 = 0;
            for (int i = 0; i < v.Length; i++)
            {
                double x = v[i].x, y = v[i].y, u = axis == 0 ? uv[i].x : uv[i].y;
                sxx += x * x; sxy += x * y; syy += y * y; sx += x; sy += y; tx += x * u; ty += y * u; t1 += u;
            }
            return Solve(sxx, sxy, syy, sx, sy, n, tx, ty, t1, out r);
        }

        static bool Solve(double sxx, double sxy, double syy, double sx, double sy, double n, double tx, double ty, double t1, out Vector3 r)
        {
            double det = sxx * (syy * n - sy * sy) - sxy * (sxy * n - sy * sx) + sx * (sxy * sy - syy * sx);
            r = Vector3.zero;
            if (System.Math.Abs(det) < 1e-12) return false;
            double a = (tx * (syy * n - sy * sy) - sxy * (ty * n - sy * t1) + sx * (ty * sy - syy * t1)) / det;
            double b2 = (sxx * (ty * n - sy * t1) - tx * (sxy * n - sy * sx) + sx * (sxy * t1 - ty * sx)) / det;
            double c = (sxx * (syy * t1 - ty * sy) - sxy * (sxy * t1 - ty * sx) + tx * (sxy * sy - syy * sx)) / det;
            r = new Vector3((float)a, (float)b2, (float)c);
            return true;
        }
    }
}
