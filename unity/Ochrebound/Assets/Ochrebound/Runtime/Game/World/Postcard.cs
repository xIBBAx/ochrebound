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
    /// mark in the lower right ("Ochrebound · ochrebound.ibrahimsultan.com", Resources/Menu/postcard_mark.png).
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Keeping = false; LastPath = null; LastSize = Vector2Int.zero;
            note = null; noteBack = null; noteCanvas = null; noteScaler = null; noteAt = -99f;
        }

        /// <summary>Render, mark and save a postcard; <paramref name="done"/> gets where it went (for the player), or null if
        /// it failed. Asynchronous: the result comes a few frames later.</summary>
        public static void KeepAsync(Action<string> done, bool marginStamp = false, string stampCaption = null)
        {
            if (Keeping) { Debug.Log("[Ochrebound] postcard: one is being kept already; this request waits for none"); return; }
            Runner.Get().StartCoroutine(KeepRoutine(done, marginStamp, stampCaption));
        }

        static IEnumerator KeepRoutine(Action<string> done, bool marginStamp, string stampCaption)
        {
            Keeping = true;
            int mark = InkMark.Begin();
            string where = null;
            if (Capture(out byte[] raw, out int w, out int h, marginStamp, stampCaption))
            {
                string name = $"Ochrebound_{FileWords()}_{DateTime.Now:yyyyMMdd_HHmmss}.png";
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

        /// <summary>The picture: the street camera rendered once into a temporary target, optionally framed inside a hand-inked
        /// parchment margin with a Cormorant district &amp; hour stamp, read back as RGB24 rows.</summary>
        /// <summary>Where and when, for the file's name (8 Dec 2026): "The-High-Parapet_Night", so a folder of postcards reads
        /// like a journal. Letters, digits and dashes only; "postcard" if the place is not known.</summary>
        static string FileWords()
        {
            string place = null;
            try
            {
                var cam = Camera.main;
                if (cam != null) place = PlaceLedger.NearestPlaceTitle(cam.transform.position.x);
            }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("postcard place name", e); }
            var st = SettingsService.Current;
            string hour = SceneLighting.HourName(st != null ? st.SunHour : Ochrebound.Core.Settings.GameSettings.SunAfternoon);
            var sb = new System.Text.StringBuilder(48);
            void Put(string t)
            {
                if (string.IsNullOrEmpty(t)) return;
                if (sb.Length > 0) sb.Append('_');
                bool dash = false;
                foreach (char c in t)
                {
                    if (char.IsLetterOrDigit(c) && c < 128) { if (dash && sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('-'); sb.Append(c); dash = false; }
                    else dash = true;
                }
            }
            Put(place); Put(hour);
            return sb.Length > 0 ? sb.ToString() : "postcard";
        }

        static bool Capture(out byte[] raw, out int w, out int h, bool marginStamp = false, string stampCaption = null)
        {
            raw = null; w = h = 0;
            var cam = Camera.main;
            if (cam == null) { Debug.LogWarning("[Ochrebound] postcard: no street camera to draw from"); return false; }
            w = Mathf.Min(MaxWidth, Mathf.Max(640, Screen.width)); h = Mathf.RoundToInt(w * (float)Screen.height / Mathf.Max(1, Screen.width));
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture innerRt = null;
            var prevTarget = cam.targetTexture; var prevRect = cam.rect; var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.rect = new Rect(0f, 0f, 1f, 1f);                             // never bake pillarbox/letterbox bars into the postcard
                if (marginStamp)
                {
                    int padX = Mathf.RoundToInt(w * 0.036f), padTop = Mathf.RoundToInt(h * 0.044f), padBot = Mathf.RoundToInt(h * 0.118f);
                    int iw = Mathf.Max(320, w - padX * 2), ih = Mathf.Max(180, h - padTop - padBot);
                    innerRt = RenderTexture.GetTemporary(iw, ih, 24, RenderTextureFormat.ARGB32);
                    cam.targetTexture = innerRt;
                    cam.Render();
                    cam.targetTexture = prevTarget;
                    cam.rect = prevRect;
                    RenderTexture.active = rt;
                    GL.Clear(true, true, new Color(0.953f, 0.914f, 0.863f, 1f)); // warm Ochrebound parchment (#F3E9DC)
                    GL.PushMatrix(); GL.LoadPixelMatrix(0, w, h, 0);
                    var paper = Ink.Paper();
                    if (paper != null) Graphics.DrawTexture(new Rect(0, 0, w, h), paper, new Rect(0, 0, w / 256f, h / 256f), 0, 0, 0, 0, new Color(0.953f, 0.914f, 0.863f, 0.45f), null);
                    // Inner hand-inked hairline rules around the picture plate
                    DrawBorder(padX - 3f, padTop - 3f, iw + 6f, ih + 6f, 1.5f, new Color(0.165f, 0.106f, 0.071f, 0.55f));
                    DrawBorder(padX - 8f, padTop - 8f, iw + 16f, ih + 16f, 1f, new Color(0.345f, 0.247f, 0.188f, 0.28f));
                    Graphics.DrawTexture(new Rect(padX, padTop, iw, ih), innerRt);
                    var mark = Resources.Load<Texture2D>("Menu/postcard_mark");
                    if (mark != null)
                    {
                        float mw = Mathf.Min(w * 0.20f, mark.width * (w / 2200f)), mh = mw * mark.height / mark.width;
                        Graphics.DrawTexture(new Rect(w - padX - mw, h - padBot * 0.5f - mh * 0.5f, mw, mh), mark);
                    }
                    GL.PopMatrix();
                    RenderStampCaption(rt, w, h, padX, padBot, stampCaption);
                }
                else
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = prevTarget;
                    cam.rect = prevRect;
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
                }
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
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
                cam.rect = prevRect;
                RenderTexture.active = prevActive;
                if (innerRt != null) RenderTexture.ReleaseTemporary(innerRt);
                RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
        }

        static void DrawBorder(float x, float y, float w, float h, float t, Color c)
        {
            var wt = Texture2D.whiteTexture;
            Graphics.DrawTexture(new Rect(x, y, w, t), wt, new Rect(0, 0, 1, 1), 0, 0, 0, 0, c, null);
            Graphics.DrawTexture(new Rect(x, y + h - t, w, t), wt, new Rect(0, 0, 1, 1), 0, 0, 0, 0, c, null);
            Graphics.DrawTexture(new Rect(x, y, t, h), wt, new Rect(0, 0, 1, 1), 0, 0, 0, 0, c, null);
            Graphics.DrawTexture(new Rect(x + w - t, y, t, h), wt, new Rect(0, 0, 1, 1), 0, 0, 0, 0, c, null);
        }

        static void RenderStampCaption(RenderTexture rt, int w, int h, int padX, int padBot, string caption)
        {
            if (string.IsNullOrEmpty(caption)) return;
            GameObject camGo = null, cvGo = null;
            try
            {
                const int UiLayer = 5;
                camGo = new GameObject("Postcard stamp cam");
                var sc = camGo.AddComponent<Camera>();
                sc.clearFlags = CameraClearFlags.Nothing;
                sc.cullingMask = 1 << UiLayer;
                sc.orthographic = true;
                sc.nearClipPlane = 0.1f; sc.farClipPlane = 10f;
                sc.targetTexture = rt;
                sc.enabled = false;

                cvGo = new GameObject("Postcard stamp canvas");
                cvGo.layer = UiLayer;
                var cv = cvGo.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceCamera;
                cv.worldCamera = sc;
                cv.planeDistance = 1f;
                var cs = cvGo.AddComponent<UnityEngine.UI.CanvasScaler>();
                cs.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                cs.referenceResolution = new Vector2(1920f, 1080f);
                cs.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                cs.matchWidthOrHeight = 1f;

                var style = MenuStyle.Load();
                var txt = MenuUi.Text(cvGo.transform, "Stamp", style != null ? style.SerifItalic : null, TypeRole.Body, new Color32(0x2A, 0x1B, 0x12, 0xE2), TextAlignmentOptions.MidlineLeft);
                txt.gameObject.layer = UiLayer;
                txt.text = caption;
                var tr = (RectTransform)txt.transform;
                tr.anchorMin = tr.anchorMax = new Vector2(0f, 0f); tr.pivot = new Vector2(0f, 0.5f);
                tr.anchoredPosition = new Vector2(1920f * (padX / (float)w), 1080f * (padBot * 0.5f / h));
                tr.sizeDelta = new Vector2(1150f, 44f);
                Canvas.ForceUpdateCanvases();
                sc.Render();
            }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("rendering postcard margin stamp", e); }
            finally
            {
                if (cvGo != null) UnityEngine.Object.Destroy(cvGo);
                if (camGo != null) UnityEngine.Object.Destroy(camGo);
            }
        }

        static Canvas noteCanvas; static UnityEngine.UI.CanvasScaler noteScaler;
        static UnityEngine.UI.RawImage noteBack; static TextMeshProUGUI note; static float noteAt = -99f;

        /// <summary>P in the street (or Viewfinder): keep it, and say so quietly in the corner for a moment.</summary>
        public static void KeepQuietly(bool marginStamp = false, string stampCaption = null) => KeepAsync(Say, marginStamp, stampCaption);

        static void Say(string where) => Whisper(where != null ? "Postcard kept  \u00B7  " + where : "The postcard could not be kept on this machine.");

        /// <summary>A quiet, feathered vellum-backed Cormorant margin whisper in the lower-left corner (Postcards, Hour of Day).</summary>
        public static void Whisper(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (note == null)
            {
                var go = new GameObject("Postcard note");
                UnityEngine.Object.DontDestroyOnLoad(go);
                noteCanvas = go.AddComponent<Canvas>(); noteCanvas.renderMode = RenderMode.ScreenSpaceOverlay; noteCanvas.sortingOrder = 450;
                noteScaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
                noteScaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                noteScaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; noteScaler.matchWidthOrHeight = 1f;
                var style = MenuStyle.Load();
                // Feathered parchment wash behind the ink so the whisper reads cleanly over both bright stone and dark shadow (zero hard box)
                noteBack = MenuUi.Raw(go.transform, "Wash", Ink.Paper(), Ink.A(Ink.Parchment, 0f));
                var br = (RectTransform)noteBack.transform;
                br.anchorMin = br.anchorMax = new Vector2(0f, 0f); br.pivot = new Vector2(0f, 0.5f);
                br.anchoredPosition = new Vector2(22f, 54f); br.sizeDelta = new Vector2(560f, 76f);
                note = MenuUi.Text(go.transform, "Note", style != null ? style.SerifItalic : null, TypeRole.Body, Ink.A(PlaceLedger.IronGallDeep, 0f), TextAlignmentOptions.MidlineLeft);
                var nr = (RectTransform)note.transform;
                nr.anchorMin = nr.anchorMax = new Vector2(0f, 0f); nr.pivot = new Vector2(0f, 0.5f);
                nr.anchoredPosition = new Vector2(58f, 54f); nr.sizeDelta = new Vector2(960f, 36f);
                go.AddComponent<NoteFader>();
            }
            // While composing, reserve the lower margin for the Viewfinder controls.
            float y = ViewfinderMode.Active ? 148 : 56;
            note.rectTransform.anchoredPosition = new Vector2(56, y);
            noteBack.rectTransform.anchoredPosition = new Vector2(20, y);
            note.text = text;
            note.ForceMeshUpdate();
            if (noteBack != null)
            {
                float w = Mathf.Clamp(note.preferredWidth + 148f, 300f, 1080f);
                ((RectTransform)noteBack.transform).sizeDelta = new Vector2(w, 86f);
            }
            noteAt = Time.unscaledTime;
            if (noteCanvas != null && !noteCanvas.enabled) noteCanvas.enabled = true;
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
            void OnEnable() { SettingsService.Changed += OnSettingsDomains; ApplyScale(); }
            void OnDisable() { SettingsService.Changed -= OnSettingsDomains; }
            /// <summary>Settings changed: acts only when its own domains did (the interface size).</summary>
            void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.Hud)) != 0) ApplyScale(); }

            void ApplyScale()
            {
                if (noteScaler == null) return;
                float k = Mathf.Clamp(SettingsService.Current != null ? SettingsService.Current.UiScale : 1f, 0.9f, 1.3f);
                noteScaler.referenceResolution = new Vector2(1920f / k, 1080f / k);
            }
            void Update()
            {
                if (note == null || noteCanvas == null) return;
                float y = ViewfinderMode.Active ? 148 : 56;
                if (note.rectTransform.anchoredPosition.y != y)
                {
                    note.rectTransform.anchoredPosition = new Vector2(56, y);
                    noteBack.rectTransform.anchoredPosition = new Vector2(20, y);
                }
                float age = Time.unscaledTime - noteAt;
                float a = Mathf.Clamp01(age / 0.22f) * Mathf.Clamp01(1f - (age - 2.6f) / 0.75f);
                if (a <= 0.001f || MenuRoot.Blocking || StreetInspections.SlipVisible)
                {
                    note.color = Ink.A(PlaceLedger.IronGallDeep, 0f);
                    if (noteBack != null) noteBack.color = Ink.A(Ink.Parchment, 0f);
                    if (noteCanvas.enabled) noteCanvas.enabled = false;
                    return;
                }
                noteCanvas.enabled = true;
                float e = MenuUi.Ease(a);
                note.color = Ink.A(PlaceLedger.IronGallDeep, 0.94f * e);
                if (noteBack != null) noteBack.color = Ink.A(Ink.Parchment, 0.90f * e);
            }
        }
    }
}
