using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Ochrebound.Game.Rendering;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
#endif

namespace Ochrebound.Game.Menu.World
{
    /// <summary>
    /// The street front as it is built. In the street's own picture it is four painted sheets, and from where the player's camera stands
    /// nobody can tell. Turned, a sheet is a sheet. So the same painting was taken apart into the things it shows (tools/art/menuworld/street):
    /// each is a solid of its own, painted on the sides the painter could not show, and every corner of it knows its place in the painting and
    /// its place in the world. As the menu's camera leaves home the street stands up from the one to the other (Shaders/OchreStand.hlsl). At
    /// the first step it is still the painting, point for point: that is where it takes over from the sheets, and where it hands back to them.
    ///
    /// What hangs and moves before it is the game's own and stays so: awnings, lanterns, washing, lit windows, the people at their stalls. For
    /// the one frame that is drawn turned each stands where it would hang, and is put back with the planes.
    ///
    /// Nothing is allocated while it stands, and with the camera home it does nothing at all.
    /// </summary>
    public sealed class MenuStreet
    {
        public const string File = "standing.shape";
        /// <summary>The share of the turn over which the street stands up (0 at home, 1 at any other view), and how little of it is still the painting.</summary>
        const float Begins = 0.10f, Stands = 0.75f, Least = 0.002f;
        /// <summary>How far back the street's solid models go (m): they were set down before the painted walls, with a depth of their own.</summary>
        const float Models = 0.46f;
        const int DepthOrder = -210, Rest = 7;
        enum Kind { Solid, Soft, Leaves, Fading, Night }                // as the file has them: whole paint, paint with an edge, leaves, what comes and goes with the turn, what lies there by night
        static readonly int[] Orders = { -33, -32, -31, -30, -29 };

        /// <summary>Tests and measurements: stand up this far instead of as far as the turn says.</summary>
        public static float? Force;
        public bool Ready { get; private set; }
        public bool Failed { get; private set; }
        /// <summary>The turned view shows the street as it is built: its painted sheets are held off the screen.</summary>
        public bool Standing { get; private set; }

        static readonly int StandId = Shader.PropertyToID("_OchreStand"), PaintedId = Shader.PropertyToID("_OchrePainted"), WriteId = Shader.PropertyToID("_ZWrite"), OpaqueId = Shader.PropertyToID("_OpaquePlate"), WhereId = Shader.PropertyToID("_ReliefRect"), MainTexId = Shader.PropertyToID("_MainTex"), ColorId = Shader.PropertyToID("_Color"), BiasId = Shader.PropertyToID("_MipBiasGL"), NightTexId = Shader.PropertyToID("_NightTex");
        static readonly int[] Looks = Array.ConvertAll(new[] { "_Saturation", "_Contrast", "_Lift", "_Brightness", "_Haze", "_Mist", "_MistTop", "_MistBottom", "_CloudShadow" }, Shader.PropertyToID), Airs = Array.ConvertAll(new[] { "_HazeColor", "_MistColor" }, Shader.PropertyToID), Cuts = Array.ConvertAll(new[] { "_NightCut0", "_NightCut1", "_NightCut2", "_NightAt0", "_NightAt1", "_NightAt2" }, Shader.PropertyToID);

        // --- the shape: tools/art/menuworld/street/ship.py writes it. One word, three numbers, then for every mesh its head, then their corners and triangles.
        [StructLayout(LayoutKind.Sequential)] struct Corner { public float X, Y, Z; public uint Colour, Paint, Goes, Stir; }
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.SNorm16, 4),
        };
        const int Word = 0x4454534f, Head = 16, Ints = 29, PerCorner = 22;
        sealed class Piece { public int Stretch, Corners, Indices; public Kind Kind; public int X, Y, Z; public Bounds Box; public int[] Paint, First, Count; public Mesh Mesh; public MeshRenderer Body, Depth; public Material Own; public bool On; }
        Piece[] pieces = Array.Empty<Piece>();

        MenuWorldAsset asset; Texture sheet; GameObject root; Material deep; bool made, able; int layer; MaterialPropertyBlock block;
        readonly SpriteRenderer[] plates = new SpriteRenderer[4], flat = new SpriteRenderer[4]; readonly Vector4[] where = new Vector4[4];
        readonly Dictionary<int, Material> paints = new Dictionary<int, Material>(); readonly List<Renderer> stoodDown = new List<Renderer>(); readonly SpriteRenderer[] night = new SpriteRenderer[Rest + 1];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Force = null; Shader.SetGlobalVector(StandId, Vector4.zero); Shader.SetGlobalVector(PaintedId, Vector4.zero); }

        /// <param name="page">the sheet of everything the painter could not show</param>
        public IEnumerator Load(MenuWorldAsset world, Texture page)
        {
            asset = world; sheet = page; using var from = new Source(); from.Open(world);
            while (from.State == 0) yield return null;
            var b = new byte[Head]; if (from.State < 0 || !from.Read(b, 0, Head) || BitConverter.ToInt32(b, 0) != Word || BitConverter.ToInt32(b, 4) != 1 || BitConverter.ToInt32(b, 12) != Ints) { Fail("is not there"); yield break; }
            int n = BitConverter.ToInt32(b, 8), at = 0; b = new byte[n * Ints * 4]; if (!from.Read(b, 0, b.Length)) { Fail("is short"); yield break; }
            int Whole() { at += 4; return BitConverter.ToInt32(b, at - 4); } Vector3 Place() { at += 12; return new Vector3(BitConverter.ToSingle(b, at - 12), BitConverter.ToSingle(b, at - 8), BitConverter.ToSingle(b, at - 4)); }
            var all = new Piece[n]; int most = 0, corners = 0, indices = 0;
            for (int i = 0; i < n; i++)
            {
                var p = all[i] = new Piece { Stretch = Whole(), Kind = (Kind)Whole(), Corners = Whole(), Indices = Whole() }; int parts = Whole(); p.X = Whole(); p.Y = Whole(); p.Z = Whole(); Vector3 lo = Place(), hi = Place(); p.Box = new Bounds((lo + hi) * 0.5f, hi - lo);
                p.Paint = new int[parts]; p.First = new int[parts]; p.Count = new int[parts]; for (int s = 0; s < 5; s++) { int paint = Whole(), first = Whole(), count = Whole(); if (s < parts) { p.Paint[s] = paint; p.First[s] = first; p.Count[s] = count; } }
                most = Mathf.Max(most, Size(p)); corners = Mathf.Max(corners, p.Corners); indices = Mathf.Max(indices, p.Indices);
            }
            var raw = new byte[most]; var into = new Corner[corners]; var order = new ushort[indices]; float since = Time.realtimeSinceStartup;
            bool Enough() { if (MenuWorldPaint.Hurry && Time.realtimeSinceStartup - since < 0.03f) return false; since = Time.realtimeSinceStartup; return true; }      // under the title's paper: as many as fit
            foreach (var p in all)                                       // one mesh at a time, and never two steps of it in one frame
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                bool whole = from.Read(raw, 0, Size(p)); if (whole) Decode(raw, p.Corners, p.Indices, p.X, p.Y, p.Z, into, order); if (Enough()) yield return null;
#else
                var work = Task.Run(() => { if (!from.Read(raw, 0, Size(p))) return false; Decode(raw, p.Corners, p.Indices, p.X, p.Y, p.Z, into, order); return true; });
                while (!work.IsCompleted) yield return null;
                bool whole = !work.IsFaulted && work.Result;
#endif
                if (!whole) { Fail("is short"); yield break; }
                const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
                var m = p.Mesh = new Mesh { name = $"The standing street {p.Stretch} {p.Kind}", hideFlags = HideFlags.DontSave }; m.SetVertexBufferParams(p.Corners, Layout); m.SetVertexBufferData(into, 0, 0, p.Corners, 0, Quiet); m.SetIndexBufferParams(p.Indices, IndexFormat.UInt16); m.SetIndexBufferData(order, 0, 0, p.Indices, Quiet);
                m.subMeshCount = p.Paint.Length; for (int s = 0; s < p.Paint.Length; s++) m.SetSubMesh(s, new SubMeshDescriptor(p.First[s], p.Count[s]) { firstVertex = 0, vertexCount = p.Corners, bounds = p.Box }, Quiet);
                m.bounds = p.Box; m.UploadMeshData(true); if (Enough()) yield return null;
            }
            pieces = all; Ready = true;
        }
        static int Size(Piece p) => PerCorner * p.Corners + 2 * p.Indices;
        void Fail(string what) { Failed = true; Debug.LogWarning($"[Ochrebound] menu world: {File} {what}; the pages open without the turn"); }

        /// <summary>Eleven numbers a corner, each written as what it differs by from the corner before, first all their high bytes, then all their low ones; a
        /// triangle's corner as how far it lies below the next new one. That is what makes them small to send.</summary>
        static void Decode(byte[] b, int corners, int indices, int zx, int zy, int zz, Corner[] into, ushort[] order)
        {
            const float Grid = 1f / 4096f; int low = 11 * corners; Span<int> last = stackalloc int[11]; last.Clear();
            for (int i = 0; i < corners; i++)
            {
                for (int a = 0, hi = i; a < 11; a++, hi += corners) last[a] = (last[a] + (b[hi] << 8 | b[hi + low])) & 0xffff;
                ref var c = ref into[i]; c.X = (zx + last[0]) * Grid; c.Y = (zy + last[1]) * Grid; c.Z = (zz + last[2]) * Grid;
                c.Paint = (uint)(last[3] | last[4] << 16); c.Goes = (uint)(last[5] | last[6] << 16); c.Stir = (uint)(last[7] | last[8] << 16); c.Colour = (uint)(last[9] | last[10] << 16);
            }
            for (int i = 0, at = PerCorner * corners, top = 0; i < indices; i++, at++) { int below = b[at] << 8 | b[at + indices]; order[i] = (ushort)(top - below); if (below == 0) top++; }
        }

        // --- where it comes from: on the web the page fetches and unpacks it (Plugins/WebGL/OchrePaint.jslib) and hands over a piece at a time, so the whole of it is never in the game's memory
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int OchreBytesOpen(string url);
        [DllImport("__Internal")] static extern int OchreBytesState(int job);
        [DllImport("__Internal")] static extern int OchreBytesRead(int job, int from, int count, byte[] into);
        [DllImport("__Internal")] static extern void OchreBytesDrop(int job);
        sealed class Source : IDisposable
        {
            int job, at;
            public void Open(MenuWorldAsset world) => job = OchreBytesOpen(Application.streamingAssetsPath + "/" + MenuWorldPaint.Folder + "/" + File + "?v=" + world.Paint);
            /// <summary>1 here, 0 not yet, -1 it will not come.</summary>
            public int State => OchreBytesState(job);
            public bool Read(byte[] into, int offset, int count) { bool got = offset == 0 && OchreBytesRead(job, at, count, into) == count; at += count; return got; }
            public void Dispose() { if (job != 0) OchreBytesDrop(job); job = 0; }
        }
#else
        sealed class Source : IDisposable
        {
            Stream stream;
            public void Open(MenuWorldAsset world) { string path = Path.Combine(Application.streamingAssetsPath, MenuWorldPaint.Folder, File); if (System.IO.File.Exists(path)) stream = new GZipStream(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16), CompressionMode.Decompress); }
            public int State => stream != null ? 1 : -1;
            public bool Read(byte[] into, int offset, int count) { for (int k; count > 0; offset += k, count -= k) if ((k = stream.Read(into, offset, count)) <= 0) return false; return true; }
            public void Dispose() => stream?.Dispose();
        }
#endif

        // --- what it is drawn with

        /// <summary>Before the menu can turn at all (MenuCameraRig.Prime): the street's sheets are found, and everything that will stand in their place is made.</summary>
        internal void Make(MenuPlateCuts cuts)
        {
            if (made) return; made = true; block = new MaterialPropertyBlock();
            string[] names = { "L4", "L4 (panel 2)", "L4 (panel 3)", "L4 (panel 4)" }; var plane = GameObject.Find("Plane L4"); if (plane == null) return;
            for (int i = 0; i < 4; i++)
            {
                var t = plane.transform.Find(names[i]); var r = t != null ? t.GetComponent<SpriteRenderer>() : null; if (r == null || r.sprite == null || r.sprite.texture == null) return;
                // where on its picture a place on the street is, from two corners of the sheet itself: it holds whatever size the picture ships at
                Vector2[] v = r.sprite.vertices, u = r.sprite.uv; int a = 0, b = 0; for (int k = 1; k < v.Length; k++) { if (v[k].x + v[k].y < v[a].x + v[a].y) a = k; if (v[k].x + v[k].y > v[b].x + v[b].y) b = k; }
                Vector2 at = t.position, scale = new Vector2((u[b].x - u[a].x) / (v[b].x - v[a].x), (u[b].y - u[a].y) / (v[b].y - v[a].y)), off = u[a] - Vector2.Scale(at + v[a], scale); where[i] = new Vector4(scale.x, scale.y, off.x, off.y); plates[i] = r; stoodDown.Add(r);
            }
            layer = plates[0].sortingLayerID; root = new GameObject("The standing street"); deep = new Material(Resources.Load<Shader>("Shaders/OchreStreetDepth")) { hideFlags = HideFlags.DontSave };
            Loose(plane.transform);
            foreach (var p in pieces)
            {
                var m = new Material[p.Paint.Length]; if (p.Kind == Kind.Night) night[p.Stretch] = Stall(plane.transform, p.Stretch == 2 ? "Plate smith (flipbook)" : "Plate reader (flipbook)");
                for (int s = 0; s < m.Length; s++) m[s] = Paint(p.Paint[s], p.Kind, p.Stretch);
                p.Body = Part(p.Mesh, m, Orders[(int)p.Kind]); if (p.Kind != Kind.Solid) continue;
                for (int s = 0; s < m.Length; s++) m[s] = deep; p.Depth = Part(p.Mesh, m, DepthOrder);
            }
            // The street's lamps were set before a painting: what they light is worked out on the flat street still, from the relief its sheets carry, and
            // the standing one asks there for the light of each place (OchreStoodLight). So the sheets go on drawing their relief, and nothing else.
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Relief of " + plates[i].name); go.transform.SetParent(root.transform, false); go.transform.SetPositionAndRotation(plates[i].transform.position, plates[i].transform.rotation); go.transform.localScale = plates[i].transform.lossyScale;
                var m = new Material(plates[i].sharedMaterial) { hideFlags = HideFlags.DontSave }; m.SetShaderPassEnabled("Universal2D", false); m.SetShaderPassEnabled("UniversalForward", false); paints.Add(-1 - i, m);
                var r = flat[i] = go.AddComponent<SpriteRenderer>(); r.sprite = cuts.Of(plates[i]); r.sharedMaterial = m; r.sortingLayerID = layer; r.sortingOrder = plates[i].sortingOrder; r.enabled = false;
            }
            Hold(true); Hold(false);                                     // (whatever a hold keeps is made now, not at the first turn)
        }

        static SpriteRenderer Stall(Transform plane, string who) { var t = plane.Find(who + "/Night (empty stall)"); return t != null ? t.GetComponent<SpriteRenderer>() : null; }

        MeshRenderer Part(Mesh mesh, Material[] m, int order)
        {
            var go = new GameObject(mesh.name); go.transform.SetParent(root.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = m; r.sortingLayerID = layer; r.sortingOrder = order; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.allowOcclusionWhenDynamic = false; r.enabled = false; return r;
        }

        /// The street's own paint and shader, on things that stand. from: the made sheet (-1) or one of the four plates. (What lies there by night has its own weight in each stretch.)
        Material Paint(int from, Kind kind, int stretch)
        {
            int key = (from + 1) * 64 + (kind == Kind.Night ? 8 * stretch : 0) + (kind == Kind.Leaves ? (int)Kind.Soft : (int)kind); if (paints.TryGetValue(key, out var m)) return m;
            m = new Material(asset.Street) { hideFlags = HideFlags.DontSave }; m.SetTexture(MainTexId, from < 0 ? sheet : plates[from].sprite.texture); m.SetVector(WhereId, from < 0 ? Vector4.zero : where[from]);
            m.SetFloat(OpaqueId, kind == Kind.Solid ? 1f : 0f); m.SetFloat(WriteId, Writes(kind) ? 1f : 0f); m.SetFloat(BiasId, ParallaxLayer.PlateMipBias); m.SetShaderPassEnabled("NormalsRendering", false); paints.Add(key, m); return m;
        }
        static bool Writes(Kind k) => k < Kind.Fading;

        /// What the plates look like now is what the street looks like: the band their paint is held in, the air before it, and the night's own cuts in it.
        void Dress()
        {
            foreach (var kv in paints)
            {
                if (kv.Key < 0) continue; int from = kv.Key / 64 - 1; var plate = plates[Mathf.Max(from, 0)]; Material own = plate.sharedMaterial, m = kv.Value;
                foreach (int id in Looks) m.SetFloat(id, own.GetFloat(id)); foreach (int id in Airs) m.SetColor(id, own.GetColor(id)); m.SetColor(ColorId, own.GetColor(ColorId) * plate.color); if (from < 0) continue;
                plate.GetPropertyBlock(block); if (!block.HasTexture(NightTexId)) continue;
                m.SetTexture(NightTexId, block.GetTexture(NightTexId)); foreach (int id in Cuts) m.SetVector(id, block.GetVector(id));
            }
        }

        // --- the turn

        /// <summary>Its programs are linked and its paint goes to the card with the rest of the menu's world, behind the title's own sky (MenuCameraRig.Prime).</summary>
        public void Prime(bool begin)
        {
            if (root == null) return; if (begin) Dress();
            foreach (var kv in paints) if (kv.Key >= 0) kv.Value.SetFloat(WriteId, !begin && Writes((Kind)(kv.Key % 8)) ? 1f : 0f);
            deep.SetFloat(WriteId, begin ? 0f : 1f); foreach (var p in pieces) { p.Body.sortingOrder = begin ? -300 : Orders[(int)p.Kind]; p.Body.enabled = begin; if (p.Depth != null) p.Depth.enabled = begin; }
            Shader.SetGlobalVector(StandId, begin ? new Vector4(1f, 0.5f, Models, 0f) : Vector4.zero);
        }

        /// <summary>Lift-off. can: the street is what the player sees (up on the High Parapet it is put away).</summary>
        public void Begin(bool can) { able = can && root != null; if (able && !Standing) foreach (var p in plates) able &= RenderHolds.Drawn(p); if (able) Dress(); }

        /// <summary>For the frame about to be drawn turned. away: how far the picture has left home, 0..1; oak: the old oak's crown past the sheets' own top, which grows on the street's oak;
        /// eye: where the look is from; painter: the place the Sound page's painting was made from, over the flat street (OchreStand.hlsl, OchreOnItsRay).</summary>
        public void Stand(float away, Transform oak, Vector3 eye, Vector3 painter)
        {
            painted = new Vector4(painter.x, painter.y, -1f / painter.z, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PaintedFrom, PaintedTo, Vector3.Distance(eye, painter)))); Shader.SetGlobalVector(PaintedId, painted);
            up = able ? Force ?? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Begins, Stands, away)) : 0f; bool stands = up > Least;
            if (stands != Standing) Rise(stands); if (!stands) { up = 0f; Shader.SetGlobalVector(StandId, Vector4.zero); return; }
            gone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.30f, up)); Shader.SetGlobalVector(StandId, new Vector4(up, gone, Models, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LeftFrom, LeftTo, Vector3.Distance(eye, painter))))); oak.position = new Vector3(0f, 0f, 2.0f * up);
            foreach (var p in pieces)
            {
                if (p.Kind != Kind.Night) continue; var by = night[p.Stretch]; float w = by != null && by.enabled ? by.color.a : 0f; if (p.On != w > 0.004f) { p.On = w > 0.004f; p.Body.enabled = p.On; }
                if (p.On) foreach (int from in p.Paint) { var m = Paint(from, p.Kind, p.Stretch); var c = plates[0].sharedMaterial.GetColor(ColorId); c.a *= w; m.SetColor(ColorId, c); }
            }
        }
        float up, gone; Vector4 painted;
        /// <summary>How far (m) the look may lean from that painter's place before the street begins to go to its own places, and where it has got there: about the last two thirds of the way in.</summary>
        const float PaintedFrom = 0.12f, PaintedTo = 1.3f;
        /// <summary>The same for what is only painted on it (the old picture's beams between the real ones): it is gone a forearm away from there.</summary>
        const float LeftFrom = 0.04f, LeftTo = 0.28f;
        /// How far on that ray a thing is, 0..1, as the shader has it for the street's own corners.
        float OnItsRay(Vector3 rest) => painted.w * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.0f, 4.4f, rest.y)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.6f, 8.4f, rest.x)));

        void Rise(bool on)
        {
            Standing = on; Hold(on); if (on) Pages(); foreach (var f in flat) if (f != null) f.enabled = on; foreach (var w in workers) if (w.Body != null) w.Body.enabled = on && w.Still.enabled;
            foreach (var p in pieces) { p.On = on && p.Kind != Kind.Night; if (p.Body != null) p.Body.enabled = p.On; if (p.Depth != null) p.Depth.enabled = on; }
        }
        void Hold(bool on) { foreach (var r in stoodDown) if (r != null) RenderHolds.Set(this, r, on); }

        /// <summary>The camera is home: the street is a painting again.</summary>
        public void Home() { PutBack(); if (Standing) Rise(false); up = 0f; Shader.SetGlobalVector(StandId, Vector4.zero); }

        // --- what hangs and moves before it. Each is moved only while the picture is being drawn (Place, PutBack), so nothing that animates it ever finds it elsewhere.
        // They go straight back to where they belong. In the painting every one of them lies over whatever it covers: at the first step of the
        // turn it still does, for the street's own depths are written a quarter up (OchreStand.hlsl), and what is truly nearer passes before it only
        // when the look has moved. (name; which of several: the place along the street, or 0 and 1 for the larger and the smaller of two at one
        // place; how deep at its top and at its foot, m; and how far it comes down with the walls it hangs on)
        static readonly (string Name, float Pick, float Top, float Foot, float Down)[] Table =
        {
            ("Plate awning", Any, 0.38f, 0.07f, 0f), ("Plate awning_forge (panel 2)", Any, 0.98f, 0.55f, -0.15f), ("Plate awning_carp (panel 2)", Any, 1.10f, 0.60f, -0.15f), ("Plate awning_bake (panel 2)", Any, 1.15f, 0.62f, -0.13f),
            ("Plate awning_scribe (panel 3)", Any, 1.15f, 0.60f, -0.14f), ("Plate awning_potter (panel 3)", Any, 0.88f, 0.80f, -0.38f), ("Plate awning_binder (panel 4)", Any, 1.15f, 0.62f, -0.05f),
            ("Plate lantern", Any, 0.33f, 0.33f, 0f), ("Plate lantern (panel 2)", Any, 1.10f, 1.10f, -0.12f), ("Plate lantern (panel 3)", Any, 0.76f, 0.76f, -0.16f), ("Plate lantern (panel 4)", Any, 1.36f, 1.36f, -0.05f),
            ("Plate banner (verlet cloth)", Any, 0.465f, 0.465f, 0.16f), ("Plate laundry_alley (panel 2) (verlet cloth)", Any, 1.42f, 1.42f, 0f), ("Plate laundry_street (panel 2) (verlet cloth)", Any, 1.05f, 1.05f, -0.13f),
            ("Plate cloth_red (panel 3) (verlet cloth)", Any, 1.32f, 1.02f, -0.27f), ("Plate cloth_blue (panel 3) (verlet cloth)", Any, 1.32f, 1.02f, -0.27f), ("Plate vines", Any, 0.006f, 0.006f, 0f), ("Plate vines (panel 2)", Any, 1.36f, 1.36f, -0.15f),
            ("Night (printer's window)", 0f, 0.60f, 0.60f, 0f), ("Night (printer's window)", 1f, 0.93f, 0.93f, 0f), ("Night (smith's shutters)", 0f, 1.27f, 1.27f, -0.15f), ("Night (smith's shutters)", 1f, 1.43f, 1.43f, -0.15f),
            ("Night (round house door)", 0f, 1.64f, 1.64f, -0.13f), ("Night (round house door)", 1f, 1.81f, 1.81f, -0.13f), ("Night (round house window)", 0f, 1.37f, 1.37f, -0.13f), ("Night (round house window)", 1f, 1.57f, 1.57f, -0.13f),
            ("Night (bakery's upper window)", 0f, 1.28f, 1.28f, -0.13f), ("Night (bakery's upper window)", 1f, 1.60f, 1.60f, -0.13f), ("Night (scribe's slit)", 0f, 1.44f, 1.44f, -0.12f), ("Night (scribe's slit)", 1f, 1.68f, 1.68f, -0.12f),
            ("Night (potter's shutters)", 0f, 2.34f, 2.34f, -0.33f), ("Night (potter's shutters)", 1f, 2.52f, 2.52f, -0.33f), ("Night (potter's upper window)", 0f, 2.34f, 2.34f, -0.33f), ("Night (potter's upper window)", 1f, 2.56f, 2.56f, -0.33f), ("Night (second oven, banked)", Any, 1.97f, 1.97f, -0.10f),
            ("Night (cat eye)", 3.0f, 0.29f, 0.29f, 0f), ("Night (cat eye)", 10.8f, 0.85f, 0.85f, 0f), ("Night (cat eye)", 22.6f, 2.43f, 2.43f, -0.07f), ("Night (cat eye)", 28.8f, 1.98f, 1.98f, -0.08f), ("Night (cat eye)", 31.9f, 0.94f, 0.94f, -0.17f),
            ("Night (cat eye)", 38.3f, 0.97f, 0.97f, -0.29f), ("Night (cat eye)", 50.1f, 1.35f, 1.35f, -0.07f), ("Night (cat eye)", 54.3f, 1.73f, 1.73f, -0.05f), ("Night (cat eye)", 56.9f, 1.32f, 1.32f, -0.07f),
            ("Pigeons ab (Flow)", Any, 1.14f, 1.14f, -0.12f), ("Pigeons c (Flow)", Any, 1.26f, 1.26f, -0.40f), ("Pigeons d (Flow)", Any, 1.60f, 1.60f, -0.30f), ("Plate smoke (panel 2)", Any, 1.15f, 1.15f, -0.18f),
            ("Chimney smoke · the forge", Any, 1.15f, 1.15f, -0.18f), ("Chimney smoke · the kiln, west stack", Any, 2.30f, 2.30f, -0.11f), ("Chimney smoke · the kiln, east stack", Any, 2.10f, 2.10f, -0.11f), ("Chimney smoke · the bakery, behind its ridge", Any, 2.00f, 2.00f, -0.12f),
            ("Plate press (flipbook)", Any, 0.42f, 0.42f, 0f), ("Plate smith (flipbook)", Any, 1.20f, 1.20f, -0.10f), ("Plate carpenter (flipbook)", Any, 1.60f, 1.60f, -0.09f), ("Plate baker (flipbook)", Any, 1.20f, 1.20f, -0.14f), ("Plate scribe (flipbook)", Any, 1.28f, 1.28f, -0.12f),
            ("Plate potter (flipbook)", Any, 1.36f, 1.36f, -0.30f), ("Plate binder (flipbook)", Any, 1.05f, 1.05f, -0.06f), ("Plate reader (flipbook)", Any, 1.20f, 1.20f, -0.05f), ("Plate comma (flipbook)", Any, 0.24f, 0.24f, 0f), ("Night (Comma by the kiln door)", Any, 1.12f, 1.12f, 0f),
            ("Porter (his job)", Any, 0.90f, 0.90f, 0f), ("Flour sack (sack_lift.png)", Any, 0.90f, 0.90f, 0f), ("Flour sack (sack_drop.png)", Any, 0.90f, 0.90f, 0f), ("Flour sack behind (sack_lift.png)", Any, 0.92f, 0.92f, 0f), ("Flour sack behind (sack_drop.png)", Any, 0.92f, 0.92f, 0f),
            ("Plate bucket (panel 3)", Any, 1.00f, 1.00f, -0.13f), ("Street models (Poly Haven CC0)", Any, Models, Models, 0f), ("L4 (panel 4)/Fig crown (top)", Any, 2.60f, 2.60f, -0.01f),
            ("/Forge glow", Any, 1.10f, 1.10f, -0.10f), ("/Oven glow", Any, 1.10f, 1.10f, -0.13f), ("/The Door's breath of light", Any, 1.40f, 1.40f, 0f), ("/Potter's wheel glint", Any, 0.95f, 0.95f, -0.29f),
            ("/Door grass (interactive)/Grass tuft", 13.4f, 1.32f, 1.32f, 0f), ("/Door grass (interactive)/Grass tuft", 14.4f, 1.35f, 1.35f, 0f), ("/Door grass (interactive)/Grass tuft", 15.4f, 0.59f, 0.59f, 0f),
        };
        const float Any = -1f;
        /// <summary>What is worked into the plates' own paint, and what stood before it only because it had no depth: the shimmer over the fires, the stalls as they are at night, the well's second copy before the children.</summary>
        static readonly string[] Down = { "Heat over the forge", "Heat over the oven", "L4 (panel 3)/Occluder well (panel 3)" };

        /// <summary>What the street has of its own as soon as it stands: the fig's crown goes on above the painting's top edge as a sprite (the High Parapet looks down on it), and on the standing street it is one tree.</summary>
        static readonly string[] Gives = { "Fig crown (top)" };

        struct Thing { public Transform At; public float Deep, Slope, Down; public Vector3 Position, Scale; public Quaternion Turn; }
        struct Kept { public Transform At; public Vector3 World, Local; }
        struct Faded { public SpriteRenderer At; public Color Own; }
        struct Worker { public SpriteRenderer Still, Body; }
        Thing[] things = Array.Empty<Thing>(); Kept[] lamps = Array.Empty<Kept>(); Faded[] stills = Array.Empty<Faded>(); Worker[] workers = Array.Empty<Worker>(); bool placed;

        // The copied pages lie about on the stones (StreetInspections). In the painting each is drawn upright, a sheet leaning where it caught; on a street that has a floor it lies
        // on it, as far back as its foot was painted high (strip.py's floor: the walk at its front, then the terrace, rising a little).
        struct Page { public Transform Root, Paper, Shade; public Vector3 At, Laid, Wide; public Quaternion Turn, Flat; }
        readonly List<Page> pages = new List<Page>(4); Transform inspections;
        void Pages()
        {
            pages.Clear(); if (inspections == null) { var s = StreetInspections.Instance; if (s == null) return; inspections = s.transform; }
            foreach (Transform t in inspections)
            {
                if (!t.gameObject.activeSelf || !t.name.StartsWith("Smooth page (")) continue; Transform paper = t.Find("paper"), shade = t.Find("shadow"); if (paper == null || shade == null) continue;
                pages.Add(new Page { Root = t, Paper = paper, Shade = shade });
            }
        }
        void Lie(bool down)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                var p = pages[i]; if (p.Root == null) continue;
                if (!down) { p.Root.position = p.At; p.Paper.localRotation = p.Turn; p.Shade.localRotation = p.Flat; p.Shade.localScale = p.Wide; p.Shade.localPosition = p.Laid; continue; }
                p.At = p.Root.position; p.Turn = p.Paper.localRotation; p.Flat = p.Shade.localRotation; p.Wide = p.Shade.localScale; p.Laid = p.Shade.localPosition; pages[i] = p;
                float back = p.At.y > 0.5f * (Paving + Terrace) ? Edge + Mathf.Max(0f, p.At.y - Terrace) / Fall : 0.03f; Quaternion lean = Quaternion.Euler(84f * up, 0f, 0f);
                p.Root.position = p.At + new Vector3(0f, 0.012f * up, up * back); p.Paper.localRotation = lean * p.Turn;
                p.Shade.localRotation = lean * p.Flat; p.Shade.localScale = new Vector3(Mathf.Lerp(p.Wide.x, 0.24f, up), Mathf.Lerp(p.Wide.y, 0.28f, up), p.Wide.z); p.Shade.localPosition = p.Laid + new Vector3(0f, 0.011f * up, 0.18f * up);
            }
        }

        // The water that stands by the well (StreetAtmosphere) is a band drawn upright, as high as paving looks from the walk: it lies on the stones with them, from just behind the terrace's edge.
        const float PoolFrom = 0.50f, PoolTo = 1.75f, PoolLift = 0.008f;
        Transform pool; Vector3 poolAt, poolWide; Quaternion poolTurn;
        void Spill(bool down)
        {
            if (pool == null) return; if (!down) { pool.position = poolAt; pool.localRotation = poolTurn; pool.localScale = poolWide; return; }
            poolAt = pool.position; poolTurn = pool.localRotation; poolWide = pool.localScale; const float High = StreetAtmosphere.PuddleHeight;
            float y0 = Mathf.Lerp(poolAt.y - 0.5f * High, Terrace + Fall * (PoolFrom - Edge) + PoolLift, gone), y1 = Mathf.Lerp(poolAt.y + 0.5f * High, Terrace + Fall * (PoolTo - Edge) + PoolLift, gone), deep = up * (PoolTo - PoolFrom), rise = y1 - y0;
            pool.position = new Vector3(poolAt.x, 0.5f * (y0 + y1), poolAt.z + 0.5f * up * (PoolFrom + PoolTo)); pool.localRotation = Quaternion.Euler(Mathf.Atan2(deep, rise) * Mathf.Rad2Deg, 0f, 0f) * poolTurn;
            pool.localScale = new Vector3(poolWide.x, poolWide.y * Mathf.Sqrt(deep * deep + rise * rise) / High, poolWide.z);
        }

        /// Whoever works at that stall, out of its picture at rest and at its own place in it. The picture goes as the street stands up, with all it shows of the wall behind them; they stay.
        SpriteRenderer Cast(SpriteRenderer still, string plate)
        {
            Sprite s = still.sprite; if (s == null || s.packed) return null; int f = Array.FindIndex(asset.Figures, k => plate == $"Plate {k.Stall} (flipbook)"); if (f < 0) return null; Rect rect = s.rect;
            var others = new SecondarySpriteTexture[s.GetSecondaryTextureCount()]; s.GetSecondaryTextures(others);
            var part = Sprite.Create(s.texture, rect, new Vector2(s.pivot.x / rect.width, s.pivot.y / rect.height), s.pixelsPerUnit, 0, SpriteMeshType.FullRect, s.border, false, others); part.name = s.name; part.hideFlags = HideFlags.DontSave;
            part.OverrideGeometry(Array.ConvertAll(asset.Figures[f].Corners, c => Vector2.Scale(c, rect.size)), asset.Figures[f].Triangles);
            var go = new GameObject("At work"); go.transform.SetParent(still.transform, false); var r = go.AddComponent<SpriteRenderer>(); r.sprite = part; r.sharedMaterial = still.sharedMaterial; r.flipX = still.flipX; r.flipY = still.flipY;
            r.sortingLayerID = still.sortingLayerID; r.sortingOrder = still.sortingOrder; r.enabled = false; return r;
        }

        void Loose(Transform plane)
        {
            pool = plane.Find("Well flagstone puddle"); var cast = new List<Worker>();
            var found = new List<Thing>(); var kept = new List<Kept>(); var soft = new List<Faded>(); var several = new List<Transform>(); var roots = plane.gameObject.scene.GetRootGameObjects();
            foreach (var row in Table)
            {
                several.Clear(); int cut = row.Name.LastIndexOf('/');
                if (cut == 0) { foreach (var g in roots) if (g.name == row.Name[1..]) several.Add(g.transform); }
                else
                {
                    Transform on = cut < 0 ? plane : row.Name[0] != '/' ? plane.Find(row.Name[..cut]) : null; if (cut > 0 && row.Name[0] == '/') foreach (var g in roots) if (g.name == row.Name[1..cut]) on = g.transform; string name = row.Name[(cut + 1)..]; if (on != null) foreach (Transform t in on) if (t.name == name) several.Add(t); }
                if (row.Pick == 0f || row.Pick == 1f) { several.Sort((a, b) => (b.lossyScale.x * b.lossyScale.y).CompareTo(a.lossyScale.x * a.lossyScale.y)); if (several.Count > (int)row.Pick) { var one = several[(int)row.Pick]; several.Clear(); several.Add(one); } }
                else if (row.Pick > 1f) several.RemoveAll(t => Mathf.Abs(t.position.x - row.Pick) > 0.5f);
                foreach (var t in several)
                {
                    var thing = new Thing { At = t, Deep = row.Top, Down = row.Down };
                    if (row.Top != row.Foot && t.TryGetComponent<Renderer>(out var r)) { var b = r.bounds; thing.Slope = (row.Top - row.Foot) / Mathf.Max(b.size.y, 0.1f); thing.Deep += thing.Slope * (t.position.y - b.max.y); }
                    found.Add(thing); foreach (var l in t.GetComponentsInChildren<UnityEngine.Rendering.Universal.Light2D>(true)) kept.Add(new Kept { At = l.transform });
                    var still = Array.IndexOf(Gives, t.name) >= 0 ? t : t.Find("Still"); if (still != null && still.TryGetComponent<SpriteRenderer>(out var s)) { soft.Add(new Faded { At = s }); var body = Cast(s, t.name); if (body != null) cast.Add(new Worker { Still = s, Body = body }); }
                    var empty = t.Find("Night (empty stall)"); if (empty != null && empty.TryGetComponent<Renderer>(out var e)) stoodDown.Add(e);
                }
            }
            foreach (var name in Down) { var t = plane.Find(name); if (t != null && t.TryGetComponent<Renderer>(out var r)) stoodDown.Add(r); }
            things = found.ToArray(); lamps = kept.ToArray(); stills = soft.ToArray(); workers = cast.ToArray(); Walkers();
        }

        /// <summary>Just before the picture is drawn (RenderPipelineManager.beginContextRendering).</summary>
        public void Place(Vector3 eye)
        {
            if (!Standing || placed) return; placed = true;
            for (int i = 0; i < lamps.Length; i++) { ref var l = ref lamps[i]; l.World = l.At.position; l.Local = l.At.localPosition; }
            for (int i = 0; i < things.Length; i++)
            {
                ref var t = ref things[i]; if (t.At == null) continue; t.Position = t.At.localPosition; t.Turn = t.At.localRotation; t.Scale = t.At.localScale;
                Vector3 rest = t.At.position; float ray = OnItsRay(rest), on = ray * up * t.Deep * painted.z;
                t.At.localPosition = new Vector3(t.Position.x + on * (rest.x - painted.x), t.Position.y + (1f - ray) * up * t.Down + on * (rest.y - painted.y), t.Position.z + up * t.Deep);
                float lean = up * t.Slope; if (on == 0f && t.Slope == 0f) continue; t.At.localScale = new Vector3(t.Scale.x * (1f + on), t.Scale.y * (1f + on) * Mathf.Sqrt(1f + lean * lean), t.Scale.z);
                if (t.Slope != 0f) t.At.localRotation = Quaternion.Euler(Mathf.Atan(lean) * Mathf.Rad2Deg, 0f, 0f) * t.Turn;
            }
            // a lamp lights the flat street, where its light is worked out: it stays before the place it lights
            for (int i = 0; i < lamps.Length; i++) lamps[i].At.position = lamps[i].World;
            foreach (var w in workers) w.Body.color = w.Still.color;          // (whoever has gone home for the night is gone here too)
            for (int i = 0; i < stills.Length; i++) { ref var s = ref stills[i]; s.Own = s.At.color; s.At.color = new Color(s.Own.r, s.Own.g, s.Own.b, s.Own.a * (1f - gone)); }
            Round(eye, true); Lie(true); Spill(true);
        }

        /// <summary>As soon as it is drawn.</summary>
        public void PutBack()
        {
            if (!placed) return; placed = false; Round(default, false); Lie(false); Spill(false);
            for (int i = 0; i < stills.Length; i++) if (stills[i].At != null) stills[i].At.color = stills[i].Own;
            for (int i = 0; i < things.Length; i++) { ref var t = ref things[i]; if (t.At == null) continue; t.At.localPosition = t.Position; t.At.localScale = t.Scale; if (t.Slope != 0f) t.At.localRotation = t.Turn; }
            for (int i = 0; i < lamps.Length; i++) if (lamps[i].At != null) lamps[i].At.localPosition = lamps[i].Local;
        }

        // The children walk before everything, but at the well their way goes round behind it (StreetDepthLane): there they stand back on the paving. In the
        // painting they are behind the well from the first, so unlike the rest they are drawn, in the street's quarter-up depths, along the eye's own ray.
        sealed class Walker { public PlatformerController Body; public Transform[] Parts; public Vector3[] Position, Scale; public bool Behind; }
        Walker[] walkers = Array.Empty<Walker>(); float laneDeep;
        const float Paving = 1.44f, Edge = 0.42f, Terrace = 1.84f, Fall = 0.08f;      // the walk's height, how deep it is, and the terrace behind it (tools/art/menuworld/street/strip.py)
        /// <summary>How far back behind the well they are (m).</summary>
        const float Behind = 1.45f;

        void Walkers()
        {
            var lane = StreetDepthLane.Instance; if (lane == null || lane.Lookers == null || lane.Features == null) return; foreach (var f in lane.Features) laneDeep = Mathf.Max(laneDeep, f.Depth); if (laneDeep <= 0f) return;
            var scarves = UnityEngine.Object.FindObjectsByType<ScarfRibbon>(FindObjectsInactive.Include, FindObjectsSortMode.None); var all = new List<Walker>();
            foreach (var l in lane.Lookers)
            {
                if (l == null || l.Body == null) continue; var parts = new List<Transform>(); foreach (Transform t in l.Body.transform) if (t.TryGetComponent<Renderer>(out _)) parts.Add(t); foreach (var s in scarves) if (s.Body == l.Body) parts.Add(s.transform);
                all.Add(new Walker { Body = l.Body, Parts = parts.ToArray(), Position = new Vector3[parts.Count], Scale = new Vector3[parts.Count] });
            }
            walkers = all.ToArray();
        }

        void Round(Vector3 eye, bool go)
        {
            foreach (var w in walkers)
            {
                if (!go) { if (w.Behind) for (int i = 0; i < w.Parts.Length; i++) if (w.Parts[i] != null) { w.Parts[i].position = w.Position[i]; w.Parts[i].localScale = w.Scale[i]; } w.Behind = false; continue; }
                float along = w.Body != null ? Mathf.Clamp01(w.Body.DepthY / laneDeep) : 0f; w.Behind = along > 0.001f; if (!w.Behind) continue;
                float back = Behind * along, feet = Paving + w.Body.DepthY, floor = back > Edge ? Terrace + Fall * (back - Edge) : Paving; var off = new Vector3(0f, up * Mathf.Max(0f, floor - feet), up * back);
                float k = (Mathf.Max(up, 0.25f) * back - eye.z) / (up * back - eye.z);
                for (int i = 0; i < w.Parts.Length; i++) { var t = w.Parts[i]; w.Position[i] = t.position; w.Scale[i] = t.localScale; t.position = eye + (w.Position[i] + off - eye) * k; t.localScale = w.Scale[i] * k; }
            }
        }

        public void Dispose()
        {
            Home(); foreach (var w in workers) if (w.Body != null) { UnityEngine.Object.Destroy(w.Body.sprite); UnityEngine.Object.Destroy(w.Body.gameObject); }
            foreach (var p in pieces) if (p.Mesh != null) UnityEngine.Object.Destroy(p.Mesh); foreach (var m in paints.Values) if (m != null) UnityEngine.Object.Destroy(m); if (deep != null) UnityEngine.Object.Destroy(deep); if (root != null) UnityEngine.Object.Destroy(root);
            pieces = Array.Empty<Piece>(); paints.Clear(); stoodDown.Clear(); things = Array.Empty<Thing>(); lamps = Array.Empty<Kept>(); stills = Array.Empty<Faded>(); workers = Array.Empty<Worker>(); walkers = Array.Empty<Walker>(); pool = null; able = Ready = false;
        }
    }
}
