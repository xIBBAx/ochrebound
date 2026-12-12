using Ochrebound.Game.Menu;
using System;
using System.IO;
using Ochrebound.Core.Cinema;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Ochrebound.Game.Cinema
{
    /// <summary>
    /// Plays one of the opening's films (Core.Cinema.Films) full screen, letterboxed 16:9 over black, from
    /// StreamingAssets (streamed, never bundled). The same skip as every cinematic: hold the skip control for 1.0 s or
    /// press it twice within 3 s (Esc, Enter, Backspace; Start, Select, East; a touch), with a hint after any input.
    /// Controls and the game's own sound are held for the length of the film and returned after. If the film cannot
    /// be prepared (missing file, a browser that refuses the codec), it ends at once and reports failure, so the
    /// caller can fall back; the game is never left waiting on a video.
    /// </summary>
    public sealed class FilmPlayer : MonoBehaviour
    {
        public static bool Playing => current != null;
        static FilmPlayer current;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { current = null; }

        public const float PrepareTimeout = 10f;
        public Films.Film Film;
        public bool Succeeded { get; private set; }
        public bool WasSkipped { get; private set; }
        public bool TestSkip;                      // PlayMode tests trigger the skip without a device
        Action<bool> done;
        VideoPlayer video; RenderTexture rt; RawImage image; TextMeshProUGUI hint; Image bar;
        readonly SkipGesture skip = new SkipGesture();
        float started, hintUntil; bool prepared, finished;

        /// <summary>Play a film; onDone(true) when it ended or was skipped, onDone(false) if it could not play.</summary>
        public static FilmPlayer Play(Films.Film film, Action<bool> onDone)
        {
            if (current != null) current.Finish(false, true);
            var go = new GameObject($"Film: {film.Title}");
            var p = go.AddComponent<FilmPlayer>();
            p.Film = film; p.done = onDone;
            p.Build();
            current = p;
            return p;
        }

        public static string UrlFor(Films.Film film)
        {
            string root = Application.streamingAssetsPath;
            return root.Contains("://") ? root + "/" + film.File : Path.Combine(root, film.File);
        }

        void BuildCanvas()
        {
            var canvasGo = new GameObject("Film canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            var black = new GameObject("Black", typeof(Image)); black.transform.SetParent(canvasGo.transform, false);
            var bi = black.GetComponent<Image>(); bi.color = Color.black; Stretch(bi.rectTransform);
            rt = new RenderTexture(1280, 720, 0) { name = "Film" };
            var imgGo = new GameObject("Picture", typeof(RawImage), typeof(AspectRatioFitter)); imgGo.transform.SetParent(canvasGo.transform, false);
            image = imgGo.GetComponent<RawImage>(); image.texture = rt; image.color = new Color(1, 1, 1, 0);
            var fit = imgGo.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 16f / 9f;
            hint = MenuUi.Text(canvasGo.transform, "Skip hint", MenuStyle.Load().Serif, TypeRole.Body, Ink.Vellum);
            hint.text = "Hold to skip"; hint.alignment = TextAlignmentOptions.BottomRight; hint.color = new Color(0.96f, 0.93f, 0.87f, 0f);
            var hr = hint.rectTransform; hr.anchorMin = new Vector2(1, 0); hr.anchorMax = new Vector2(1, 0); hr.pivot = new Vector2(1, 0); hr.anchoredPosition = new Vector2(-48, 40); hr.sizeDelta = new Vector2(600, 60);
            var barGo = new GameObject("Skip progress", typeof(Image)); barGo.transform.SetParent(canvasGo.transform, false);
            bar = barGo.GetComponent<Image>(); bar.color = new Color(0.96f, 0.93f, 0.87f, 0.85f);
            var br = bar.rectTransform; br.anchorMin = new Vector2(1, 0); br.anchorMax = new Vector2(1, 0); br.pivot = new Vector2(1, 0); br.anchoredPosition = new Vector2(-48, 30); br.sizeDelta = new Vector2(0, 3);
        }

        void Build()
        {
            BuildCanvas();
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false; video.source = VideoSource.Url; video.url = UrlFor(Film);
            video.renderMode = VideoRenderMode.RenderTexture; video.targetTexture = rt;
            video.isLooping = false; video.skipOnDrop = true; video.waitForFirstFrame = true;
            video.audioOutputMode = VideoAudioOutputMode.Direct;
            video.controlledAudioTrackCount = 1; video.EnableAudioTrack(0, true);
            video.SetDirectAudioVolume(0, Mathf.Clamp01(SettingsService.Current != null ? SettingsService.Current.Master : 1f));
            video.prepareCompleted += _ => { prepared = true; video.Play(); };
            video.loopPointReached += _ => Finish(true, false);
            video.errorReceived += (_, msg) => { Debug.LogWarning($"[film] {Film.File}: {msg}"); Finish(false, false); };
            PlayerInput2D.Lock(this);
            Ochrebound.Game.Audio.AudioBus.FilmDuck = 0f;            // the game's own sound out from under the film
            started = Time.unscaledTime;
            video.Prepare();
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        void Update()
        {
            if (finished) return;
            float dt = Time.unscaledDeltaTime;
            if (!prepared && Time.unscaledTime - started > PrepareTimeout) { Debug.LogWarning($"[film] {Film.File}: not prepared in {PrepareTimeout} s"); Finish(false, false); return; }
            if (prepared && video.isPlaying) image.color = new Color(1, 1, 1, Mathf.MoveTowards(image.color.a, 1f, dt * 4f));
            bool held = TestSkip, pressed = TestSkip; TestSkip = false;
            var k = Keyboard.current; var g = Gamepad.current; var ts = Touchscreen.current;
            if (k != null)
            {
                held |= k.escapeKey.isPressed || k.enterKey.isPressed || k.backspaceKey.isPressed;
                pressed |= k.escapeKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
                if (k.anyKey.wasPressedThisFrame) hintUntil = Time.unscaledTime + 2.5f;
            }
            if (g != null)
            {
                held |= g.startButton.isPressed || g.selectButton.isPressed || g.buttonEast.isPressed;
                pressed |= g.startButton.wasPressedThisFrame || g.selectButton.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame;
                if (g.wasUpdatedThisFrame && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) hintUntil = Time.unscaledTime + 2.5f;
            }
            if (ts != null) { held |= ts.primaryTouch.press.isPressed; pressed |= ts.primaryTouch.press.wasPressedThisFrame; }
            if (held || pressed) hintUntil = Time.unscaledTime + 2.5f;
            skip.Step(Time.deltaTime, held, pressed);              // game time, like every cinematic's skip
            bool showHint = Time.unscaledTime < hintUntil;
            hint.color = new Color(hint.color.r, hint.color.g, hint.color.b, Mathf.MoveTowards(hint.color.a, showHint ? 0.85f : 0f, dt * 5f));
            hint.text = skip.AwaitingSecondPress ? "Press again to skip" : "Hold to skip";
            bar.rectTransform.sizeDelta = new Vector2(220f * (float)skip.HoldProgress, 3);
            if (skip.Triggered) { WasSkipped = true; Finish(true, false); }
        }

        void Finish(bool ok, bool replaced)
        {
            if (finished) return;
            finished = true; Succeeded = ok;
            if (video != null) video.Stop();
            PlayerInput2D.Unlock(this, 0.15f);                          // the key that skipped must not also play
            Ochrebound.Game.Audio.AudioBus.FilmDuck = 1f;
            if (current == this) current = null;
            var cb = done; done = null;
            if (rt != null) rt.Release();
            Destroy(gameObject);
            if (!replaced) cb?.Invoke(ok);
        }

        void OnDestroy()
        {
            if (!finished) { PlayerInput2D.Unlock(this); Ochrebound.Game.Audio.AudioBus.FilmDuck = 1f; if (current == this) current = null; }
        }
    }
}
