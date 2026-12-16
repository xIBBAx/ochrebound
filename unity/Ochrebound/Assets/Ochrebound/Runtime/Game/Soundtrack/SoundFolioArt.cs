using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Ochrebound.Game.Soundtrack
{
    /// <summary>
    /// The Sound Folio's pictures, fetched when the folio is opened and let go when it is closed (StreamingAssets/soundtrack:
    /// the jackets' living layers and the machines' parts). They are never in the first download: a visitor who never opens
    /// the folio never pays for it. Asking twice for the same picture is one fetch.
    /// </summary>
    public sealed class SoundFolioArt
    {
        /// <summary>The build's own mark on every address, so a year-long browser cache never shows yesterday's.</summary>
        public static string Version => version ??= Hash128.Compute(BuildInfo.Label).ToString().Substring(0, 8);
        static string version;

        readonly MonoBehaviour host;
        readonly Dictionary<string, Texture2D> held = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, List<Action<Texture2D>>> waiting = new Dictionary<string, List<Action<Texture2D>>>();
        int era, uploadFrame = -1;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int OchreSleeveStart(byte[] data, int length);
        [DllImport("__Internal")] static extern int OchreSleeveSize(int ticket);
        [DllImport("__Internal")] static extern int OchreSleeveUpload(int ticket, int handle);
        [DllImport("__Internal")] static extern void OchreSleeveEnd(int ticket);
        readonly HashSet<int> decoding = new HashSet<int>();
#endif

        static Texture2D Sheet(string file, int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = file, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
                anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave
            };

        public SoundFolioArt(MonoBehaviour host) { this.host = host; }
        public int Held => held.Count;

        /// <summary>The picture, now if it is held, otherwise as soon as it lands (never, if it cannot be fetched: logged once).</summary>
        public void Ask(string file, Action<Texture2D> got)
        {
            if (held.TryGetValue(file, out var t) && t != null) { got(t); return; }
            if (waiting.TryGetValue(file, out var line)) { line.Add(got); return; }
            waiting[file] = new List<Action<Texture2D>> { got };
            host.StartCoroutine(Fetch(file, era));
        }

        IEnumerator Fetch(string file, int mine)
        {
            string path = Application.streamingAssetsPath + "/soundtrack/" + file;
            byte[] bytes = null; string problem = null;
            if (path.Contains("://"))
            {
                using (var r = UnityWebRequest.Get(path + "?v=" + Version))
                {
                    yield return r.SendWebRequest();
                    if (r.result == UnityWebRequest.Result.Success) bytes = r.downloadHandler.data; else problem = r.error;
                }
            }
            else
            {
                yield return null;
                try { bytes = File.ReadAllBytes(path); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { problem = e.Message; }
            }
            if (mine != era) yield break;                 // the folio was closed meanwhile
            Texture2D t = null;
            if (bytes != null)
            {
                // A cached jacket and every part of its mechanism can arrive
                // together. Decode in parallel but submit at most one per frame.
#if UNITY_WEBGL && !UNITY_EDITOR
                int ticket = OchreSleeveStart(bytes, bytes.Length);
                int size = -1;
                if (ticket != 0)
                {
                    decoding.Add(ticket);
                    while (mine == era && (size = OchreSleeveSize(ticket)) == 0) yield return null;
                }
#endif
                while (mine == era && uploadFrame == Time.frameCount) yield return null;
                if (mine != era) yield break;
                uploadFrame = Time.frameCount;
#if UNITY_WEBGL && !UNITY_EDITOR
                if (ticket != 0)
                {
                    if (size > 0)
                    {
                        t = Sheet(file, size >> 16, size & 65535);
                        t.Apply(false, true);
                        if (OchreSleeveUpload(ticket, t.GetNativeTexturePtr().ToInt32()) == 0)
                        {
                            UnityEngine.Object.Destroy(t);
                            t = null;
                        }
                    }
                    decoding.Remove(ticket);
                    OchreSleeveEnd(ticket);
                }
#endif
                if (t == null)
                {
                    t = Sheet(file, 2, 2);
                    if (!t.LoadImage(bytes, true)) { UnityEngine.Object.Destroy(t); t = null; problem = "not a picture"; }
                }
            }
            if (t == null) Debug.LogWarning($"[Ochrebound] sound folio: {file} could not be fetched ({problem})");
            else held[file] = t;
            if (waiting.TryGetValue(file, out var line)) { waiting.Remove(file); if (t != null) foreach (var got in line) got(t); }
        }

        /// <summary>The folio is shut: every picture goes back.</summary>
        public void LetGo()
        {
            era++;
#if UNITY_WEBGL && !UNITY_EDITOR
            foreach (int ticket in decoding) OchreSleeveEnd(ticket);
            decoding.Clear();
#endif
            foreach (var t in held.Values) if (t != null) UnityEngine.Object.Destroy(t);
            held.Clear(); waiting.Clear();
        }
    }

    /// <summary>The piece's whole length as a line of ink strokes, one for each moment, heavier where the music is; what has
    /// played is in brass. It is the scrub bar.</summary>
    public sealed class InkWave : MaskableGraphic
    {
        public const int Strokes = 220;
        readonly float[] level = new float[Strokes];
        float played;
        public Color Played = new Color32(0xE2, 0xB4, 0x62, 0xFF);

        public void Set(Func<float, float> at) { for (int i = 0; i < Strokes; i++) level[i] = Mathf.Clamp01(at((i + 0.5f) / Strokes)); SetVerticesDirty(); }
        public void Show(float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            if (Mathf.Abs(fraction - played) < 0.0004f) return;
            played = fraction; SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect(); float step = r.width / Strokes, w = step * 0.46f, mid = r.center.y;
            Color32 rest = color, done = Played;
            for (int i = 0; i < Strokes; i++)
            {
                float x = r.xMin + (i + 0.5f) * step, h = Mathf.Lerp(1.5f, r.height * 0.5f, level[i]);
                Color32 c = (i + 1f) / Strokes <= played ? done : rest;
                int v = vh.currentVertCount;
                vh.AddVert(new Vector3(x - w * 0.5f, mid - h), c, Vector4.zero); vh.AddVert(new Vector3(x - w * 0.5f, mid + h), c, Vector4.zero);
                vh.AddVert(new Vector3(x + w * 0.5f, mid + h), c, Vector4.zero); vh.AddVert(new Vector3(x + w * 0.5f, mid - h), c, Vector4.zero);
                vh.AddTriangle(v, v + 1, v + 2); vh.AddTriangle(v, v + 2, v + 3);
            }
        }
    }

    /// <summary>A pen on a moving strip of paper: the music's level as one continuous oxblood line, the newest at the nib.</summary>
    public sealed class InkTrace : MaskableGraphic
    {
        const int Points = 150;
        readonly float[] y = new float[Points];
        int head; float carry;
        public float Weight = 2.4f;
        /// <summary>Where the nib is, from the middle of the strip (canvas units).</summary>
        public float Nib { get; private set; }

        /// <param name="level">the line's height now, -1..1</param>
        /// <param name="rate">how fast the paper runs, 0..1</param>
        public void Tick(float level, float rate, float dt)
        {
            carry += dt * 60f * Mathf.Clamp01(rate);
            int n = Mathf.Min(Points, (int)carry); if (n <= 0) return;
            carry -= n;
            float from = y[head], to = Mathf.Clamp(level, -1f, 1f);
            for (int i = 1; i <= n; i++) { head = (head + 1) % Points; y[head] = Mathf.Lerp(from, to, i / (float)n); }
            Nib = to * rectTransform.rect.height * 0.5f;
            SetVerticesDirty();
        }

        public void Wipe() { Array.Clear(y, 0, Points); SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect(); float half = r.height * 0.5f, mid = r.center.y;
            Color c = color; float pa = 0f, px = 0f;
            for (int i = 0; i < Points; i++)
            {
                float k = i / (Points - 1f), x = r.xMin + r.width * k, v = mid + y[(head + 1 + i) % Points] * half;
                c.a = color.a * Mathf.Clamp01(k * 5f);                 // the oldest ink runs off the end of the paper
                int b = vh.currentVertCount;
                vh.AddVert(new Vector3(x, v - Weight * 0.5f), c, Vector4.zero); vh.AddVert(new Vector3(x, v + Weight * 0.5f), c, Vector4.zero);
                if (i > 0)
                {   // a steep stroke is as heavy as a flat one
                    float slope = Mathf.Abs(v - pa) / Mathf.Max(0.01f, x - px); float grow = Weight * 0.5f * Mathf.Min(slope, 3f);
                    var u = new UIVertex(); vh.PopulateUIVertex(ref u, b); u.position.y -= grow; vh.SetUIVertex(u, b); vh.PopulateUIVertex(ref u, b + 1); u.position.y += grow; vh.SetUIVertex(u, b + 1);
                    vh.AddTriangle(b - 2, b - 1, b + 1); vh.AddTriangle(b - 2, b + 1, b);
                }
                pa = v; px = x;
            }
        }
    }

    /// <summary>Press, drag and let go on a bar (the scrub, the volume): how far along it, 0..1.</summary>
    public sealed class Slide : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IPointerUpHandler
    {
        public Action<float> Moved; public Action<bool> Held;
        void Go(UnityEngine.EventSystems.PointerEventData e)
        {
            var rt = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p)) Moved?.Invoke(Mathf.Clamp01((p.x - rt.rect.xMin) / Mathf.Max(1f, rt.rect.width)));
        }
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { if (e.button != UnityEngine.EventSystems.PointerEventData.InputButton.Left) return; Held?.Invoke(true); Go(e); }
        public void OnDrag(UnityEngine.EventSystems.PointerEventData e) { if (e.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left) Go(e); }
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { if (e.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left) Held?.Invoke(false); }
    }
}
