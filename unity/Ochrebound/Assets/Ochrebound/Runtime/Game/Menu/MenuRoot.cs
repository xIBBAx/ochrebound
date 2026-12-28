using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using Ochrebound.Game.Audio;
using Ochrebound.Game.Performance;
using Ochrebound.Game.Soundtrack;
using Ochrebound.Game.Story;
using Ochrebound.Game.World;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Ochrebound.Game.Menu
{
    /// <summary>
    /// The Ochrebound title page, options, pause and the way into the street (owner, 28 Nov 2026), one manuscript for the
    /// desktop player and the web:
    ///   * Desktop: the player boots into a tiny Boot scene; this page appears at once: the Folio, a sepia ink-and-wash study
    ///     of the basin on parchment (tools/art/menu_folio.py; the owner's ink-sketch direction, strictly unlike the painted
    ///     game; Gemini's spec for type, life and the way in): a hand's breath of camera, paper fibres in the window light,
    ///     a slow shade crossing the drawing, sepia ink birds; the street loads behind it (a quiet line at the foot).
    ///     STORY, WANDER, SOUNDTRACK, OPTIONS, QUIT (owner, 28 Nov 2026). STORY opens its leaf (10 Dec 2026): Chapter 1, "The Desk
    ///     wakes", begun or continued straight down the hatch under the Presshouse (StoryService.BeginChapterOne), or Back /
    ///     Esc / B. WANDER plays the opening teaser (VideoPlayer, StreamingAssets/film/opening.mp4, its
    ///     own score cut dead on the Door's burst), skippable with Esc, Space, Enter or a click on SKIP, then the street in
    ///     Wander, where the street's music rises after it.
    ///     SOUNDTRACK (10 Dec 2026) opens the Sound Folio (Soundtrack/SoundFolio.cs): every piece of the score, its jacket and
    ///     the machine that plays it; Esc comes back, and the title's theme goes on from where it was.
    ///   * Web: the page is the title (tools/web/webgl_living.html: the same painting, the same words, its film and its
    ///     measured music hand-over, untouched); it tells the game the mode (SendMessage "Ochrebound Menu" PageMode) and
    ///     "Main menu" here hands back to it (HardwareProbe.jslib OchreShowMenu).
    ///   * Esc in the street: Resume, Keep a Postcard, Options (kept on Save), Main menu, Quit (desktop only).
    /// The world pauses (time scale 0, the children's controls held) under every page but the film; the music plays on.
    /// Automation routes (LaunchArgs.Automated) get no pages at all; a -ochre-spawn start goes straight into the street.
    /// </summary>
    [DefaultExecutionOrder(-250)]
    public sealed class MenuRoot : MonoBehaviour
    {
        public static MenuRoot Instance { get; private set; }
        public const string StreetScene = "HeroFrame_OldQuarter", BootScene = "Boot";

        enum Page { None, Title, Options, Pause, Film, PageMenu, Story, Ledger, Folio }
        Page page = Page.None, optionsFrom = Page.None, ledgerFrom = Page.None, folioFrom = Page.None;
        /// <summary>A page is up (or the way in is under way), or one of the story's full-screen pages (the Listening Desk, a
        /// folio): the street holds still and its own cues stay down.</summary>
        public static bool Blocking => (Instance != null && (Instance.page != Page.None || Instance.busy)) || StoryOverlay.Open;
        public static bool Busy => Instance != null && Instance.busy;
        /// <summary>The opening teaser is on screen (WANDER's way in).</summary>
        public static bool InFilm => Instance != null && Instance.page == Page.Film;
        /// <summary>QA: the Field Ledger is open (L / Tab, or from the Pause page).</summary>
        public static bool LedgerOpen => Instance != null && Instance.page == Page.Ledger;
        public static FieldLedger Ledger => Instance != null ? Instance.ledger : null;
        /// <summary>The Sound Folio is open (SOUNDTRACK on the title, or the web page's).</summary>
        public static bool FolioOpen => Instance != null && Instance.page == Page.Folio;
        public static SoundFolio Folio => Instance != null ? Instance.folio : null;
        /// <summary>The tests' view of the pages (11 Dec 2026): which page is up, the Options, and where each list's focus is.</summary>
        public static string PageName => Instance != null ? Instance.page.ToString() : "";
        public static OptionsLedger OptionsPage => Instance != null ? Instance.options : null;
        public static int TitleChoice => Instance != null ? Instance.titleWords.Sel : -1;
        public static int PauseChoice => Instance != null ? Instance.pauseWords.Sel : -1;
        public static int TitleIndexOf(string label) => Instance != null ? Instance.titleWords.Items.FindIndex(i => i.Label == label) : -1;
        public static int PauseIndexOf(string label) => Instance != null ? Instance.pauseWords.Items.FindIndex(i => i.Label == label) : -1;

        MenuStyle style;
        RectTransform canvasRt;
        CanvasScaler scaler;
        CanvasGroup titleGroup, pauseGroup, filmGroup;
        RawImage veil;
        WordList titleWords, pauseWords;
        OptionsLedger options;
        FieldLedger ledger;
        SoundFolio folio; bool menuHeld;                   // menuHeld: the title's theme is paused, keeping its place, under the folio
        TextMeshProUGUI loadLine, skipLine;
        RawImage loadRule;
        RectTransform plate;
        RectTransform[] birds; Image[] birdImgs; float[] birdT0; Vector2[] birdFrom, birdTo; float birdNext;
        StoryChronicle chronicle;
        VideoPlayer film; RenderTexture filmRt; RawImage filmImage; bool filmDone;
        AsyncOperation loadOp; float loadProgress; bool loaded;
        bool busy, frozen, menuOverWorld;
        AudioSource menuMusic, filmAudio; const float MusicLevel = 0.7f;
        // Contextual Drift (MenuUi.Drift): the title's words, the Story leaf and the pause each come and go element by element
        readonly Drift titleDrift = new Drift(), storyDrift = new Drift(), pauseDrift = new Drift();
        CanvasGroup storyGroup; WordList storyWords;
        TextMeshProUGUI keptLine; float keptT = -99f;
        RectTransform titleRt, creedRt, ruleRt;
        float veilTarget, t;
        bool padStick;
        // held directions in the pages repeat like a keyboard (11 Dec 2026: the pad's stick had to come back to the middle
        // for every step, and a held key took one step)
        readonly Ochrebound.Core.Ui.NavRepeat repV = new Ochrebound.Core.Ui.NavRepeat(), repH = new Ochrebound.Core.Ui.NavRepeat();
        // every press of a direction, counted as its event arrives (OnInputEvent), so several inside one slow frame each step
        // (TapQueue, 13 Dec 2026); the hold's direction last frame tells a hold that began from one that goes on
        readonly Ochrebound.Core.Ui.TapQueue tapsV = new Ochrebound.Core.Ui.TapQueue(), tapsH = new Ochrebound.Core.Ui.TapQueue();
        int pressesV, pressesH, lastHoldV, lastHoldH;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OchreShowMenu();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null || LaunchArgs.Automated) return;
            string s = SceneManager.GetActiveScene().name;
            if (s != StreetScene && s != BootScene) return;                  // only the live game (never the dropped scenes)
            var go = new GameObject("Ochrebound Menu");                       // the page's SendMessage target on the web
            DontDestroyOnLoad(go);
            go.AddComponent<MenuRoot>();
        }

        void Awake()
        {
            Instance = this;
            style = MenuStyle.Load();
            if (style == null) Debug.LogWarning("[Ochrebound] Resources/Menu/MenuStyle is missing: the pages draw with the default font and no painting");
            BuildCanvas();
            BuildTitle();
            BuildPause();
            options = new OptionsLedger(canvasRt, style);
            options.Closed = CloseOptions;
            ledger = new FieldLedger(canvasRt, style);
            ledger.Closed = CloseLedger;
            BuildStory();
            BuildFilm();
            folio = new SoundFolio(canvasRt, style, this);
            folio.Closed = CloseFolio;
            veil = MenuUi.Raw(canvasRt, "Gold", Ink.GoldVeil(), new Color(1, 1, 1, 0));
            MenuUi.Stretch((RectTransform)veil.transform);
            BuildVeilWait();
            BuildPresenting();
            if (!LaunchArgs.Web)
            {   // the title's own theme (audio/ost: "The Colossus Rests", approved 28 Nov 2026); on the web the page plays it
                var clip = Resources.Load<AudioClip>("Audio/menu_theme");
                if (clip != null)
                {
                    menuMusic = gameObject.AddComponent<AudioSource>();
                    menuMusic.clip = clip; menuMusic.loop = true; menuMusic.playOnAwake = false; menuMusic.volume = 0f; menuMusic.spatialBlend = 0f;
                }
                else Debug.LogWarning("[Ochrebound] Resources/Audio/menu_theme is missing: the title is silent");
            }
            chronicle = gameObject.AddComponent<StoryChronicle>();
            chronicle.Init(canvasRt, style);
            SceneManager.sceneLoaded += OnScene;
            SettingsService.Changed += OnSettingsDomains;
            ApplyUiScale();
        }

        // hooked while enabled: the input manager live at that moment (a test fixture installs its own) gets the listener
        void OnEnable() => InputSystem.onEvent += OnInputEvent;
        void OnDisable() { InputSystem.onEvent -= OnInputEvent; pressesV = pressesH = 0; }

        // one press is the event that takes a direction from up to down; the device still holds the state before the event
        void OnInputEvent(UnityEngine.InputSystem.LowLevel.InputEventPtr e, InputDevice d)
        {
            if (!e.IsA<UnityEngine.InputSystem.LowLevel.StateEvent>() && !e.IsA<UnityEngine.InputSystem.LowLevel.DeltaStateEvent>()) return;
            if (d is Keyboard k)
            {
                pressesV += Down(k.downArrowKey, e) + Down(k.sKey, e) - Down(k.upArrowKey, e) - Down(k.wKey, e);
                pressesH += Down(k.rightArrowKey, e) + Down(k.dKey, e) - Down(k.leftArrowKey, e) - Down(k.aKey, e);
            }
            else if (d is Gamepad g)
            {
                pressesV += Down(g.dpad.down, e) - Down(g.dpad.up, e);
                pressesH += Down(g.dpad.right, e) - Down(g.dpad.left, e);
            }
        }

        static int Down(UnityEngine.InputSystem.Controls.ButtonControl b, UnityEngine.InputSystem.LowLevel.InputEventPtr e)
            => b.ReadValueFromEvent(e, out float now) && now >= b.pressPointOrDefault && b.ReadValue() < b.pressPointOrDefault ? 1 : 0;

        void OnDestroy()
        {
            TitleWindow.Close();
            SceneManager.sceneLoaded -= OnScene;
            SettingsService.Changed -= OnSettingsDomains;
            options?.Dispose();
            folio?.Dispose();
            if (frozen) Freeze(false);
            // torn down mid-film (a scene change, the editor leaving Play, a test's tear-down): the film's hold on the
            // player's controls goes with it, or the street would wake with the children locked (PlayerInput2D's locks
            // are static and outlive this object)
            if (film != null) { film.Stop(); PlayerInput2D.Unlock(film); }
            if (filmRt != null) { filmRt.Release(); Destroy(filmRt); }
            if (frozenRt != null) { frozenRt.Release(); Destroy(frozenRt); frozenRt = null; }
            if (bleedMat != null) { Destroy(bleedMat); bleedMat = null; }
            if (sketchMat != null) { Destroy(sketchMat); sketchMat = null; }
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            string s = SceneManager.GetActiveScene().name;
            if (s == StreetScene) NoteStart();
            if (LaunchArgs.Web) { Session.Set(PlayMode.Wander); return; }      // the page tells the mode (PageMode)
            if (LaunchArgs.SkipMenu)
            {
                Session.Set(PlayMode.Wander); StreetMusic.FilmLead = false; StreetMusic.Known = true;
                // QA routes (-ochre-spawn / -perf / -capture / -script) skip the title, but the desktop player boots
                // into the Boot scene: go straight to the street, or the run waits on the boot leaf for ever (it did,
                // from Stage A's boot scene until 29 Nov: every Win64 QA route hung on a dark screen)
                if (s == BootScene) SceneManager.LoadScene(StreetScene);
                return;
            }
            if (s == BootScene) { ShowTitle(true); StartCoroutine(LoadStreet()); }
            else { Freeze(true); ShowTitle(true); }                          // the street already here (editor Play): the title over it
        }

        void OnScene(Scene s, LoadSceneMode m) { if (s.name == StreetScene) NoteStart(); }

        static void NoteStart()
        {
            if (!float.IsNaN(Session.StartX)) return;
            var lead = Session.Lead();
            if (lead != null) Session.StartX = lead.transform.position.x;
        }

        // ---------------------------------------------------------------- building

        void BuildCanvas()
        {
            var c = gameObject.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 1000;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            canvasRt = (RectTransform)transform;
            if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("Ochrebound Menu Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                DontDestroyOnLoad(es);
            }
        }

        /// <summary>Settings changed: acts only when its own domains did (the interface size or custom key bindings).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d)
        {
            if ((d & Ochrebound.Core.Settings.SettingsDomain.Hud) != 0) ApplyUiScale();
        }

        void OnApplicationFocus(bool hasFocus) { if (!hasFocus) { options?.CancelListen(); repV.Reset(); repH.Reset(); padStick = false; } }
        public void CancelRebindListen() => options?.CancelListen();

        void ApplyUiScale()
        {
            float k = Mathf.Clamp(SettingsService.Current.UiScale, 0.9f, Mathf.Min(1.24f, (float)Screen.width / Screen.height * 1080 / 1300));
            scaler.referenceResolution = new Vector2(1920f / k, 1080f / k);
        }

        TMP_FontAsset Serif => style != null ? style.Serif : null;
        TMP_FontAsset Italic => style != null ? style.SerifItalic : null;

        // the Folio's inks (Gemini's spec, 28 Nov 2026): iron-gall for the title and the chosen word, walnut for the rest
        static readonly Color IronGall = new Color32(0x2A, 0x1B, 0x12, 0xFF), Walnut = new Color32(0x58, 0x3F, 0x30, 0xFF);
        static readonly Color PaperTone = new Color32(0xF3, 0xE9, 0xDC, 0xFF);
        RectTransform block, shadowPass; RawImage shadowPassImg, bleedImg; Material bleedMat; CanvasGroup blockGroup;
        // the loading runner (the web page's .run, tools/art/shadow_spinner.py): along the title's loading rule, and on the
        // gold while the street is still loading under it; the three manuscript lines; a far Kiln-Swift over the gold
        LoaderRunner ruleRunner, veilRunner; CanvasGroup veilWait; RawImage veilBar; TextMeshProUGUI veilLine;
        Image veilSwift; RectTransform veilSwiftRt; float waitT, loadA;
        static readonly string[] LoadLines = { "Inking the Basin…", "Waking the Aqueducts…", "Opening the Ledger…" };
        // the opening leaf (IBRAHIM SULTAN / presents / OCHREBOUND), before the teaser
        CanvasGroup presenting;
        RectTransform[] fibres; RawImage[] fibreImgs; float[] fibreSeed;

        /// <summary>The gold's loader sits in the centre of the screen (owner, 29 Nov 2026), as the page's --gline: its progress
        /// line lies 11 px below the middle, which centres the group (the runner's 56 px above the line, the manuscript line
        /// 12-34 px below it).</summary>
        const float VeilLineY = -11f;

        /// <summary>On the gold, while the street still loads under it (the page's #gold.wait): the progress line, the runner on
        /// it, the three manuscript lines under it, and a far Kiln-Swift across the upper margin.</summary>
        void BuildVeilWait()
        {
            var root = MenuUi.Stretch(MenuUi.Rect("Gold wait", canvasRt));
            veilWait = MenuUi.Group(root); veilWait.alpha = 0f;
            var line = (RectTransform)MenuUi.Raw(root, "Line", Texture2D.whiteTexture, new Color32(80, 48, 14, 46)).transform;
            line.anchorMin = line.anchorMax = new Vector2(0.5f, 0.5f); line.pivot = new Vector2(0.5f, 0f); line.sizeDelta = new Vector2(220f, 2f); line.anchoredPosition = new Vector2(0f, VeilLineY);
            veilBar = MenuUi.Raw(root, "Bar", Texture2D.whiteTexture, new Color32(80, 48, 14, 140));
            var bar = (RectTransform)veilBar.transform; bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0.5f); bar.pivot = new Vector2(0f, 0f);
            bar.anchoredPosition = new Vector2(-110f, VeilLineY); bar.sizeDelta = new Vector2(0f, 2f);
            veilRunner = LoaderRunner.Create(root, "Runner (gold)");
            if (veilRunner != null) { var rr = veilRunner.Rt; rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 0.5f); rr.pivot = new Vector2(0.5f, 0f); }
            veilLine = MenuUi.Text(root, "Manuscript line", Italic, TypeRole.Secondary, new Color32(80, 48, 14, 0), TextAlignmentOptions.Center);
            var vl = veilLine.rectTransform; vl.anchorMin = vl.anchorMax = new Vector2(0.5f, 0.5f); vl.pivot = new Vector2(0.5f, 1f); vl.anchoredPosition = new Vector2(0f, VeilLineY - 12f); vl.sizeDelta = new Vector2(600f, 22f);
            veilLine.characterSpacing = 6f; veilLine.text = LoadLines[0];
            if (style != null && style.Birds != null && style.Birds.Length > 0)
            {
                veilSwiftRt = MenuUi.Rect("Kiln-Swift", root);
                veilSwift = veilSwiftRt.gameObject.AddComponent<Image>(); veilSwift.raycastTarget = false; veilSwift.preserveAspect = true;
                veilSwift.sprite = style.Birds[0]; veilSwift.color = Ink.A(Walnut, 0f);
                veilSwiftRt.anchorMin = veilSwiftRt.anchorMax = new Vector2(0f, 0.83f); veilSwiftRt.sizeDelta = new Vector2(31f, 16f);
            }
        }

        /// <summary>The opening leaf (owner, 29 Nov 2026): the bookplate alone on the Folio before the teaser (the page's
        /// #presenting): IBRAHIM SULTAN, presents, a rubric, the engraved OCHREBOUND, on a soft vellum light.</summary>
        void BuildPresenting()
        {
            var root = MenuUi.Stretch(MenuUi.Rect("Presenting", canvasRt));
            presenting = MenuUi.Group(root); presenting.alpha = 0f;
            // a firmer vellum under the credit (Gemini's 29 Nov review: the sketch's hatching showed through the letters at ~1/3):
            // ~81 % paper behind IBRAHIM SULTAN, near-opaque behind the mark, the Folio still breathing at the edges
            var wash = (RectTransform)MenuUi.Raw(root, "Vellum light", Ink.Radial(), Ink.A(PaperTone, 0.96f)).transform;
            wash.anchorMin = wash.anchorMax = new Vector2(0.5f, 0.5f); wash.sizeDelta = new Vector2(1700f, 900f);
            var by = MenuUi.Text(root, "Ibrahim Sultan", Serif, TypeRole.Body, Ink.A(IronGall, 0.86f), TextAlignmentOptions.Center);
            by.text = "IBRAHIM SULTAN"; by.characterSpacing = 42f;
            MenuUi.At(by.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 118f), new Vector2(1200f, 32f));
            var pr = MenuUi.Text(root, "presents", Italic, TypeRole.Body, Ink.A(Walnut, 0.88f), TextAlignmentOptions.Center);
            pr.text = "presents"; pr.characterSpacing = 5f;
            MenuUi.At(pr.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 76f), new Vector2(1200f, 36f));
            var rule = MenuUi.Raw(root, "Rubric", Ink.Hairline(), Ink.A(Ink.Rubric, 0.75f));
            MenuUi.At((RectTransform)rule.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 44f), new Vector2(100f, 7f));
            if (style != null && style.Wordmark != null)
            {
                var mark = MenuUi.Raw(root, "OCHREBOUND (engraved)", style.Wordmark, Color.white);
                float w = 560f, h = w * style.Wordmark.height / style.Wordmark.width;
                MenuUi.At((RectTransform)mark.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -h * 0.5f + 8f), new Vector2(w, h));
            }
            else Debug.LogWarning("[Ochrebound] Resources/Menu/wordmark.png is missing: the opening leaf shows the credit without the mark");
        }

        /// <summary>The leaf: 0.5 s in, 0.9 s held, 0.45 s out (unscaled time, clamped against tab-switch spikes).</summary>
        IEnumerator Presenting()
        {
            for (float k = 0f; k < 1f; k += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.5f) { presenting.alpha = MenuUi.Ease(k); yield return null; }
            presenting.alpha = 1f;
            for (float k = 0f; k < 0.9f; k += Mathf.Min(Time.unscaledDeltaTime, 0.05f)) yield return null;
            for (float k = 0f; k < 1f; k += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.45f) { presenting.alpha = 1f - MenuUi.Ease(k); yield return null; }
            presenting.alpha = 0f;
        }

        void BuildTitle()
        {
            var root = MenuUi.Stretch(MenuUi.Rect("Title page", canvasRt));
            titleGroup = MenuUi.Group(root);
            MenuUi.Stretch((RectTransform)MenuUi.Raw(root, "Paper", Texture2D.whiteTexture, PaperTone).transform);
            plate = MenuUi.Stretch(MenuUi.Rect("Folio", root));
            var fitter = plate.gameObject.AddComponent<AspectRatioFitter>(); fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 3344f / 1880f;
            if (style != null && style.PlateBase != null)
            {
                MenuUi.Stretch((RectTransform)MenuUi.Raw(plate, "Ink study", style.PlateBase, Color.white).transform);
                // a slow shadow passing over the drawing, as afternoon light through a window moves across a sketchbook
                shadowPassImg = MenuUi.Raw(plate, "Window light", Ink.Radial(), Ink.A(IronGall, 0f));
                shadowPass = (RectTransform)shadowPassImg.transform;
                shadowPass.anchorMin = shadowPass.anchorMax = new Vector2(0.75f, 0.55f); shadowPass.sizeDelta = new Vector2(1500f, 1100f);
                // the watercolour twin, held back until the way into the game (Shaders/UI/InkBleed)
                if (style.PlateColour != null && style.BleedMaterial != null)
                {
                    bleedImg = MenuUi.Raw(plate, "Colour bleeding in", style.PlateColour, Color.white);
                    MenuUi.Stretch((RectTransform)bleedImg.transform);
                    bleedMat = new Material(style.BleedMaterial) { name = "Ink bleed (live)" };
                    if (style.Bleed != null) bleedMat.SetTexture("_Bleed", style.Bleed);
                    bleedMat.SetFloat("_T", 0f);
                    bleedImg.material = bleedMat; bleedImg.enabled = false;
                }
                // ink birds, far off, now and then (sepia, never black)
                birds = new RectTransform[2]; birdImgs = new Image[2]; birdT0 = new float[2]; birdFrom = new Vector2[2]; birdTo = new Vector2[2];
                for (int i = 0; i < birds.Length; i++)
                {
                    var r = MenuUi.Rect("Bird " + i, plate); var img = r.gameObject.AddComponent<Image>(); img.raycastTarget = false; img.preserveAspect = true;
                    img.color = Ink.A(Walnut, 0f);
                    r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(22f, 14f);
                    birds[i] = r; birdImgs[i] = img; birdT0[i] = -999f;
                }
                birdNext = 7f;
            }
            // paper fibres drifting in the light (a dozen specks; ink-brown, faint)
            fibres = new RectTransform[12]; fibreImgs = new RawImage[fibres.Length]; fibreSeed = new float[fibres.Length];
            for (int i = 0; i < fibres.Length; i++)
            {
                var img = MenuUi.Raw(root, "Fibre " + i, Ink.Radial(), Ink.A(Walnut, 0f));
                var r = (RectTransform)img.transform;
                r.anchorMin = r.anchorMax = new Vector2(0f, 0f); float sz = 3f + (i % 3) * 1.5f; r.sizeDelta = new Vector2(sz, sz);
                fibres[i] = r; fibreImgs[i] = img; fibreSeed[i] = i * 0.618f;
            }
            // the words, anchored 11.5 % in from the left (Gemini: a fixed inset, so 16:9 and 21:9 both keep the paper's margin)
            block = MenuUi.Rect("Words block", root);
            block.anchorMin = block.anchorMax = new Vector2(0.115f, 1f); block.pivot = new Vector2(0f, 1f); block.anchoredPosition = Vector2.zero; block.sizeDelta = new Vector2(900f, 1080f);
            blockGroup = block.gameObject.AddComponent<CanvasGroup>();
            // the bookplate's credit (owner, 29 Nov 2026), above the engraved mark: IBRAHIM SULTAN in spaced capitals, then
            // "presents" in walnut italic (the page's #presents); the mark itself keeps its place
            var by = MenuUi.Text(block, "Ibrahim Sultan", Serif, TypeRole.Label, IronGall, TextAlignmentOptions.TopLeft);
            by.text = "IBRAHIM SULTAN"; by.characterSpacing = 36f;
            MenuUi.At((RectTransform)by.transform, new Vector2(0, 1), new Vector2(2f, -44f), new Vector2(900f, 26f));
            var presents = MenuUi.Text(block, "presents", Italic, TypeRole.Body, Walnut, TextAlignmentOptions.TopLeft);
            presents.text = "presents"; presents.characterSpacing = 4f;
            MenuUi.At((RectTransform)presents.transform, new Vector2(0, 1), new Vector2(3f, -72f), new Vector2(900f, 30f));
            // everything above the drawing's aqueduct (its left end sits ~58 % down, ~22 % in): measured on the live page
            if (style != null && style.Wordmark != null)
            {   // the engraved logotype (owner, 28 Nov 2026: a master letterer's mark, never typed in a text box)
                var mark = MenuUi.Raw(block, "OCHREBOUND (engraved)", style.Wordmark, Color.white);
                float h = 1100f * style.Wordmark.height / style.Wordmark.width;
                MenuUi.At((RectTransform)mark.transform, new Vector2(0, 1), new Vector2(0f, -118f - (104f - h) * 0.5f), new Vector2(1100f, h));
                titleRt = (RectTransform)mark.transform;
            }
            else
            {
                Debug.LogWarning("[Ochrebound] Resources/Menu/wordmark.png is missing: the title is set in type");
                var title = MenuUi.Text(block, "OCHREBOUND", Serif, TypeRole.Display, IronGall, TextAlignmentOptions.TopLeft);
                title.text = "OCHREBOUND"; title.characterSpacing = 15f;
                MenuUi.At((RectTransform)title.transform, new Vector2(0, 1), new Vector2(0f, -118f), new Vector2(1100f, 104f));
                titleRt = (RectTransform)title.transform;
            }
            var creed = MenuUi.Text(block, "Creed", Italic, TypeRole.Body, Walnut, TextAlignmentOptions.TopLeft);
            creed.text = "To the world, for the world."; creed.characterSpacing = 8f;
            MenuUi.At((RectTransform)creed.transform, new Vector2(0, 1), new Vector2(4f, -218f), new Vector2(900f, 40f));
            creedRt = (RectTransform)creed.transform;
            var rule = MenuUi.Raw(block, "Rubric rule", Ink.Hairline(), Color.clear);
            MenuUi.At((RectTransform)rule.transform, new Vector2(0, 1), new Vector2(4f, -264f), new Vector2(118f, 7f));
            ruleRt = (RectTransform)rule.transform;
            titleWords = new WordList(block, style, TypeRole.Body, 52f) { Rest = IronGall, Chosen = IronGall, Spacing = 12f };
            titleWords.Note = MenuUi.Text(block, "Note", Italic, TypeRole.Body, Walnut, TextAlignmentOptions.TopLeft);
            if (StoryService.ChapterAvailable)
                titleWords.Add("Story", "Follow Comma down the hatch.", OpenStory, cut: WordList.Cut.Quill);
            titleWords.Add("Wander", "Explore the Old Quarter.", () => Choose(PlayMode.Wander, false, false, true), cut: WordList.Cut.Wander);
            if (!StoryService.ChapterAvailable)
                titleWords.Add("Chapter 1", null, null, cut: WordList.Cut.Lock);
            titleWords.Add("Soundtrack", "Listen to the score.", () => OpenFolio(Page.Title), cut: WordList.Cut.Sound);
            titleWords.Add("Options", "Picture, sound and controls", () => OpenOptions(Page.Title), cut: WordList.Cut.Tuning);
#if !UNITY_WEBGL
            titleWords.Add("Quit", "Close Ochrebound", Quit, cut: WordList.Cut.Door);
#endif
            // the drift's order (Gemini's spec): the note, the unchosen words, the chosen word, the rubric and creed, the title
            titleDrift.Add((RectTransform)titleWords.Note.transform, () => 0f);
            for (int i = 0; i < titleWords.Items.Count; i++) { int k = i; titleDrift.Add(titleWords.Items[i].Row, () => 1f + (titleWords.Sel == k ? 0.5f : 0f) + k * 0.01f); }
            titleDrift.Add(ruleRt, () => 3f).Add(creedRt, () => 3.5f).Add(titleRt, () => 4f)
                      .Add((RectTransform)presents.transform, () => 4.2f).Add((RectTransform)by.transform, () => 4.4f);
            loadLine = MenuUi.Text(block, "Loading", Italic, TypeRole.Secondary, Ink.A(Walnut, 0f), TextAlignmentOptions.BottomLeft);
            loadLine.rectTransform.anchorMin = loadLine.rectTransform.anchorMax = loadLine.rectTransform.pivot = new Vector2(0, 0);
            loadLine.rectTransform.anchoredPosition = new Vector2(4f, 64f); loadLine.rectTransform.sizeDelta = new Vector2(700f, 30f);
            loadRule = MenuUi.Raw(block, "Loading rule", Ink.Hairline(), Ink.A(Ink.Rubric, 0f));
            var lr = (RectTransform)loadRule.transform; lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0, 0); lr.anchoredPosition = new Vector2(4f, 52f); lr.sizeDelta = new Vector2(0f, 7f);
            ruleRunner = LoaderRunner.Create(block, "Runner (loading)");
            if (ruleRunner != null) { var rr = ruleRunner.Rt; rr.anchorMin = rr.anchorMax = new Vector2(0, 0); rr.pivot = new Vector2(0.5f, 0f); }
        }

        void BuildPause()
        {
            var root = MenuUi.Stretch(MenuUi.Rect("Pause", canvasRt));
            pauseGroup = MenuUi.Group(root);
            var wash = (RectTransform)MenuUi.Raw(root, "Paper", Ink.WashLeft(), PaperTone).transform;
            wash.anchorMin = Vector2.zero; wash.anchorMax = new Vector2(0.72f, 1f); wash.offsetMin = wash.offsetMax = Vector2.zero;
            var pb = MenuUi.Rect("Words block", root);
            pb.anchorMin = pb.anchorMax = new Vector2(0.115f, 1f); pb.pivot = new Vector2(0f, 1f); pb.anchoredPosition = Vector2.zero; pb.sizeDelta = new Vector2(900f, 1080f);
            var head = MenuUi.Text(pb, "Paused", Italic, TypeRole.Heading, IronGall, TextAlignmentOptions.TopLeft);
            head.text = "Paused";
            MenuUi.At((RectTransform)head.transform, new Vector2(0, 1), new Vector2(0f, -224f), new Vector2(600f, 60f));
            var rule = MenuUi.Raw(pb, "Rubric rule", Ink.Hairline(), Ink.A(Ink.Rubric, 0.7f));
            MenuUi.At((RectTransform)rule.transform, new Vector2(0, 1), new Vector2(0f, -288f), new Vector2(110f, 7f));
            pauseWords = new WordList(pb, style, TypeRole.Body, 52f) { Rest = IronGall, Chosen = IronGall, Spacing = 12f };
            pauseWords.Add("Resume", null, Resume, cut: WordList.Cut.Resume);
            pauseWords.Add("Field Ledger", null, () => OpenLedger(Page.Pause), cut: WordList.Cut.Ledger);
            pauseWords.Add("Open viewfinder", null, OpenViewfinderFromPause, cut: WordList.Cut.Viewfinder);
            pauseWords.Add("Save a postcard", null, KeepPostcard, cut: WordList.Cut.Letter);
            pauseWords.Add("Options", null, () => OpenOptions(Page.Pause), cut: WordList.Cut.Tuning);
            pauseWords.Add("Main menu", null, ToTitle, cut: WordList.Cut.Seal);
#if !UNITY_WEBGL
            pauseWords.Add("Quit", null, Quit, cut: WordList.Cut.Door);
#endif
            keptLine = MenuUi.Text(pb, "Postcard kept", Italic, TypeRole.Secondary, Ink.A(Walnut, 0f), TextAlignmentOptions.TopLeft);
            keptLine.textWrappingMode = TextWrappingModes.Normal;
            MenuUi.At((RectTransform)keptLine.transform, new Vector2(0, 1), new Vector2(0f, -732f), new Vector2(760f, 60f));
            for (int i = 0; i < pauseWords.Items.Count; i++) { int k = i; pauseDrift.Add(pauseWords.Items[i].Row, () => 1f + (pauseWords.Sel == k ? 0.5f : 0f) + k * 0.01f); }
            pauseDrift.Add((RectTransform)rule.transform, () => 3f).Add((RectTransform)head.transform, () => 4f);
            pauseDrift.Snap(false);
        }

        /// <summary>STORY (owner, 28 Nov 2026; Chapter 1 wired 10 Dec 2026): a quiet manuscript leaf over the title's drawing.
        /// Its first word begins Chapter 1, "The Desk wakes" (or continues it, or returns to the Desk once it is done): the
        /// prologue's smooth pages are taken as read, the children stand by the hatch under the Presshouse and the Listening
        /// Desk opens as the gold lifts. WANDER still finds the same hatch the long way, through the street's own pages.
        /// Back (Esc, B) returns to the title.</summary>
        void BuildStory()
        {
            var root = MenuUi.Stretch(MenuUi.Rect("Story leaf", canvasRt));
            storyGroup = MenuUi.Group(root);
            storyGroup.alpha = 1f;                       // the drift draws it; the group only gates the clicks
            var sb = MenuUi.Rect("Words block", root);
            sb.anchorMin = sb.anchorMax = new Vector2(0.115f, 1f); sb.pivot = new Vector2(0f, 1f); sb.anchoredPosition = Vector2.zero; sb.sizeDelta = new Vector2(900f, 1080f);
            var head = MenuUi.Text(sb, "Heading", Serif, TypeRole.Heading, IronGall, TextAlignmentOptions.TopLeft);
            head.text = "STORY  \u00B7  CHAPTER 1"; head.characterSpacing = 12f;
            MenuUi.At((RectTransform)head.transform, new Vector2(0, 1), new Vector2(0f, -150f), new Vector2(1000f, 56f));
            var rule = MenuUi.Raw(sb, "Rubric rule", Ink.Hairline(), Ink.A(Ink.Rubric, 0.7f));
            MenuUi.At((RectTransform)rule.transform, new Vector2(0, 1), new Vector2(4f, -216f), new Vector2(118f, 7f));
            var body = MenuUi.Text(sb, "Act I", Italic, TypeRole.Body, Walnut, TextAlignmentOptions.TopLeft);
            body.text = "The Desk wakes. Comma has gone down a hatch under the Presshouse, and something down there answers when you write.";
            body.textWrappingMode = TextWrappingModes.Normal; body.lineSpacing = 6f;
            MenuUi.At((RectTransform)body.transform, new Vector2(0, 1), new Vector2(4f, -240f), new Vector2(760f, 92f));
            storyWords = new WordList(sb, style, TypeRole.Body, 52f) { Rest = IronGall, Chosen = IronGall, Spacing = 12f };
            storyWords.Note = MenuUi.Text(sb, "Note", Italic, TypeRole.Body, Walnut, TextAlignmentOptions.TopLeft);
            chapterWord = storyWords.Add("Begin", "Down the hatch under the Presshouse, where the Listening Desk waits", BeginChapter);
            storyWords.Add("Back", "Return to the title page (Esc)", CloseStory);
            storyWords.Layout(4f, -380f);
            storyDrift.Add((RectTransform)storyWords.Note.transform, () => 0f);
            for (int i = 0; i < storyWords.Items.Count; i++) { int k = i; storyDrift.Add(storyWords.Items[i].Row, () => 1f + (storyWords.Sel == k ? 0.5f : 0f) + k * 0.01f); }
            storyDrift.Add((RectTransform)body.transform, () => 2.5f).Add((RectTransform)rule.transform, () => 3f).Add((RectTransform)head.transform, () => 4f);
            storyDrift.Snap(false);
        }

        WordList.Item chapterWord;

        /// <summary>STORY's first word: Chapter 1 from where the story stands, straight into the street at the hatch.</summary>
        void BeginChapter()
        {
            if (busy || !StoryService.ChapterAvailable) return;
            StoryService.BeginChapterOne();
            Choose(PlayMode.Wander, false, false, false);
        }

        void OpenStory()
        {
            if (busy || !StoryService.ChapterAvailable) return;
            if (chapterWord != null) { chapterWord.Text.text = StoryService.ChapterWord.ToUpperInvariant(); storyWords.Layout(4f, -380f); }
            page = Page.Story; storyWords.Sel = 0;
            titleDrift.Set(false); storyDrift.Set(true, 0.14f);
            MenuUi.Show(storyGroup, true);
        }

        void CloseStory()
        {
            if (page != Page.Story) return;
            page = Page.Title;
            storyDrift.Set(false); titleDrift.Set(true, 0.12f);
            MenuUi.Show(storyGroup, false);
            titleWords.Layout(4f, -300f);
        }

        void BuildFilm()
        {
            var root = MenuUi.Stretch(MenuUi.Rect("Film", canvasRt));
            filmGroup = MenuUi.Group(root);
            MenuUi.Stretch((RectTransform)MenuUi.Raw(root, "Black", Texture2D.whiteTexture, Color.black).transform);
            filmImage = MenuUi.Raw(root, "Picture", null, Color.white);
            var fr = MenuUi.Stretch((RectTransform)filmImage.transform);
            var f = fr.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = 16f / 9f;   // letterboxed, never cropped
            skipLine = MenuUi.Text(root, "Skip", Serif, TypeRole.Label, Ink.A(Ink.Vellum, 0f), TextAlignmentOptions.BottomRight);
            skipLine.text = "ESC  \u00B7  SKIP"; skipLine.characterSpacing = 18f;
            MenuUi.At((RectTransform)skipLine.transform, new Vector2(1, 0), new Vector2(-40f, 30f), new Vector2(400f, 30f));
        }

        // ---------------------------------------------------------------- flow

        void Freeze(bool on)
        {
            if (on == frozen) return;
            frozen = on;
            WorldTime.Hold(this, on);                                         // the clock's one writer (Viewfinder holds it too)
            if (on) PlayerInput2D.Lock(this); else PlayerInput2D.Unlock(this, TitleWindow.Entering ? 0f : 0.25f);
        }

        void ShowTitle(bool overWorld)
        {
            menuOverWorld = overWorld;
            if (overWorld && StreetMusic.Instance != null) StreetMusic.Instance.Hold(true);
            page = Page.Title;
            titleWords.Sel = TitleIndexOf("Wander");
            titleWords.Layout(4f, -300f);
            titleDrift.Set(true, 0.05f);
        }

        IEnumerator LoadStreet()
        {
            loadOp = SceneManager.LoadSceneAsync(StreetScene);
            if (loadOp == null) { Debug.LogError("[Ochrebound] the street scene is not in the build"); yield break; }
            loadOp.allowSceneActivation = false;
            while (loadOp.progress < 0.9f) { loadProgress = loadOp.progress / 0.9f; yield return null; }
            loadProgress = 1f; loaded = true;
        }

        void Choose(PlayMode mode, bool newStory, bool resume, bool teaser = false)
        {
            if (busy || (!StoryService.ChapterAvailable && (mode == PlayMode.Story || newStory || resume))) return;
            StartCoroutine(Enter(mode, newStory, resume, teaser));
        }

        IEnumerator Veil(float to, float seconds)
        {
            float from = veil.color.a;
            for (float k = 0f; k < 1f; k += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.01f, seconds))
            { veil.color = new Color(1, 1, 1, Mathf.Lerp(from, to, MenuUi.Ease(k))); yield return null; }
            veil.color = new Color(1, 1, 1, to);
        }

        IEnumerator Enter(PlayMode mode, bool newStory, bool resume, bool teaser = false)
        {
            busy = true;
            teaser |= mode == PlayMode.Story && newStory;                   // Act I's new story opens with the same film
            // Gemini's way in (28 Nov 2026): the words drift from the page, pigment bleeds into the drawing's lines, then the
            // golden breath, then the street (skipped under Reduced Motion: straight to the gold). With the teaser: the film
            // first, its score cut dead on the Door's burst; its white becomes the gold, and the street's music rises after it.
            titleDrift.Set(false);
            for (float k = 0f; k < 1f; k += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.45f) { if (blockGroup != null) blockGroup.alpha = 1f - MenuUi.Ease(k); yield return null; }
            if (blockGroup != null) blockGroup.alpha = 0f;
            bool filmed = teaser && !LaunchArgs.Web;
            if (filmed) { yield return Presenting(); yield return PlayFilm(); }
            if (!filmed && bleedImg != null && titleGroup.alpha > 0.5f && !SettingsService.Current.ReducedMotion)
            {
                bleedImg.enabled = true;
                for (float k = 0f; k < 1f; k += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 1.8f) { bleedMat.SetFloat("_T", MenuUi.Ease(k)); yield return null; }
                bleedMat.SetFloat("_T", 1f);
            }
            yield return Veil(1f, 0.9f);
            ClearFrozen();
            if (blockGroup != null) blockGroup.alpha = 1f;
            if (bleedImg != null) { bleedImg.enabled = false; bleedMat.SetFloat("_T", 0f); }
            page = Page.None;
            // the mode and the music are decided before the street starts
            if (newStory) Session.NewStory();
            Session.Set(mode);
            StreetMusic.FilmLead = filmed; StreetMusic.Known = true;
            if (loadOp != null)
            {   // desktop boot: the street has loaded behind the title; now it comes in under the gold
                while (!loaded) yield return null;
                loadOp.allowSceneActivation = true;
                while (!loadOp.isDone) yield return null;
                loadOp = null;
                yield return null; yield return null;
            }
            Freeze(false);
            if (StreetMusic.Instance != null) StreetMusic.Instance.Restart(filmed);   // the street's music enters after the film, cleanly
            if (mode == PlayMode.Story)
            {
                if (newStory && menuOverWorld && !float.IsNaN(Session.StartX)) Session.Place(Session.StartX);
                else if (resume && !float.IsNaN(Session.LastX)) Session.Place(Session.LastX);
            }
            PlaceForChapter();
            chronicle.Restart(mode == PlayMode.Story && newStory);
            // the camera settles on the children under the gold (a placement can move them far)
            for (float k = 0f; k < 0.6f; k += Mathf.Min(Time.unscaledDeltaTime, 0.05f)) yield return null;
            menuOverWorld = true;
            busy = false;
            yield return Veil(0f, 1.6f);
            if (mode == PlayMode.Story) chronicle.Opening(newStory);
        }

        IEnumerator PlayFilm()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "film", "opening.mp4");
#if UNITY_EDITOR
            // the editor plays the film's source: the player build copies this very file in (OchreboundBuild)
            if (!File.Exists(path)) path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../web_cinematic/opening_cinematic.mp4"));
#endif
            if (!File.Exists(path)) { Debug.LogWarning("[Ochrebound] the opening film is not in this build: " + path); yield break; }
            if (film == null)
            {
                film = gameObject.AddComponent<VideoPlayer>();
                film.playOnAwake = false; film.isLooping = false; film.skipOnDrop = true; film.waitForFirstFrame = true;
                // the teaser carries its own score (cut dead on the Door's burst): played through an AudioSource so the
                // game's volume applies; Soundtrack Off mutes it like any music
                filmAudio = gameObject.AddComponent<AudioSource>();
                filmAudio.playOnAwake = false; filmAudio.spatialBlend = 0f; filmAudio.loop = false;
                film.audioOutputMode = VideoAudioOutputMode.AudioSource;
                film.controlledAudioTrackCount = 1; film.EnableAudioTrack(0, true); film.SetTargetAudioSource(0, filmAudio);
                film.renderMode = VideoRenderMode.RenderTexture; film.timeReference = VideoTimeReference.Freerun;
                filmRt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32) { name = "Opening film" };
                film.targetTexture = filmRt; filmImage.texture = filmRt;
                film.loopPointReached += _ => filmDone = true;
                film.errorReceived += (_, m) => { Debug.LogWarning("[Ochrebound] the opening film could not play: " + m); filmDone = true; };
            }
            film.url = path; filmDone = false;
            filmAudio.volume = Audio.AudioBus.MusicSwitch * MusicLevel;
            PlayerInput2D.Lock(film);
            film.Prepare();
            for (float k = 0f; !film.isPrepared && !filmDone && k < 8f; k += Mathf.Min(Time.unscaledDeltaTime, 0.05f)) yield return null;
            page = Page.Film; filmGroup.alpha = 1f; MenuUi.Show(filmGroup, true);
            film.Play();
            for (int i = 0; i < 3 && !film.isPlaying && !filmDone; i++) yield return null;
            // the veil lifts off the film inside the loop, so the film can be skipped from the start (owner: "skippable
            // anytime"); only the first 0.4 s ignore a press (the Enter that chose WANDER must not also skip it)
            float shown = 0f, veilFrom = veil.color.a;
            while (!filmDone)
            {
                shown += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (veil.color.a > 0f) veil.color = new Color(1, 1, 1, shown >= 0.7f ? 0f : Mathf.Lerp(veilFrom, 0f, MenuUi.Ease(shown / 0.7f)));
                skipLine.color = Ink.A(Ink.Vellum, Mathf.Clamp01((shown - 1.2f) / 0.6f) * 0.6f);
                var k = Keyboard.current; var pad = Gamepad.current;
                var mouse = Mouse.current;
                bool skip = (k != null && (k.escapeKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame))
                            || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame))
                            || (mouse != null && mouse.leftButton.wasPressedThisFrame && skipLine.color.a > 0.05f
                                && RectTransformUtility.RectangleContainsScreenPoint(skipLine.rectTransform, mouse.position.ReadValue(), null));
                if (shown > 0.4f && skip) break;
                yield return null;
            }
            yield return Veil(1f, 0.9f);
            film.Stop();
            filmGroup.alpha = 0f; MenuUi.Show(filmGroup, false);
            page = Page.None;
            PlayerInput2D.Unlock(film, 0.3f);
        }

        RawImage frozenImg; Material sketchMat; RenderTexture frozenRt; float sketch;

        /// <summary>Esc in the street: the frame freezes and is drawn into the manuscript (Shaders/UI/SepiaSketch: its values
        /// to iron-gall and parchment, its edges inked; Gemini's spec), the pause page over it.
        /// The frozen frame is the street camera rendered once into a target this page owns (29 Nov 2026), never a screen
        /// capture: ScreenCapture.CaptureScreenshotAsTexture read the frame back to the CPU and up again (a hitch on Esc) through
        /// an engine read-back buffer the game cannot free (the Win64 log's "Unreleased evictable resource (6,553,600 B)"
        /// appeared with the pause page); and the place cards and notes no longer freeze into the sketch.</summary>
        IEnumerator PauseIn(Page dest = Page.Pause)
        {
            busy = true;
            yield return new WaitForEndOfFrame();
            FreezeFrame();
            if (frozenImg == null && style != null && style.SketchMaterial != null)
            {
                frozenImg = MenuUi.Raw(canvasRt, "Frozen frame", null, Color.white);
                MenuUi.Stretch((RectTransform)frozenImg.transform);
                frozenImg.transform.SetSiblingIndex(0);
                sketchMat = new Material(style.SketchMaterial) { name = "Sepia sketch (live)" };
                frozenImg.material = sketchMat;
            }
            if (frozenImg != null) { frozenImg.texture = frozenRt; frozenImg.enabled = frozenRt != null; sketch = 0f; }
            Freeze(true);
            if (StreetMusic.Instance != null) StreetMusic.Instance.Muffle(true);    // the same music, muffled under the sketch
            if (dest == Page.Ledger)
            {
                ledgerFrom = Page.None; page = Page.Ledger;
                ledger.Show(true);
            }
            else
            {
                page = Page.Pause;
                pauseWords.Layout(0f, -324f); pauseWords.Sel = 0;

                keptLine.color = Ink.A(Walnut, 0f); keptT = -99f;
                pauseDrift.Set(true, 0.08f);
            }
            busy = false;
        }

        void Resume()
        {
            page = Page.None;
            pauseDrift.Set(false);
            if (StreetMusic.Instance != null) StreetMusic.Instance.Muffle(false);
            Freeze(false);
            // Let the sepia sketch dissolve smoothly back into living color before releasing frozenRt (eliminates pop on Resume)
            if (frozenImg == null || !frozenImg.enabled || sketch <= 0.001f) ClearFrozen();
        }

        void OpenViewfinderFromPause()
        {
            page = Page.None;
            pauseDrift.Set(false);
            if (StreetMusic.Instance != null) StreetMusic.Instance.Muffle(false);
            Freeze(false);
            ClearFrozen();
            ViewfinderMode.Open();
        }

        /// <summary>Keep a Postcard (Pause, or P in the street): the view without any page over it, saved for the player.</summary>
        void KeepPostcard() => Postcard.KeepAsync(PostcardKept);

        void PostcardKept(string where)
        {
            keptT = t;
            keptLine.text = where != null ? "Postcard saved." : "This device could not save the postcard.";
        }

        void ClearFrozen()
        {
            if (frozenImg != null) { frozenImg.enabled = false; frozenImg.texture = null; }
            if (frozenRt != null) { frozenRt.Release(); Destroy(frozenRt); frozenRt = null; }
        }

        /// <summary>The street camera's view this frame, rendered into frozenRt (made at the screen's size; a resize while
        /// paused keeps the old frame stretched to fit, as the screenshot did).</summary>
        void FreezeFrame()
        {
            var cam = Camera.main;
            if (cam == null) { Debug.LogWarning("[Ochrebound] pause: no street camera to freeze; the pause page shows over the live view"); return; }
            int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
            if (frozenRt != null && (frozenRt.width != w || frozenRt.height != h)) { frozenRt.Release(); Destroy(frozenRt); frozenRt = null; }
            if (frozenRt == null) { frozenRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Frozen frame" }; frozenRt.Create(); }
            var prev = cam.targetTexture;
            try { cam.targetTexture = frozenRt; cam.Render(); }
            catch (System.Exception e) { Ochrebound.Core.Diag.Fallback("freezing the street for the pause page", e); }
            finally { cam.targetTexture = prev; }
        }

        void SwitchMode(PlayMode m)
        {
            Session.Set(m);
            chronicle.Restart(false);
            Resume();
            if (m == PlayMode.Story) chronicle.Opening(false);
        }

        void ToTitle()
        {
            pauseDrift.Set(false);
            if (StreetMusic.Instance != null) StreetMusic.Instance.Muffle(false);
            if (LaunchArgs.Web)
            {   // the page's own title over the paused street; it answers with PageMode
                page = Page.PageMenu;
                if (StreetMusic.Instance != null) StreetMusic.Instance.Hold(true);     // the page plays the title's theme
#if UNITY_WEBGL && !UNITY_EDITOR
                try { OchreShowMenu(); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page main menu", e); page = Page.Pause; }
#endif
                return;
            }
            ShowTitle(true);
        }

        void OpenOptions(Page from)
        {
            optionsFrom = from; page = Page.Options;
            if (from == Page.Title) titleDrift.Set(false); else pauseDrift.Set(false);
            options.Show(true);
        }

        void CloseOptions()
        {
            options.Show(false);
            page = optionsFrom;
            if (page == Page.Title) { titleWords.Layout(4f, -300f); titleDrift.Set(true, 0.1f); }
            else pauseDrift.Set(true, 0.28f);
        }

        void OpenLedger(Page from)
        {
            ledgerFrom = from; page = Page.Ledger;
            if (from == Page.Pause) pauseDrift.Set(false);
            ledger.Show(true);
        }

        void CloseLedger()
        {
            ledger.Show(false);
            if (ledgerFrom == Page.Pause)
            {
                page = Page.Pause;

                pauseDrift.Set(true, 0.28f);
            }
            else Resume();
        }

        /// <summary>SOUNDTRACK: the Sound Folio over the title (or over the web page's held street). The title's theme, or the
        /// street's, is kept where it is and goes on from there.</summary>
        void OpenFolio(Page from)
        {
            if (busy || page == Page.Folio) return;
            folioFrom = from; page = Page.Folio;
            if (from == Page.Title) titleDrift.Set(false);
            folio.Show(true);
        }

        void CloseFolio()
        {
            if (page != Page.Folio) return;
            folio.Show(false);
            page = folioFrom;
            if (page == Page.Title) { titleWords.Layout(4f, -300f); titleDrift.Set(true, 0.1f); return; }
            // the web page's own title comes back over the held street
            if (StreetMusic.Instance != null) StreetMusic.Instance.Hold(true);
#if UNITY_WEBGL && !UNITY_EDITOR
            try { OchreShowMenu(); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page main menu", e); }
#endif
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Web: the engine started behind the page's film (4 Dec 2026): the street waits frozen under it, its input
        /// locked and its music held, as under the page's title, until PageMode sends it on. Never on a street in play.</summary>
        public void PageHold(string _)
        {
            if (page != Page.None && page != Page.PageMenu) return;
            TitleWindow.Open();
            page = Page.PageMenu;
            Freeze(true);
            if (StreetMusic.Instance != null) StreetMusic.Instance.Hold(true);
            Debug.Log("[Ochrebound] page: the street waits under the film until the page sends it on");
        }

        /// <summary>Web (11 Dec 2026): the browser took Esc to leave full screen, so the game never heard it. The page sends
        /// this instead, and the street pauses as the Esc meant it to; any page already up (the pause, the Options, the
        /// Viewfinder, a folio, the Desk) is left as it is, and the next Esc reaches it now the window is no longer full.</summary>
        public void PagePause(string _)
        {
            if (page != Page.None || busy || StoryOverlay.Holding || StoryOverlay.Open || ViewfinderMode.Active) return;
            if (SceneManager.GetActiveScene().name != StreetScene || PlayerInput2D.Blocked) return;
            StartCoroutine(PauseIn());
            Debug.Log("[Ochrebound] page: the window left full screen in play, the street pauses");
        }

        bool ReleaseStreet()
        {
            page = Page.None;
            Freeze(false);
            World.MenuCameraRig.Wanted = World.MenuView.Wander;      // a turned camera finishes its way home over the first steps
            bool scoreStarted = TitleWindow.ScoreStarted;
            TitleWindow.Close();
            ClearFrozen();
            return scoreStarted;
        }

        /// <summary>Web: the page's title chose (story-new, story, continue, wander). The street resumes in that mode.</summary>
        public void PageMode(string m)
        {
            m = (m ?? "").Trim().ToLowerInvariant();
            if (m == "soundtrack")
            {
                TitleWindow.Close();   // the page's SOUNDTRACK: the street stays held behind the folio, as it is behind the page's title
                Freeze(true); ClearFrozen();
                if (StreetMusic.Instance != null) StreetMusic.Instance.Hold(true);
                page = Page.PageMenu; OpenFolio(Page.PageMenu);
#if UNITY_WEBGL && !UNITY_EDITOR
                // The page already owns this dissolve. A second fade inside
                // the game would expose the street between the two pages.
                // With the camera already up in the sky there is no gap to hide: the folio comes in over the painted world.
                if (page == Page.Folio && !World.MenuCameraRig.Turned) folio.Group.alpha = 1f;
#endif
                Debug.Log("[Ochrebound] page mode: soundtrack -> the Sound Folio");
                return;
            }
            if (page == Page.Folio) folio.Show(false);
            bool returning = page == Page.PageMenu || page == Page.Folio;
            bool scoreStarted = ReleaseStreet();
            // Cached pages can still request a restart, checkpoint or chapter.
            // Resolve the request before touching the chronicle or moving the children.
            if (!StoryService.ChapterAvailable) m = "wander";
            bool newStory = m == "story-new";
            if (newStory) Session.NewStory();
            if (m == "chapter-1") { StoryService.BeginChapterOne(); m = "wander"; }
            var mode = m.StartsWith("story", StringComparison.Ordinal) || m == "continue" ? PlayMode.Story : PlayMode.Wander;
            if (returning && newStory && !float.IsNaN(Session.StartX)) Session.Place(Session.StartX);
            else if (m == "continue" && !float.IsNaN(Session.LastX)) Session.Place(Session.LastX);
            Session.Set(mode);
            PlaceForChapter();
            // the page played the film (and its lo-fi) for a story; WANDER / CONTINUE go straight to the street theme
            if (!scoreStarted || m != "wander")
            {
                if (StreetMusic.Instance != null) StreetMusic.Instance.Restart(m == "story-new" || m == "story");
                else { StreetMusic.FilmLead = m == "story-new" || m == "story"; StreetMusic.Known = true; }
            }
            chronicle.Restart(newStory);
            if (mode == PlayMode.Story) chronicle.Opening(newStory, 2.2f);
            Debug.Log($"[Ochrebound] page mode: {m} -> {mode}");
        }

        /// <summary>Chapter 1 chosen (STORY, or the page's "chapter-1"): the children stand just short of the hatch under the
        /// gold, so the street opens on them there and the Desk opens a breath later (StreetInspections.Story.cs).</summary>
        static void PlaceForChapter()
        {
            if (!StoryService.OpenDeskOnArrival) return;
            float x = StreetInspections.HatchX;
            if (!float.IsNaN(x)) Session.Place(x - 0.8f);
        }

        /// <summary>Web: what the page asks for Chapter 1's word on its Story leaf (Begin, Continue, Return to the Desk).</summary>
        public string ChapterWordForPage => StoryService.ChapterWord;

        /// <summary>Web: what the page knows about a saved story (CONTINUE STORY), asked when its title opens.</summary>
        public bool HasSavedStory => StoryService.ChapterAvailable && Session.HasStory && Session.BeatsSeen > 0;

        // ---------------------------------------------------------------- per frame

        void Update()
        {
            if (TitleWindow.Active)
            {
                TitleWindow.Tick();
                if (page == Page.PageMenu && TitleWindow.State == Ochrebound.Core.Ui.TitleState.Wander)
                {
                    // The web street already selected Wander at Start. Finish that same
                    // street here, without marshaling a mode name or saving it a second time.
                    if (Session.Mode == PlayMode.Wander && !StoryService.OpenDeskOnArrival && TitleWindow.ScoreStarted)
                    {
                        ReleaseStreet();
                        chronicle.Restart(false);
                    }
                    else PageMode("wander");
                    return;
                }
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            t += dt;
            var k = Keyboard.current;
            UiInput.TrackPointer();
            int nav = 0, change = 0, leaf = 0; bool confirm = false, back = false, postcard = false;
            int holdV = 0, holdH = 0;                                         // the directions held this frame
            int tapV = 0, tapH = 0;                                           // and pressed this frame (a tap can be down and up in one frame)
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) tapV = -1;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) tapV = 1;
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) tapH = -1;
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) tapH = 1;
                if (k.upArrowKey.isPressed || k.wKey.isPressed) holdV -= 1;
                if (k.downArrowKey.isPressed || k.sKey.isPressed) holdV += 1;
                if (k.leftArrowKey.isPressed || k.aKey.isPressed) holdH -= 1;
                if (k.rightArrowKey.isPressed || k.dKey.isPressed) holdH += 1;
                confirm = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
                back = k.escapeKey.wasPressedThisFrame;
                if (k.tabKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame) leaf = 1;
                if (k.qKey.wasPressedThisFrame) leaf = -1;
                postcard = k.pKey.wasPressedThisFrame;
            }
            var pad = Gamepad.current;                                        // the same pages with a controller
            if (pad != null)
            {
                Vector2 st = pad.leftStick.ReadValue();
                bool stickUp = st.y > 0.6f, stickDown = st.y < -0.6f, stickLeft = st.x < -0.6f, stickRight = st.x > 0.6f;
                if (tapV == 0) tapV = pad.dpad.up.wasPressedThisFrame ? -1 : pad.dpad.down.wasPressedThisFrame ? 1 : 0;
                if (tapH == 0) tapH = pad.dpad.left.wasPressedThisFrame ? -1 : pad.dpad.right.wasPressedThisFrame ? 1 : 0;
                if (holdV == 0) holdV = pad.dpad.up.isPressed || stickUp ? -1 : pad.dpad.down.isPressed || stickDown ? 1 : 0;
                if (holdH == 0) holdH = pad.dpad.left.isPressed || stickLeft ? -1 : pad.dpad.right.isPressed || stickRight ? 1 : 0;
                padStick = stickUp || stickDown || stickLeft || stickRight;
                confirm |= pad.buttonSouth.wasPressedThisFrame;
                back |= pad.buttonEast.wasPressedThisFrame || (page != Page.None && pad.startButton.wasPressedThisFrame);
                if (pad.rightShoulder.wasPressedThisFrame) leaf = 1;
                if (pad.leftShoulder.wasPressedThisFrame) leaf = -1;
                postcard |= pad.buttonNorth.wasPressedThisFrame;
                if (page == Page.None && pad.startButton.wasPressedThisFrame && !busy && !StoryOverlay.Holding && !ViewfinderMode.Active
                    && SceneManager.GetActiveScene().name == StreetScene && UiInput.TakeBack()) StartCoroutine(PauseIn());
            }
            // a held direction steps on the press, then repeats; in the street (no page) nothing is read from them here
            int stepV = page == Page.None ? 0 : repV.Tick(holdV, dt), stepH = page == Page.None ? 0 : repH.Tick(holdH, dt);
            bool beganV = holdV != 0 && holdV != lastHoldV, beganH = holdH != 0 && holdH != lastHoldH;
            lastHoldV = holdV; lastHoldH = holdH;
            // the presses since last frame, as their events arrived; if none were counted (no listener yet) the frame's own
            // "pressed this frame" stands in for one
            int pv = pressesV, ph = pressesH; pressesV = pressesH = 0;
            if (pv == 0) pv = tapV;
            if (ph == 0) ph = tapH;
            // a press always steps once, held or not by the time the frame reads it (a quick tap, a slow frame, a macro key):
            // the hold only adds the repeats (12 Dec 2026, live: four quick taps on the pause page moved nothing); several
            // presses inside one slow frame step once each, a frame apart (13 Dec 2026)
            if (page == Page.None) { repV.Reset(); repH.Reset(); tapsV.Clear(); tapsH.Clear(); }
            else { nav = tapsV.Step(pv, stepV, beganV); change = tapsH.Step(ph, stepH, beganH); }
            if (nav != 0 || change != 0 || leaf != 0 || confirm) UiInput.Keyed();   // a resting pointer no longer takes the focus
            // one Back per key-down: a page that already closed on it this frame (the Viewfinder, a folio, the Desk) keeps it
            if (back && UiInput.BackTaken) back = false;
            if (!busy)
            {
                bool vfKey = GameControls.Viewfinder != null && GameControls.Viewfinder.WasPressedThisFrame();
                bool ledgerKey = GameControls.Ledger != null && GameControls.Ledger.WasPressedThisFrame();
                bool cardKey = (GameControls.Postcard != null && GameControls.Postcard.WasPressedThisFrame());
                switch (page)
                {
                    case Page.Title:
                        if (nav != 0) titleWords.Move(nav);
                        if (confirm) titleWords.Confirm();
                        break;
                    case Page.Story:
                        if (nav != 0) storyWords.Move(nav);
                        if (confirm) storyWords.Confirm();
                        else if ((back || (k != null && k.bKey.wasPressedThisFrame)) && UiInput.TakeBack()) CloseStory();
                        break;
                    case Page.Pause:
                        if (nav != 0) pauseWords.Move(nav);
                        if (confirm) pauseWords.Confirm();
                        else if (back && UiInput.TakeBack()) Resume();
                        else if (cardKey || postcard) KeepPostcard();
                        else if (vfKey) OpenViewfinderFromPause();
                        else if (ledgerKey) OpenLedger(Page.Pause);
                        break;
                    case Page.Options:
                        if (options.Listening) options.TickListen();
                        else
                        {
                            if (back && !UiInput.TakeBack()) back = false;
                            if (nav != 0 || change != 0 || confirm || back || leaf != 0) options.Keys(nav, change, confirm, back, leaf);
                        }
                        break;
                    case Page.Ledger:
                        // a key that turns a leaf (Tab, E, Q) turns it, even when it is also the Field Ledger's own key (Tab
                        // became the ledger's second key with the customizable controls, and then shut the book under the
                        // reader instead of turning to Living Notes: 5 Dec 2026, LiveStreetTests); L and Esc still close it
                        bool closeKey = (back && UiInput.TakeBack()) || (ledgerKey && leaf == 0);
                        if (change != 0 || leaf != 0 || confirm || closeKey) ledger.Keys(change, leaf, confirm, closeKey);
                        break;
                    case Page.Folio: break;                                              // the Sound Folio reads its own keys (SoundFolio.Keys)
                    case Page.None:
                        if (ViewfinderMode.Active) break;                                 // Viewfinder owns Esc / P / V while framing
                        if (StoryOverlay.Holding) break;                                  // the Desk or a folio owns Esc, and the key that shut it
                        if (back && SceneManager.GetActiveScene().name == StreetScene && UiInput.TakeBack()) StartCoroutine(PauseIn());
                        else if (vfKey && SceneManager.GetActiveScene().name == StreetScene && !PlayerInput2D.Blocked) ViewfinderMode.Open();
                        else if (ledgerKey && SceneManager.GetActiveScene().name == StreetScene && !PlayerInput2D.Blocked) StartCoroutine(PauseIn(Page.Ledger));
                        else if (cardKey && SceneManager.GetActiveScene().name == StreetScene && !PlayerInput2D.Blocked) Postcard.KeepQuietly();
                        break;
                }
            }
            // fades
            bool titleOn = page == Page.Title || page == Page.Story || (page == Page.Folio && folioFrom == Page.Title && folio.Alpha < 0.999f) || (page == Page.Options && optionsFrom == Page.Title) || (busy && titleGroup.alpha > 0f && veil.color.a < 0.99f);
            titleGroup.alpha = Mathf.MoveTowards(titleGroup.alpha, titleOn ? 1f : 0f, dt * (titleOn ? 2.5f : 6f));
            if (busy && veil.color.a >= 0.99f) titleGroup.alpha = 0f;
            MenuUi.Show(titleGroup, (page == Page.Title || page == Page.Story) && !busy);
            titleDrift.Tick(dt); storyDrift.Tick(dt); pauseDrift.Tick(dt);
            if (keptT > -90f) keptLine.color = Ink.A(Walnut, 0.85f * Mathf.Clamp01(1f - (t - keptT - 3.5f) / 0.8f) * Mathf.Clamp01((t - keptT) / 0.25f));
            bool pauseOn = page == Page.Pause || (page == Page.Options && optionsFrom == Page.Pause) || (page == Page.Ledger && ledgerFrom == Page.Pause);
            bool sketchOn = pauseOn || page == Page.Ledger;
            pauseGroup.alpha = Mathf.MoveTowards(pauseGroup.alpha, pauseOn ? 1f : 0f, dt * 6f);
            MenuUi.Show(pauseGroup, page == Page.Pause);
            // A fast return and a second choice can outrun the departing sheet's fade.
            if (page == Page.Ledger) options.Group.alpha = 0;
            if (page == Page.Options) ledger.Group.alpha = 0;
            options.Tick(dt, page == Page.Options ? 1f : 0f);
            ledger.Tick(dt, page == Page.Ledger ? 1f : 0f);
            folio.Tick(dt, page == Page.Folio ? 1f : 0f); if (folio.Alpha >= 1f) World.MenuCameraRig.Cover();      // its first sheet is solid: nothing of the street shows through
            if (menuMusic != null)
            {   // the title's theme: rises with the title, falls as the colour bleeds in (or the game resumes)
                bool want = (page == Page.Title || page == Page.Story || (page == Page.Options && optionsFrom == Page.Title)) && !busy
                            && (SettingsService.Current.MusicEnabled || Audio.AudioBus.MusicSwitch > 0f);
                if (want && menuHeld) { menuHeld = false; menuMusic.UnPause(); }      // back from the Sound Folio, where it left off
                if (want && !menuMusic.isPlaying) { menuMusic.time = 0f; menuMusic.Play(); }
                // falls away quickly before the teaser (its own score must not meet the title's theme)
                float fall = page == Page.Film || busy ? 0.35f : page == Page.Folio ? 0.6f : 1.4f;
                float allowed = Audio.AudioBus.MusicSwitch;
                float target = want ? MusicLevel * allowed : 0f;
                float ramp = !SettingsService.Current.MusicEnabled || allowed < 1f ? 0.25f : want ? 1.5f : fall;
                menuMusic.volume = Mathf.MoveTowards(menuMusic.volume, target, dt * MusicLevel / ramp);
                if (!want && menuMusic.volume <= 0f && menuMusic.isPlaying) { if (page == Page.Folio) { menuMusic.Pause(); menuHeld = true; } else menuMusic.Stop(); }
                if (!want && page != Page.Folio) menuHeld = false;
            }
            if (titleGroup.alpha > 0f) { titleWords.Tick(dt); if (page == Page.Story || storyWords.Items[0].Lit > 0f) storyWords.Tick(dt); TickPainting(dt); TickLoading(dt); }
            TickVeilWait(dt);
            if (pauseGroup.alpha > 0f) pauseWords.Tick(dt);
            if (frozenImg != null && frozenImg.enabled)
            {
                sketch = Mathf.MoveTowards(sketch, sketchOn ? 1f : 0f, dt / (sketchOn ? 0.55f : 0.22f));
                sketchMat.SetFloat("_Amount", MenuUi.Ease(sketch) * (SettingsService.Current.ReducedMotion ? 0.85f : 1f));
                if (!sketchOn && sketch <= 0.001f) ClearFrozen();
            }
        }

        /// <summary>The gold's wait: shown only while the street is still loading under an opaque gold.</summary>
        void TickVeilWait(float dt)
        {
            bool want = busy && veil.color.a >= 0.99f && loadOp != null && !loaded;
            veilWait.alpha = Mathf.MoveTowards(veilWait.alpha, want ? 1f : 0f, dt / 0.4f);
            if (veilWait.alpha <= 0f) { waitT = 0f; return; }
            waitT += dt;
            ((RectTransform)veilBar.transform).sizeDelta = new Vector2(220f * loadProgress, 2f);
            if (veilRunner != null) veilRunner.Tick(dt, 0.92f, new Vector2(-110f + 220f * loadProgress, VeilLineY));
            int li = (int)(waitT / 2.6f) % LoadLines.Length; float lp = waitT % 2.6f;
            veilLine.text = LoadLines[li];
            veilLine.color = new Color32(80, 48, 14, (byte)(184f * Mathf.Clamp01(lp / 0.25f) * Mathf.Clamp01((2.6f - lp) / 0.25f)));
            if (veilSwift != null)
            {   // one glide every 19 s, whisper-faint; still under Reduced Motion and Eco (then it simply is not shown)
                bool still = LoaderRunner.Still;
                float g = (waitT - 1.5f) / 19f; g -= Mathf.Floor(g);
                float w = canvasRt.rect.width;
                veilSwiftRt.anchoredPosition = new Vector2(-40f + g * (w + 80f), -18f * Mathf.Sin(g * Mathf.PI));
                float fa = Mathf.Clamp01(g / 0.06f) * Mathf.Clamp01((1f - g) / 0.12f) * 0.34f;
                veilSwift.color = Ink.A(Walnut, still || waitT < 1.5f ? 0f : fa);
                veilSwift.sprite = style.Birds[(int)(waitT / 0.64f * style.Birds.Length) % style.Birds.Length];
            }
        }

        void TickLoading(float dt)
        {
            bool show = loadOp != null && !loaded;
            float a = loadA = Mathf.MoveTowards(loadA, show ? 0.85f : 0f, dt * 1.5f);   // its own state: the line's colour also carries its fade
            loadRule.color = Ink.A(Ink.Rubric, a * 0.8f);
            // the three manuscript lines, one at a time (2.6 s each, 0.25 s fades): the page's #glines
            int li = (int)(t / 2.6f) % LoadLines.Length; float lp = t % 2.6f;
            float la = Mathf.Clamp01(lp / 0.25f) * Mathf.Clamp01((2.6f - lp) / 0.25f);
            loadLine.text = LoadLines[li];
            loadLine.color = Ink.A(Ink.Brown, a * la);
            ((RectTransform)loadRule.transform).sizeDelta = new Vector2(220f * loadProgress, 7f);
            if (ruleRunner != null) ruleRunner.Tick(dt, a / 0.85f, new Vector2(4f + 220f * loadProgress, 52f + 1.5f));
        }

        void TickPainting(float dt)
        {
            if (plate == null) return;
            bool still = SettingsService.Current.ReducedMotion;
            // a hand holding a camera over the sketch: the slightest breath of scale, drift and roll (Gemini: "Handmade Breathe")
            float s = still ? 1.012f : 1.014f + 0.004f * Mathf.Sin(t * Mathf.PI * 2f / 83f);
            plate.localScale = new Vector3(s, s, 1f);
            plate.anchoredPosition = still ? Vector2.zero : new Vector2(5f * Mathf.Sin(t * Mathf.PI * 2f / 97f), 3f * Mathf.Sin(t * Mathf.PI * 2f / 71f));
            plate.localRotation = still ? Quaternion.identity : Quaternion.Euler(0f, 0f, 0.08f * Mathf.Sin(t * Mathf.PI * 2f / 113f));
            if (shadowPass != null && shadowPassImg != null)
            {   // every ~70 s a soft shade crosses the drawing from left to right over ~30 s, then light again
                float cyc = Mathf.Repeat(t + 20f, 70f) / 30f;
                float a = still || cyc > 1f ? 0f : Mathf.Sin(cyc * Mathf.PI) * 0.07f;
                shadowPass.anchorMin = shadowPass.anchorMax = new Vector2(Mathf.Lerp(0.35f, 1.15f, Mathf.Clamp01(cyc)), 0.55f);
                shadowPassImg.color = Ink.A(IronGall, a);
            }
            if (fibres != null && fibreImgs != null && canvasRt != null)
            {
                var size = canvasRt.rect.size;
                for (int i = 0; i < fibres.Length; i++)
                {   // fibres drifting very slowly on a warm breeze through the window light, fading in and out
                    float ph = fibreSeed[i], u = Mathf.Repeat(t * (0.006f + 0.002f * (i % 4)) + ph, 1f);
                    float x = Mathf.Lerp(0.2f, 1.05f, u) * size.x, y = (0.25f + 0.55f * Mathf.Repeat(ph * 1.7f, 1f)) * size.y + 22f * Mathf.Sin(t * 0.21f + ph * 6f);
                    fibres[i].anchoredPosition = new Vector2(x, y);
                    float a = still ? 0f : 0.22f * Mathf.Sin(u * Mathf.PI) * (0.6f + 0.4f * Mathf.Sin(t * 0.7f + ph * 9f));
                    fibreImgs[i].color = Ink.A(Walnut, Mathf.Max(0f, a));
                }
            }
            if (birds == null || style == null || style.Birds == null || style.Birds.Length == 0 || still) return;
            if (t > birdNext)
            {   // two birds cross the open sky together, a little apart, then nothing for a while
                birdNext = t + UnityEngine.Random.Range(28f, 46f);
                float y = UnityEngine.Random.Range(0.74f, 0.88f); bool ltr = UnityEngine.Random.value < 0.6f;
                for (int i = 0; i < birds.Length; i++)
                {
                    birdT0[i] = t + i * 0.7f;
                    birdFrom[i] = new Vector2(ltr ? 0.42f : 1.03f, y + 0.015f * i);
                    birdTo[i] = new Vector2(ltr ? 1.03f : 0.42f, y + 0.05f + 0.01f * i);
                    birds[i].localScale = new Vector3(ltr ? 1f : -1f, 1f, 1f);
                }
            }
            for (int i = 0; i < birds.Length; i++)
            {
                float u = (t - birdT0[i]) / 22f;
                if (u < 0f || u > 1f) { birdImgs[i].color = Ink.A(Walnut, 0f); continue; }
                var p = Vector2.Lerp(birdFrom[i], birdTo[i], u); p.y += 0.008f * Mathf.Sin(u * 9f + i);
                birds[i].anchorMin = birds[i].anchorMax = p;
                birdImgs[i].sprite = style.Birds[(int)((t - birdT0[i]) * 9f) % style.Birds.Length];
                birdImgs[i].color = Ink.A(Walnut, 0.5f * Mathf.Min(Mathf.Clamp01(u / 0.08f), Mathf.Clamp01((1f - u) / 0.08f)));
            }
        }
    }
}
