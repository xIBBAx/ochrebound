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
    /// icons, no labels over the street, nothing explained before it is reached. On arrival, high in the open sky: the
    /// place's name in engraved capitals, a terracotta hairline drawing itself out from the centre, and one short italic
    /// line from the canon underneath. It drifts in (0.6 s), holds while you keep walking (2.6 s) and drifts back into the
    /// air (0.8 s); the frame breathes out 2-3 % with it at the larger places. Each place speaks once per visit, or again
    /// only after the children have been 8 m away from it for 90 s. The pause page shows a quiet tally (Places walked).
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
        public const float In = 0.6f, Hold = 2.6f, Out = 0.8f, Cooldown = 90f, AwayMetres = 8f, BridgeSteps = 1.2f, BridgeDelay = 2.5f;

        /// <summary>The pause page's line, e.g. "Places walked · 4 of 8".</summary>
        public static string Tally { get { int n = 0; foreach (var p in Places) if (p.Seen) n++; return $"Places walked  ·  {n} of {Places.Count}"; } }
        public static int SeenCount { get { int n = 0; foreach (var p in Places) if (p.Seen) n++; return n; } }
        /// <summary>QA: the place now on screen (null when none) and how far through its arrival it is (0..1).</summary>
        public static string Showing => Instance != null && Instance.current != null ? Instance.current.Id : null;
        public static float Breath => Instance != null ? Instance.breath : 0f;

        RectTransform root; TextMeshProUGUI nameText, lineText; RawImage rule;
        readonly Drift drift = new Drift { Stagger = 0.09f, Each = In, Travel = 0f };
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
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 400;   // under the menu (1000)
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;
            var canvas = (RectTransform)transform;
            // the open sky above the street: centred, upper third
            root = MenuUi.At(MenuUi.Rect("Place", canvas), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1400f, 180f));
            nameText = MenuUi.Text(root, "Name", style != null ? style.Serif : null, 44f, Ink.A(Ink.Black, 0.9f), TextAlignmentOptions.Center);
            nameText.characterSpacing = 22f;
            MenuUi.At((RectTransform)nameText.transform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1400f, 60f));
            rule = MenuUi.Raw(root, "Rubric", Ink.Hairline(), Ink.A(Ink.Rubric, 0.85f));
            MenuUi.At((RectTransform)rule.transform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(0f, 7f));
            lineText = MenuUi.Text(root, "Line", style != null ? style.SerifItalic : null, 27f, Ink.A(Ink.Brown, 0.92f), TextAlignmentOptions.Center);
            MenuUi.At((RectTransform)lineText.transform, new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(1400f, 40f));
            drift.Add((RectTransform)lineText.transform, () => 0f).Add((RectTransform)nameText.transform, () => 1f);
            drift.Snap(false);
            ApplyScale();
            if (Camera.main != null && Camera.main.GetComponent<CameraBreath>() == null) Camera.main.gameObject.AddComponent<CameraBreath>();
            SettingsService.Changed += ApplyScale;
        }

        void ApplyScale()
        {
            var sc = GetComponent<UnityEngine.UI.CanvasScaler>();
            float k = Mathf.Clamp(SettingsService.Current.UiScale, 0.9f, 1.3f);
            sc.referenceResolution = new Vector2(1920f / k, 1080f / k);
        }

        void OnDestroy() { if (Instance == this) Instance = null; SettingsService.Changed -= ApplyScale; }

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
                    float dist = p.Id == "bridge" ? 0f : Mathf.Max(p.From - x, x - p.To, 0f);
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
                if (age > In + Hold && drift.Shown) drift.Set(false);
                if (age > In + Hold + Out + 0.05f) { current = null; }
                float wantRule = age < In + Hold ? 1f : 0f;
                ruleK = Mathf.MoveTowards(ruleK, wantRule, dt / (wantRule > ruleK ? 0.7f : Out));
                float w = nameText.preferredWidth * 0.62f * MenuUi.Ease(ruleK);
                ((RectTransform)rule.transform).sizeDelta = new Vector2(w, 7f);      // drawn out from the centre (centred pivot)
                rule.color = Ink.A(Ink.Rubric, 0.85f * MenuUi.Ease(ruleK));
                bool breathe = current != null && current.Breath && !SettingsService.Current.ReducedMotion;
                float target = breathe && age < In + Hold ? 1f : 0f;
                breath = Mathf.MoveTowards(breath, target, dt / (target > breath ? 1.6f : 1.8f));
            }
            else breath = Mathf.MoveTowards(breath, 0f, dt / 1.8f);
            drift.Tick(dt);
        }

        void Show(Place p, float now)
        {
            current = p; shownAt = now; p.Seen = true; p.LeftAt = -1f;
            nameText.text = p.Name; lineText.text = p.Line;
            nameText.ForceMeshUpdate();
            drift.Set(true);
            Debug.Log($"[Ochrebound] place: {p.Name} ({SeenCount} of {Places.Count} walked)");
        }
    }
}
