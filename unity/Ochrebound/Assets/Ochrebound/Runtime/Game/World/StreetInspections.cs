using System.Collections.Generic;
using Ochrebound.Core.Movement;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Quiet street inspections (1 Dec 2026; docs/STORY.md + OCHREBOUND_Master_Narrative.txt): four canon landmarks along
    /// the sunlit quarter where pressing E (gamepad West) reveals a short parchment margin slip and a living world response:
    ///   1. The Presshouse stack beside Comma (x 4.46 m) — nudges Comma awake if resting;
    ///   2. The Door of the Kiln (x 13.70 m) — pulses the Door's warm light and stirs its Chalk-Moths;
    ///   3. Mirek's bookstall (x 49.55 m) — reads a margin entry from the Unfinished Atlas;
    ///   4. The Walled-Up Arch (x 59.95 m) — wakes the canon three-beat acoustic harmonic resonance behind the sealed
    ///      brickwork (three concentric parchment-ochre wash rings on a three-beat cadence, warm mortar seam breath,
    ///      mortar dust sifting from the keystone, Chalk-Moths swirling, and the Field Ledger's "The Listening Stone" seal).
    /// Zero HUD clutter while walking: an inked Cormorant E breathes softly on the stone only while Ishia stands grounded
    /// beside a landmark (matching HomeArch and DepthClimbPath's inked W). Scaled time (LiveClock): Esc freezes every ring
    /// and fade where it is. Zero audio changes; allocation-free per frame.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed partial class StreetInspections : MonoBehaviour
    {
        public static StreetInspections Instance { get; private set; }

        public sealed class Site
        {
            public string Id, Title, Note;
            /// <summary>What the same place says at night (Night of the Basin, round 3); empty: the day's note.</summary>
            public string NightNote;
            /// <summary>Kai's aside when he is beside her (8 Dec 2026; docs/STORY.md: "Kai's deadpan"), by day and at night;
            /// empty: he says nothing then.</summary>
            public string KaiNote, KaiNight;
            public float X, Reach;
            public Vector2 CuePos;
            public TextMeshPro Cue;
            public SpriteRenderer CueHalo;
            public float CueAlpha;
            public int Inspected;
            /// <summary>A smooth page (9 Dec 2026, StreetInspections.SmoothPages.cs): a Copyhouse copy of <see cref="Source"/>'s
            /// line with one phrase wrong, checkable only once the true line has been read.</summary>
            public bool Smooth, Checked;
            /// <summary>The page with no original (Chapter 5 in miniature): smooth, never checkable, the siblings disagree.</summary>
            public bool Orphan;
            public string Source, Wrong, Right, Unread, KaiChecked;
            public float CheckedAt = -1f;
            /// <summary>Not there now (10 Dec 2026, StreetInspections.Story.cs): the hatch before Comma finds it, a folio before
            /// the chapter is done, at the wrong hour, or once it has been picked up. A hidden site is never the nearest.</summary>
            public bool Hidden;
            /// <summary>The Last Hour place whose folio lies here (null for every other site).</summary>
            public string Folio;
        }

        public readonly List<Site> Sites = new List<Site>();

        /// <summary>QA: id of the margin slip currently shown (null when closed), and how many times the Walled-Up Arch has resonated.</summary>
        public static string Showing => Instance != null && Instance.slipOn && Instance.shownSite != null ? Instance.shownSite.Id : null;
        public static int ArchResonances => Instance != null ? Instance.archResonances : 0;
        public static bool ArchResonating => Instance != null && Instance.archResStart >= 0f && LiveClock.Time - Instance.archResStart < ArchResDuration;
        /// <summary>Coordinated warm pulse boost on "The Door's warmth" (read by SceneLighting so the two never overwrite each other).</summary>
        public static float DoorPulseBoost { get; private set; }

        readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>(6);

        Canvas slipCanvas;
        CanvasGroup slipGroup;
        RectTransform slipRt;
        TextMeshProUGUI slipTitle, slipBody, slipHint, slipAside;
        RawImage slipSeal;
        TMP_FontAsset slipUpright, slipItalic;
        /// <summary>QA: how many slips have carried an aside from Kai.</summary>
        public static int KaiAsides { get; private set; }
        Site shownSite;
        bool slipOn;
        float slipShownAt = -99f, slipOpenX;
        const float SlipHold = 6.8f, SlipWalkAway = 3.6f;

        // Walled-Up Arch three-beat harmonic resonance (0.0 s, 0.55 s, 1.10 s — Tariq & Nadia's acoustic checksum)
        readonly SpriteRenderer[] archRings = new SpriteRenderer[3];
        SpriteRenderer archGlow;
        float archResStart = -999f;
        int archResonances;
        int archSiftsFired;
        const float ArchResDuration = 4.2f;
        static readonly float[] BeatOffsets = { 0f, 0.55f, 1.10f };
        static readonly Vector2 ArchCentre = new Vector2(59.95f, 3.35f);
        static readonly Vector2 ArchKeystone = new Vector2(59.95f, 4.72f);

        // Door warm light breath on inspection
        Light2D doorLight;
        float doorBaseIntensity = -1f, doorPulseStart = -999f;
        const float DoorPulseDuration = 2.4f;

        PlatformerController ishia, kai;
        GroundFX groundFx;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; DoorPulseBoost = 0f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            var go = new GameObject("Street inspections");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<StreetInspections>();
        }

        void Awake()
        {
            Instance = this;
            var style = MenuStyle.Load();
            BuildSites(style);
            BuildSmoothPages();
            BuildStory();
            BuildSlip(style);
            BuildArchResonance();
            SettingsService.Changed += OnSettingsDomains;
            ApplyScale();
            RefreshKeyGlyphs();
        }

        void Start()
        {
            foreach (var pc in FindObjectsByType<PlatformerController>(FindObjectsSortMode.None))
            {
                if (pc.GetComponent<Companion>() == null) ishia = pc;
                else kai = pc;
            }
            groundFx = FindAnyObjectByType<GroundFX>();
            var dw = GameObject.Find("The Door's warmth");
            if (dw != null)
            {
                doorLight = dw.GetComponent<Light2D>();
                if (doorLight != null) doorBaseIntensity = doorLight.intensity;
            }
            // align the Presshouse landmark to Comma's exact measured middle (the press's own Comma, not the night's)
            var cat = CommaCat.Day;
            if (cat != null && Sites.Count > 0)
            {
                Sites[0].X = cat.CentreX;
                Sites[0].CuePos = new Vector2(cat.CentreX, 4.35f);
                if (Sites[0].Cue != null) Sites[0].Cue.transform.position = new Vector3(Sites[0].CuePos.x, Sites[0].CuePos.y, 0f);
                if (Sites[0].CueHalo != null) Sites[0].CueHalo.transform.position = new Vector3(Sites[0].CuePos.x, Sites[0].CuePos.y, 0f);
            }
            PlaceSheets();
            RestoreStory();
        }

        void OnDestroy()
        {
            SettingsService.Changed -= OnSettingsDomains;
            ForgetStory();
            DoorPulseBoost = 0f;
            if (doorLight != null && doorBaseIntensity >= 0f && SceneLighting.Instance == null) doorLight.intensity = doorBaseIntensity;
            for (int i = 0; i < ownedAssets.Count; i++) if (ownedAssets[i] != null) Destroy(ownedAssets[i]);
            ownedAssets.Clear();
            if (Instance == this) Instance = null;
        }

        MenuStyle siteStyle;
        Sprite siteHalo;

        void BuildSites(MenuStyle style)
        {
            siteStyle = style;
            siteHalo = SoftGlowSprite(64);
            void Add(string id, string title, string note, float x, float reach, Vector2 cuePos, string night = null, string kaiDay = null, string kaiNight = null)
                => AddSite(id, title, note, x, reach, cuePos, night, kaiDay, kaiNight);

            Add("press", "THE PRESSHOUSE",
                "Fresh sheets warming beside the platen. Comma sleeps on whichever page matters most.",
                4.46f, 1.15f, new Vector2(4.46f, 4.35f),
                "The platen is cold and tomorrow\u2019s sheets are stacked to dry. Comma has claimed the warmest one, as always.",
                "She isn\u2019t asleep. She\u2019s proofreading.",
                "Still proofreading.");
            Add("door", "THE DOOR OF THE KILN",
                "Cut into the lintel and worn smooth by palms: To the world, for the world.",
                13.70f, 1.15f, new Vector2(13.70f, 4.78f),
                "Too dark to read the lintel now, but a hand finds the words easily: To the world, for the world.",
                "Everyone touches it on the way past. Nobody can tell you why.",
                "Everyone touches it. Even now. Even us.");
            // the working stretch between the Door and the Atlas (8 Dec 2026): the smithy, the bakery oven, the potter's wheel,
            // each placed over its own glow and each with what it is after the curfew
            Add("forge", "THE SMITHY",
                "Hammer, quench, hammer. Every hinge is swung twice on the anvil before it is allowed to leave the shop.",
                20.26f, 1.15f, new Vector2(20.26f, 4.20f),
                "The forge is banked under ash for the night. It ticks as it cools, like a clock nobody remembers winding.",
                "He swung that last one three times. I counted.");
            Add("oven", "THE BAKERY OVEN",
                "First loaves at dawn, last loaves at dusk. The baker presses a thumb into every crust before it goes in.",
                29.09f, 1.15f, new Vector2(29.09f, 4.35f),
                "The oven door is shut, but the bricks still hold the day\u2019s heat. Tomorrow\u2019s dough rises under a cloth.",
                "The thumbprint is how he finds his own breakfast.");
            Add("potter", "THE POTTER\u2019S WHEEL",
                "The wheel hardly ever stops. Bowls dry in rows along the sill, each one a little truer than the last.",
                38.56f, 1.15f, new Vector2(38.56f, 4.35f),
                "The wheel is still at last. A half-thrown bowl waits under a damp cloth for the morning.",
                "Truer. Not true. She\u2019d never say true.");
            Add("mirek", "THE UNFINISHED ATLAS",
                "Bridge-load notes in two hands: one cautious, one hurried in the margin. Both carry an ochre thumbprint.",
                49.55f, 1.25f, new Vector2(49.55f, 4.45f),
                "By lantern light the hurried hand is easier to follow. It stops mid-line, as if its writer was called away.",
                "The careful hand is Mum\u2019s. The hurry was always Dad.",
                "He never finished a line in his life.");
            Add("arch", "THE WALLED-UP ARCH",
                "Behind the mortar, a dry draught of paper-dust and a faint three-beat hum, slow as a mountain\u2019s pulse.",
                59.95f, 1.45f, new Vector2(59.95f, 4.60f),
                "At night the hum is plainer, or the street is quieter. Three beats, then a long rest, like something breathing in its sleep.",
                "It\u2019s a draught. Draughts don\u2019t hum. I checked.",
                "I checked again. Still humming.");
        }

        void AddSite(string id, string title, string note, float x, float reach, Vector2 cuePos, string night = null, string kaiDay = null, string kaiNight = null)
        {
            var style = siteStyle; var haloSp = siteHalo;
            var s = new Site { Id = id, Title = title, Note = note, NightNote = night, X = x, Reach = reach, CuePos = cuePos, KaiNote = kaiDay, KaiNight = kaiNight };
            var hGo = new GameObject($"E halo ({id})"); hGo.transform.SetParent(transform, false);
            hGo.transform.position = new Vector3(cuePos.x, cuePos.y, 0f);
            hGo.transform.localScale = new Vector3(0.32f, 0.32f, 1f);
            var hsr = hGo.AddComponent<SpriteRenderer>();
            hsr.sprite = haloSp; hsr.sortingOrder = 11; hsr.color = new Color(0.985f, 0.953f, 0.886f, 0f); hsr.enabled = false;
            s.CueHalo = hsr;

            var gGo = new GameObject($"E glyph ({id})"); gGo.transform.SetParent(transform, false);
            var tmp = gGo.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(2f, 2f);
            gGo.transform.position = new Vector3(cuePos.x, cuePos.y, 0f);
            if (style != null && style.Serif != null) tmp.font = style.Serif;
            tmp.text = "E"; tmp.fontSize = 2f; tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = new Color(0.165f, 0.106f, 0.071f, 0f); tmp.sortingOrder = 12;
            tmp.ForceMeshUpdate();
            float h = tmp.textBounds.size.y;
            if (h > 1e-4f) gGo.transform.localScale = Vector3.one * (0.20f / h);
            tmp.enabled = false;
            s.Cue = tmp;
            Sites.Add(s);
        }

        void BuildSlip(MenuStyle style)
        {
            var go = new GameObject("Inspection slip"); go.transform.SetParent(transform, false);
            slipCanvas = go.AddComponent<Canvas>(); slipCanvas.renderMode = RenderMode.ScreenSpaceOverlay; slipCanvas.sortingOrder = 410;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; sc.matchWidthOrHeight = 1f;

            var canvasRt = (RectTransform)go.transform;
            slipRt = MenuUi.At(MenuUi.Rect("Slip", canvasRt), new Vector2(0f, 0f), new Vector2(60f, 64f), new Vector2(620f, 166f));
            slipGroup = slipRt.gameObject.AddComponent<CanvasGroup>(); slipGroup.alpha = 0f; slipGroup.interactable = false; slipGroup.blocksRaycasts = false;

            var paper = MenuUi.Stretch((RectTransform)MenuUi.Raw(slipRt, "Paper", Ink.Paper(), Ink.A(Ink.Parchment, 0.94f)).transform);
            paper.GetComponent<RawImage>().uvRect = new Rect(0, 0, 620f / 256f, 166f / 256f);

            // subtle hairline frame + left rubric rule
            var rule = MenuUi.Raw(slipRt, "Rubric", Texture2D.whiteTexture, Ink.A(Ink.Rubric, 0.65f));
            var er = (RectTransform)rule.transform; er.anchorMin = new Vector2(0, 0); er.anchorMax = new Vector2(0, 1); er.offsetMin = new Vector2(14f, 16f); er.offsetMax = new Vector2(16f, -16f);

            var seal = MenuUi.Raw(slipRt, "Thumbprint", Ink.Thumbprint(), Ink.A(Color.white, 0.62f));
            slipSeal = seal;
            var sr = MenuUi.At((RectTransform)seal.transform, new Vector2(1, 1), new Vector2(-14f, -12f), new Vector2(44f, 54f));
            sr.localRotation = Quaternion.Euler(0f, 0f, -7f);

            var serif = style != null ? style.Serif : null;
            var italic = style != null ? style.SerifItalic : null;
            slipUpright = serif; slipItalic = italic;

            slipTitle = MenuUi.Text(slipRt, "Title", serif, TypeRole.Label, Ink.Rubric, TextAlignmentOptions.TopLeft);
            slipTitle.characterSpacing = 16f;
            MenuUi.At((RectTransform)slipTitle.transform, new Vector2(0, 1), new Vector2(36f, -18f), new Vector2(510f, 26f));

            slipBody = MenuUi.Text(slipRt, "Body", italic, TypeRole.Body, Ink.A(Ink.Black, 0.9f), TextAlignmentOptions.TopLeft);
            slipBody.textWrappingMode = TextWrappingModes.Normal; slipBody.lineSpacing = -5f;
            MenuUi.At((RectTransform)slipBody.transform, new Vector2(0, 1), new Vector2(36f, -48f), new Vector2(514f, 92f));

            slipAside = MenuUi.Text(slipRt, "Kai", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.86f), TextAlignmentOptions.TopLeft);
            slipAside.textWrappingMode = TextWrappingModes.Normal; slipAside.lineSpacing = -4f;
            MenuUi.At((RectTransform)slipAside.transform, new Vector2(0, 1), new Vector2(36f, -120f), new Vector2(514f, 30f));
            slipAside.gameObject.SetActive(false);

            slipHint = MenuUi.Text(slipRt, "Hint", serif, TypeRole.Label, Ink.A(Ink.Brown, 0.6f), TextAlignmentOptions.BottomRight);
            slipHint.characterSpacing = 14f; slipHint.text = "E  \u00B7  CLOSE";
            MenuUi.At((RectTransform)slipHint.transform, new Vector2(1, 0), new Vector2(-18f, 10f), new Vector2(220f, 20f));

            slipCanvas.enabled = false;
        }

        void BuildArchResonance()
        {
            var street = GameObject.Find("Plane L4");
            Transform parent = street != null ? street.transform : transform;
            var ringSp = HarmonicRingSprite(256);
            for (int i = 0; i < archRings.Length; i++)
            {
                var go = new GameObject($"Arch harmonic ring {i}"); go.transform.SetParent(parent, true);
                go.transform.position = new Vector3(ArchCentre.x, ArchCentre.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = ringSp; sr.sortingOrder = -26; sr.enabled = false;
                archRings[i] = sr;
            }
            var gGo = new GameObject("Arch harmonic breath"); gGo.transform.SetParent(parent, true);
            gGo.transform.position = new Vector3(ArchCentre.x, ArchCentre.y, 0f);
            archGlow = gGo.AddComponent<SpriteRenderer>();
            archGlow.sprite = SoftGlowSprite(128);
            archGlow.sortingOrder = -27;
            archGlow.enabled = false;
        }

        Sprite HarmonicRingSprite(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Arch harmonic ring", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // fine hand-inked sunlit-lime harmonic line with a soft parchment wash halo (painterly, never harsh neon)
                    float primary = Mathf.Exp(-Mathf.Pow((r - 0.87f) / 0.036f, 2f));
                    float halo = Mathf.Exp(-Mathf.Pow((r - 0.84f) / 0.092f, 2f)) * 0.36f;
                    float a = Mathf.Clamp01(primary + halo) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.94f, 1.0f, r)));
                    // warm sunlit lime-parchment core blending toward soft ochre wash along the halo
                    Color c = Color.Lerp(new Color32(0xEB, 0xC6, 0x8D, 0xFF), new Color32(0xFF, 0xF7, 0xE2, 0xFF), primary * 0.82f);
                    px[y * n + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n * 0.5f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            ownedAssets.Add(tex); ownedAssets.Add(sp);
            return sp;
        }

        Sprite SoftGlowSprite(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Arch seam glow", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx * 1.3f + dy * dy * 0.85f);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                    px[y * n + x] = new Color32(0xF6, 0xE1, 0xB8, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n * 0.5f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            ownedAssets.Add(tex); ownedAssets.Add(sp);
            return sp;
        }

        /// <summary>Settings changed: acts only when its own domains did (the interface size or custom key bindings).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d)
        {
            if ((d & Ochrebound.Core.Settings.SettingsDomain.Hud) != 0) ApplyScale();
            if ((d & Ochrebound.Core.Settings.SettingsDomain.Controls) != 0) RefreshKeyGlyphs();
        }

        void RefreshKeyGlyphs()
        {
            string k = GameControls.KeyShort("interact");
            if (string.IsNullOrEmpty(k)) k = "E";
            for (int i = 0; i < Sites.Count; i++)
                if (Sites[i].Cue != null) Sites[i].Cue.text = k;
            if (slipHint != null) slipHint.text = $"{k}  \u00B7  CLOSE";
        }

        void ApplyScale()
        {
            if (slipCanvas == null) return;
            var sc = slipCanvas.GetComponent<CanvasScaler>();
            float k = Mathf.Clamp(SettingsService.Current.UiScale, 0.9f, 1.3f);
            sc.referenceResolution = new Vector2(1920f / k, 1080f / k);
        }

        bool StandingFree()
        {
            if (ishia == null || ishia.Model == null) return false;
            return !MenuRoot.Blocking && Time.timeScale > 0f && !PlayerInput2D.Blocked
                   && !DepthClimbPath.Busy && !HomeArch.KidsAway && ishia.DrawOverride == null
                   && ishia.Model.Phase == MovePhase.Grounded && Mathf.Abs(ishia.Model.Velocity.X) < 0.65f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool free = StandingFree();
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            Site nearest = null;
            float bestD = float.MaxValue;
            if (free && !onParapet)
            {
                float ix = ishia.RenderPosition.x;
                for (int i = 0; i < Sites.Count; i++)
                {
                    if (Sites[i].Hidden) continue;
                    float d = Mathf.Abs(ix - Sites[i].X);
                    if (d <= Sites[i].Reach && d < bestD) { bestD = d; nearest = Sites[i]; }
                }
            }

            // quiet E cue on the nearest landmark (never while the slip is already open for that landmark)
            float breathe = 0.82f + 0.18f * Mathf.Sin(LiveClock.Time * 2f * Mathf.PI / 3.4f);
            for (int i = 0; i < Sites.Count; i++)
            {
                var s = Sites[i];
                bool want = nearest == s && !(slipOn && shownSite == s);
                s.CueAlpha = Mathf.MoveTowards(s.CueAlpha, want ? 1f : 0f, dt / (want ? 0.55f : 0.3f));
                if (s.Cue != null)
                {
                    s.Cue.enabled = s.CueAlpha > 0.001f && !onParapet;
                    var c = s.Cue.color; c.a = 0.86f * s.CueAlpha * breathe; s.Cue.color = c;
                }
                if (s.CueHalo != null)
                {
                    s.CueHalo.enabled = s.CueAlpha > 0.001f && !onParapet;
                    var hc = s.CueHalo.color; hc.a = 0.54f * s.CueAlpha * breathe; s.CueHalo.color = hc;
                }
            }

            bool pressedE = free && !onParapet && GameControls.Interact != null && GameControls.Interact.WasPressedThisFrame();
            if (pressedE)
            {
                if (slipOn && shownSite != null && nearest == shownSite && StoryPress(shownSite)) { }
                else if (slipOn && shownSite != null && shownSite.Smooth && nearest == shownSite && CanCheck(shownSite) && !shownSite.Checked)
                    Check(shownSite);
                else if (slipOn && (nearest == null || nearest == shownSite))
                    slipOn = false;
                else if (nearest != null)
                    Inspect(nearest);
            }

            // auto-dismiss the slip after SlipHold or if the player walks away or pauses
            if (slipOn)
            {
                float ix = ishia != null ? ishia.RenderPosition.x : slipOpenX;
                if (MenuRoot.Blocking || onParapet || LiveClock.Time - slipShownAt > SlipHold || Mathf.Abs(ix - slipOpenX) > SlipWalkAway)
                    slipOn = false;
            }
            float targetA = slipOn && !MenuRoot.Blocking ? 1f : 0f;
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            slipGroup.alpha = Mathf.MoveTowards(slipGroup.alpha, targetA, udt * (targetA > slipGroup.alpha ? 3.2f : 2.2f));
            bool showCanvas = slipGroup.alpha > 0.001f;
            if (slipCanvas.enabled != showCanvas) slipCanvas.enabled = showCanvas;

            TickArchResonance(onParapet);
            TickDoorPulse();
            TickSheets(dt, udt);
            TickStory(dt);
        }

        /// <summary>Inspect a landmark (E in play, or called directly in tests).</summary>
        public void Inspect(Site s)
        {
            if (s == null) return;
            s.Inspected++;
            shownSite = s;
            slipTitle.text = s.Title;
            bool night = SceneLighting.Night > 0.5f;
            slipBody.text = night && !string.IsNullOrEmpty(s.NightNote) ? s.NightNote : s.Note;
            // Kai's aside, when he is close enough to have seen it too
            string aside = night ? s.KaiNight : s.KaiNote;
            if (s.Id == "door" && SmoothChecked > 0 && SmoothChecked == SmoothTotal) aside = DoorAfterPages;
            if (s.Id == "arch" && OrphanRead) aside = ArchAfterOrphan;
            bool kaiNear = kai != null && ishia != null && Mathf.Abs(kai.RenderPosition.x - ishia.RenderPosition.x) < 3.2f;
            string speaker = "Kai: ";
            DressSlip(s, ref aside, ref speaker, ref kaiNear);
            DressStory(s, ref aside, ref speaker, ref kaiNear);
            slipBody.ForceMeshUpdate();
            bool showAside = kaiNear && !string.IsNullOrEmpty(aside);
            float asideH = 0f;
            if (slipAside != null)
            {
                slipAside.gameObject.SetActive(showAside);
                if (showAside)
                {
                    slipAside.text = speaker + aside;
                    slipAside.ForceMeshUpdate();
                    asideH = slipAside.preferredHeight + 10f;
                    var ar = (RectTransform)slipAside.transform;
                    ar.anchoredPosition = new Vector2(36f, -48f - slipBody.preferredHeight - 10f);
                    ar.sizeDelta = new Vector2(514f, slipAside.preferredHeight + 6f);
                    if (speaker == "Kai: ") KaiAsides++;
                }
            }
            float h = Mathf.Max(140f, 68f + slipBody.preferredHeight + asideH + 28f);
            slipRt.sizeDelta = new Vector2(620f, h);
            ((RectTransform)slipBody.transform).sizeDelta = new Vector2(514f, slipBody.preferredHeight + 8f);
            var paper = slipRt.Find("Paper")?.GetComponent<RawImage>();
            if (paper != null) paper.uvRect = new Rect(0, 0, 620f / 256f, h / 256f);
            slipOn = true;
            slipShownAt = LiveClock.Time;
            slipOpenX = ishia != null ? ishia.RenderPosition.x : s.X;
            Debug.Log($"[Ochrebound] inspect: {s.Id} ({s.Title}){(s.Smooth ? (s.Checked ? " checked" : CanCheck(s) ? " can be checked" : " true words not read yet") : "")}");

            if (s.Id == "press")
            {
                var cat = CommaCat.Day;
                // at night she sleeps by the kiln door; while she is down in the cellar there is nobody on the stack to nudge
                if (cat != null && SceneLighting.Night < 0.5f && CommaCat.Presence > 0.5f) cat.NudgeFromChild();
            }
            else if (s.Id == "door")
            {
                doorPulseStart = LiveClock.Time;
                StirMothsNear(s.X);
            }
            else if (s.Id == "arch")
            {
                TriggerArchResonance();
            }
        }

        void StirMothsNear(float x)
        {
            foreach (var cm in FindObjectsByType<ChalkMoths>(FindObjectsSortMode.None))
                if (Mathf.Abs(cm.Centre.x - x) < 4f) cm.Stir();
        }

        void TriggerArchResonance()
        {
            archResStart = LiveClock.Time;
            archResonances++;
            archSiftsFired = 0;
            FieldLedger.Witness("arch");
            StirMothsNear(ArchCentre.x);
            if (groundFx != null) groundFx.Sift(ArchKeystone, 0.72f);
            Debug.Log("[Ochrebound] arch: the sealed brick answers in three slow beats");
        }

        void TickArchResonance(bool onParapet)
        {
            float age = LiveClock.Time - archResStart;
            bool live = !onParapet && archResStart >= 0f && age >= 0f && age < ArchResDuration;
            bool reduced = SettingsService.Current.ReducedMotion;
            if (!live)
            {
                for (int i = 0; i < archRings.Length; i++) if (archRings[i] != null && archRings[i].enabled) archRings[i].enabled = false;
                if (archGlow != null && archGlow.enabled) archGlow.enabled = false;
                return;
            }
            // second and third mortar sifts on beats 2 and 3
            if (archSiftsFired < 1 && age >= BeatOffsets[1])
            {
                archSiftsFired = 1;
                if (groundFx != null) groundFx.Sift(ArchKeystone + new Vector2(-0.55f, -0.22f), 0.52f);
            }
            else if (archSiftsFired < 2 && age >= BeatOffsets[2])
            {
                archSiftsFired = 2;
                if (groundFx != null) groundFx.Sift(ArchKeystone + new Vector2(0.55f, -0.22f), 0.52f);
            }
            if (archGlow != null)
            {
                float gu = age / ArchResDuration;
                float env = Mathf.Sin(gu * Mathf.PI);
                float pulse = reduced ? 1f : 0.85f + 0.15f * Mathf.Sin(age * Mathf.PI / 0.55f);
                archGlow.enabled = true;
                archGlow.transform.position = new Vector3(ArchCentre.x + SeismicEmpowerment.Tremor.x, ArchCentre.y + SeismicEmpowerment.Tremor.y, 0f);
                archGlow.transform.localScale = new Vector3(1.55f, 1.85f, 1f);
                archGlow.color = new Color(1f, 1f, 1f, (reduced ? 0.12f : 0.22f) * env * pulse);
            }
            for (int i = 0; i < archRings.Length; i++)
            {
                var sr = archRings[i]; if (sr == null) continue;
                float u = (age - BeatOffsets[i]) / 2.25f;
                bool on = !reduced && u > 0f && u < 1f;
                sr.enabled = on;
                if (!on) continue;
                float e = 1f - (1f - u) * (1f - u);
                float sc = Mathf.Lerp(0.28f, 1.65f, e);
                sr.transform.position = new Vector3(ArchCentre.x + SeismicEmpowerment.Tremor.x, ArchCentre.y + SeismicEmpowerment.Tremor.y, 0f);
                sr.transform.localScale = new Vector3(sc * 0.92f, sc * 1.12f, 1f);
                sr.color = new Color(1f, 1f, 1f, 0.60f * Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.72f));
            }
        }

        void TickDoorPulse()
        {
            if (doorPulseStart < 0f) { DoorPulseBoost = 0f; return; }
            float age = LiveClock.Time - doorPulseStart;
            if (age < 0f || age >= DoorPulseDuration)
            {
                DoorPulseBoost = 0f;
                if (SceneLighting.Instance == null && doorLight != null && doorBaseIntensity >= 0f && Mathf.Abs(doorLight.intensity - doorBaseIntensity) > 1e-4f)
                    doorLight.intensity = doorBaseIntensity;
                return;
            }
            float env = Mathf.Sin((age / DoorPulseDuration) * Mathf.PI);
            DoorPulseBoost = 0.28f * env;
            if (SceneLighting.Instance == null && doorLight != null && doorBaseIntensity >= 0f)
                doorLight.intensity = doorBaseIntensity * (1f + DoorPulseBoost);
        }
    }
}
