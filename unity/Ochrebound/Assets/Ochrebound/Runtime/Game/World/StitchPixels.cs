using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Game.Performance;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// What a stitch looks like on one child (2 Dec 2026, owner: "as if the pixels of their body are deteriorating and then
    /// coming back"). At the press the drawing is cut into square cells where it stands (a copy that keeps the very drawing
    /// on screen), each cell's picture shrinks to the colour at its centre (the page's grain), and the cells leave along
    /// the stitch, leading edge first, thinning as they go. Where the body now stands, cells of the LIVE drawing come in
    /// from behind, settle into place and open back out into the full drawing, and only then is the sprite itself shown
    /// again: at that moment the cells are exactly the drawing, so the hand-over cannot be seen. Both are drawn with the
    /// children's own paint (Resources/Shaders/OchreStitch: their dyes and the street's 2D lights). The scarf and the
    /// shadow under the feet go and come back with the body. Scaled time: Esc holds a stitch mid-air like everything else.
    /// Rapid presses (3 Dec 2026, owner: "whenever she rapidly teleports this issue is caused, which should not happen at
    /// all": a chain of presses kept both children as stacks of flat colour blocks, and every press left another such
    /// figure standing): a press within RapidWindow of the last is a blink. Both children are drawn whole where they land
    /// on the press frame; where they stood, the very drawing lingers a moment as a fading afterimage (never blocks); any
    /// cloud still on its way fades out at once. A single press is the stitch as it always was.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after every drawing, scarf and body has placed itself this frame
    public sealed class StitchPixels : MonoBehaviour
    {
        /// <summary>Seconds the leaving cells take, the arriving cells wait, and the arriving cells take (3 Dec 2026: quicker,
        /// so a press reads at once and a chain of presses stays legible).</summary>
        public const float OutTime = 0.28f, InDelay = 0.04f, InTime = 0.26f;
        /// <summary>Share of the stitch the leaving cells travel (the arriving ones come the rest of the way).</summary>
        public const float Reach = 0.55f;
        /// <summary>A press this soon after the last (s, scaled) is a blink: whole bodies, an afterimage, no cells.</summary>
        public const float RapidWindow = 0.6f;
        /// <summary>Seconds an afterimage takes to fade, its opacity at first, and the seconds a cloud on its way takes to
        /// fade out when a rapid press comes.</summary>
        public const float AfterTime = 0.16f, AfterAlpha = 0.55f, CloudFade = 0.1f;
        /// <summary>Cell size (m): ~8 px at the street's 132 px/m at 1080p (blocks of 2, 4 and 8 px); larger on Eco.</summary>
        public static float CellM => PerformanceGovernor.ActiveTier == QualityTier.Eco && !PerformanceGovernor.StoodDown ? 0.08f : 0.06f;

        public PlatformerController Body;
        public SpriteRenderer Sprite;
        public MeshRenderer Scarf;
        public GroundShadow Shadow;

        /// <summary>A stitch is being drawn (from the press until the drawing is whole again).</summary>
        public bool Active { get; private set; }
        /// <summary>The arriving cells' progress (0..1; 1 = whole).</summary>
        public float InProgress => Active ? (Time.time - startAt - lag - InDelay) / InTime : 1f;
        /// <summary>Cells in the last arriving drawing (tests: the drawing really was cut up).</summary>
        public int CellCount { get; private set; }
        public int Begun { get; private set; }
        /// <summary>Presses drawn as blinks (rapid presses: tests).</summary>
        public int Blinks { get; private set; }
        /// <summary>The child is drawn whole now (no cells standing in for the drawing).</summary>
        public bool DrawnWhole => !spriteHidden;
        /// <summary>A leaving cloud is drawn now as block grain (tests: never while presses come quickly).</summary>
        public bool CloudInBlocks
        {
            get
            {
                foreach (var g in outs)
                {
                    if (g == null || !g.On || g.Mode != 0) continue;
                    float p = (Time.time - g.StartAt - g.Lag) / OutTime;
                    if (p >= 0f && Mathf.Clamp01(g.Grain0 + p / 0.34f) >= 0.25f && g.Fade(Time.time) > 0.05f) return true;
                }
                return false;
            }
        }

        static Shader shader;
        static Material material;
        static readonly int StitchId = Shader.PropertyToID("_Stitch"), MoveId = Shader.PropertyToID("_StitchMove");
        static readonly int MainTexId = Shader.PropertyToID("_MainTex"), DyeTexelId = Shader.PropertyToID("_DyeTexel");

        /// <summary>The live drawing is hidden by its colour's alpha, never by forceRenderingOff (4 Dec 2026, caught on the
        /// live GPU and in the editor frame by frame): a SpriteRenderer kept out of rendering while the walk changes its
        /// drawing from one sheet page to the other draws, once shown again, the new drawing's uvs on the page it last took
        /// while hidden, for up to 7 frames (a patchwork of other drawings) until a visible page change rebinds it. At alpha
        /// 0 it keeps rendering, so its page is always its own; and the cast shadow, which follows the drawing's alpha
        /// (OchreShadowSystem, like a child fading into the shade at the home arch), leaves and comes back with the body.</summary>
        public bool LiveHidden => spriteHidden;
        float shownAlpha = 1f;
        Color BodyColor { get { var c = Sprite.color; if (spriteHidden) c.a = shownAlpha; return c; } }
        /// <summary>Tests: the sheet page each drawn copy samples, and the page its mesh's uvs belong to, for every copy drawn now.</summary>
        public IEnumerable<(Texture bound, Texture built)> DrawnCopies()
        {
            foreach (var g in outs) if (g != null && g.On && g.Mr != null && g.Mr.enabled) yield return (g.Mpb.GetTexture(MainTexId), g.Built != null ? g.Built.texture : null);
            if (inG != null && inG.On && inG.Mr != null && inG.Mr.enabled) yield return (inG.Mpb.GetTexture(MainTexId), inG.Built != null ? inG.Built.texture : null);
        }

        void HideLive()
        {
            if (spriteHidden || Sprite == null) return;
            var c = Sprite.color; shownAlpha = c.a; c.a = 0f; Sprite.color = c; spriteHidden = true;
        }

        void ShowLive()
        {
            if (!spriteHidden) return;
            spriteHidden = false;
            if (Sprite == null) return;
            // a scripted path (the home arch, the stair) owns the drawing's colour from here: it sets it every frame
            if (Body != null && Body.DrawOverride != null) return;
            var c = Sprite.color; c.a = shownAlpha; Sprite.color = c;
        }

        sealed class Ghost
        {
            public GameObject Go; public Mesh Mesh; public MeshRenderer Mr; public MaterialPropertyBlock Mpb;
            public float StartAt, Lag, Grain0; public Vector2 Travel; public bool On;
            /// <summary>The drawing this mesh was cut from: its uvs are on THAT drawing's sheet page, so the page, the normal
            /// and class textures and the dye texel bound to it are always this drawing's (4 Dec 2026: binding the drawing
            /// the walk shows now put page-1 uvs on page 0, a squashed patchwork of other drawings).</summary>
            public Sprite Built;
            public int Mode;                    // 0 leaving in cells, 2 the drawing's afterimage
            public float FadeFrom = -1f;        // a rapid press: fading out from this time
            public float Fade(float now) => FadeFrom < 0f ? 1f : Mathf.Clamp01(1f - (now - FadeFrom) / CloudFade);
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<Vector4> Cell = new List<Vector4>(); public readonly List<Vector4> Order = new List<Vector4>();
            public readonly List<Vector4> Duv = new List<Vector4>();
            public readonly List<Color> Col = new List<Color>(); public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector4> T = new List<Vector4>(); public readonly List<int> Tri = new List<int>();
        }

        readonly Ghost[] outs = new Ghost[3];
        Ghost inG;
        int nextOut;
        float startAt = -1f, lag, lastPressAt = -10f;
        Vector2 travel;
        bool scarfHidden, spriteHidden, chained;
        // boot: every drawing of this child is cut into cells a few a frame, so a press never cuts (allocates) one
        readonly List<Sprite> toCut = new List<Sprite>(256);
        int cutAt, warmFrames;
        const int CutsPerFrame = 6;

        // a drawing cut into cells once (sprite-local, unflipped): centres and the sprite's local -> atlas uv map
        sealed class Template { public Vector2[] Centre; public float Half; public Vector3 U, V; }
        static readonly Dictionary<(Sprite, int), Template> templates = new Dictionary<(Sprite, int), Template>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { templates.Clear(); }

        void Awake()
        {
            if (shader == null) shader = Resources.Load<Shader>("Shaders/OchreStitch");
            if (material == null && shader != null) material = new Material(shader) { name = "Stitch cells", hideFlags = HideFlags.DontSave };
        }

        void OnDisable() { Finish(); for (int i = 0; i < outs.Length; i++) Hide(outs[i]); Hide(inG); }

        void OnDestroy()
        {
            foreach (var g in outs) if (g != null) { if (g.Mesh != null) Destroy(g.Mesh); if (g.Go != null) Destroy(g.Go); }
            if (inG != null) { if (inG.Mesh != null) Destroy(inG.Mesh); if (inG.Go != null) Destroy(inG.Go); }
        }

        Ghost Make(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform.parent, false);   // a sibling of the body: never moved by it
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            var g = new Ghost { Go = go, Mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave }, Mpb = new MaterialPropertyBlock() };
            g.Mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = g.Mesh;
            g.Mr = go.AddComponent<MeshRenderer>();
            g.Mr.sharedMaterial = material;
            g.Mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.Mr.receiveShadows = false;
            g.Mr.enabled = false;
            return g;
        }

        static void Hide(Ghost g) { if (g != null) { g.On = false; if (g.Mr != null) g.Mr.enabled = false; } }

        /// <summary>The press: the drawing where it is drawn now leaves; call BEFORE the body is moved. travel: from where
        /// the body stood to where it will stand. delay: this child's beat after the other (Kai follows a moment later).</summary>
        public bool Begin(Vector2 travelBy, float delay)
        {
            if (material == null || Sprite == null || Sprite.sprite == null) return false;
            if (float.IsNaN(travelBy.x) || float.IsNaN(travelBy.y) || float.IsInfinity(travelBy.x) || float.IsInfinity(travelBy.y)) return false;
            bool rapid = Time.time - lastPressAt < RapidWindow;  // the player's last press (stitched or refused), NotePress
            if (rapid)
            {
                // every cloud still on its way fades out now, as it moves (nothing snaps back, no block figure stands)
                foreach (var o in outs) if (o != null && o.On && o.FadeFrom < 0f) o.FadeFrom = Time.time;
                // where they stood, the very drawing lingers and fades (the cells at rest ARE the drawing)
                var a = outs[nextOut] ??= Make($"{name} stitch (leaving {nextOut})");
                nextOut = (nextOut + 1) % outs.Length;
                a.StartAt = Time.time; a.Lag = 0f; a.Travel = travelBy; a.Grain0 = AfterAlpha; a.Mode = 2; a.FadeFrom = -1f;
                if (Build(a, travelBy)) { a.On = true; a.Mr.enabled = true; Props(a, 0f, 2f, AfterAlpha, 1f); } else Hide(a);
                Finish();                                        // drawn whole where the body lands, on this frame
                chained = false; Blinks++; Begun++;
                return true;
            }
            var g = outs[nextOut] ??= Make($"{name} stitch (leaving {nextOut})");
            nextOut = (nextOut + 1) % outs.Length;
            g.StartAt = Time.time; g.Lag = delay; g.Travel = travelBy; g.Grain0 = 0f; g.Mode = 0; g.FadeFrom = -1f;
            if (!Build(g, travelBy)) { Hide(g); return false; }
            g.On = true; g.Mr.enabled = true;
            inG ??= Make($"{name} stitch (arriving)");
            chained = Active;                                    // a press while the last stitch still arrives: whole cells
            startAt = Time.time; lag = delay; travel = travelBy; Active = true; Begun++;
            return true;
        }

        /// <summary>A press happened (stitched or refused at a wall): StitchStep calls it after acting on the press, so the
        /// next press knows whether the player is pressing quickly.</summary>
        public void NotePress() => lastPressAt = Time.time;

        /// <summary>Ready every press's work at boot (StitchStep calls it): the leaving and arriving meshes and renderers made,
        /// the stitch shader drawn once (unseen) so it is compiled before the first press, every drawing in art queued to
        /// be cut into cells a few a frame. A press then makes nothing and allocates nothing.</summary>
        public void Prewarm(CharacterArt art)
        {
            if (material == null || Sprite == null || Sprite.sprite == null) return;
            for (int i = 0; i < outs.Length; i++) outs[i] ??= Make($"{name} stitch (leaving {i})");
            inG ??= Make($"{name} stitch (arriving)");
            toCut.Clear(); cutAt = 0;
            if (art != null)
                foreach (var c in art.Clips)
                    if (c != null)
                        foreach (var d in c.Drawings)
                            if (d != null && d.Sprite != null && !toCut.Contains(d.Sprite)) toCut.Add(d.Sprite);
            // the shader's first draw compiles it (a hitch on the web): draw the arriving cells once, fully gone
            if (Build(inG, Vector2.right)) { Props(inG, -5f, 1f, 1f, 1f); inG.Mr.enabled = true; inG.On = true; warmFrames = 2; }
        }

        void Update()
        {
            if (warmFrames > 0 && --warmFrames == 0 && !Active) Hide(inG);
            if (cutAt >= toCut.Count || Sprite == null) return;
            float scaleY = Mathf.Max(1e-4f, Mathf.Abs(Sprite.transform.lossyScale.y));
            int cellKey = Mathf.RoundToInt(Mathf.Log(CellM / scaleY) / Mathf.Log(1.05f));
            for (int n = 0; n < CutsPerFrame && cutAt < toCut.Count; n++, cutAt++)
            {
                var sp = toCut[cutAt];
                if (!templates.ContainsKey((sp, cellKey))) templates[(sp, cellKey)] = Cut(sp, Mathf.Pow(1.05f, cellKey));
            }
        }

        void LateUpdate()
        {
            float now = Time.time;
            for (int i = 0; i < outs.Length; i++)
            {
                var g = outs[i];
                if (g == null || !g.On) continue;
                float fade = g.Fade(now);
                float p = (now - g.StartAt - g.Lag) / (g.Mode == 2 ? AfterTime : OutTime);
                if (p > (g.Mode == 2 ? 1f : 1.15f) || fade <= 0f) { Hide(g); continue; }
                Props(g, p, g.Mode, g.Grain0, fade);
            }
            if (!Active) return;
            float pin = (now - startAt - lag - InDelay) / InTime;
            // done, or a scripted path (the home arch, the stair) has taken the body: the drawing is its own again
            if (pin >= 1f || (Body != null && Body.DrawOverride != null)) { Finish(); return; }
            // the live drawing is the arriving one: hidden, and drawn in cells instead (rebuilt each frame from the
            // drawing the animator shows now, where the body stands now)
            HideLive();
            // the scarf goes with the body from the press frame: Shift() set it down where the body lands, and a scarf
            // shown there while the drawing still stands where it was hung in the air on its own (4 Dec 2026, live GPU)
            bool scarfOff = pin < 0.9f;
            if (Scarf != null && scarfOff != scarfHidden) { Scarf.forceRenderingOff = scarfOff; scarfHidden = scarfOff; }
            if (Shadow != null) Shadow.Fade = Mathf.Clamp01((pin - 0.4f) / 0.6f);
            if (Build(inG, travel)) { inG.On = true; inG.Mr.enabled = true; Props(inG, pin, 1f, chained ? 1f : 0f, 1f); CellCount = inG.V.Count / 4; }
            else Hide(inG);
        }

        void Finish()
        {
            Active = false;
            ShowLive();
            if (Scarf != null && scarfHidden) Scarf.forceRenderingOff = false;
            scarfHidden = false;
            if (Shadow != null) Shadow.Fade = 1f;
            Hide(inG);
        }

        void Props(Ghost g, float p, float mode, float grain0, float fade)
        {
            Sprite.GetPropertyBlock(g.Mpb);                  // the child's dyes (DyeApplier), as the sprite has them now
            // the textures of the drawing the mesh was cut from, never the one the walk shows now (another sheet page)
            var sp = g.Built != null ? g.Built : Sprite.sprite;
            if (sp != null)
            {
                var tex = sp.texture;
                g.Mpb.SetTexture(MainTexId, tex);
                if (tex != null) g.Mpb.SetVector(DyeTexelId, new Vector4(1f / tex.width, 1f / tex.height, 0f, 0f));
                int n = sp.GetSecondaryTextureCount();
                if (n > 0)
                {
                    if (secondary == null || secondary.Length < n) secondary = new SecondarySpriteTexture[n];
                    sp.GetSecondaryTextures(secondary);
                    for (int i = 0; i < n; i++) if (secondary[i].texture != null) g.Mpb.SetTexture(secondary[i].name, secondary[i].texture);
                }
            }
            g.Mpb.SetVector(StitchId, new Vector4(p, mode, grain0, CellM));
            g.Mpb.SetVector(MoveId, new Vector4(g.Travel.x, g.Travel.y, Reach, fade));
            g.Mr.SetPropertyBlock(g.Mpb);
            g.Mr.sortingLayerID = Sprite.sortingLayerID;
            g.Mr.sortingOrder = Sprite.sortingOrder;
        }
        static SecondarySpriteTexture[] secondary;

        /// <summary>The drawing the sprite shows now, where it is drawn now, as cells (world space).</summary>
        bool Build(Ghost g, Vector2 trav)
        {
            g.Travel = trav;
            var sp = Sprite.sprite;
            if (sp == null) return false;
            var m = Sprite.transform.localToWorldMatrix;
            float scaleY = Mathf.Max(1e-4f, Mathf.Abs(Sprite.transform.lossyScale.y));
            // the local cell size in 5% steps (the drawing is drawn smaller behind the well): a few templates a drawing
            int cellKey = Mathf.RoundToInt(Mathf.Log(CellM / scaleY) / Mathf.Log(1.05f));
            if (!templates.TryGetValue((sp, cellKey), out var t)) templates[(sp, cellKey)] = t = Cut(sp, Mathf.Pow(1.05f, cellKey));
            if (t == null || t.Centre.Length == 0) return false;
            g.Built = sp;
            float fx = Sprite.flipX ? -1f : 1f;
            var col = BodyColor;                                  // her own colour, never the alpha that hides her
            Vector2 dir = trav.sqrMagnitude > 1e-6f ? trav.normalized : Vector2.right;
            g.V.Clear(); g.Uv.Clear(); g.Cell.Clear(); g.Order.Clear(); g.Duv.Clear(); g.Col.Clear(); g.N.Clear(); g.T.Clear(); g.Tri.Clear();
            float h = t.Half, lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            var duv = new Vector4(t.U.x * 2f * h, t.V.x * 2f * h, t.U.y * 2f * h, t.V.y * 2f * h);   // uv across the cell along x, along y
            var nrm = new Vector3(0f, 0f, -1f); var tan = new Vector4(fx, 0f, 0f, -1f);
            Vector2 bmin = new Vector2(float.PositiveInfinity, float.PositiveInfinity), bmax = -bmin;
            for (int i = 0; i < t.Centre.Length; i++)
            {
                var c = t.Centre[i];
                Vector2 cw = m.MultiplyPoint3x4(new Vector3(c.x * fx, c.y, 0f));
                var uvc = new Vector2(t.U.x * c.x + t.U.y * c.y + t.U.z, t.V.x * c.x + t.V.y * c.y + t.V.z);
                int b = g.V.Count;
                for (int k = 0; k < 4; k++)
                {
                    float ox = (k == 1 || k == 2) ? h : -h, oy = k >= 2 ? h : -h;
                    var lc = new Vector2(c.x + ox, c.y + oy);
                    Vector3 w = m.MultiplyPoint3x4(new Vector3(lc.x * fx, lc.y, 0f));
                    g.V.Add(w);
                    g.Uv.Add(new Vector2(t.U.x * lc.x + t.U.y * lc.y + t.U.z, t.V.x * lc.x + t.V.y * lc.y + t.V.z));
                    g.Cell.Add(new Vector4(uvc.x, uvc.y, cw.x, cw.y)); g.Duv.Add(duv);
                    g.Col.Add(col); g.N.Add(nrm); g.T.Add(tan);
                }
                g.Tri.Add(b); g.Tri.Add(b + 2); g.Tri.Add(b + 1); g.Tri.Add(b); g.Tri.Add(b + 3); g.Tri.Add(b + 2);
                float d = Vector2.Dot(cw, dir); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d);
                bmin = Vector2.Min(bmin, cw); bmax = Vector2.Max(bmax, cw);
            }
            // order along the stitch (0 = the leading edge) and a seed per cell (stable for the drawing's cell)
            for (int i = 0; i < t.Centre.Length; i++)
            {
                var cw = g.Cell[i * 4]; float d = Vector2.Dot(new Vector2(cw.z, cw.w), dir);
                float k = hi > lo ? (hi - d) / (hi - lo) : 0.5f;
                float seed = Mathf.Repeat(Mathf.Sin(i * 12.9898f + 4.1f) * 43758.5453f, 1f);
                // the corner's place in its cell (unflipped: the cell's uv runs with the drawing's own x)
                g.Order.Add(new Vector4(k, seed, 0f, 0f)); g.Order.Add(new Vector4(k, seed, 1f, 0f));
                g.Order.Add(new Vector4(k, seed, 1f, 1f)); g.Order.Add(new Vector4(k, seed, 0f, 1f));
            }
            var mesh = g.Mesh;
            mesh.Clear();
            mesh.indexFormat = g.V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(g.V); mesh.SetUVs(0, g.Uv); mesh.SetUVs(1, g.Cell); mesh.SetUVs(2, g.Order); mesh.SetUVs(3, g.Duv);
            mesh.SetColors(g.Col); mesh.SetNormals(g.N); mesh.SetTangents(g.T);
            mesh.SetTriangles(g.Tri, 0, false);
            // the cells travel up to the whole stitch either way and scatter a little across it
            float reach = trav.magnitude + 1.2f;
            var size = (Vector3)(bmax - bmin) + new Vector3(reach * 2f, reach * 2f, 1f);
            mesh.bounds = new Bounds((Vector3)((bmin + bmax) * 0.5f), size);
            return true;
        }

        /// <summary>The rectangle the cells of a drawing span (sprite-local units) for a cell of side cell: the whole drawing
        /// lies inside it, or the drawing in cells would lose an edge (tests: every drawing of both children).</summary>
        public static Rect CellExtent(Sprite sp, float cell)
        {
            var t = Cut(sp, cell);
            if (t == null || t.Centre.Length == 0) return Rect.zero;
            float x0 = float.PositiveInfinity, y0 = float.PositiveInfinity, x1 = float.NegativeInfinity, y1 = float.NegativeInfinity;
            foreach (var c in t.Centre) { x0 = Mathf.Min(x0, c.x - t.Half); x1 = Mathf.Max(x1, c.x + t.Half); y0 = Mathf.Min(y0, c.y - t.Half); y1 = Mathf.Max(y1, c.y + t.Half); }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>Cut a drawing into cells of side cell (sprite-local units), keeping the cells its mesh covers.</summary>
        static Template Cut(Sprite sp, float cell)
        {
            var verts = sp.vertices; var uvs = sp.uv; var tris = sp.triangles;
            if (verts == null || verts.Length < 3) return null;
            // the sprite's local -> atlas uv map, least squares over its vertices (exact for any packing without warping)
            if (!Fit(verts, uvs, 0, out var U) || !Fit(verts, uvs, 1, out var V)) return null;
            var b = sp.bounds;
            int nx = Mathf.Max(1, Mathf.CeilToInt(b.size.x / cell)), ny = Mathf.Max(1, Mathf.CeilToInt(b.size.y / cell));
            if (nx * ny > 6000) { cell = Mathf.Sqrt(b.size.x * b.size.y / 6000f); nx = Mathf.CeilToInt(b.size.x / cell); ny = Mathf.CeilToInt(b.size.y / cell); }
            var keep = new bool[nx * ny];
            float x0 = b.min.x, y0 = b.min.y;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector2 a = verts[tris[t]], c1 = verts[tris[t + 1]], c2 = verts[tris[t + 2]];
                int ix0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(c1.x, c2.x)) - x0) / cell), 0, nx - 1);
                int ix1 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(c1.x, c2.x)) - x0) / cell), 0, nx - 1);
                int iy0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.y, Mathf.Min(c1.y, c2.y)) - y0) / cell), 0, ny - 1);
                int iy1 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(a.y, Mathf.Max(c1.y, c2.y)) - y0) / cell), 0, ny - 1);
                // every cell the triangle touches at all (3 Dec 2026: five sample points dropped the cells a hair tip or a
                // boot sole only partly covers, and the drawing in cells lost its top and bottom in a straight line)
                for (int iy = iy0; iy <= iy1; iy++)
                    for (int ix = ix0; ix <= ix1; ix++)
                    {
                        int id = iy * nx + ix; if (keep[id]) continue;
                        float bx0 = x0 + ix * cell, by0 = y0 + iy * cell;
                        if (TriBox(a, c1, c2, bx0, by0, bx0 + cell, by0 + cell)) keep[id] = true;
                    }
            }
            var list = new List<Vector2>(nx * ny / 2);
            for (int iy = 0; iy < ny; iy++)
                for (int ix = 0; ix < nx; ix++)
                    if (keep[iy * nx + ix]) list.Add(new Vector2(x0 + (ix + 0.5f) * cell, y0 + (iy + 0.5f) * cell));
            return new Template { Centre = list.ToArray(), Half = cell * 0.5f, U = U, V = V };
        }

        /// <summary>Does triangle abc overlap the box [x0, x1] x [y0, y1]? Separating axes: the box's two and the
        /// triangle's three edge normals (exact for a triangle and a box).</summary>
        static bool TriBox(Vector2 a, Vector2 b, Vector2 c, float x0, float y0, float x1, float y1)
        {
            if (Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < x0 || Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > x1) return false;
            if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < y0 || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > y1) return false;
            return !Separates(a, b, c, x0, y0, x1, y1) && !Separates(b, c, a, x0, y0, x1, y1) && !Separates(c, a, b, x0, y0, x1, y1);
        }

        /// <summary>True when the line through edge p-q has the whole box on the side away from the triangle's third vertex.</summary>
        static bool Separates(Vector2 p, Vector2 q, Vector2 other, float x0, float y0, float x1, float y1)
        {
            float nx = -(q.y - p.y), ny = q.x - p.x;
            float side = nx * (other.x - p.x) + ny * (other.y - p.y);
            if (Mathf.Abs(side) < 1e-12f) return false;                    // a degenerate triangle separates nothing
            float s = Mathf.Sign(side);
            float m = Mathf.Max(Mathf.Max(s * (nx * (x0 - p.x) + ny * (y0 - p.y)), s * (nx * (x1 - p.x) + ny * (y0 - p.y))),
                                Mathf.Max(s * (nx * (x0 - p.x) + ny * (y1 - p.y)), s * (nx * (x1 - p.x) + ny * (y1 - p.y))));
            return m < 0f;                                                  // every box corner is beyond the edge
        }


        /// <summary>uv[axis] = r.x * x + r.y * y + r.z over the sprite's vertices (normal equations, 3x3).</summary>
        static bool Fit(Vector2[] v, Vector2[] uv, int axis, out Vector3 r)
        {
            double sxx = 0, sxy = 0, syy = 0, sx = 0, sy = 0, n = v.Length, tx = 0, ty = 0, t1 = 0;
            for (int i = 0; i < v.Length; i++)
            {
                double x = v[i].x, y = v[i].y, u = axis == 0 ? uv[i].x : uv[i].y;
                sxx += x * x; sxy += x * y; syy += y * y; sx += x; sy += y; tx += x * u; ty += y * u; t1 += u;
            }
            // | sxx sxy sx | |a|   |tx|
            // | sxy syy sy | |b| = |ty|
            // | sx  sy  n  | |c|   |t1|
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
