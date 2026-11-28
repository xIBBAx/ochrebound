using System;
using System.IO;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEngine;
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

        /// <summary>Render, mark and save a postcard. Returns where it went (for the player), or null if it failed.</summary>
        public static string Keep()
        {
            var cam = Camera.main;
            if (cam == null) { Debug.LogWarning("[Ochrebound] postcard: no street camera to draw from"); return null; }
            int w = Mathf.Min(MaxWidth, Mathf.Max(640, Screen.width)), h = Mathf.RoundToInt(w * (float)Screen.height / Mathf.Max(1, Screen.width));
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
                byte[] png = tex.EncodeToPNG();
                string name = $"Ochrebound_postcard_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                LastSize = new Vector2Int(w, h);
#if UNITY_WEBGL && !UNITY_EDITOR
                if (OchreDownloadPng(png, png.Length, name) != 1) { Debug.LogWarning("[Ochrebound] postcard: the browser refused the download"); return null; }
                LastPath = name;
                Debug.Log($"[Ochrebound] postcard handed to the browser: {name} ({w}x{h}, {png.Length / 1024} KB)");
                return "your downloads";
#else
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Ochrebound");
                if (string.IsNullOrEmpty(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)))
                    dir = Path.Combine(Application.persistentDataPath, "Postcards");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, name);
                File.WriteAllBytes(path, png);
                LastPath = path;
                Debug.Log($"[Ochrebound] postcard kept: {path} ({w}x{h}, {png.Length / 1024} KB)");
                return dir.Contains("Postcards") ? path : "Pictures › Ochrebound";
#endif
            }
            catch (Exception e)
            {
                Ochrebound.Core.Diag.Fallback("keeping a postcard", e);
                return null;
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
        public static void KeepQuietly()
        {
            string where = Keep();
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
