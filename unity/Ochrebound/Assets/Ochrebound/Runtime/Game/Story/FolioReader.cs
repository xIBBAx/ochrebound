using Ochrebound.Core.Story;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ochrebound.Game.Story
{
    /// <summary>
    /// A folio of the Last Hour, read (10 Dec 2026; docs/STORY.md "Three threads, three clocks"): the torn, twice-folded
    /// page held up close over the dimmed street. The time Idris wrote in the corner, as he timed everything, in rubric;
    /// the words coming out in the writer's own hand (Idris hurried and leaning, Noor careful and upright, her crossings-out
    /// struck through where she struck them); then what Ishia and Kai say over it. Once every folio the quarter holds has
    /// been read, the two of them say what that means. E (or a click) finishes the writing, then folds the page away;
    /// Esc folds it away at once. The street's controls are held while it is up; no sound; Reduced Motion writes it at once.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class FolioReader : MonoBehaviour
    {
        public static FolioReader Instance { get; private set; }
        public static bool Visible => Instance != null && (Instance.open || Instance.alpha > 0f);
        public static bool IsOpen => Instance != null && Instance.open;
        /// <summary>QA: the folio on show, and how many have been read since the game started.</summary>
        public static LastHour.Folio Showing => IsOpen ? Instance.folio : null;
        public static int Reads { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Reads = 0; }

        const float PW = 960f, PH = 640f;
        const string RubricHex = "#9A3B22";

        bool open, built;
        float openedAt, alpha, writeAt;
        LastHour.Folio folio;
        bool allRead;
        int total;

        Canvas canvas; CanvasScaler scaler; CanvasGroup group;
        RectTransform panel;
        TextMeshProUGUI time, hand, words, ishia, kai, after1, after2, hint, count;
        TMP_FontAsset serif, italic;
        Texture2D torn;

        /// <summary>Hold a folio up to read: the number it is in the order found, of how many the quarter holds.</summary>
        public static FolioReader Show(LastHour.Folio f, int number, int of, bool everyOneRead)
        {
            if (f == null) return null;
            if (Instance == null) new GameObject("Folio reader").AddComponent<FolioReader>();
            Instance.Open(f, number, of, everyOneRead);
            return Instance;
        }

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            if (open) { PlayerInput2D.Unlock(this, 0.3f); StoryOverlay.MarkClosed(); }
            if (torn != null) Destroy(torn);
            if (Instance == this) Instance = null;
        }

        void Open(LastHour.Folio f, int number, int of, bool everyOneRead)
        {
            if (!built) Build();
            folio = f; allRead = everyOneRead;
            bool noor = f.Hand == "Noor";
            time.text = f.Time;
            hand.text = noor ? "In Noor’s hand" : "In Idris’s hand";
            count.text = $"THE LAST HOUR  ·  {number} OF {of}";
            words.text = f.Text;
            // the two hands: his hurried and leaning, hers careful, upright, a little wider
            TypeScale.Apply(words, TypeRole.Heading);
            words.characterSpacing = noor ? 3f : -1.5f;
            words.lineSpacing = noor ? 10f : 0f;
            words.rectTransform.localRotation = Quaternion.Euler(0f, 0f, noor ? 0.3f : -1.2f);
            words.ForceMeshUpdate();
            total = words.textInfo.characterCount;
            words.maxVisibleCharacters = SettingsService.Current.ReducedMotion ? total : 0;
            ishia.text = $"<color={RubricHex}>Ishia:</color> {f.Ishia}";
            kai.text = $"<color={RubricHex}>Kai:</color> {f.Kai}";
            after1.text = $"<color={RubricHex}>Ishia:</color> {LastHour.AllReadIshia}";
            after2.text = $"<color={RubricHex}>Kai:</color> {LastHour.AllReadKai}";
            // Measure the full text before the pen starts. The final reply can span two lines.
            float inner = PW - 168;
            float top = TypeScale.Stack(words, 84, 112, inner, TypeScale.Space);
            float replies = TypeScale.Height(ishia, inner) + TypeScale.Height(kai, inner) + TypeScale.Gap;
            if (allRead) replies += TypeScale.Inset + TypeScale.Height(after1, inner) + TypeScale.Height(after2, inner) + TypeScale.Gap;
            float y = Mathf.Max(top, PH - 72 - replies);
            y = TypeScale.Stack(ishia, 84, y, inner);
            y = TypeScale.Stack(kai, 84, y, inner, TypeScale.Inset);
            y = TypeScale.Stack(after1, 84, y, inner);
            TypeScale.Stack(after2, 84, y, inner);
            string k = GameControls.KeyShort("interact"); if (string.IsNullOrEmpty(k)) k = "E";
            hint.text = $"{k}  ·  FOLD IT AWAY";
            float s = Mathf.Clamp(SettingsService.Current.UiScale, 0.9f, 1.3f);
            scaler.referenceResolution = new Vector2(1920f / s, 1080f / s);
            open = true; openedAt = writeAt = Time.unscaledTime;
            canvas.enabled = true;
            PlayerInput2D.Lock(this);
            Reads++;
            Debug.Log($"[Ochrebound] folio: {f.Time} in {f.Hand}'s hand ({number} of {of})");
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            PlayerInput2D.Unlock(this, 0.3f);
            StoryOverlay.MarkClosed();
        }

        bool Written => words.maxVisibleCharacters >= total;

        /// <summary>One step on: finish the writing, then fold the page away.</summary>
        public void Confirm()
        {
            if (!open) return;
            if (!Written) { words.maxVisibleCharacters = total; writeAt = Time.unscaledTime - total / 24f; return; }
            Close();
        }

        void ClickConfirm() { if (Time.unscaledTime - openedAt > 0.3f) Confirm(); }

        void Update()
        {
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            alpha = Mathf.MoveTowards(alpha, open ? 1f : 0f, udt / (open ? 0.4f : 0.35f));
            if (group != null) group.alpha = MenuUi.Ease(alpha);
            if (!open) { if (canvas != null && canvas.enabled && alpha <= 0f) canvas.enabled = false; return; }

            float t = Time.unscaledTime;
            bool ready = t - openedAt > 0.3f;
            var kb = Keyboard.current; var g = Gamepad.current;
            if (ready && ((kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) || (g != null && g.buttonEast.wasPressedThisFrame)) && UiInput.TakeBack()) { Close(); return; }
            bool confirm = (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                           || (g != null && g.buttonSouth.wasPressedThisFrame)
                           || (GameControls.Interact != null && GameControls.Interact.WasPressedThisFrame());
            if (ready && confirm) { Confirm(); if (!open) return; }

            // the hand writes at a person's pace; the siblings answer once it has stopped
            if (!Written) words.maxVisibleCharacters = Mathf.Min(total, (int)((t - writeAt) * 24f));
            float done = Written ? t - (writeAt + total / 24f) : -1f;
            Fade(ishia, done - 0.4f); Fade(kai, done - 1.3f);
            Fade(after1, allRead ? done - 2.6f : -1f); Fade(after2, allRead ? done - 3.5f : -1f);
        }

        static void Fade(TextMeshProUGUI t, float age)
        {
            float a = age < 0f ? 0f : Mathf.Clamp01(age / 0.5f);
            if (SettingsService.Current.ReducedMotion && age >= 0f) a = 1f;
            var c = t.color; if (Mathf.Abs(c.a - a) < 0.002f) return; c.a = a; t.color = c;
        }

        void Build()
        {
            built = true;
            var style = MenuStyle.Load();
            serif = style != null ? style.Serif : null;
            italic = style != null ? style.SerifItalic : null;
            gameObject.layer = 5;
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 414;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();

            var root = MenuUi.Stretch(MenuUi.Rect("Folio", transform));
            group = root.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f;
            var dim = MenuUi.Stretch((RectTransform)MenuUi.Raw(root, "Dim", Texture2D.whiteTexture, Ink.A(Ink.Night, 0.93f)).transform);
            MenuUi.HitArea(dim, null, ClickConfirm);
            var glow = MenuUi.Raw(root, "Warmth", Ink.Radial(), Ink.A(Ink.Gold, 0.18f));
            MenuUi.At((RectTransform)glow.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PW + 700f, PH + 520f));

            panel = MenuUi.At(MenuUi.Rect("Page", root), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(PW, PH));
            panel.localRotation = Quaternion.Euler(0f, 0f, 0.8f);
            torn = TornPage(360, 240);
            MenuUi.Stretch((RectTransform)MenuUi.Raw(panel, "Paper", torn, Color.white).transform);

            time = MenuUi.Text(panel, "Time", serif, TypeRole.Heading, Ink.Rubric, TextAlignmentOptions.TopRight);
            time.characterSpacing = 6f;
            MenuUi.At(time.rectTransform, new Vector2(1f, 1f), new Vector2(-84f, -52f), new Vector2(200f, 40f));
            hand = MenuUi.Text(panel, "Hand", italic, TypeRole.Secondary, Ink.Brown, TextAlignmentOptions.TopLeft);
            MenuUi.At(hand.rectTransform, new Vector2(0f, 1f), new Vector2(84f, -60f), new Vector2(400f, 30f));

            words = MenuUi.Text(panel, "Words", italic, TypeRole.Heading, Ink.Black, TextAlignmentOptions.TopLeft);
            words.textWrappingMode = TextWrappingModes.Normal;
            MenuUi.At(words.rectTransform, new Vector2(0f, 1f), new Vector2(84f, -118f), new Vector2(PW - 168f, 230f));

            ishia = Said("Ishia"); kai = Said("Kai");
            after1 = Said("All read, Ishia"); after2 = Said("All read, Kai");

            count = MenuUi.Text(root, "Count", serif, TypeRole.Label, Ink.Vellum, TextAlignmentOptions.Center);
            count.characterSpacing = 18f;
            MenuUi.At(count.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, PH * 0.5f + 56f), new Vector2(900f, 28f));
            hint = MenuUi.Text(root, "Hint", serif, TypeRole.Label, Ink.Vellum, TextAlignmentOptions.Center);
            hint.characterSpacing = 14f;
            MenuUi.At(hint.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -PH * .5f - 52), new Vector2(PW, 32));
            canvas.enabled = false;
        }

        TextMeshProUGUI Said(string name)
        {
            var t = MenuUi.Text(panel, name, italic, TypeRole.Body, Ink.A(Ink.Brown, 0f), TextAlignmentOptions.TopLeft);
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        /// <summary>A page torn from the Atlas and folded in four: warm rag paper, ragged on the torn edge, the two folds
        /// still showing, a tide line where it lay on wet stone.</summary>
        static Texture2D TornPage(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Folio torn page", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[w * h];
            Color paper = Ink.Parchment, edge = new Color32(0xD9, 0xBF, 0x93, 0xFF), fold = new Color32(0xC9, 0xB0, 0x86, 0xFF);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    uint hs = (uint)(x * 374761393 + y * 668265263) ^ 0x27d4eb2du; hs = (hs ^ (hs >> 15)) * 2246822519u;
                    float grain = ((hs ^ (hs >> 13)) & 0xFFFF) / 65536f;
                    // ragged on the right and bottom, where it was torn; cut straight on the left and top
                    float tearR = 0.975f - 0.018f * Mathf.Abs(Mathf.Sin(v * 47f) + 0.6f * Mathf.Sin(v * 113f + 1.3f)) - 0.006f * grain;
                    float tearB = 0.035f + 0.02f * Mathf.Abs(Mathf.Sin(u * 39f + 0.4f) + 0.5f * Mathf.Sin(u * 97f)) + 0.006f * grain;
                    float inside = Mathf.Min(Mathf.Min(u - 0.012f, tearR - u), Mathf.Min(v - tearB, 0.988f - v));
                    if (inside <= 0f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                    float rim = 1f - Mathf.Clamp01(inside / 0.04f);
                    Color c = Color.Lerp(paper, edge, rim * 0.8f);
                    // the two folds (in four), and a faint tide line from the wet stone it lay on
                    float fx = Mathf.Exp(-Mathf.Pow((u - 0.5f) / 0.006f, 2f)), fy = Mathf.Exp(-Mathf.Pow((v - 0.5f) / 0.009f, 2f));
                    c = Color.Lerp(c, fold, Mathf.Max(fx, fy) * 0.55f);
                    float tide = Mathf.Exp(-Mathf.Pow((v - (0.2f + 0.03f * Mathf.Sin(u * 9f))) / 0.01f, 2f));
                    c = Color.Lerp(c, edge, tide * 0.35f);
                    float k = 0.97f + 0.05f * grain;
                    px[y * w + x] = new Color(c.r * k, c.g * k, c.b * k, Mathf.Clamp01(inside / 0.006f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }
    }
}
