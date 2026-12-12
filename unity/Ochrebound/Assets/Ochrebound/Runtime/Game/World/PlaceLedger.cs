using System.Collections.Generic;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The Living Ledger (owner, 28 Nov 2026): a place names itself only when Kai and Ishia walk into it. No minimap, no
    /// icons, no labels over the street, nothing explained before it is reached. Each place speaks once per visit, or again
    /// only after the children have been 8 m away from it for 90 s. The pause page shows a quiet tally (Places walked).
    /// The card (owner, 29 Nov 2026: the names were barely visible over bright sky and roofs): high in the open sky, a strip
    /// of warm translucent vellum torn by hand at both ends (Resources/Menu/place_ribbon.png, tools/art/place_ribbon.py:
    /// #F3E9DC at ~86 % in the middle, deckled edges, paper tooth, two fine terracotta rules; 9-sliced, so the tears never
    /// stretch), the place's name in deep iron-gall capitals (#24160E, 38 px at 1080p, scaled by UI Size), the terracotta
    /// rule drawing itself out from the place's own marginal sigil at its centre (place_sigils.png, tools/art/place_sigils.py),
    /// and one walnut italic line from the canon underneath. A Contextual Drift in (0.55 s), held while you keep walking
    /// (3.2 s), drifting out (0.8 s); the frame breathes in 2-3 % with it at the larger places.
    /// Positions are the street's world metres (measured on the painted planes, 28 Nov 2026: the Door at 12.8, the well
    /// at 35.6, the dye-makers' stair at 43.9, the walled-up arch at 57.7).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PlaceLedger : MonoBehaviour
    {
        public sealed class Place
        {
            public string Id, Name, Line; public float From, To; public bool Breath; public bool Special;
            public bool Seen; public float LeftAt = -1f, FarFrom = -1f;
        }

        public static PlaceLedger Instance { get; private set; }
        public static readonly List<Place> Places = new List<Place>
        {
            new Place { Id = "bridge", Name = "THE SHARED BRIDGE", Line = "Where Giants and townsfolk once traded.", From = -999f, To = 999f },
            new Place { Id = "door", Name = "THE DOOR OF THE KILN", Line = "Every ledger begins at a door.", From = 11.0f, To = 15.0f, Breath = true },
            new Place { Id = "lane", Name = "ARTISANS’ LANE", Line = "Every method stamped in clay.", From = 17.0f, To = 24.0f },
            new Place { Id = "square", Name = "OLD KILN SQUARE", Line = "Where the basin keeps its ledgers open.", From = 32.0f, To = 38.0f, Breath = true },
            new Place { Id = "steps", Name = "DYE-MAKERS’ STEPS", Line = "Indigo drying in the climbing light.", From = 41.6f, To = 45.4f },
            new Place { Id = "parapet", Name = "THE HIGH PARAPET", Line = "The whole basin, held in one breath.", From = 0f, To = 0f, Breath = true, Special = true },
            new Place { Id = "scar", Name = "THE EASTERN SCAR", Line = "The mountain remembers what was taken.", From = 47.0f, To = 53.0f, Breath = true },
            new Place { Id = "walled", Name = "THE WALLED-UP ARCH", Line = "No one remembers what it opened.", From = 55.5f, To = 60.0f },
        };
        public const float In = 0.55f, Hold = 3.2f, Out = 0.8f, Cooldown = 90f, AwayMetres = 8f, BridgeSteps = 1.2f, BridgeDelay = 2.5f;
        /// <summary>The sigils' order in place_sigils.png (tools/art/place_sigils.py ORDER).</summary>
        static readonly string[] SigilOrder = { "bridge", "door", "lane", "square", "steps", "parapet", "scar", "walled" };
        public static readonly Color IronGallDeep = new Color32(0x24, 0x16, 0x0E, 0xFF);
        public const float RibbonHeight = 168f, RibbonPad = 200f;

        /// <summary>The pause page's line, e.g. "Places walked · 4 of 8".</summary>
        public static string Tally { get { int n = 0; foreach (var p in Places) if (p.Seen) n++; return $"Places walked  ·  {n} of {Places.Count}"; } }
        public static int SeenCount { get { int n = 0; foreach (var p in Places) if (p.Seen) n++; return n; } }

        /// <summary>Title-cased name of the district at world x (or The High Parapet when overlooking the valley): for Postcard margin stamps.</summary>
        public static string NearestPlaceTitle(float x)
        {
            if (VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet) return "The High Parapet";
            if (x < 10.8f) return "The Shared Bridge";
            if (x < 16.5f) return "The Door of the Kiln";
            if (x < 28.5f) return "Artisans\u2019 Lane";
            if (x < 40.5f) return "Old Kiln Square";
            if (x < 46.5f) return "Dye-Makers\u2019 Steps";
            if (x < 54.5f) return "The Eastern Scar";
            return "The Walled-Up Arch";
        }
        /// <summary>QA: the place now on screen (null when none) and how far through its arrival it is (0..1).</summary>
        public static string Showing => Instance != null && Instance.current != null ? Instance.current.Id : null;
        public static float Breath => Instance != null ? Instance.breath : 0f;

        RectTransform root, ribbonRt; TextMeshProUGUI nameText, lineText; RawImage ruleL, ruleR, sigil; Image ribbon; Canvas cardCanvas;
        readonly Drift drift = new Drift { Stagger = 0.08f, Each = In, Travel = 14f };
        Place current; float shownAt = -99f, startX = float.NaN, streetAt = -1f;
        readonly Queue<Place> queue = new Queue<Place>();
        float breath, ruleK;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; foreach (var p in Places) { p.Seen = false; p.LeftAt = -1f; p.FarFrom = -1f; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            var go = new GameObject("Place ledger");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<PlaceLedger>();
        }

        void Awake()
        {
            Instance = this;
            var style = MenuStyle.Load();
            var c = cardCanvas = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 400;   // under the menu (1000)
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;
            var canvas = (RectTransform)transform;
            // the open sky above the street: centred, upper third
            root = MenuUi.At(MenuUi.Rect("Place", canvas), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(1600f, RibbonHeight));
            // the vellum strip (9-sliced: the torn ends keep their shape at any width)
            ribbonRt = MenuUi.Rect("Vellum", root);
            ribbonRt.anchorMin = ribbonRt.anchorMax = ribbonRt.pivot = new Vector2(0.5f, 0.5f); ribbonRt.anchoredPosition = Vector2.zero;
            ribbon = ribbonRt.gameObject.AddComponent<Image>(); ribbon.raycastTarget = false;
            var paper = Resources.Load<Texture2D>("Menu/place_ribbon");
            if (paper != null)
            {
                const float End = 320f;                                    // tools/art/place_ribbon.py END (the tears' width)
                ribbon.sprite = Sprite.Create(paper, new Rect(0, 0, paper.width, paper.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(End, 0f, End, 0f));
                ribbon.type = Image.Type.Sliced; ribbon.fillCenter = true;
                ribbon.pixelsPerUnitMultiplier = paper.height / RibbonHeight;     // the tears scale with the strip's height
            }
            else { Debug.LogWarning("[Ochrebound] Resources/Menu/place_ribbon is missing: the place cards are drawn without their vellum"); ribbon.enabled = false; }
            nameText = MenuUi.Text(root, "Name", style != null ? style.Serif : null, TypeRole.Heading, IronGallDeep, TextAlignmentOptions.Center);
            nameText.characterSpacing = 22f;
            MenuUi.At((RectTransform)nameText.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(1400f, 50f));
            // the rule, drawn out to both sides from the sigil at its centre
            ruleL = MenuUi.Raw(root, "Rubric left", Ink.Hairline(), Ink.A(Ink.Rubric, 0f));
            ruleR = MenuUi.Raw(root, "Rubric right", Ink.Hairline(), Ink.A(Ink.Rubric, 0f));
            var l = (RectTransform)ruleL.transform; l.anchorMin = l.anchorMax = new Vector2(0.5f, 0.5f); l.pivot = new Vector2(1f, 0.5f); l.anchoredPosition = new Vector2(-21f, -6f); l.sizeDelta = new Vector2(0f, 7f);
            // the right half is the left one mirrored (localScale x -1, so the hairline's taper thins outwards); mirrored about its
            // RIGHT end it still grows rightwards from the sigil (pivoted on its left end, the mirror sent it left, through the
            // sigil and over the left half: Gemini's 29 Nov review, confirmed at 1:1)
            var r = (RectTransform)ruleR.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(1f, 0.5f); r.anchoredPosition = new Vector2(21f, -6f); r.sizeDelta = new Vector2(0f, 7f);
            r.localScale = new Vector3(-1f, 1f, 1f);
            var sig = Resources.Load<Texture2D>("Menu/place_sigils");
            sigil = MenuUi.Raw(root, "Sigil", sig != null ? sig : Texture2D.whiteTexture, Ink.A(Color.white, 0f));
            MenuUi.At((RectTransform)sigil.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(30f, 30f));
            ((RectTransform)sigil.transform).pivot = new Vector2(0.5f, 0.5f); ((RectTransform)sigil.transform).anchoredPosition = new Vector2(0f, -6f);
            if (sig == null) { Debug.LogWarning("[Ochrebound] Resources/Menu/place_sigils is missing: the place cards are drawn without their sigils"); sigil.enabled = false; }
            lineText = MenuUi.Text(root, "Line", style != null ? style.SerifItalic : null, TypeRole.Body, Ink.Brown, TextAlignmentOptions.Center);
            MenuUi.At((RectTransform)lineText.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(1400f, 36f));
            // the drift: the epithet leaves first and returns last, the vellum leaves last and arrives first
            drift.Add((RectTransform)lineText.transform, () => 0f).Add((RectTransform)nameText.transform, () => 1f).Add(ribbonRt, () => 2f);
            drift.Snap(false);
            ApplyScale();
            if (Camera.main != null && Camera.main.GetComponent<CameraBreath>() == null) Camera.main.gameObject.AddComponent<CameraBreath>();
            SettingsService.Changed += OnSettingsDomains;
        }

        /// <summary>Settings changed: acts only when its own domains did (the interface size).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.Hud)) != 0) ApplyScale(); }

        void ApplyScale()
        {
            var sc = GetComponent<UnityEngine.UI.CanvasScaler>();
            float k = Mathf.Clamp(SettingsService.Current.UiScale, 0.9f, 1.3f);
            sc.referenceResolution = new Vector2(1920f / k, 1080f / k);
        }

        void OnDestroy() { if (Instance == this) Instance = null; SettingsService.Changed -= OnSettingsDomains; }

        /// <summary>The High Parapet names itself only when the children step out onto it (DepthClimbPath).</summary>
        public static void Arrive(string id)
        {
            if (Instance == null) return;
            foreach (var p in Places) if (p.Id == id) Instance.Offer(p, Time.time);
        }

        void Offer(Place p, float now)
        {
            if (current == p || queue.Contains(p)) return;
            if (p.Seen && (p.LeftAt < 0f || now - p.LeftAt < Cooldown)) return;
            queue.Enqueue(p);
        }

        void Update()
        {
            float dt = Time.deltaTime, now = Time.time;           // world time: the pause holds the place's name where it is
            var lead = Session.Lead();
            bool blocked = MenuRoot.Blocking;
            if (lead != null && !blocked)
            {
                float x = lead.transform.position.x;
                if (float.IsNaN(startX)) { startX = x; streetAt = now; }
                foreach (var p in Places)
                {
                    if (p.Special) continue;
                    bool inside = p.Id == "bridge"
                        ? Mathf.Abs(x - startX) >= BridgeSteps && now - streetAt >= BridgeDelay
                        : x >= p.From && x <= p.To;
                    float dist = p.Id == "bridge" ? 0f : Mathf.Max(Mathf.Max(p.From - x, x - p.To), 0f);   // two-argument form: Max(a, b, c) is params float[] (GC)
                    if (inside) Offer(p, now);
                    if (p.Seen && p.Id != "bridge")
                    {   // the cooldown counts only once the children are well away from the place
                        if (dist >= AwayMetres) { if (p.LeftAt < 0f) p.LeftAt = now; }
                        else if (!inside) { } else p.LeftAt = -1f;
                    }
                }
            }
            if (current == null && queue.Count > 0 && !blocked) Show(queue.Dequeue(), now);
            if (current != null)
            {
                float age = now - shownAt;
                if (age > In + Hold && drift.Shown) { drift.Each = Out; drift.Set(false); }
                if (age > In + Hold + Out + 0.05f) { current = null; }
                float wantRule = age < In + Hold ? 1f : 0f;
                ruleK = Mathf.MoveTowards(ruleK, wantRule, dt / (wantRule > ruleK ? 0.7f : Out));
                float e = MenuUi.Ease(ruleK), half = Mathf.Max(60f, nameText.preferredWidth * 0.3f) * e;
                ((RectTransform)ruleL.transform).sizeDelta = new Vector2(half, 7f);  // both halves drawn out from the sigil
                ((RectTransform)ruleR.transform).sizeDelta = new Vector2(half, 7f);
                var rc = Ink.A(Ink.Rubric, 0.85f * e); ruleL.color = rc; ruleR.color = rc;
                sigil.color = Ink.A(Color.white, 0.95f * e);
                bool breathe = current != null && current.Breath && !SettingsService.Current.ReducedMotion;
                float target = breathe && age < In + Hold ? 1f : 0f;
                breath = Mathf.MoveTowards(breath, target, dt / (target > breath ? 1.6f : 1.8f));
            }
            else breath = Mathf.MoveTowards(breath, 0f, dt / 1.8f);
            drift.Tick(dt);
            // between places nothing of the card is drawn (an alpha-0 card still costs its draw calls)
            bool live = !blocked && !Story.FolioReader.Visible && !ViewfinderMode.Active
                && (current != null || queue.Count > 0 || !drift.Settled);
            if (cardCanvas.enabled != live) cardCanvas.enabled = live;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void OchreRememberWalked(string id);
#endif
        /// <summary>The title page remembers the walk (9 Dec 2026): each place walked is kept in the browser (ochre.walked),
        /// and the title drawing shows it as the ledger's thumbprint. Only the web build has a title page to tell.</summary>
        internal static void RememberWalked(string id)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (LaunchArgs.Automated) return;
            try { OchreRememberWalked(id); } catch (System.Exception e) { Ochrebound.Core.Diag.Fallback("the walk for the title page", e); }
#endif
        }

        void Show(Place p, float now)
        {
            if (!p.Seen) RememberWalked(p.Id);
            current = p; shownAt = now; p.Seen = true; p.LeftAt = -1f;
            nameText.text = p.Name; lineText.text = p.Line;
            nameText.ForceMeshUpdate(); lineText.ForceMeshUpdate();
            // the vellum fits the longer of the two lines, with room for its torn ends
            float w = Mathf.Max(nameText.preferredWidth, lineText.preferredWidth) + 2f * RibbonPad;
            ribbonRt.sizeDelta = new Vector2(Mathf.Clamp(w, 760f, 1560f), RibbonHeight);
            int si = System.Array.IndexOf(SigilOrder, p.Id);
            if (si < 0) Debug.LogWarning($"[Ochrebound] place {p.Id} has no sigil in place_sigils.png");
            sigil.uvRect = si >= 0 ? new Rect(si / (float)SigilOrder.Length, 0f, 1f / SigilOrder.Length, 1f) : new Rect(0, 0, 0, 0);
            ruleK = 0f;
            drift.Each = In; drift.Set(true);
            Debug.Log($"[Ochrebound] place: {p.Name} ({SeenCount} of {Places.Count} walked)");
        }
    }
}
