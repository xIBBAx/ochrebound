using System;
using System.Collections;
using System.IO;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Keep a Postcard (owner, 28 Nov 2026): the street's view, rendered once by its own camera (no page, no name, no
    /// note over it: those are overlay canvases the camera never draws), the film print included, with a small hand-set
    /// mark in the lower right ("Ochrebound · ochrebound.ibrahim-sultan.workers.dev", Resources/Menu/postcard_mark.png).
    /// Desktop: saved as PNG to Pictures/Ochrebound. Web: handed to the browser as a download (OchreShare.jslib).
    /// From the Pause page, or P (gamepad North) in the street. On the High Parapet it keeps the open vista.
    /// Asynchronous (29 Nov 2026): the picture is taken in one frame (the camera's render and a read-back, a few ms); the
    /// PNG encoding and the file write (~0.2-0.6 s for a 2560 px postcard) run on a worker thread on the desktop, so the
    /// game keeps drawing and the ink mark (InkMark) appears if it takes longer than 400 ms. WebGL has no threads: there it
    /// encodes in place, and the page's own stall watch shows the mark if that frame runs long.
    /// </summary>
    public static class Postcard
    {
        public const int MaxWidth = 2560;
        /// <summary>QA: the last postcard's path (desktop) or file name (web), and its size.</summary>
        public static string LastPath { get; private set; }
        public static Vector2Int LastSize { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int OchreDownloadPng(byte[] data, int length, string name);
#endif

        /// <summary>True while a postcard is being kept (a second request meanwhile is refused, with a log line).</summary>
        public static bool Keeping { get; private set; }

        /// <summary>Render, mark and save a postcard; <paramref name="done"/> gets where it went (for the player), or null if
        /// it failed. Asynchronous: the result comes a few frames later.</summary>
        public static void KeepAsync(Action<string> done)
        {
            if (Keeping) { Debug.Log("[Ochrebound] postcard: one is being kept already; this request waits for none"); return; }
            Runner.Get().StartCoroutine(KeepRoutine(done));
        }

        static IEnumerator KeepRoutine(Action<string> done)
        {
            Keeping = true;
            int mark = InkMark.Begin();
            string where = null;
            if (Capture(out byte[] raw, out int w, out int h))
            {
                string name = $"Ochrebound_postcard_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                LastSize = new Vector2Int(w, h);
#if UNITY_WEBGL && !UNITY_EDITOR
                try
                {
                    byte[] png = ImageConversion.EncodeArrayToPNG(raw, GraphicsFormat.R8G8B8_SRGB, (uint)w, (uint)h);
                    if (OchreDownloadPng(png, png.Length, name) != 1) Debug.LogWarning("[Ochrebound] postcard: the browser refused the download");
                    else { LastPath = name; where = "your downloads"; Debug.Log($"[Ochrebound] postcard handed to the browser: {name} ({w}x{h}, {png.Length / 1024} KB)"); }
                }
                catch (Exception e) { Ochrebound.Core.Diag.Fallback("keeping a postcard", e); }
#else
                string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                string dir = string.IsNullOrEmpty(pictures) ? Path.Combine(Application.persistentDataPath, "Postcards") : Path.Combine(pictures, "Ochrebound");
                string path = Path.Combine(dir, name);
                Exception failed = null; int bytes = 0;
                var job = System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        Directory.CreateDirectory(dir);
                        byte[] png = ImageConversion.EncodeArrayToPNG(raw, GraphicsFormat.R8G8B8_SRGB, (uint)w, (uint)h);   // thread-safe
                        File.WriteAllBytes(path, png);
                        bytes = png.Length;
                    }
                    catch (Exception e) { failed = e; }                          // reported on the main thread below
                });
                while (!job.IsCompleted) yield return null;
                if (failed != null) Ochrebound.Core.Diag.Fallback("keeping a postcard", failed);
                else
                {
                    LastPath = path;
                    Debug.Log($"[Ochrebound] postcard kept: {path} ({w}x{h}, {bytes / 1024} KB)");
                    where = dir.Contains("Postcards") ? path : "Pictures \u2192 Ochrebound";   // the brand atlas has the arrows, not › (a missing glyph draws a box)
                }
#endif
            }
            InkMark.End(mark);
            Keeping = false;
            done?.Invoke(where);
#if UNITY_WEBGL && !UNITY_EDITOR
            yield break;
#endif
        }

        /// <summary>The picture: the street camera rendered once into a temporary target, the mark drawn over it, read back as
        /// RGB24 rows (bottom row first, the layout EncodeArrayToPNG expects).</summary>
        static bool Capture(out byte[] raw, out int w, out int h)
        {
            raw = null; w = h = 0;
            var cam = Camera.main;
            if (cam == null) { Debug.LogWarning("[Ochrebound] postcard: no street camera to draw from"); return false; }
            w = Mathf.Min(MaxWidth, Mathf.Max(640, Screen.width)); h = Mathf.RoundToInt(w * (float)Screen.height / Mathf.Max(1, Screen.width));
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture; var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = prevTarget;
                RenderTexture.active = rt;
                var mark = Resources.Load<Texture2D>("Menu/postcard_mark");
                if (mark != null)
                {   // the mark, lower right, a fifth of the width at most, drawn over the picture with its own alpha
                    float mw = Mathf.Min(w * 0.28f, mark.width * (w / 1920f)), mh = mw * mark.height / mark.width;
                    GL.PushMatrix(); GL.LoadPixelMatrix(0, w, h, 0);
                    Graphics.DrawTexture(new Rect(w - mw - w * 0.018f, h - mh - h * 0.022f, mw, mh), mark);
                    GL.PopMatrix();
                }
                else Debug.LogWarning("[Ochrebound] postcard: Resources/Menu/postcard_mark is missing: the postcard is kept without its mark");
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(false);
                raw = tex.GetRawTextureData();                                   // a copy: the worker owns it from here
                return true;
            }
            catch (Exception e)
            {
                Ochrebound.Core.Diag.Fallback("taking a postcard's picture", e);
                return false;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
        }

        static TextMeshProUGUI note; static float noteAt = -99f;

        /// <summary>P in the street: keep it, and say so quietly in the corner for a moment.</summary>
        public static void KeepQuietly() => KeepAsync(Say);

        static void Say(string where)
        {
            if (note == null)
            {
                var go = new GameObject("Postcard note");
                UnityEngine.Object.DontDestroyOnLoad(go);
                var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 450;
                var sc = go.AddComponent<UnityEngine.UI.CanvasScaler>(); sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 1f;
                var style = MenuStyle.Load();
                note = MenuUi.Text(go.transform, "Note", style != null ? style.SerifItalic : null, 22f, Ink.A(Ink.Black, 0f), TextAlignmentOptions.BottomLeft);
                MenuUi.At((RectTransform)note.transform, new Vector2(0, 0), new Vector2(60f, 40f), new Vector2(900f, 34f));
                ((RectTransform)note.transform).pivot = new Vector2(0, 0);
                go.AddComponent<NoteFader>();
            }
            note.text = where != null ? "Postcard kept  ·  " + where : "The postcard could not be kept on this machine.";
            noteAt = Time.unscaledTime;
        }

        /// <summary>The coroutine host (survives scene loads; one per run).</summary>
        sealed class Runner : MonoBehaviour
        {
            static Runner one;
            public static Runner Get()
            {
                if (one != null) return one;
                var go = new GameObject("Ochrebound postcard keeper");
                UnityEngine.Object.DontDestroyOnLoad(go);
                return one = go.AddComponent<Runner>();
            }
            void OnDestroy() { if (one == this) one = null; }
        }

        sealed class NoteFader : MonoBehaviour
        {
            void Update()
            {
                if (note == null) return;
                float age = Time.unscaledTime - noteAt;
                float a = Mathf.Clamp01(age / 0.25f) * Mathf.Clamp01(1f - (age - 2.6f) / 0.8f);
                note.color = Ink.A(Ink.Black, 0.82f * a);
            }
        }
    }
}
