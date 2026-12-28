using System;
using System.Collections;
using Ochrebound.Game.World;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.IO;
using Unity.Collections;
using UnityEngine.Networking;
#endif

namespace Ochrebound.Game.Menu.World
{
    /// <summary>
    /// The paint of the world round the title page. It is not in the game's own data: the title opens without it, and it comes
    /// in afterwards, one picture at a time. On the web the page itself unpacks the pictures and hands over finished textures
    /// (Plugins/WebGL/OchrePaint.jslib): not a byte of them passes through the game's memory, and no frame waits for them. In
    /// the editor the same files were made into textures' own bytes beforehand (Editor/MenuWorldBuilder.cs, Unpack).
    /// Until the last of it is here the menu's pages open the way they always have.
    /// </summary>
    public sealed class MenuWorldPaint
    {
        public const string Folder = "menuworld", Extension = ".paint";
        public const int Views = 4, Maps = 2 * Views;

        /// <summary>Every file, in the order it comes: the four paintings, the masonry round the eye, everything out in the street, what stands out from the walls, the sides
        /// of the street's own things that its painter could not show, the giant, his eyes, the street past its painted end, the oak, the sky, what the lamps give, what stirs, how freely the clouds go, and what
        /// each painting surely sees (1 / depth) with, along its outlines, what it may see close by (from and to).</summary>
        public static readonly string[] Names = { "story", "options", "sound", "films", "surfaces", "street", "relief", "standing", "titan", "eyes", "east", "tree", "sky", "light", "life", "drift", "seen" };
        enum Page { Story, Options, Sound, Films, Surfaces, Street, Relief, Standing, Titan, Eyes, East, Tree, Sky, Light, Life, Drift, Seen }

        static readonly int[] ViewIds = { Shader.PropertyToID("_View0"), Shader.PropertyToID("_View1"), Shader.PropertyToID("_View2"), Shader.PropertyToID("_View3") };
        static readonly int AtlasId = Shader.PropertyToID("_Atlas"), SkyId = Shader.PropertyToID("_Sky"), SeenId = Shader.PropertyToID("_Seen"), SpanId = Shader.PropertyToID("_Span"), TitanId = Shader.PropertyToID("_Titan"), PaintId = Shader.PropertyToID("_Paint"),
            EyesId = Shader.PropertyToID("_Eyes"), LifeId = Shader.PropertyToID("_Life"), LightId = Shader.PropertyToID("_Light"), DriftId = Shader.PropertyToID("_Drift");

        public bool Ready { get; private set; }
        public bool Failed { get; private set; }
        /// <summary>Nobody is looking: the title's paper is still over everything and waits for this. All of it goes on the card as fast as it comes, not a small step a frame.</summary>
        public static bool Hurry { get; internal set; }
        public float Progress => (float)done / Names.Length;
        readonly Texture[] all = new Texture[Names.Length + 1]; int done;
        public Texture this[string name] => all[Array.IndexOf(Names, name)];

        /// <param name="loggia">the masonry round the eye: it has a page of paint to itself</param>
        /// <param name="relief">what stands out from the walls: a page of its own as well</param>
        /// <param name="on">everything out in the street, and the sky</param>
        public IEnumerator Load(MenuWorldAsset world, Material loggia, Material far, Material east, Material tree, Material[] relief, params Material[] on)
        {
            void Both(int id, Texture t) { loggia.SetTexture(id, t); foreach (var m in on) m.SetTexture(id, t); foreach (var m in relief) m.SetTexture(id, t); }
            Begin(world);
            for (int i = 0; i < Names.Length; i++)
            {
                yield return Bring(i);
                var t = all[i]; if (t == null) { Failed = true; yield break; }
                bool walls = i <= (int)Page.Standing || i == (int)Page.East || i == (int)Page.Tree, exact = i == (int)Page.Seen;
                Look(t, Names[i], exact ? FilterMode.Point : walls ? FilterMode.Trilinear : FilterMode.Bilinear, walls ? 16 : 1);     // the pictures on walls have their smaller sizes: seen small, nothing in them glitters
                switch ((Page)i)
                {
                    case Page.Surfaces: loggia.SetTexture(AtlasId, t); break;
                    case Page.Street: foreach (var m in on) m.SetTexture(AtlasId, t); break;
                    case Page.Relief: foreach (var m in relief) m.SetTexture(AtlasId, t); break;
                    case Page.Standing: t.mipMapBias = ParallaxLayer.PlateMipBias; break;                                              // MenuStreet asks for it, and shows it as sharp as the plates it stands beside
                    case Page.Titan: far.SetTexture(TitanId, t); break;
                    case Page.Eyes: far.SetTexture(EyesId, t); break;
                    case Page.East: east.SetTexture(PaintId, t); break;
                    case Page.Tree: tree.SetTexture(PaintId, t); break;
                    case Page.Sky: Both(SkyId, t); break;
                    case Page.Light: Both(LightId, t); break;
                    case Page.Life: Both(LifeId, t); break;
                    case Page.Drift: far.SetTexture(DriftId, t); break;
                    case Page.Seen: Look(all[Names.Length], "span", FilterMode.Point, 1); Both(SeenId, t); Both(SpanId, all[Names.Length]); break;
                    default: Both(ViewIds[i], t); break;
                }
                done++; if (!Hurry) yield return null;
            }
            Ready = true;
        }

        static void Look(Texture t, string name, FilterMode filter, int aniso) { t.name = "Menu world: " + name; t.filterMode = filter; t.anisoLevel = aniso; t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.DontSave; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int OchrePaintOpen(string url);
        [DllImport("__Internal")] static extern int OchrePaintStep(int job);
        [DllImport("__Internal")] static extern int OchrePaintRead(int job, int what);
        [DllImport("__Internal")] static extern void OchrePaintInto(int job, int what, int texture, int width, int height);
        [DllImport("__Internal")] static extern void OchrePaintDrop(int texture);
        string stamp; int next; readonly int[] cards = new int[Names.Length];

        void Begin(MenuWorldAsset world) { stamp = "?v=" + world.Paint; next = Open(0); }
        int Open(int i) => OchrePaintOpen(Application.streamingAssetsPath + "/" + Folder + "/" + Names[i] + Extension + stamp);

        /// <summary>One small step on the card a frame; the file after this one is already on its way. Unity takes a finished picture or cube from outside, but
        /// no finished stack of pictures: the two files that are stacks are given empty ones of Unity's own to fill.</summary>
        IEnumerator Bring(int i)
        {
            int job = next, at; if (i + 1 < Names.Length) next = Open(i + 1);
            Texture2DArray stack = null, span = null;
            if (i == (int)Page.Life) stack = Stack(job, 0, LifeW, LifeH, Views, TextureFormat.RGBA32);
            if (i == (int)Page.Seen) { stack = Stack(job, 0, SeenW, SeenH, Maps, TextureFormat.RHalf); span = Stack(job, 1, SpanW, SpanH, Maps, TextureFormat.RGHalf); }
            while ((at = OchrePaintStep(job)) == 0) { GL.InvalidateState(); yield return null; }
            GL.InvalidateState();
            if (at < 0) { if (stack != null) UnityEngine.Object.Destroy(stack); if (span != null) UnityEngine.Object.Destroy(span); yield break; }
            if (stack != null) { all[i] = stack; if (span != null) all[Names.Length] = span; yield break; }
            int card = cards[i] = OchrePaintRead(job, 0), w = OchrePaintRead(job, 1), h = OchrePaintRead(job, 2), sizes = OchrePaintRead(job, 3); var id = (IntPtr)card;
            var blocks = SystemInfo.SupportsTextureFormat(TextureFormat.BC7) ? TextureFormat.BC7 : TextureFormat.RGBA32;
            switch ((Page)i)
            {
                case Page.Sky: all[i] = Cubemap.CreateExternalTexture(w, blocks, false, id); break;
                case Page.Drift: all[i] = Cubemap.CreateExternalTexture(w, TextureFormat.R8, false, id); break;
                default: all[i] = Texture2D.CreateExternalTexture(w, h, i == (int)Page.Eyes ? TextureFormat.RGBA32 : blocks, sizes > 1, false, id); break;
            }
        }
        static Texture2DArray Stack(int job, int what, int w, int h, int layers, TextureFormat form)
        {
            var t = new Texture2DArray(w, h, layers, form, false, true, true); t.Apply(false, true);
            OchrePaintInto(job, what, t.GetNativeTexturePtr().ToInt32(), w, h); GL.InvalidateState(); return t;
        }
        void Drop() { for (int i = 0; i < cards.Length; i++) if (cards[i] != 0) { OchrePaintDrop(cards[i]); cards[i] = 0; } }
#else
        /// <summary>Where the editor keeps the textures' own bytes, made from the files that ship: four numbers (width, height, sizes, layers), then the bytes.</summary>
        public static string Kept(string name) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "MenuWorld", name + ".raw"));

        void Begin(MenuWorldAsset world) { }
        IEnumerator Bring(int i)
        {
            string file = Kept(Names[i]);
            using (var q = UnityWebRequest.Get("file:///" + file.Replace('\\', '/')))
            {
                yield return q.SendWebRequest(); var got = q.result == UnityWebRequest.Result.Success ? q.downloadHandler.nativeData : default;
                if (got.Length < 16) { Debug.LogWarning($"[Ochrebound] menu world: {file} is not there ({q.error}). In the editor: Ochrebound > Menu > Unpack the world's paint. The pages open without the turn"); yield break; }
                using (var head = new NativeArray<int>(4, Allocator.Temp)) using (var b = new NativeArray<byte>(got.Length - 16, Allocator.Persistent, NativeArrayOptions.UninitializedMemory))
                {
                    NativeArray<byte>.Copy(got, 0, head.Reinterpret<byte>(4), 0, 16); NativeArray<byte>.Copy(got, 16, b, 0, b.Length);
                    all[i] = Made((Page)i, head[0], head[1], head[2], b);
                }
            }
        }
        Texture Made(Page page, int w, int h, int sizes, NativeArray<byte> b)
        {
            switch (page)
            {
                case Page.Sky: case Page.Drift:
                    var c = new Cubemap(w, page == Page.Sky ? UnityEngine.Experimental.Rendering.GraphicsFormat.RGBA_BC7_SRGB : UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm, UnityEngine.Experimental.Rendering.TextureCreationFlags.None);
                    for (int f = 0; f < 6; f++) c.SetPixelData(b, 0, (CubemapFace)f, f * (b.Length / 6)); c.Apply(false, true); return c;
                case Page.Life:
                    var l = new Texture2DArray(w, h, Views, TextureFormat.RGBA32, false, true); for (int f = 0; f < Views; f++) l.SetPixelData(b, 0, f, f * (b.Length / Views)); l.Apply(false, true); return l;
                case Page.Seen:
                    var u = b.Reinterpret<ushort>(1); var s = new Texture2DArray(SeenW, SeenH, Maps, TextureFormat.RHalf, false, true); var n = new Texture2DArray(SpanW, SpanH, Maps, TextureFormat.RGHalf, false, true); int one = SeenW * SeenH, two = SpanW * SpanH * 2;
                    for (int f = 0; f < Maps; f++) { s.SetPixelData(u, 0, f, f * one); n.SetPixelData(u, 0, f, Maps * one + f * two); } s.Apply(false, true); n.Apply(false, true); all[Names.Length] = n; return s;
                default:
                    var t = new Texture2D(w, h, page == Page.Eyes ? TextureFormat.RGBA32 : TextureFormat.BC7, sizes, false); t.GetRawTextureData<byte>().CopyFrom(b); t.Apply(false, true); return t;
            }
        }
        void Drop() { }
#endif
        public const int SeenW = 960, SeenH = 540, SpanW = 480, SpanH = 270, LifeW = 512, LifeH = 288;

        public void Dispose()
        {
            for (int i = 0; i < all.Length; i++) if (all[i] != null) { UnityEngine.Object.Destroy(all[i]); all[i] = null; }
            Drop(); Ready = false;
        }
    }
}
