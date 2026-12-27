using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;

namespace Ochrebound.Game.Rendering
{
    /// <summary>
    /// The street's painterly shadows (owner, 29 Nov 2026). Every shadow is drawn as COVERAGE into one single-channel target
    /// with BlendOp Max (Resources/Shaders/OchreShadowCoverage), then laid once over the paving by one quad multiplying the
    /// painting with a gouache tint (OchreShadowComposite): where Kai's and Ishia's shadows, a worker's and a giant's cross,
    /// the street darkens once, never twice. The quad sits where the contact shadows always sat (sorting order 7: over the
    /// paving, under the children and every occluder: the balustrade, the well), so a shadow is hidden behind what stands in
    /// front of it. The tiers (TierSettings.Shadows):
    ///   Eco (Contact)        the contact ovals only, merged inside the quad's own shader: no render target at all
    ///   Laptop Cool (Heroes) + Kai's and Ishia's own drawings laid along the afternoon sun (upper left: they fall right and a
    ///                        little back), height-aware (a jump lifts the shadow off and away), crisp, half resolution
    ///   Balanced (Street)    + the porter's, the artisans' and the working figures' silhouettes; shadows thrown by the
    ///                        forge, the oven and the Door's warm lights (each silhouette projected away from the fire,
    ///                        enlarged on the wall behind, fading with distance); one soft blur; leaf light under the fig
    ///   Painterly (High)     + perched birds; two blurs at full resolution (ultra-soft penumbrae); the giants' shadow
    ///                        sweeping across the street while they loom and laugh (CinemaPrint.Dread)
    /// The painted planes' drifting cloud shadows follow TierSettings.CloudShadow (global _OchreCloudCut in WorldLit).
    /// Everything moves on the world's clock (LiveClock / _OchreWorldTime): the pause holds every shadow exactly where it is.
    /// The target is allocated only on tiers that need it and released on a tier change down to Eco, on a resize or a
    /// device-pixel-ratio change (reallocated at the new size), and when the street goes (OnDestroy): never leaked.
    /// Zero allocation per frame (lists and meshes reused; each drawing's geometry read once into a cache, filled for every
    /// drawing the casters can show when the street starts). Sprite.GetVertexAttribute's NativeSlices are NOT used: their
    /// safety handle belongs to the sprite's native data and was found deallocated under the running street (29 Nov 2026:
    /// ObjectDisposedException in BuildSilhouette every frame in the editor's Play mode).
    /// Unity's ShadowCaster2D is not used: a ShadowCaster2D added at run time takes its shape from a sprite only in the
    /// editor (URP 17.6 ShadowCaster2D.Awake: the sprite provider is #if UNITY_EDITOR), the children's drawings change every
    /// frame, and each Light2D's shadow is applied in its own light pass, where it would darken on top of the sun's shadow.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class OchreShadowSystem : MonoBehaviour
    {
        // ---- the look ----
        /// <summary>The afternoon sun's lean (the key light sits upper left): a point h metres up falls h * SunSkew to the right
        /// and h * Flatten back along the paving (the walkway seen from just above).</summary>
        public const float SunSkew = 0.62f, Flatten = 0.17f;
        /// <summary>Silhouette depths in the coverage (the multiply runs in linear light, so 0.62 reads about a quarter darker on
        /// screen, the contact ovals' 0.78 plateau about 38 %: measured 29 Nov 2026 by an on/off A/B in Play mode; 0.46 read
        /// only 14 % darker, too faint for the Laptop Cool tier's "crisp" silhouettes).</summary>
        public const float KidStrength = 0.62f, FigureStrength = 0.5f, BirdStrength = 0.3f;
        /// <summary>The contact ovals' own plateaus, as their textures drew them (measured 29 Nov 2026: kid_shadow.png alpha
        /// 200/255, contact_shadow.png 150/255): the merged ovals keep the depth of the shadows the owner approved.</summary>
        public const float KidPlateau = 200f / 255f, ContactPlateau = 150f / 255f;
        public const float HearthMagnify = 0.55f, HearthStrength = 0.42f, SweepStrength = 0.32f;
        static readonly Color Cool = new Color(0.22f, 0.20f, 0.30f), Hot = new Color(0.36f, 0.22f, 0.16f);   // indigo-ochre, burnt umber

        public static OchreShadowSystem Instance { get; private set; }
        /// <summary>QA: the set in force, whether a target is allocated, its size, the casters drawn last frame.</summary>
        public static ShadowSet Active => Instance != null ? Instance.set : ShadowSet.Contact;
        public static bool HasTarget => Instance != null && Instance.rt != null;
        public static Vector2Int TargetSize => Instance != null && Instance.rt != null ? new Vector2Int(Instance.rt.width, Instance.rt.height) : Vector2Int.zero;
        public static int DrawnSilhouettes => Instance != null ? Instance.drawnSil : 0;
        public static int Contacts => Instance != null ? Instance.contacts.Count : 0;
        public static float SweepNow => Instance != null ? Instance.sweepK : 0f;

        sealed class Contact { public SpriteRenderer Sr; public GroundShadow Gs; public float Alpha, Plateau; }
        sealed class Caster
        {
            public SpriteRenderer Sr; public GroundShadow Ground; public PerchedBird Bird; public float Strength; public ShadowSet From;
            public Mesh Sun, Hearth; public Texture2D Tex;
            public readonly List<Vector3> V = new List<Vector3>(64), HV = new List<Vector3>(64);
            public readonly List<Vector2> U = new List<Vector2>(64);
            public readonly List<Color32> C = new List<Color32>(64), HC = new List<Color32>(64);
            public readonly List<int> I = new List<int>(96);
        }
        struct Hearth { public Vector2 At; public float Radius; public Transform T; public bool NightOnly; }
        /// <summary>A drawing's mesh as the sprite describes it (local units around the pivot) and its page, read once: in a
        /// player Sprite.texture builds a new managed wrapper on a call (measured 29 Nov 2026: ~2 x 24 B a frame).</summary>
        sealed class Geo { public Vector2[] V, U; public ushort[] T; public Texture2D Tex; }
        readonly Dictionary<Sprite, Geo> geo = new Dictionary<Sprite, Geo>(2048);
        /// <summary>QA: drawings whose geometry is cached, and how many had to be read after the street started (0 when the
        /// prewarm saw every drawing; each late read allocates once).</summary>
        public static int CachedDrawings => Instance != null ? Instance.geo.Count : 0;
        public static int LateDrawings => Instance != null ? Instance.lateReads : 0;
        int lateReads; bool prewarmed;

        Geo GeoOf(Sprite sp)
        {
            if (geo.TryGetValue(sp, out var g)) return g;
            g = new Geo { V = sp.vertices, U = sp.uv, T = sp.triangles, Tex = sp.texture };
            geo[sp] = g;
            if (prewarmed) lateReads++;
            return g;
        }

        void Prewarm(Sprite sp) { if (sp != null) GeoOf(sp); }

        readonly List<Contact> contacts = new List<Contact>();
        readonly List<Caster> casters = new List<Caster>();
        readonly List<Hearth> hearths = new List<Hearth>(3);
        ShadowSet set = ShadowSet.Contact;
        Camera cam; RenderTexture rt, tmp; Material coverMat, compMat, dappleMat;
        float reduce = 1f;                             // the coverage's size under the canvas's (EnsureTargets)
        static bool QaShadowFull => LaunchArgs.Value("ochre-shadow-full") == "1";
        MeshRenderer comp, dapple; Mesh compMesh, bandMesh, dappleMesh;
        CommandBuffer cmd; MaterialPropertyBlock mpb;
        readonly Vector4[] ell = new Vector4[8]; readonly Vector4[] ellA = new Vector4[2]; readonly Vector4[] warm = new Vector4[3];
        readonly List<Rect> soft = new List<Rect>(32);   // where a shadow lies this frame, with its penumbra: whole pixels of the coverage
        readonly List<Vector3> sv = new List<Vector3>(128); readonly List<int> si = new List<int>(192);
        Mesh softMesh; readonly Plane[] frustum = new Plane[6]; readonly bool[] laid = new bool[LaidX * LaidY];
        const int LaidX = 32, LaidY = 18;                // the composite's cells
        readonly List<Vector3> qv = new List<Vector3>(4); readonly List<Vector2> qu = new List<Vector2>(4); readonly List<Color32> qc = new List<Color32>(4);
        int drawnSil, lastW, lastH, ellN; float sweepK, sweepT0 = -1f;
        Rect view;                                     // the camera's world rect this frame (the coverage's frame)

        static readonly int TexId = Shader.PropertyToID("_OchreShTex"), RectId = Shader.PropertyToID("_OchreShRect"),
            EllId = Shader.PropertyToID("_OchreShEll"), EllAId = Shader.PropertyToID("_OchreShEllA"), EllNId = Shader.PropertyToID("_OchreShEllN"),
            WarmId = Shader.PropertyToID("_OchreShWarm"), CoolId = Shader.PropertyToID("_OchreShCool"), HotId = Shader.PropertyToID("_OchreShHot"),
            MainTexId = Shader.PropertyToID("_MainTex"), BlurId = Shader.PropertyToID("_BlurStep"), CloudCutId = Shader.PropertyToID("_OchreCloudCut"),
            StrengthId = Shader.PropertyToID("_Strength"), ScaleId = Shader.PropertyToID("_Scale"),
            LiveId = Shader.PropertyToID("_OchreShLive"), DappleId = Shader.PropertyToID("_OchreDapple"), DappleRectId = Shader.PropertyToID("_OchreDappleRect"),   // for the menu's standing street (OchreStreetShade.hlsl)
            MatV = Shader.PropertyToID("unity_MatrixV"), MatP = Shader.PropertyToID("glstate_matrix_projection"), MatVP = Shader.PropertyToID("unity_MatrixVP");
        const int PassSil = 0, PassOval = 1, PassBand = 2, PassBlur = 3, PassSoft = 4;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null) return;
            var go = new GameObject("Ochrebound shadows");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<OchreShadowSystem>();
        }

        void Awake()
        {
            Instance = this;
            var cs = Resources.Load<Shader>("Shaders/OchreShadowCoverage");
            var ps = Resources.Load<Shader>("Shaders/OchreShadowComposite");
            var ds = Resources.Load<Shader>("Shaders/OchreCanopyDapple");
            if (cs == null || ps == null || ds == null)
            {
                Debug.LogError("[Ochrebound] Resources/Shaders/OchreShadow* are missing: the street keeps its old contact shadows");
                enabled = false; return;
            }
            coverMat = new Material(cs) { name = "Shadow coverage (live)", hideFlags = HideFlags.HideAndDontSave };
            compMat = new Material(ps) { name = "Shadow composite (live)", hideFlags = HideFlags.HideAndDontSave };
            dappleMat = new Material(ds) { name = "Fig leaf light (live)", hideFlags = HideFlags.HideAndDontSave };
            cmd = new CommandBuffer { name = "Ochrebound shadow coverage" };
            mpb = new MaterialPropertyBlock();
            bandMesh = NewDynamicMesh("Shadow band"); softMesh = NewDynamicMesh("Shadow penumbrae");
            Shader.SetGlobalColor(CoolId, Cool); Shader.SetGlobalColor(HotId, Hot);
            Collect();
            BuildComposite();
            BuildDapple();
            PerformanceGovernor.Changed += Apply;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            Apply();
        }

        void OnDestroy()
        {
            PerformanceGovernor.Changed -= Apply;
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            ReleaseTargets();
            foreach (var c in contacts) if (c.Gs != null) c.Gs.Draw = true; else if (c.Sr != null) c.Sr.enabled = true;
            foreach (var c in casters) { if (c.Sun != null) Destroy(c.Sun); if (c.Hearth != null) Destroy(c.Hearth); }
            foreach (var om in ovalPool) Destroy(om);
            if (bandMesh != null) Destroy(bandMesh); if (softMesh != null) Destroy(softMesh); if (compMesh != null) Destroy(compMesh); if (dappleMesh != null) Destroy(dappleMesh);
            if (coverMat != null) Destroy(coverMat); if (compMat != null) Destroy(compMat); if (dappleMat != null) Destroy(dappleMat);
            cmd?.Release();
            Shader.SetGlobalFloat(CloudCutId, 0f); Shader.SetGlobalVector(DappleId, Vector4.zero);
            if (Instance == this) Instance = null;
        }

        static Mesh NewDynamicMesh(string name) { var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave }; m.MarkDynamic(); return m; }

        /// <summary>The street's casters, found once (the street is built once; its figures never come and go).</summary>
        void Collect()
        {
            foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
            {
                if (sr.gameObject.name != "Contact shadow") continue;
                var gs = sr.GetComponent<GroundShadow>();
                float plateau = sr.sprite != null && sr.sprite.name.StartsWith("kid_shadow") ? KidPlateau : ContactPlateau;
                contacts.Add(new Contact { Sr = sr, Gs = gs, Alpha = sr.color.a, Plateau = plateau });
                if (gs != null) gs.Draw = false; else sr.enabled = false;   // the composite draws it now, merged
            }
            foreach (var pc in FindObjectsByType<PlatformerController>(FindObjectsInactive.Exclude))
            {
                var vis = pc.Visual != null ? pc.Visual.GetComponent<SpriteRenderer>() : null;
                if (vis == null) continue;
                var gs = pc.GetComponentInChildren<GroundShadow>(true);
                casters.Add(new Caster { Sr = vis, Ground = gs, Strength = KidStrength, From = ShadowSet.Heroes });
                var anim = pc.GetComponentInChildren<FrameAnimator>(true);          // every drawing the child can show
                if (anim != null && anim.Art != null)
                    foreach (var clip in anim.Art.Clips) foreach (var d in clip.Drawings) Prewarm(d.Sprite);
            }
            foreach (var fa in FindObjectsByType<FlipbookActor>(FindObjectsInactive.Include))
            {
                var sr = fa.GetComponent<SpriteRenderer>(); if (sr == null) continue;
                casters.Add(new Caster { Sr = sr, Strength = FigureStrength, From = ShadowSet.Street });
                if (fa.Frames != null) foreach (var f in fa.Frames) Prewarm(f);
            }
            foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
                if (sr.gameObject.name.StartsWith("Porter")) casters.Add(new Caster { Sr = sr, Strength = FigureStrength, From = ShadowSet.Street });
            foreach (var pr in FindObjectsByType<PorterRoutine>(FindObjectsInactive.Include))   // his five clips, every drawing
            {
                if (pr.Walk != null) foreach (var f in pr.Walk) Prewarm(f);
                if (pr.Drop != null) foreach (var f in pr.Drop) Prewarm(f);
                if (pr.Empty != null) foreach (var f in pr.Empty) Prewarm(f);
                if (pr.Lift != null) foreach (var f in pr.Lift) Prewarm(f);
                if (pr.Rest != null) foreach (var f in pr.Rest) Prewarm(f);
            }
            foreach (var pb in FindObjectsByType<PerchedBird>(FindObjectsInactive.Include))
            {
                var sr = pb.GetComponent<SpriteRenderer>(); if (sr == null) continue;
                casters.Add(new Caster { Sr = sr, Bird = pb, Strength = BirdStrength, From = ShadowSet.Painterly });
                if (pb.FlapFrames != null) foreach (var f in pb.FlapFrames) Prewarm(f);
            }
            foreach (var c in casters) Prewarm(c.Sr.sprite);                            // and whatever each shows now
            prewarmed = true;
            foreach (var c in casters) { c.Sun = NewDynamicMesh("Shadow of " + c.Sr.name); c.Hearth = NewDynamicMesh("Hearth shadow of " + c.Sr.name); }
            foreach (var l in FindObjectsByType<Light2D>(FindObjectsInactive.Exclude))
            {
                string n = l.gameObject.name;
                if (n == "Forge fire" || n == "Oven fire" || n == "The Door's warmth")
                    hearths.Add(new Hearth { At = l.transform.position, Radius = Mathf.Max(2.4f, l.pointLightOuterRadius * 1.25f) });
                // the street's lanterns throw the children's shadows too, but only at night, when they are the light (round
                // 4); they hang on swinging chains, so the lantern's own transform is followed
                else if (n == "Lantern flame")
                    hearths.Add(new Hearth { At = l.transform.position, Radius = 5.5f, T = l.transform, NightOnly = true });
            }
            // the warm rims: the forge and the oven (the Door's warmth is a soft glow, its shade stays cool)
            int k = 0;
            foreach (var l in FindObjectsByType<Light2D>(FindObjectsInactive.Exclude))
                if (k < 3 && (l.gameObject.name == "Forge fire" || l.gameObject.name == "Oven fire"))
                    warm[k++] = new Vector4(l.transform.position.x, l.transform.position.y, Mathf.Max(2.2f, l.pointLightOuterRadius * 1.4f), 0.85f);
            for (; k < 3; k++) warm[k] = Vector4.zero;
            Shader.SetGlobalVectorArray(WarmId, warm);
            Debug.Log($"[Ochrebound] shadows: {contacts.Count} contact, {casters.Count} figures, {hearths.Count} hearth lights, {geo.Count} drawings cached");
        }

        void BuildComposite()
        {
            var go = new GameObject("Shadow composite");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = compMesh = NewDynamicMesh("Shadow composite quad");
            comp = go.AddComponent<MeshRenderer>(); comp.sharedMaterial = compMat;
            comp.shadowCastingMode = ShadowCastingMode.Off; comp.receiveShadows = false;
            // the children's own contact-shadow place (7): over the paving, under the children (9, 10) and every occluder. Not
            // simply the first contact found: that was the porter's (21, above the children; caught 29 Nov 2026 in Play mode)
            SpriteRenderer kid = null;
            foreach (var c in contacts)
                if (c.Sr != null && c.Sr.GetComponentInParent<PlatformerController>() != null && (kid == null || c.Sr.sortingOrder < kid.sortingOrder)) kid = c.Sr;
            if (kid == null) Debug.LogWarning("[Ochrebound] shadows: no child's contact shadow found; the composite takes order 7 on the default layer");
            comp.sortingLayerID = kid != null ? kid.sortingLayerID : 0;
            comp.sortingOrder = kid != null ? kid.sortingOrder : 7;
        }

        void BuildDapple()
        {
            // Place dappled leaf shade under the Door's fig (x ~ 13.8 m), never over Panel 4's High Parapet vista (x ~ 40.5 m)
            var door = GameObject.Find("The Door's warmth");
            float cx = door != null ? door.transform.position.x + 0.25f : 13.8f;
            float ground = float.NaN;
            foreach (var c in contacts) if (c.Gs != null) { ground = c.Gs.transform.position.y; break; }
            if (float.IsNaN(ground)) ground = 2.0f;
            var go = new GameObject("Leaf light under the fig");
            go.transform.SetParent(transform, false);
            dappleMesh = new Mesh { name = "Fig leaf light quad", hideFlags = HideFlags.HideAndDontSave };
            float x0 = cx - 3.0f, x1 = cx + 2.8f, y0 = ground - 0.35f, y1 = ground + 3.2f;
            Shader.SetGlobalVector(DappleRectId, new Vector4(x0, y0, 1f / (x1 - x0), 1f / (y1 - y0)));
            dappleMesh.SetVertices(new List<Vector3> { new Vector3(x0, y0), new Vector3(x1, y0), new Vector3(x1, y1), new Vector3(x0, y1) });
            dappleMesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            dappleMesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            dappleMesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = dappleMesh;
            dapple = go.AddComponent<MeshRenderer>(); dapple.sharedMaterial = dappleMat;
            dapple.shadowCastingMode = ShadowCastingMode.Off; dapple.receiveShadows = false;
            dapple.sortingLayerID = comp.sortingLayerID; dapple.sortingOrder = 10;   // over the children (9), under every occluder (15+)
            dappleMat.SetFloat(StrengthId, 0.12f);
        }

        /// <summary>The tier's set (PerformanceGovernor.Changed): targets made or released, keywords, the cloud share.</summary>
        void Apply()
        {
            var t = PerformanceGovernor.Current;
            set = t.Shadows;
            Shader.SetGlobalFloat(CloudCutId, 1f - Mathf.Clamp01(t.CloudShadow));
            if (set == ShadowSet.Contact) { ReleaseTargets(); compMat.DisableKeyword("_OCHRE_SH_TARGET"); drawnSil = 0; }   // Eco draws none
            else compMat.EnableKeyword("_OCHRE_SH_TARGET");
            if (dapple != null) dapple.enabled = set >= ShadowSet.Street;
            lastW = lastH = -1;                                                    // re-size the target on the next frame
        }

        void ReleaseTargets()
        {
            Shader.SetGlobalFloat(LiveId, 0f);
            if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
            if (tmp != null) { tmp.Release(); Destroy(tmp); tmp = null; }
        }

        void EnsureTargets()
        {
            if (cam == null) return;
            // Painterly: the coverage at the SCREEN's own resolution. A chosen Painterly High draws the web canvas at twice the
            // screen's pixels (PerformanceGovernor.CanvasScale), and the coverage with its two blurs followed it to four times
            // the screen's pixels (1.1 ms a frame on a GTX 1660 Ti, 13 Dec 2026) for soft shadows the browser then halves. The
            // blur's radius is divided by the same factor (OnBeginCamera), so its reach in uv, and the penumbra on screen, are as
            // before. ?ochre-shadow-full=1 keeps the whole canvas for a QA A/B
            reduce = set == ShadowSet.Painterly && !QaShadowFull ? Mathf.Max(1f, PerformanceGovernor.CanvasScale) : 1f;
            // Keep the same coverage through PageHold and play. A separate 1080p
            // title cap replaced both shadow targets on the last tick of a 4K entry.
            float k = set == ShadowSet.Painterly ? 1f / reduce : 0.5f;
            int w = Mathf.Max(64, Mathf.RoundToInt(cam.pixelWidth * k)), h = Mathf.Max(64, Mathf.RoundToInt(cam.pixelHeight * k));
            if (rt != null && w == lastW && h == lastH) return;
            ReleaseTargets();                                                      // a resize or a DPR change: the old size goes
            // one channel (R8; WebGL 2 renders to it); a device without R8 targets gets RGBA8 with only red used
            var fmt = SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Render) ? GraphicsFormat.R8_UNorm : GraphicsFormat.R8G8B8A8_UNorm;
            rt = new RenderTexture(w, h, fmt, GraphicsFormat.None) { name = "Shadow coverage", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false };
            rt.Create();
            if (set >= ShadowSet.Street)
            {
                tmp = new RenderTexture(w, h, rt.graphicsFormat, GraphicsFormat.None) { name = "Shadow coverage (blur)", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false };
                tmp.Create();
            }
            Shader.SetGlobalTexture(TexId, rt); Shader.SetGlobalFloat(LiveId, 1f);
            lastW = w; lastH = h;
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            // the camera's world rect (orthographic street camera), with a margin for silhouettes reaching in from the sides
            float hh = cam.orthographicSize, hw = hh * cam.aspect;
            Vector3 c = cam.transform.position;
            view = new Rect(c.x - hw, c.y - hh, hw * 2f, hh * 2f);
            // the composite quad covers the view
            qv.Clear(); qv.Add(new Vector3(view.xMin, view.yMin)); qv.Add(new Vector3(view.xMax, view.yMin)); qv.Add(new Vector3(view.xMax, view.yMax)); qv.Add(new Vector3(view.xMin, view.yMax));
            compMesh.Clear(); compMesh.SetVertices(qv); compMesh.SetTriangles(Quad, 0);      // the whole view; Lay() cuts it to where a shadow lies
            compMesh.bounds = new Bounds(new Vector3(view.center.x, view.center.y, 0f), new Vector3(view.width, view.height, 26f));   // (deep enough for the menu's standing street, MenuStreet)
            // the contact ovals (all tiers): from each contact shadow as GroundShadow placed it this frame
            int n = 0;
            ellA[0] = ellA[1] = Vector4.zero;
            for (int i = 0; i < contacts.Count && n < 8; i++)
            {
                var ct = contacts[i];
                // held off the screen (the street under the High Parapet's view: RenderHolds) is not there to cast an oval
                if (ct.Sr == null || !ct.Sr.gameObject.activeInHierarchy || RenderHolds.Held(ct.Sr)) continue;
                if (ct.Gs != null && !ct.Gs.Grounded) continue;
                var b = SpriteBoundsWorld(ct.Sr);
                ell[n] = new Vector4(b.center.x, b.center.y, b.extents.x, b.extents.y);
                float a = (ct.Gs != null ? ct.Sr.color.a : ct.Alpha) * ct.Plateau;   // GroundShadow fades it with the jump
                if (n < 4) ellA[0][n] = a; else ellA[1][n - 4] = a;
                n++;
            }
            ellN = n;
            Shader.SetGlobalVectorArray(EllId, ell); Shader.SetGlobalVectorArray(EllAId, ellA); Shader.SetGlobalFloat(EllNId, n);
            Shader.SetGlobalVector(RectId, new Vector4(view.xMin, view.yMin, 1f / view.width, 1f / view.height));
            var sl = SceneLighting.Instance;
            Shader.SetGlobalColor(CoolId, sl != null ? sl.ShadowCool : Cool);
            Shader.SetGlobalColor(HotId, sl != null ? sl.ShadowHot : Hot);
            if (dapple != null)
            {
                bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
                dapple.enabled = set >= ShadowSet.Street && !onParapet;
                if (dapple.enabled && dappleMat != null)
                    dappleMat.SetFloat(StrengthId, 0.12f * (sl != null ? sl.ShadowAlphaScale : 1f));
                Shader.SetGlobalVector(DappleId, dapple.enabled && dappleMat != null ? new Vector4(dappleMat.GetFloat(StrengthId), dappleMat.GetFloat(ScaleId), 0f, 0f) : Vector4.zero);
            }
            // a giant's shadow (Painterly High): starts when a giant begins to laugh, crosses the street in ~7 s of world time
            float dread = CinemaPrint.Dread, now = LiveClock.Time;
            if (set == ShadowSet.Painterly && dread > 0.05f) { if (sweepT0 < 0f) sweepT0 = now; }
            else if (dread <= 0.02f) sweepT0 = -1f;
            sweepK = sweepT0 >= 0f ? Mathf.Clamp01((now - sweepT0) / 7f) : 0f;
        }

        static readonly int[] Quad = { 0, 1, 2, 0, 2, 3 };

        static Bounds SpriteBoundsWorld(SpriteRenderer sr)
        {
            var lb = sr.sprite != null ? sr.sprite.bounds : new Bounds(Vector3.zero, Vector3.one * 0.5f);
            var m = sr.transform.localToWorldMatrix;
            Vector3 a = m.MultiplyPoint3x4(lb.min), b = m.MultiplyPoint3x4(lb.max);
            return new Bounds((a + b) * 0.5f, new Vector3(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y), 0f));
        }

        // The five-tap blur cannot create coverage outside the source geometry plus two steps per axis per pass: `reach` pixels of
        // the coverage round every shadow hold all of it. Worked out in world space, without touching Mesh.vertices or a readback.
        void Include(Vector2 min, Vector2 max, int reach)
        {
            if (max.x < view.xMin || min.x > view.xMax || max.y < view.yMin || min.y > view.yMax) return;
            float sx = rt.width / view.width, sy = rt.height / view.height;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - view.xMin) * sx) - reach), y0 = Mathf.Max(0, Mathf.FloorToInt((min.y - view.yMin) * sy) - reach);
            int x1 = Mathf.Min(rt.width, Mathf.CeilToInt((max.x - view.xMin) * sx) + reach), y1 = Mathf.Min(rt.height, Mathf.CeilToInt((max.y - view.yMin) * sy) + reach);
            if (x1 > x0 && y1 > y0) soft.Add(Rect.MinMaxRect(x0, y0, x1, y1));
        }

        void Include(List<Vector3> vertices, int reach)
        {
            if (vertices.Count == 0) return;
            Vector2 min = vertices[0], max = min;
            for (int i = 1; i < vertices.Count; i++) { min = Vector2.Min(min, vertices[i]); max = Vector2.Max(max, vertices[i]); }
            Include(min, max, reach);
        }

        // One quad round every shadow, in the street's metres. Where two of them overlap the blur writes the same value twice (it reads
        // the other target, never the one it draws into); where the quads together are more than the target, one covers it all.
        void SoftQuads()
        {
            float sum = 0f; for (int i = 0; i < soft.Count; i++) sum += soft[i].width * soft[i].height;
            if (sum > rt.width * (float)rt.height) { soft.Clear(); soft.Add(new Rect(0f, 0f, rt.width, rt.height)); }
            float mx = view.width / rt.width, my = view.height / rt.height; sv.Clear(); si.Clear();
            for (int i = 0; i < soft.Count; i++)
                Quads(view.xMin + soft[i].xMin * mx, view.yMin + soft[i].yMin * my, view.xMin + soft[i].xMax * mx, view.yMin + soft[i].yMax * my);
            softMesh.Clear(); softMesh.SetVertices(sv); softMesh.SetTriangles(si, 0, false);
            softMesh.bounds = new Bounds(new Vector3(view.center.x, view.center.y), new Vector3(view.width + 2f, view.height + 2f, 1f));
        }

        void Quads(float x0, float y0, float x1, float y1)
        {
            int n = sv.Count; sv.Add(new Vector3(x0, y0)); sv.Add(new Vector3(x1, y0)); sv.Add(new Vector3(x1, y1)); sv.Add(new Vector3(x0, y1));
            si.Add(n); si.Add(n + 1); si.Add(n + 2); si.Add(n); si.Add(n + 2); si.Add(n + 3);
        }

        // The composite multiplies by one wherever the coverage is empty: only the cells of the view that hold a shadow are drawn, each
        // once (cells side by side share their corners to the bit, so no seam and no pixel darkened twice).
        void Lay()
        {
            System.Array.Clear(laid, 0, laid.Length); float cx = (float)LaidX / rt.width, cy = (float)LaidY / rt.height;
            for (int i = 0; i < soft.Count; i++)
            {
                int x0 = Mathf.Clamp((int)(soft[i].xMin * cx), 0, LaidX - 1), x1 = Mathf.Clamp((int)(soft[i].xMax * cx), 0, LaidX - 1), y0 = Mathf.Clamp((int)(soft[i].yMin * cy), 0, LaidY - 1), y1 = Mathf.Clamp((int)(soft[i].yMax * cy), 0, LaidY - 1);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) laid[y * LaidX + x] = true;
            }
            sv.Clear(); si.Clear(); float w = view.width / LaidX, h = view.height / LaidY;
            for (int y = 0; y < LaidY; y++) for (int x = 0; x < LaidX; x++)
                if (laid[y * LaidX + x]) Quads(view.xMin + x * w, view.yMin + y * h, view.xMin + (x + 1) * w, view.yMin + (y + 1) * h);
            var all = compMesh.bounds; compMesh.Clear(); compMesh.SetVertices(sv); compMesh.SetTriangles(si, 0, false); compMesh.bounds = all;
        }

        void Blur(RenderTexture source, RenderTexture dest, Vector4 step)
        {
            cmd.SetGlobalVector(BlurId, step);
            if (QaShadowFull) { cmd.Blit(source, dest, coverMat, PassBlur); return; }      // the QA reference: the whole target, as it was
            cmd.SetRenderTarget(dest, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            cmd.ClearRenderTarget(false, true, Color.clear);                               // a moving shadow must leave clear pixels
            mpb.SetTexture(MainTexId, source); cmd.DrawMesh(softMesh, Matrix4x4.identity, coverMat, 0, PassSoft, mpb);
        }

        void OnBeginCamera(ScriptableRenderContext ctx, Camera c)
        {
            if (c != cam || set == ShadowSet.Contact || !isActiveAndEnabled) return;
            EnsureTargets();
            if (rt == null) return;
            // The menu's turned camera may not have the paving in its view at all, and the vista holds it off the screen: then nobody
            // reads the coverage.
            if (comp.forceRenderingOff) return;                                      // (a hold, unless the renderer is lent out: RenderHolds)
            GeometryUtility.CalculateFrustumPlanes(c, frustum); if (!GeometryUtility.TestPlanesAABB(frustum, comp.bounds)) return;
            int passes = set == ShadowSet.Painterly ? 2 : 1;
            // Round out each pass separately for bilinear filtering, then
            // leave two pixels for subpixel positions and rasterization.
            int reach = (tmp == null ? 0 : passes == 2 ? Mathf.CeilToInt(3f / reduce) + Mathf.CeilToInt(5f / reduce) : 2) + 2;
            soft.Clear();
            cmd.Clear();
            cmd.SetRenderTarget(rt);
            cmd.ClearRenderTarget(false, true, Color.clear);
            // the coverage is drawn with an orthographic view of exactly the composite's world rect
            var viewM = Matrix4x4.TRS(new Vector3(view.center.x, view.center.y, -10f), Quaternion.identity, new Vector3(1f, 1f, -1f)).inverse;
            var proj = Matrix4x4.Ortho(-view.width * 0.5f, view.width * 0.5f, -view.height * 0.5f, view.height * 0.5f, 0.01f, 100f);
            // set as URP sets its own (RenderingUtils.SetViewAndProjectionMatrices): the GPU projection for a render target, so
            // the coverage is upright for a plain uv lookup on every graphics API (the composite samples it by world rect)
            var gpu = GL.GetGPUProjectionMatrix(proj, true);
            cmd.SetGlobalMatrix(MatV, viewM); cmd.SetGlobalMatrix(MatP, gpu); cmd.SetGlobalMatrix(MatVP, gpu * viewM);
            drawnSil = 0;
            // contact ovals into the same coverage (one pooled mesh per oval: a command buffer refers to meshes, it does not copy them)
            for (int i = 0; i < ellN; i++)
            {
                var e = ell[i]; float a = i < 4 ? ellA[0][i] : ellA[1][i - 4];
                var om = OvalMesh(i);
                QuadMesh(om, e.x - e.z, e.y - e.w, e.x + e.z, e.y + e.w, -1f, -1f, 1f, 1f, a);
                Include(new Vector2(e.x - e.z, e.y - e.w), new Vector2(e.x + e.z, e.y + e.w), reach);
                cmd.DrawMesh(om, Matrix4x4.identity, coverMat, 0, PassOval);
            }
            for (int i = 0; i < casters.Count; i++)
            {
                var c2 = casters[i];
                if (c2.From > set || !RenderHolds.Drawn(c2.Sr) || c2.Sr.sprite == null) continue;   // a figure not drawn casts nothing
                if (c2.Bird != null && !c2.Bird.Perched) continue;                         // airborne birds do not cast a cornice shadow in mid-air
                if (c2.From == ShadowSet.Heroes && comp != null && c2.Sr.sortingOrder <= comp.sortingOrder) continue;   // inside HomeArch: behind composite quad
                var bb = SpriteBoundsWorld(c2.Sr);
                if (bb.max.x < view.xMin - 3f || bb.min.x > view.xMax + 3f) continue;     // off screen: no shadow to draw
                float ground = c2.Ground != null && c2.Ground.Grounded ? c2.Ground.GroundY : bb.min.y;
                if (!BuildSilhouette(c2, ground) || c2.Tex == null) continue;
                mpb.SetTexture(MainTexId, c2.Tex);
                cmd.DrawMesh(c2.Sun, Matrix4x4.identity, coverMat, 0, PassSil, mpb);
                drawnSil++;
                if (c2.C.Count > 0 && c2.C[0].a != 0) Include(c2.V, reach);
                if (set >= ShadowSet.Street && c2.HV.Count > 0)
                {
                    Include(c2.HV, reach);
                    cmd.DrawMesh(c2.Hearth, Matrix4x4.identity, coverMat, 0, PassSil, mpb);
                }
            }
            if (set == ShadowSet.Painterly && sweepK > 0f && sweepK < 1f)
            {   // the band (as wide as the view) crossing from the left edge to beyond the right
                float bw = view.width * 0.9f, x = Mathf.Lerp(view.xMin - bw, view.xMax, sweepK);
                float g = view.yMin, top = view.yMin + view.height * 0.85f;
                QuadMesh(bandMesh, x, g, x + bw, top, 0f, 0f, 1f, 1f, SweepStrength * Mathf.Clamp01(CinemaPrint.Dread));
                Include(new Vector2(x, g), new Vector2(x + bw, top), reach);
                cmd.DrawMesh(bandMesh, Matrix4x4.identity, coverMat, 0, PassBand);
            }
            if (tmp != null && soft.Count > 0)
            {   // the penumbra: one separable Gaussian on Balanced, two (wider) on Painterly High
                SoftQuads();
                for (int p = 0; p < passes; p++)
                {
                    float r = set == ShadowSet.Painterly ? (1.5f + p) / reduce : 1f;     // the same reach on screen at any coverage size
                    Blur(rt, tmp, new Vector4(r / rt.width, 0f, 1f / rt.width, 1f / rt.height));
                    Blur(tmp, rt, new Vector4(0f, r / rt.height, 1f / rt.width, 1f / rt.height));
                }
            }
            if (!QaShadowFull) Lay();
            ctx.ExecuteCommandBuffer(cmd);
            cmd.Clear();
        }

        // the ovals need one mesh per draw within a frame (a command buffer keeps a reference, not a copy, of the mesh)
        readonly List<Mesh> ovalPool = new List<Mesh>(8);
        Mesh OvalMesh(int i)
        {
            while (ovalPool.Count <= i) ovalPool.Add(NewDynamicMesh("Shadow oval " + ovalPool.Count));
            return ovalPool[i];
        }

        void QuadMesh(Mesh m, float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, float alpha)
        {
            byte a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(alpha));
            qv.Clear(); qv.Add(new Vector3(x0, y0)); qv.Add(new Vector3(x1, y0)); qv.Add(new Vector3(x1, y1)); qv.Add(new Vector3(x0, y1));
            qu.Clear(); qu.Add(new Vector2(u0, v0)); qu.Add(new Vector2(u1, v0)); qu.Add(new Vector2(u1, v1)); qu.Add(new Vector2(u0, v1));
            qc.Clear(); for (int k = 0; k < 4; k++) qc.Add(new Color32(255, 255, 255, a));
            m.SetVertices(qv); m.SetUVs(0, qu); m.SetColors(qc);
            if (m.GetIndexCount(0) == 0) m.SetTriangles(Quad, 0);
            m.bounds = new Bounds(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f), new Vector3(Mathf.Abs(x1 - x0) + 1f, Mathf.Abs(y1 - y0) + 1f, 1f));
        }

        /// <summary>The figure's own drawing laid on the ground along the sun (and, on Street and up, thrown by any hearth
        /// within reach): its vertices from the cached drawing (no allocation), flipped as the renderer flips them,
        /// then projected; the strength fades with the height of a jump.</summary>
        bool BuildSilhouette(Caster c, float ground)
        {
            var g = GeoOf(c.Sr.sprite);
            c.Tex = g.Tex;
            var pos = g.V; var uv = g.U; var idx = g.T;
            if (pos == null || idx == null || pos.Length == 0 || idx.Length == 0) return false;
            var m = c.Sr.transform.localToWorldMatrix;
            float fx = c.Sr.flipX ? -1f : 1f, fy = c.Sr.flipY ? -1f : 1f;
            float feet = float.PositiveInfinity;
            c.V.Clear(); c.U.Clear(); c.C.Clear(); c.I.Clear(); c.HV.Clear(); c.HC.Clear();
            for (int i = 0; i < pos.Length; i++)
            {
                var lp = new Vector3(pos[i].x * fx, pos[i].y * fy, 0f);
                var w = m.MultiplyPoint3x4(lp);
                if (w.y < feet) feet = w.y;
                c.V.Add(w); c.U.Add(uv[i]);
            }
            float lift = Mathf.Max(0f, feet - ground);
            float fade = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(lift / 1.2f));
            var sl = SceneLighting.Instance;
            float skew = sl != null ? sl.ShadowSkew : SunSkew;
            float sunScale = sl != null ? sl.ShadowAlphaScale : 1f;
            // a child's drawing fading into the shade (World.HomeArch) takes its shadow with it
            float own = c.From == ShadowSet.Heroes ? c.Sr.color.a : 1f;
            byte a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(c.Strength * fade * own * sunScale));
            // the hearth that reaches this figure most (Street and up)
            int hi = -1; float hk = 0f; Vector2 hAt = Vector2.zero;
            float night = Ochrebound.Game.World.SceneLighting.Night;
            if (set >= ShadowSet.Street)
                for (int h = 0; h < hearths.Count; h++)
                {
                    var hh = hearths[h];
                    if (hh.NightOnly && night <= 0f) continue;                  // by day exactly the three fires as before
                    var at = hh.T != null ? (Vector2)hh.T.position : hh.At;
                    float d = Vector2.Distance(new Vector2(m.m03, feet), at);
                    float k = (1f - d / hh.Radius) * (hh.NightOnly ? night : 1f);
                    if (k > hk) { hk = k; hi = h; hAt = at; }
                }
            for (int i = 0; i < c.V.Count; i++)
            {
                var w = c.V[i];
                float up = w.y - ground;
                if (hi >= 0)
                {
                    var L = hAt;
                    if (hearths[hi].NightOnly)
                    {   // a lantern hangs overhead, in front of the wall: the figure's shadow lies on the wall just behind it,
                        // pushed aside away from the lamp and a touch lower, feet kept to the ground (round 4); a gentler
                        // falloff than a fire's, as a lamp's light reaches further
                        c.HV.Add(new Vector3(w.x + (w.x - L.x) * 0.85f, ground + up * 1.04f, 0f));
                        c.HC.Add(new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(HearthStrength * 2.3f * hk * fade * own))));
                    }
                    else
                    {   // thrown away from the fire and enlarged on the wall behind
                        c.HV.Add(new Vector3(w.x + (w.x - L.x) * HearthMagnify, w.y + (w.y - L.y) * HearthMagnify, 0f));
                        c.HC.Add(new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(HearthStrength * hk * hk * fade * own))));
                    }
                }
                c.V[i] = new Vector3(w.x + up * skew, ground + up * Flatten, 0f);
                c.C.Add(new Color32(255, 255, 255, a));
            }
            for (int i = 0; i < idx.Length; i++) c.I.Add(idx[i]);
            c.Sun.Clear(); c.Sun.SetVertices(c.V); c.Sun.SetUVs(0, c.U); c.Sun.SetColors(c.C); c.Sun.SetTriangles(c.I, 0, false);
            c.Sun.bounds = new Bounds(new Vector3(view.center.x, view.center.y), new Vector3(1e4f, 1e4f, 1f));
            c.Hearth.Clear();
            if (c.HV.Count > 0)
            {
                c.Hearth.SetVertices(c.HV); c.Hearth.SetUVs(0, c.U); c.Hearth.SetColors(c.HC); c.Hearth.SetTriangles(c.I, 0, false);
                c.Hearth.bounds = c.Sun.bounds;
            }
            return true;
        }

    }
}
