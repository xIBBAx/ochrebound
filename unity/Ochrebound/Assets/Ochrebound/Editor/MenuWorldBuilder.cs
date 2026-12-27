using System;
using System.IO;
using System.Text;
using Ochrebound.Core.Camera;
using Ochrebound.Game.Menu.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// The world round the title page, from the painter's bench to the engine (tools/art/menuworld makes what this reads).
    ///   Meshes: out/world.bin (the blockout as one closed shell, only the faces an eye can ever see) to Art/MenuWorld.
    ///   Paint:  out/*.png and out/seen.r16 to StreamingAssets/menuworld, block-compressed once, here, at the best setting.
    ///   Views:  Resources/Menu/MenuWorld.asset, the anchors, the bends and the leaves a page can lie on.
    ///     Ochrebound.EditorTools.MenuWorldBuilder.Meshes(dir) / Paint(dir) / Views()
    /// </summary>
    public static class MenuWorldBuilder
    {
        const string Art = "Assets/Ochrebound/Art/MenuWorld", Out = "Assets/StreamingAssets/" + MenuWorldPaint.Folder;
        const string AssetPath = "Assets/Ochrebound/Resources/" + MenuWorldAsset.ResourcePath + ".asset";

        /// <summary>Where the painter's bench is: Meshes and Paint are given it, Views reads the measures of the two loose pieces there.</summary>
        public static string Source = System.IO.Path.GetFullPath(System.Environment.GetEnvironmentVariable("OCHRE_MENU_SOURCE") ?? "../../../ochrebound-handoff/menu360/out").Replace('\\', '/');

        public static string Meshes(string dir)
        {
            Source = dir; Directory.CreateDirectory(Art); var log = new StringBuilder();
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(dir, "world.bin"))))
            {
                int groups = r.ReadInt32();
                for (int g = 0; g < groups; g++)
                {
                    string name = Encoding.ASCII.GetString(r.ReadBytes(16)).TrimEnd('\0'); int nv = r.ReadInt32(), ni = r.ReadInt32();
                    var v = new Vector3[nv]; var n = new Vector3[nv]; var u = new Vector2[nv]; var t = new int[ni];
                    for (int i = 0; i < nv; i++) v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < nv; i++) n[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < nv; i++) u[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < ni; i++) t[i] = r.ReadInt32();
                    string path = $"{Art}/{name}.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool made = m == null; if (made) m = new Mesh();
                    m.Clear(); m.name = "Menu world " + name; m.indexFormat = nv > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                    m.vertices = v; if (name != "sky") m.uv = u; m.triangles = t; m.RecalculateBounds(); m.UploadMeshData(false);
                    if (made) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
                    log.AppendLine($"{name}: {nv} vertices, {ni / 3} triangles, {m.bounds.min:0.0} to {m.bounds.max:0.0}");
                }
            }
            log.Append(East(dir)); log.Append(Relief(dir)); log.Append(Water(dir)); AssetDatabase.SaveAssets(); return log.ToString();
        }

        // what stands out from the walls, on a page of its own (relief/kit.py, write): every corner says where the lamps' light on it is kept, how far it stirs (m) and in what time
        static string Relief(string dir)
        {
            var log = new StringBuilder();
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(dir, "relief.bin"))))
                for (int g = r.ReadInt32(); g > 0; g--)
                {
                    string name = Encoding.ASCII.GetString(r.ReadBytes(16)).TrimEnd('\0'); int nv = r.ReadInt32(), ni = r.ReadInt32(); var v = new Vector3[nv]; var u = new Vector2[nv]; var more = new Vector4[nv]; var t = new int[ni];
                    for (int i = 0; i < nv; i++) v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < nv; i++) u[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < nv; i++) more[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int i = 0; i < ni; i++) t[i] = r.ReadInt32();
                    string path = $"{Art}/relief_{name}.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool made = m == null; if (made) m = new Mesh();
                    m.Clear(); m.name = "Menu world relief " + name; m.indexFormat = nv > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; m.vertices = v; m.uv = u; m.SetUVs(1, more); m.triangles = t; m.RecalculateBounds(); m.UploadMeshData(false);
                    if (made) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
                    log.AppendLine($"relief {name}: {nv} vertices, {ni / 3} triangles");
                }
            return log.ToString();
        }

        // the channel in the lane (tools/water.py): the place on its strip, where the lamps' light on it is kept, and how much lighter or darker the painted lane's own water is there
        static string Water(string dir)
        {
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(dir, "water.bin"))))
            {
                int nv = r.ReadInt32(), ni = r.ReadInt32(); var v = new Vector3[nv]; var u = new Vector2[nv]; var light = new Vector2[nv]; var tone = new Vector3[nv]; var t = new int[ni];
                for (int i = 0; i < nv; i++) v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < nv; i++) u[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < nv; i++) light[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < nv; i++) tone[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < ni; i++) t[i] = r.ReadInt32();
                string path = $"{Art}/water.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool made = m == null; if (made) m = new Mesh();
                m.Clear(); m.name = "Menu world water"; m.vertices = v; m.uv = u; m.SetUVs(1, light); m.SetUVs(2, tone); m.triangles = t; m.RecalculateBounds(); m.UploadMeshData(false);
                if (made) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
                return $"water: {nv} vertices, {ni / 3} triangles\n";
            }
        }

        // the street's end: every corner with the place in the painting it shows; and the oak, a card on the street's own plane
        static string East(string dir)
        {
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(dir, "east.bin"))))
            {
                int nv = r.ReadInt32(), ni = r.ReadInt32(); Vector3[] Three() { var a = new Vector3[nv]; for (int i = 0; i < nv; i++) a[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return a; }
                var v = Three(); Three(); var q = Three(); var t = new int[ni]; for (int i = 0; i < ni; i++) t[i] = r.ReadInt32();
                Save("east", v, q, t);
            }
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(dir, "hung.bin")))) foreach (var name in new[] { "hung", "lantern" })      // the bracket and the awning next door, then the lantern about its own middle (tools/hung.py)
            {
                int nv = r.ReadInt32(), ni = r.ReadInt32(); Vector3[] Three() { var a = new Vector3[nv]; for (int i = 0; i < nv; i++) a[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return a; }
                var v = Three(); var q = Three(); var own = Three(); var t = new int[ni]; for (int i = 0; i < ni; i++) t[i] = r.ReadInt32(); Save(name, v, q, t, own);
            }
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(dir, "fringe.bin")))) foreach (var name in new[] { "fringe", "fringe_beyond" })      // tiles and ivy past the walls' edges (tools/fringe.py)
            {
                int nv = r.ReadInt32(), ni = r.ReadInt32(); Vector3[] Three() { var a = new Vector3[nv]; for (int i = 0; i < nv; i++) a[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return a; }
                var v = Three(); var q = Three(); var own = Three(); var t = new int[ni]; for (int i = 0; i < ni; i++) t[i] = r.ReadInt32(); Save(name, v, q, t, own);
            }
            var e = Numbers(dir, "tree"); float x0 = e[0], y0 = e[1], x1 = x0 + e[2], y1 = y0 + e[3];
            Save("tree", new[] { new Vector3(x0, y0, 0.02f), new Vector3(x0, y1, 0.02f), new Vector3(x1, y1, 0.02f), new Vector3(x1, y0, 0.02f) }, new[] { new Vector3(0, 0), new Vector3(0, 1), new Vector3(1, 1), new Vector3(1, 0) }, new[] { 0, 1, 2, 0, 2, 3 });
            return "east, tree, hung, lantern, fringe\n";
        }
        static void Save(string name, Vector3[] v, Vector3[] paint, int[] t, Vector3[] own = null)
        {
            string path = $"{Art}/{name}.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool made = m == null; if (made) m = new Mesh();
            m.Clear(); m.name = "Menu world " + name; m.indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; m.vertices = v; m.SetUVs(0, paint); if (own != null) m.SetUVs(1, own); m.triangles = t; m.RecalculateBounds(); m.UploadMeshData(false);
            if (made) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        }
        static float[] Numbers(string dir, string line, string file = "extras.txt")
        {
            foreach (var l in File.ReadAllLines(Path.Combine(dir, file))) { var q = l.Trim().Split(' '); if (q[0] == line) return Array.ConvertAll(q[1..], x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)); }
            throw new Exception(file + " has no " + line);
        }

        /// figures.txt (tools/art/menuworld/street/figures.py): stall | x y x y .. | a b c ..
        static MenuWorldAsset.Figure[] Figures(string dir)
        {
            var o = new System.Collections.Generic.List<MenuWorldAsset.Figure>(); var inv = System.Globalization.CultureInfo.InvariantCulture; string[] Words(string s) => s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in File.ReadAllLines($"{dir}/figures.txt"))
            {
                var part = line.Split('|'); if (part.Length != 3) continue; float[] v = Array.ConvertAll(Words(part[1]), s => float.Parse(s, inv)); var c = new Vector2[v.Length / 2]; for (int i = 0; i < c.Length; i++) c[i] = new Vector2(v[2 * i], v[2 * i + 1]);
                o.Add(new MenuWorldAsset.Figure { Stall = part[0].Trim(), Corners = c, Triangles = Array.ConvertAll(Words(part[2]), s => ushort.Parse(s, inv)) });
            }
            return o.ToArray();
        }

        /// <summary>Two greys in one tile, neither of them a colour: the grain for walls close to the eye (red, tools/tooth.py) and the shade of leaves (green, light/leafshade.py).</summary>
        static Texture2D Tooth()
        {
            string p = $"{Art}/tooth.png"; var i = (TextureImporter)AssetImporter.GetAtPath(p);
            if (i.wrapMode != TextureWrapMode.Repeat || i.sRGBTexture || i.textureType != TextureImporterType.Default)
            {
                i.textureType = TextureImporterType.Default; i.sRGBTexture = false; i.mipmapEnabled = true; i.wrapMode = TextureWrapMode.Repeat; i.anisoLevel = 4; i.maxTextureSize = 512; i.textureCompression = TextureImporterCompression.CompressedHQ; i.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        /// <summary>A picture that goes round for ever along the channel (tools/water.py, tools/ripple.py): its water, or the slopes of the ripples on it.</summary>
        static Texture2D Endless(string name, bool colour)
        {
            string p = $"{Art}/{name}.png"; var i = (TextureImporter)AssetImporter.GetAtPath(p); var up = colour ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (i.wrapModeU != TextureWrapMode.Repeat || i.wrapModeV != up || i.sRGBTexture != colour || i.maxTextureSize != 4096 || i.anisoLevel != 8)
            {
                i.textureType = TextureImporterType.Default; i.sRGBTexture = colour; i.mipmapEnabled = true; i.filterMode = FilterMode.Trilinear; i.wrapModeU = TextureWrapMode.Repeat; i.wrapModeV = up; i.anisoLevel = 8; i.maxTextureSize = 4096; i.alphaSource = TextureImporterAlphaSource.None; i.textureCompression = TextureImporterCompression.CompressedHQ; i.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static Texture2D Cut(string name)
        {
            string p = $"{Art}/{name}.png"; var i = (TextureImporter)AssetImporter.GetAtPath(p);
            if (i.wrapMode != TextureWrapMode.Clamp || i.npotScale != TextureImporterNPOTScale.None || i.maxTextureSize != 4096)
            {
                i.textureType = TextureImporterType.Default; i.sRGBTexture = true; i.alphaIsTransparency = true; i.npotScale = TextureImporterNPOTScale.None; i.mipmapEnabled = true; i.filterMode = FilterMode.Trilinear; i.wrapMode = TextureWrapMode.Clamp; i.anisoLevel = 4; i.maxTextureSize = 4096; i.textureCompression = TextureImporterCompression.CompressedHQ; i.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        /// <summary>The ball on the terrace's gate pier: a sprite 0.95 m across, held at its middle.</summary>
        static Sprite Finial()
        {
            string p = $"{Art}/finial.png"; var i = (TextureImporter)AssetImporter.GetAtPath(p); const float Ppu = 268.4f / 0.95f;
            if (i.textureType != TextureImporterType.Sprite || !Mathf.Approximately(i.spritePixelsPerUnit, Ppu))
            {
                i.textureType = TextureImporterType.Sprite; i.spriteImportMode = SpriteImportMode.Single; i.spritePixelsPerUnit = Ppu; i.sRGBTexture = true; i.alphaIsTransparency = true; i.mipmapEnabled = true; i.filterMode = FilterMode.Trilinear; i.wrapMode = TextureWrapMode.Clamp;
                var t = new TextureImporterSettings(); i.ReadTextureSettings(t); t.spriteAlignment = (int)SpriteAlignment.Center; t.spriteMeshType = SpriteMeshType.FullRect; i.SetTextureSettings(t); i.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(p);
        }

        static byte[] Packed(Color32[] p, int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false); t.SetPixels32(p); t.Apply(false); EditorUtility.CompressTexture(t, TextureFormat.BC7, TextureCompressionQuality.Best);
            if (t.format != TextureFormat.BC7) throw new Exception($"{w}x{h} was left {t.format}");
            var b = t.GetRawTextureData(); UnityEngine.Object.DestroyImmediate(t); return b;
        }
        /// <summary>A picture of any size with its smaller sizes, each packed by itself: Unity leaves a chain of sizes that are not powers of two unpacked without a word.</summary>
        static void Chain(Stream to, Color32[] src, int width, int height, int sizes)
        {
            if (sizes == 1 && width % 4 == 0 && height % 4 == 0) { var b = Packed(src, width, height); to.Write(b, 0, b.Length); return; }
            var full = new Texture2D(width, height, TextureFormat.RGBA32, sizes, false); full.SetPixels32(src); full.Apply(true);
            for (int m = 0; m < sizes; m++)
            {
                int w = Math.Max(1, width >> m), h = Math.Max(1, height >> m), W = (w + 3) & ~3, H = (h + 3) & ~3; var a = full.GetPixels32(m); var one = new Color32[W * H];
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) one[y * W + x] = a[Math.Min(y, h - 1) * w + Math.Min(x, w - 1)];
                var b = Packed(one, W, H); to.Write(b, 0, b.Length);
            }
            UnityEngine.Object.DestroyImmediate(full);
        }

        [Serializable] sealed class Strip { public int y, h; public int[] c, a; }
        [Serializable] sealed class Piece { public int l, x, y, w, h, n; public string to; public int[] z; public Strip[] t; }
        [Serializable] sealed class Head { public int w, h, sizes, layers; public string kind, form; public Piece[] parts; }

        /// <summary>The files that ship hold pictures (tools/art/menuworld/pack.py). A browser unpacks them as it goes; for the editor
        /// they are made into textures' own bytes once, in the Library. Asked before every Play, and done at once when nothing changed.</summary>
        [MenuItem("Ochrebound/Menu/Unpack the world's paint")]
        public static string Unpack()
        {
            string log = "";
            foreach (var n in MenuWorldPaint.Names)
            {
                string from = $"{Out}/{n}{MenuWorldPaint.Extension}", to = MenuWorldPaint.Kept(n); if (!File.Exists(from) || File.Exists(to) && File.GetLastWriteTimeUtc(to) >= File.GetLastWriteTimeUtc(from)) continue;
                var clock = System.Diagnostics.Stopwatch.StartNew(); EditorUtility.DisplayProgressBar("The world round the title page", $"Unpacking {n}", 0.5f);
                try { Directory.CreateDirectory(Path.GetDirectoryName(to)); using (var f = File.Create(to + ".new")) Unpack(File.ReadAllBytes(from), f); File.Delete(to); File.Move(to + ".new", to); }
                finally { EditorUtility.ClearProgressBar(); }
                log += $"{n} {new FileInfo(to).Length:n0} bytes, {clock.Elapsed.TotalSeconds:0.0} s\n";
            }
            return log;
        }
        static void Unpack(byte[] b, Stream to)
        {
            if (b.Length < 8 || BitConverter.ToUInt32(b, 0) != 0x544e504f) throw new Exception("not a paint file");
            int at = BitConverter.ToInt32(b, 4); var h = JsonUtility.FromJson<Head>(System.Text.Encoding.UTF8.GetString(b, 8, at)); at += 8;
            using var w = new BinaryWriter(to, System.Text.Encoding.UTF8, true); w.Write(h.w); w.Write(h.h); w.Write(h.sizes); w.Write(h.layers);
            if (h.kind == "depth")
            {
                foreach (var p in h.parts)
                {
                    int n = p.w * p.h, all = n * p.n; var d = new byte[all * 2]; using (var g = new System.IO.Compression.GZipStream(new MemoryStream(b, at + p.z[0], p.z[1]), System.IO.Compression.CompressionMode.Decompress)) for (int got = 0, k; got < d.Length && (k = g.Read(d, got, d.Length - got)) > 0;) got += k;
                    var u = new ushort[all]; for (int c = 0; c < p.n; c++) for (int y = 0; y < p.h; y++) { ushort last = y > 0 ? u[(y - 1) * p.w * p.n + c] : (ushort)0; for (int x = 0; x < p.w; x++) { int i = c * n + y * p.w + x; last = (ushort)(last + (d[i] << 8 | d[all + i])); u[(y * p.w + x) * p.n + c] = last; } }
                    foreach (var v in u) w.Write(v);
                }
                return;
            }
            var one = new Texture2D(2, 2, TextureFormat.RGBA32, false, false); Color32[] Picture(int[] p, int W, int H) { var q = new byte[p[1]]; Array.Copy(b, at + p[0], q, 0, p[1]); if (!one.LoadImage(q) || one.width != W || one.height != H) throw new Exception($"a strip of {one.width}x{one.height}, wanted {W}x{H}"); return one.GetPixels32(); }
            for (int l = 0; l < h.layers; l++)
            {
                var full = new Color32[h.w * h.h];
                foreach (var p in h.parts) if (p.l == l) foreach (var t in p.t)
                {
                    var c = Picture(t.c, p.w, t.h); var a = t.a != null && t.a.Length == 2 ? Picture(t.a, p.w, t.h) : null;
                    for (int y = 0; y < t.h; y++) for (int x = 0; x < p.w; x++) { int i = (t.h - 1 - y) * p.w + x; var k = c[i]; k.a = a != null ? a[i].r : (byte)255; full[(p.y + t.y + y) * h.w + p.x + x] = k; }      // Unity hands a picture over from its last row up
                }
                if (h.form == "bc7") Chain(to, full, h.w, h.h, h.sizes); else if (h.form == "r8") foreach (var k in full) w.Write(k.r); else foreach (var k in full) { w.Write(k.r); w.Write(k.g); w.Write(k.b); w.Write(k.a); }
            }
            UnityEngine.Object.DestroyImmediate(one);
        }
        [InitializeOnLoadMethod] static void BeforePlay() => EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingEditMode) Unpack(); };

        /// <summary>One word for all the files as they are: the page asks for them by it, so that a browser never shows yesterday's paint.</summary>
        public static string Stamp()
        {
            using var sha = System.Security.Cryptography.SHA256.Create(); var all = new MemoryStream();
            foreach (var n in MenuWorldPaint.Names) { var d = sha.ComputeHash(File.ReadAllBytes($"{Out}/{n}{MenuWorldPaint.Extension}")); all.Write(d, 0, d.Length); }
            var shape = sha.ComputeHash(File.ReadAllBytes($"{Out}/{MenuStreet.File}")); all.Write(shape, 0, shape.Length);
            return BitConverter.ToString(sha.ComputeHash(all.ToArray())).Replace("-", "").ToLowerInvariant()[..12];
        }

        /// <summary>What flies and falls (Shaders/MenuLife.shader has the paths): birds of five strokes each, and cards for the rest.</summary>
        [MenuItem("Ochrebound/Menu/Build what flies and falls")]
        public static string Life()
        {
            var rng = new System.Random(20261223); float U(float a, float b) => a + (float)rng.NextDouble() * (b - a); Vector3 P(string n) { var q = Numbers(Source, n, "life.txt"); return new Vector3(q[0], q[1], q[2]); }
            var at = new System.Collections.Generic.List<Vector3>(); var what = new System.Collections.Generic.List<Vector4>(); var place = new System.Collections.Generic.List<Vector4>(); var way = new System.Collections.Generic.List<Vector4>(); var tri = new System.Collections.Generic.List<int>();
            void Bird(Vector3 c, float r, float high, int rounds, int beats, float span, bool his, float air)
            {
                float n = U(0f, 1f); void V(float x, float y, float z) { at.Add(new Vector3(x, y, z)); what.Add(new Vector4(0f, n, his ? 1f : 0f, air)); place.Add(new Vector4(c.x, c.y, c.z, r)); way.Add(new Vector4(rounds, high, span * 0.5f, beats)); }
                void Stroke(Vector2 a, Vector2 z) { int o = at.Count; V(a.x, -1f, a.y); V(a.x, 1f, a.y); V(z.x, -1f, z.y); V(z.x, 1f, z.y); tri.AddRange(new[] { o, o + 1, o + 2, o + 1, o + 3, o + 2 }); }
                foreach (float s in new[] { 1f, -1f }) { Stroke(new Vector2(s * 0.01f, 0f), new Vector2(s * 0.45f, 0.06f)); Stroke(new Vector2(s * 0.452f, 0.06f), new Vector2(s, -0.14f)); }
                Stroke(new Vector2(0f, -0.42f), new Vector2(0f, 0.30f));
            }
            void Card(int kind, Vector3 c, float wide, Vector4 how, float own = -1f)
            {
                float n = own < 0f ? U(0f, 1f) : own; int b = at.Count; for (int i = 0; i < 4; i++) { float x = i % 2 * 2 - 1, y = i / 2 * 2 - 1; at.Add(new Vector3(x, y, 0f)); what.Add(new Vector4(kind, n, x * 0.5f + 0.5f, y * 0.5f + 0.5f)); place.Add(new Vector4(c.x, c.y, c.z, wide)); way.Add(how); }
                tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            string Keep(string name)
            {
                string path = $"{Art}/{name}.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool made = m == null; if (made) m = new Mesh(); m.Clear(); m.name = "Menu world " + name;
                m.SetVertices(at); m.SetUVs(0, what); m.SetUVs(1, place); m.SetUVs(2, way); m.SetTriangles(tri, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 900f); m.UploadMeshData(false); if (made) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
                string s = $"{name}: {at.Count} vertices, {tri.Count / 3} triangles\n"; at.Clear(); what.Clear(); place.Clear(); way.Clear(); tri.Clear(); return s;
            }
            // about the giant's face, slow and broad-winged; over the belfry, quick and small
            Vector3 g = P("giant"), g2 = P("giant2"), bell = P("belfry"); for (int i = 0; i < 6; i++) Bird(g + new Vector3(U(-6f, 6f), U(-5f, 5f), U(-6f, 6f)), U(9f, 21f), U(1.2f, 3.4f), (i % 3 == 0 ? -1 : 1) * rng.Next(6, 10), rng.Next(330, 460), U(2.0f, 2.8f), true, 0.10f);
            for (int i = 0; i < 4; i++) Bird(g2 + new Vector3(U(-6f, 6f), U(-6f, 6f), U(-6f, 6f)), U(10f, 18f), U(1.2f, 3f), (i == 0 ? -1 : 1) * rng.Next(5, 8), rng.Next(330, 460), U(2.0f, 2.6f), true, 0.22f);
            for (int i = 0; i < 15; i++) Bird(bell + new Vector3(U(-1.5f, 1.5f), U(-1.8f, 1.8f), U(-1.5f, 1.5f)), U(3.2f, 7.6f), U(0.5f, 1.4f), (i % 5 == 0 ? -1 : 1) * rng.Next(13, 24), rng.Next(900, 1300), U(0.50f, 0.68f), false, 0.06f);
            string log = Keep("birds");
            for (int i = 0; i < 46; i++) Card(1, new Vector3(U(0.2f, 6.4f), U(2.5f, 5.6f), U(-13.8f, -9.6f)), U(0.10f, 0.40f), new Vector4(rng.Next(5, 14), 0f, U(0.0035f, 0.0085f), rng.Next(20, 60)));
            const float lane = -0.80f; float Beside(float z) => Mathf.Abs(z + 4f) < 0.62f ? z + (z > -4f ? 0.62f : -0.62f) : z;      // what falls comes to lie on the stones; what goes into the channel is carried off (below)
            for (int i = 0; i < 7; i++) Card(2, new Vector3(U(9.5f, 13f), U(7.5f, 9.5f), Beside(U(-6.2f, -4.2f))), U(-1.6f, -0.5f), new Vector4(rng.Next(5, 8), lane + 0.007f, U(0.045f, 0.07f), 0f));            // down past the Story view, from the oak
            for (int i = 0; i < 6; i++) Card(2, new Vector3(U(1.5f, 5.0f), U(8f, 9.5f), Beside(U(-6.4f, -3.8f))), U(0.4f, 1.3f), new Vector4(rng.Next(5, 8), lane + 0.007f, U(0.045f, 0.07f), 0f));               // and past the Sound Folio's, from the arch
            for (int i = 0; i < 3; i++) Card(2, new Vector3(U(5.4f, 8.6f), U(7.5f, 9f), Beside(U(-5.9f, -4.5f))), U(0.3f, 0.8f), new Vector4(rng.Next(4, 7), lane + 0.007f, U(0.045f, 0.06f), 0f));                // and before the ledger
            // the drops off the arch and off the belfry: the stone they have wetted, then each with the six it breaks into and the ring round them; and what the channel carries off
            for (int k = 0; k < 2; k++) Card(3, P("drop" + k), 0f, new Vector4(1f, lane, 0f, 8f), 0f);
            for (int k = 0; k < 2; k++) for (int i = 0; i < 3 + k * 2; i++) { float own = U(0f, 1f), big = U(0.006f, 0.010f); int rounds = rng.Next(37, 47); for (int piece = 0; piece < 8; piece++) Card(3, P("drop" + k), 0f, new Vector4(rounds, lane, big, piece), own); }
            for (int i = 0; i < 4; i++) Card(7, new Vector3(-30f, -0.944f, 0f), U(0.04f, 0.08f), new Vector4(1f, 36f, U(0.045f, 0.062f), 0f), (i + U(0.1f, 0.9f)) / 4f);
            // pollen over the lane where the sun is on it; at the flowers butterflies; at the two lamps moths; in the green by the Door, under the white vine and low over the lane the fireflies
            for (int i = 0; i < 34; i++) Card(1, new Vector3(U(1.5f, 14f), U(-0.4f, 5.2f), U(-6.6f, -2.2f)), U(0.15f, 0.55f), new Vector4(rng.Next(4, 11), 0f, U(0.0035f, 0.0075f), rng.Next(16, 48)));
            void Wings(Vector3 c, float wide, int kind, float span)
            {
                float n = U(0f, 1f); var how = new Vector4(kind > 2 ? rng.Next(60, 96) : rng.Next(26, 40), kind, span * 0.5f, kind > 2 ? rng.Next(4300, 5200) : rng.Next(1500, 2100));
                foreach (float s in new[] { 1f, -1f }) { int b = at.Count; for (int k = 0; k < 4; k++) { float x = k % 2, y = k / 2; at.Add(new Vector3(s * (x > 0.5f ? 1f : 1e-3f), y * 2f - 1f, 0f)); what.Add(new Vector4(8f, n, x, y)); place.Add(new Vector4(c.x, c.y, c.z, wide)); way.Add(how); } tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
            }
            Wings(new Vector3(13.7f, 3.05f, -1.35f), 0.75f, 0, 0.070f); Wings(new Vector3(14.2f, 2.95f, -1.25f), 0.80f, 1, 0.066f); Wings(new Vector3(13.9f, 4.5f, -1.2f), 0.70f, 0, 0.066f); Wings(new Vector3(17.5f, 4.9f, -1.5f), 0.80f, 1, 0.074f);       // the rock garden, the ivy over the arch and on the forge
            Wings(new Vector3(1.9f, 6.9f, -1.65f), 0.80f, 1, 0.084f); Wings(new Vector3(2.5f, 6.2f, -1.7f), 0.85f, 2, 0.078f); Wings(new Vector3(1.6f, 3.9f, -9.3f), 0.55f, 0, 0.060f);                // the white vine; one has come in to the ivy
            for (int i = 0; i < 4; i++) Wings(new Vector3(2.54f, 5.36f, -13.38f), U(0.20f, 0.42f), 3, U(0.030f, 0.042f)); for (int i = 0; i < 3; i++) Wings(new Vector3(13.435f, 4.62f, -7.18f), U(0.18f, 0.36f), 3, U(0.030f, 0.040f));
            void Spark(Vector3 c, float wide) => Card(9, c, wide, new Vector4(rng.Next(7, 13), rng.Next(37, 61), U(0.075f, 0.105f), 0f));
            for (int i = 0; i < 9; i++) Spark(new Vector3(U(12.4f, 15.2f), U(2.1f, 3.5f), U(-1.6f, -1.0f)), U(0.4f, 0.9f)); for (int i = 0; i < 5; i++) Spark(new Vector3(U(0.6f, 3.0f), U(5.0f, 7.4f), U(-2.3f, -1.5f)), U(0.4f, 0.9f)); for (int i = 0; i < 6; i++) Spark(new Vector3(U(4.5f, 10.5f), U(-0.45f, 0.3f), U(-6.0f, -3.0f)), U(0.5f, 1.0f));
            log += Keep("fall");
            // the pennants at the belfry, hung where they were painted (tools/bunting.py): a cord as a thin ribbon, each pennant six rows deep so that it can bend
            foreach (var l in File.ReadAllLines(Path.Combine(Source, "bunting.txt")))
            {
                var w = l.Trim().Split(' '); if (w.Length < 8) continue; int run = int.Parse(w[1]), o; var q = Array.ConvertAll(w[3..], x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)); Vector3 V3(int i) => new Vector3(q[i], q[i + 1], q[i + 2]);
                if (w[0] == "cord")
                {
                    int m = q.Length / 4; for (int i = 0; i < m; i++)
                    {
                        Vector3 p = V3(i * 4), d = (V3(Mathf.Min(i + 1, m - 1) * 4) - V3(Mathf.Max(i - 1, 0) * 4)).normalized; o = at.Count;
                        foreach (float s in new[] { -1f, 1f }) { at.Add(new Vector3(0f, s, q[i * 4 + 3])); what.Add(new Vector4(6f, run, s, 0f)); place.Add(new Vector4(p.x, p.y, p.z, 0.017f)); way.Add(new Vector4(d.x, d.y, d.z, 0f)); }
                        if (i > 0) tri.AddRange(new[] { o - 2, o - 1, o, o - 1, o + 1, o });
                    }
                    continue;
                }
                Vector3 a = V3(0), b = V3(3), tip = V3(6), mid = (a + b) * 0.5f, half = (b - a) * 0.5f; float drop = Vector3.Distance(mid, tip); const int rows = 6; o = at.Count;
                for (int r = 0; r <= rows; r++) foreach (float s in new[] { -1f, 1f }) { float k = r / (float)rows; at.Add(new Vector3(s * (1f - k), k, q[9])); what.Add(new Vector4(w[2] == "r" ? 4f : 5f, run, s * (1f - k), k)); place.Add(new Vector4(mid.x, mid.y, mid.z, half.magnitude)); var u = half.normalized; way.Add(new Vector4(u.x, u.y, u.z, drop)); }
                for (int r = 0; r < rows; r++) { int c = o + r * 2; tri.AddRange(new[] { c, c + 1, c + 2, c + 1, c + 3, c + 2 }); }
            }
            log += Keep("cloth"); log += Clouds(); AssetDatabase.SaveAssets(); return log;
        }

        /// <summary>The clouds that go by (Shaders/MenuShell.shader, MENU_CLOUD): cards, each with one of the painters' own clouds (tools/clouds.py), spread over a way of 7680 m that takes half an hour.</summary>
        static string Clouds()
        {
            var rng = new System.Random(20261227); float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var size = Array.ConvertAll(File.ReadAllLines(Path.Combine(Source, "clouds.txt")), l => { var w = l.Split(' '); return new Vector2(int.Parse(w[1]), int.Parse(w[2])); });      // each stands in the middle of its place, 1024 x 256 of 2048 x 1024
            // sixteen near by, where the Story and the Sound Folio have their open sky, so that in either one or two are on their way; eight further off, all round
            float[] side = { 380f, 900f, 560f, 1200f, 700f, 430f, 1050f, 620f, 820f, 350f, 1150f, 500f, 980f, 740f, 400f, 1100f, 2100f, -1100f, 1500f, -2300f, 2700f, -700f, 1800f, -1700f }; int[] which = { 0, 5, 3, 1, 6, 2, 4, 7, 1, 0, 5, 3, 2, 7, 6, 4, 2, 6, 0, 5, 3, 7, 1, 4 };
            var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var how = new System.Collections.Generic.List<Vector4>(); var tri = new System.Collections.Generic.List<int>();
            for (int k = 0; k < side.Length; k++)
            {
                int n = which[k]; Vector2 px = size[n] + new Vector2(8f, 8f); float wide = px.x / px.y, high = U(78f, 118f) * Mathf.Lerp(1f, 1.35f, Mathf.InverseLerp(800f, 2600f, Mathf.Abs(side[k]))), begin = k < 16 ? (k + U(0.2f, 0.8f)) / 16f : (k - 16 + U(0.2f, 0.8f)) / 8f, over = U(540f, 720f); int b = v.Count;
                float u0 = (n % 2 * 1024f + 512f) / 2048f, v0 = 1f - (n / 2 * 256f + 128f) / 1024f;
                for (int i = 0; i < 4; i++) { float x = i % 2 * 2 - 1, y = i / 2 * 2 - 1; v.Add(new Vector3(x, y / wide, 0f)); uv.Add(new Vector2(u0 + x * px.x * 0.5f / 2048f, v0 + y * px.y * 0.5f / 1024f)); how.Add(new Vector4(begin, side[k], high * wide * 0.5f, over)); }
                tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            string path = $"{Art}/clouds.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool made = m == null; if (made) m = new Mesh(); m.Clear(); m.name = "Menu world clouds";
            m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, how); m.SetTriangles(tri, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 9000f); m.UploadMeshData(false); if (made) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return $"clouds: {side.Length}\n";
        }

        static Material Mat(string name, bool far, string shader = "Ochrebound/Menu Shell")
        {
            string p = $"{Art}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var s = Shader.Find(shader);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, p); }
            m.shader = s; if (m.HasProperty("_Far")) m.SetFloat("_Far", far ? 1f : 0f); EditorUtility.SetDirty(m); return m;
        }

        [MenuItem("Ochrebound/Menu/Build the menu world's views")]
        public static string Views()
        {
            var a = AssetDatabase.LoadAssetAtPath<MenuWorldAsset>(AssetPath); bool made = a == null; if (made) a = ScriptableObject.CreateInstance<MenuWorldAsset>();
            MenuWorldAsset.Anchor At(MenuView v, float x, float y, float z, float yaw, float pitch, float fov, float ly, float lp, float ex, float ey, float painted) =>
                new MenuWorldAsset.Anchor { View = v, Pose = new OrbitView(x, y, z, yaw, pitch, fov), LookYaw = ly, LookPitch = lp, LeanX = ex, LeanY = ey, Painted = painted };
            a.Distance = 9f; a.Hub = new Vector2(7.42f, 3.806867f); a.Weight = 10f; a.Cruise = 72f; a.Stride = 0.12f;
            a.Anchors = new[]
            {
                At(MenuView.Wander, 7.42f, 3.806867f, -9f, 0f, 0f, 45.86f, 0f, 0f, 0f, 0f, 0f),
                At(MenuView.Story, 8.30f, 3.30f, -7.30f, 68f, -15f, 50f, 3.5f, 2f, -0.06f, -0.04f, 54f),
                At(MenuView.Options, 7.42f, 4.20f, -8.85f, -6f, 55f, 47f, 2f, 1.5f, -0.03f, -0.02f, 50f),
                At(MenuView.Sound, 6.70f, 4.00f, -7.40f, -52f, -34f, 52f, 3.5f, 2f, -0.06f, -0.04f, 56f),
                At(MenuView.Films, 7.20f, 3.80f, -9.60f, -112f, -2f, 48.5f, 3.5f, 1.8f, -0.06f, -0.04f, 52f),
            };
            // (The eye goes the other way than the look: whoever looks past a pillar goes round it. What is close by stays in the frame and
            // the world slides behind it, and nothing beyond a painting's edge comes in from the side.)
            // Whoever turns in an archway steps to the middle of it first: the ways through the bay swing clear of its two piers, out over
            // the parapet and back. Searched and measured in the solid world (tools/art/menuworld/way): the nearest wall stays 0.42 m off
            // from Story to Films, 0.52 to 0.55 m from Wander and Options to Story, and 0.64 m or more on the others.
            // The eye goes from the room into the street and back through the opening it stands at. It crosses the wall's own plane only when
            // the look has left the piers behind: from a hand's breadth beside that plane a pier's street side would fill part of the frame edge on.
            MenuWorldAsset.Bend Swing(MenuView from, MenuView to, float x, float y, float z) => new MenuWorldAsset.Bend { From = from, To = to, Offset = new Vector3(x, y, z) };
            a.Bends = new[] { Swing(MenuView.Wander, MenuView.Story, -0.5f, 0f, 1.0f), Swing(MenuView.Story, MenuView.Options, -0.7f, 0f, 1.2f), Swing(MenuView.Story, MenuView.Films, -0.5f, 0f, 0.8f),
                              Swing(MenuView.Sound, MenuView.Films, 2.2f, 0f, 0f), Swing(MenuView.Wander, MenuView.Sound, 0.5f, 0f, 0.6f), Swing(MenuView.Options, MenuView.Sound, 0.8f, 0f, 0.4f) };
            a.Leaves = new[]
            {
                // the open ledger on the sill
                new MenuWorldAsset.Leaf { Name = "ledger", View = MenuView.Options, A = new Vector3(6.88f, 3.095f, -7.97f), B = new Vector3(7.68f, 3.095f, -7.97f), C = new Vector3(7.68f, 3.095f, -8.51f), D = new Vector3(6.88f, 3.095f, -8.51f) },
                // the lit plaster on the end wall
                new MenuWorldAsset.Leaf { Name = "screen", View = MenuView.Films, A = new Vector3(-0.66f, 5.15f, -14.30f), B = new Vector3(-0.66f, 5.15f, -10.40f), C = new Vector3(-0.66f, 2.70f, -10.40f), D = new Vector3(-0.66f, 2.70f, -14.30f) },
            };
            Mesh M(string n) => AssetDatabase.LoadAssetAtPath<Mesh>($"{Art}/{n}.asset");
            a.Near = M("near"); a.Front = M("front"); a.Water = M("water"); a.WaterPaint = Endless("water", true); a.Ripple = Endless("ripple", false); a.Mid = M("mid"); a.Ext = M("ext"); a.Sky = M("sky"); a.Shell = Mat("MenuWorldShell", false); a.Shell.SetTexture("_Tooth", Tooth()); a.Distant = Mat("MenuWorldDistant", true);
            a.East = M("east"); a.Tree = M("tree"); a.Legs = M("legs"); a.Yard = M("yard"); a.Card = Mat("MenuWorldCard", false, "Ochrebound/Menu Card");
            a.Birds = M("birds"); a.Fall = M("fall"); a.Cloth = M("cloth"); a.Clouds = M("clouds"); a.CloudPaint = Cut("clouds"); a.Live = Mat("MenuWorldLive", false, "Ochrebound/Menu Life"); a.Live.SetTexture("_Leaf", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/fallen_leaf.png"));
            a.Street = Mat("MenuStreet", false, "Ochrebound/WorldLit"); a.Street.EnableKeyword("OCHRE_STAND"); a.Street.SetFloat("_ZWrite", 1f); a.Street.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); a.Figures = Figures(Source);
            var l = Numbers(Source, "lantern", "hung.txt"); a.LanternAt = new Vector2(l[0], l[1]); var c = Numbers(Source, "crop", "hung.txt"); a.HungCrop = new Vector4(c[0], c[1], c[2], c[3]); a.Hung = M("hung"); a.Lantern = M("lantern"); a.HungPaint = Cut("hung"); a.Fringe = M("fringe"); a.FringeBeyond = M("fringe_beyond"); a.FringePaint = Cut("fringe"); a.Terrace = M("terrace"); a.Finial = Finial();
            a.ReliefBeyond = M("relief_beyond"); a.ReliefBeyondLeaves = M("relief_beyond_leaves"); a.ReliefNear = M("relief_loggia"); a.ReliefNearLeaves = M("relief_loggia_leaves"); a.ReliefLegs = M("relief_legs"); a.ReliefLegsLeaves = M("relief_legs_leaves");
            a.GiantCrop = new Vector4(800f, 40f, 2504f, 1668f);                         // the sheet of titanbody.py: head, chest and body, to the horizon
            a.Giant = new Vector3(74.1f, 30.8f, 12000f);                                // his face, and as far off as a mountain
            var e = Numbers(Source, "east"); a.EastEye = new OrbitView(e[0], e[1], e[2], e[3], e[4], e[5]); a.EastCrop = new Vector4(e[6], e[7], e[8], e[9]); var o = Numbers(Source, "tree"); a.TreeSize = new Vector2Int((int)o[4], (int)o[5]); a.Paint = Stamp();
            if (made) AssetDatabase.CreateAsset(a, AssetPath); else EditorUtility.SetDirty(a);
            AssetDatabase.SaveAssets(); return AssetPath;
        }
    }
}
