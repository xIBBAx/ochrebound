using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ochrebound.Game.Menu
{
    /// <summary>
    /// The ink mark (owner, 29 Nov 2026): a 26 px tapered brush ring with a terracotta dot, turning slowly in the lower right
    /// corner on a faint vellum halo, shown ONLY when the player would otherwise wait on a utility action (keeping a postcard,
    /// saving the options): it appears once the action has run for 400 ms (an action done sooner never shows it, so it never
    /// blinks), stays 300 ms at least once shown, and fades in and out over 160 ms. The same mark as the web page's (#busy in
    /// tools/web/webgl_living.html, which also shows it when the game's frames stall). Zero allocation per frame.
    /// Usage: int t = InkMark.Begin(); ... InkMark.End(t);
    /// </summary>
    public sealed class InkMark : MonoBehaviour
    {
        public const float ShowAfter = 0.4f, MinShown = 0.3f, Fade = 0.16f, Turn = 1.3f, Size = 26f;
        static InkMark instance;
        static readonly HashSet<int> active = new HashSet<int>();
        static int nextToken = 1;
        static float since = -1f, shownAt = -1f;
        CanvasGroup group; RectTransform ring; float alpha; Canvas canvas; CanvasScaler scaler;

        /// <summary>QA: how many actions are running, and whether the mark is on screen.</summary>
        public static int Pending => active.Count;
        public static bool Visible => instance != null && instance.alpha > 0.01f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null; active.Clear(); nextToken = 1; since = shownAt = -1f;
            if (ringTex != null) { Destroy(ringTex); ringTex = null; }
            Application.quitting -= ReleaseTexture;
            Application.quitting += ReleaseTexture;
        }

        static void ReleaseTexture() { if (ringTex != null) { Destroy(ringTex); ringTex = null; } }

        /// <summary>An action starts; the returned token ends it.</summary>
        public static int Begin()
        {
            Ensure();
            int tok = nextToken++;
            if (active.Count == 0) since = Time.unscaledTime;
            active.Add(tok);
            return tok;
        }

        public static void End(int token)
        {
            if (token <= 0) { Debug.LogWarning("[Ochrebound] ink mark: an action ended that never began"); return; }
            if (!active.Remove(token)) Debug.LogWarning("[Ochrebound] ink mark: token ended twice or never began (" + token + ")");
        }

        static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("Ochrebound ink mark");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<InkMark>();
        }

        void Awake()
        {
            var c = canvas = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 1100;   // over the menu (1000)
            c.enabled = false;                                                // nothing drawn until the mark shows
            scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;
            var root = MenuUi.Rect("Mark", transform);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 0f);
            root.anchoredPosition = new Vector2(-24f, 20f); root.sizeDelta = new Vector2(44f, 44f);
            group = root.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
            var halo = MenuUi.Raw(root, "Vellum", Ink.Radial(), Ink.A(Ink.Vellum, 0.82f));
            MenuUi.Stretch((RectTransform)halo.transform);
            var img = MenuUi.Raw(root, "Brush ring", RingTexture(), Color.white);
            ring = (RectTransform)img.transform;
            ring.anchorMin = ring.anchorMax = ring.pivot = new Vector2(0.5f, 0.5f); ring.anchoredPosition = Vector2.zero; ring.sizeDelta = new Vector2(Size, Size);
            SettingsService.Changed += OnSettingsDomains;
            ApplyScale();
        }

        /// <summary>Settings changed: acts only when its own domains did (the interface size).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.Hud)) != 0) ApplyScale(); }

        void ApplyScale()
        {
            if (scaler == null) return;
            float k = Mathf.Clamp(SettingsService.Current != null ? SettingsService.Current.UiScale : 1f, 0.9f, 1.3f);
            scaler.referenceResolution = new Vector2(1920f / k, 1080f / k);
        }

        void OnDestroy() { SettingsService.Changed -= OnSettingsDomains; if (instance == this) instance = null; }

        void Update()
        {
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            int pending = active.Count;
            bool want;
            if (pending > 0) want = now - since >= ShowAfter || alpha > 0f;      // past 400 ms, or already on screen
            else want = shownAt >= 0f && now - shownAt < MinShown;             // done: hold the 300 ms out if it was shown
            if (want && alpha <= 0f) shownAt = now;
            if (!want && pending == 0 && alpha <= 0f) shownAt = -1f;
            alpha = Mathf.MoveTowards(alpha, want ? 1f : 0f, dt / Fade);
            group.alpha = alpha;
            if (canvas.enabled != alpha > 0f) canvas.enabled = alpha > 0f;   // an alpha-0 group still costs its draw calls
            if (alpha > 0f) ring.localEulerAngles = new Vector3(0f, 0f, -360f * (now % Turn) / Turn);
        }

        static Texture2D ringTex;
        /// <summary>The brush ring (2x supersampled, 64 px): a crescent whose width runs 2.7 -> 0.35 units over 300 degrees from
        /// the top, clockwise, in iron-gall ink; the terracotta dot just ahead of its thick start. Same geometry as the page's SVG.</summary>
        static Texture2D RingTexture()
        {
            if (ringTex != null) return ringTex;
            const int N = 64; const float U = N / 26f;                      // texels per SVG unit
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Ink mark ring", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[N * N];
            Color32 ink = new Color32(0x1E, 0x14, 0x10, 0), rub = new Color32(0x9A, 0x3B, 0x22, 0);
            float r = 9.2f, span = 300f * Mathf.Deg2Rad;
            float da = -Mathf.PI / 2f - 14f * Mathf.Deg2Rad;
            Vector2 dot = new Vector2(13f + r * Mathf.Cos(da), 13f + r * Mathf.Sin(da));
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // SVG space (y down), 4x4 supersampling per texel
                    float cover = 0f, dcover = 0f;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float u = (x + (sx + 0.5f) / 4f) / U, v = ((N - 1 - y) + (sy + 0.5f) / 4f) / U;
                            float dx = u - 13f, dy = v - 13f, d = Mathf.Sqrt(dx * dx + dy * dy);
                            float a = Mathf.Atan2(dy, dx) + Mathf.PI / 2f; if (a < 0f) a += 2f * Mathf.PI;   // 0 at the top, clockwise
                            if (a <= span)
                            {
                                float k = a / span, w = 2.7f * Mathf.Pow(1f - k, 1.15f) + 0.35f * k;
                                if (Mathf.Abs(d - r) <= w * 0.5f) cover += 1f;
                            }
                            if ((new Vector2(u, v) - dot).sqrMagnitude <= 1.9f * 1.9f) dcover += 1f;
                        }
                    cover /= 16f; dcover /= 16f;
                    float ia = cover * 0.86f * (1f - dcover);
                    float alpha = ia + dcover;
                    Color32 c = dcover > 0f ? Color32.Lerp(ink, rub, dcover / Mathf.Max(1e-4f, alpha)) : ink;
                    c.a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(alpha));
                    px[y * N + x] = c;
                }
            t.SetPixels32(px); t.Apply(false, true);
            return ringTex = t;
        }
    }
}
