using System.Collections.Generic;
using Ochrebound.Core.Story;
using Ochrebound.Game.Menu;
using Ochrebound.Game.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ochrebound.Game.Story
{
    /// <summary>
    /// The Listening Desk (10 Dec 2026; docs/STORY.md Chapter 1, "The Desk wakes"): the cellar under the Presshouse as one
    /// full-screen page, made in code (UGUI + TextMeshPro, no prefabs). A lamp's warmth on dark stone; a desk of brass and
    /// vellum; Idris's line cut into the brass plate below the roll. What is said and written there grows down the vellum
    /// one line at a time, at the player's pace (E, Enter, Space, a click, the pad's South): the room in the margin's
    /// italic, the siblings' words in their own hand, what they type in even upright letters, and what the other page
    /// sends back coming up through the vellum in a darker ink behind an ochre rule.
    ///
    /// The lesson is a real reading, not a quiz: Kai's tally of the Shared Bridge and the three changes the Desk proposes
    /// for it. Each change opens in turn; the player can ask where it comes from (asking never decides anything), press it
    /// (an ochre thumbprint beside it) or strike it, and send the page back once every change is decided. The page comes
    /// back with exactly what was pressed: true, or plainly wrong in one of two ways, and then it can be read again; nobody
    /// is scored and nothing is lost. A true page earns the Proof-Seal, pressed by holding E until the print goes down.
    /// The same page reads whichever lesson the story stands at (DeskLessons): Kai's tally, then Hesper's sum for the dye
    /// cart, Orrin's index, Saba's week at the vats; with nothing brought down, the Desk only listens. Chapter 5's page is
    /// read the other way, line by line, each traced to where it came from (ListeningDesk.Trace.cs).
    ///
    /// The engine-free <see cref="DeskSession"/> decides everything; this page only shows it and passes the keys on.
    /// Esc (the pad's East) climbs back up at any time: a visit always picks up where the story stands. The street's
    /// controls are held while the page is up. No sound (the street's only sound is its music); Reduced Motion writes
    /// every line at once and keeps the seal and the page still.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed partial class ListeningDesk : MonoBehaviour
    {
        public static ListeningDesk Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;
        /// <summary>QA: the visit in progress (null when the Desk has not been opened).</summary>
        public static DeskSession Session => Instance != null ? Instance.session : null;
        /// <summary>QA: how many times the Desk has been opened, and the row and action chosen in the reading.</summary>
        public static int Visits { get; private set; }
        public static int ChosenRow => Instance != null ? Instance.selRow : -1;
        public static int ChosenAct => Instance != null ? Instance.selAct : -1;
        /// <summary>QA: true while the newest line is still being written out (a confirm finishes it first).</summary>
        public static bool Writing => Instance != null && Instance.Revealing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Visits = 0; }

        /// <summary>Go down the hatch: open the Desk where the story stands (made the first time it is needed).</summary>
        public static ListeningDesk Descend()
        {
            if (IsOpen) return Instance;
            if (Instance == null) new GameObject("Listening Desk").AddComponent<ListeningDesk>();
            Instance.Open();
            return Instance;
        }

        // ---- layout (canvas units at 1920 x 1080) ----
        const float VW = 1180f, VH = 800f, PadX = 72f, PadTop = 58f, PadBottom = 52f;
        const float CW = VW - 2f * PadX, CH = VH - PadTop - PadBottom;
        const string RubricHex = "#9A3B22";
        static readonly Color DeskInk = new Color32(0x22, 0x1D, 0x2B, 0xFF);   // the other page's ink: darker, a little cold
        static readonly Color Brass = new Color32(0xC9, 0x9B, 0x48, 0xFF);

        bool open, built;
        float openedAt, closingAt = -1f, alpha;
        DeskSession session;
        int recorded;
        DeskSession.Phase lastPhase;
        int lastIndex = -1;

        Canvas canvas;
        CanvasScaler scaler;
        CanvasGroup group;
        RectTransform vellum, content, shakeRt;
        TextMeshProUGUI heading, hint, plateText;
        RawImage plateGlow, lamp;
        Image commaImg;
        float commaA, plateLit;
        TMP_FontAsset serif, italic;
        readonly List<Object> owned = new List<Object>();

        // ---- the growing column ----
        sealed class LineView
        {
            public RectTransform Rt;
            public CanvasGroup G;
            public TextMeshProUGUI T;
            public RawImage Bar;
            public DeskLine Line;
            public float ShownAt, Rate, Start;
            public int Total;
            public float H;
        }
        readonly List<LineView> pool = new List<LineView>();
        readonly List<DeskLine> transcript = new List<DeskLine>();
        const int MaxLines = 12;

        // ---- the reading ----
        sealed class RowView
        {
            public RectTransform Rt;
            public TextMeshProUGUI After, Before, Why, From;
            public readonly TextMeshProUGUI[] Acts = new TextMeshProUGUI[3];
            public readonly RawImage[] ActRules = new RawImage[3];
            public RawImage Print, Strike, Sel;
        }
        RectTransform reviewRt, sealRt;
        TextMeshProUGUI pageTitle, pageLines, reviewHint, sendWord, sendNote;
        RawImage pageRule, sendRule;
        readonly List<RowView> rows = new List<RowView>();
        int selRow, selAct = 1;
        bool nudge;
        float navCool;
        static readonly string[] ActNames = { "Ask where from", "Press", "Strike" };
        static readonly string[] ActWords = { "ASK WHERE FROM", "PRESS", "STRIKE" };
        const string SendWords = "SEND IT BACK";

        // ---- the seal ----
        RawImage sealPrint, sealGhost;
        Image sealRing;
        TextMeshProUGUI sealTitle, sealLine;
        float hold, stampAt = -1f, shakeUntil = -1f;
        bool holdArmed, snapSeal;
        Vector2 sealHome;
        int hintKey = -1;

        void Awake()
        {
            Instance = this;      // made in the street's own scene: it goes with the street
        }

        void OnDestroy()
        {
            if (open) Release();
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
            if (Instance == this) Instance = null;
        }

        // =============================================================== opening and closing

        public void Open()
        {
            if (!built) Build();
            session = new DeskSession(StoryService.Story);
            recorded = 0;
            Drain();
            transcript.Clear();
            lastPhase = session.Now; lastIndex = -1;
            selRow = 0; selAct = 1; hold = 0f; stampAt = -1f; nudge = false; snapSeal = true; hintKey = -1;
            open = true; closingAt = -1f; openedAt = Time.unscaledTime;
            Visits++;
            PlayerInput2D.Lock(this);
            float k = Mathf.Clamp(SettingsService.Current.UiScale, 0.9f, 1.3f);
            scaler.referenceResolution = new Vector2(1920f / k, 1080f / k);
            var lesson = session.Lesson;
            heading.text = session.Now == DeskSession.Phase.Revisit ? "THE LISTENING DESK" : "THE LISTENING DESK  ·  " + lesson.Name.ToUpperInvariant();
            sealTitle.text = lesson.SealTitle.ToUpperInvariant();
            sealLine.text = lesson.SealLine;
            plateLit = StoryService.Has(StoryBeats.DeskFound) && !(lesson == DeskLessons.One && session.Now == DeskSession.Phase.Arrival) ? 1f : 0f;
            commaA = lesson == DeskLessons.One && session.Now == DeskSession.Phase.Arrival ? 1f : 0f;
            if (commaImg != null) commaImg.color = new Color(1f, 1f, 1f, commaA);
            canvas.enabled = true;
            Follow();
            Debug.Log($"[Ochrebound] desk: down the hatch ({session.Now})");
        }

        /// <summary>Climb back up (Esc, the pad's East, or the end of a visit).</summary>
        public void Close()
        {
            if (!open) return;
            open = false; closingAt = Time.unscaledTime;
            Release();
            Debug.Log($"[Ochrebound] desk: back up into the street ({session.Now})");
        }

        void Release()
        {
            PlayerInput2D.Unlock(this, 0.35f);
            StoryOverlay.MarkClosed();
        }

        /// <summary>Record the beats this visit has reached (each once, in order).</summary>
        void Drain()
        {
            while (session != null && recorded < session.Reached.Count) StoryService.Record(session.Reached[recorded++]);
        }

        // =============================================================== input

        static bool ConfirmPressed()
        {
            var k = Keyboard.current; var g = Gamepad.current;
            if (k != null && (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) return true;
            if (g != null && g.buttonSouth.wasPressedThisFrame) return true;
            return GameControls.Interact != null && GameControls.Interact.WasPressedThisFrame();
        }

        static bool ConfirmHeld()
        {
            var k = Keyboard.current; var g = Gamepad.current; var m = Mouse.current;
            if (k != null && (k.eKey.isPressed || k.enterKey.isPressed || k.numpadEnterKey.isPressed || k.spaceKey.isPressed)) return true;
            if (g != null && g.buttonSouth.isPressed) return true;
            if (m != null && m.leftButton.isPressed) return true;
            return GameControls.Interact != null && GameControls.Interact.IsPressed();
        }

        static bool BackPressed()
        {
            var k = Keyboard.current; var g = Gamepad.current;
            return (k != null && (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)) || (g != null && g.buttonEast.wasPressedThisFrame);
        }

        void Nav(out int v, out int h)
        {
            v = 0; h = 0;
            var k = Keyboard.current; var g = Gamepad.current;
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) v = -1;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) v = 1;
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) h = -1;
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) h = 1;
            }
            if (g != null)
            {
                if (g.dpad.up.wasPressedThisFrame) v = -1;
                if (g.dpad.down.wasPressedThisFrame) v = 1;
                if (g.dpad.left.wasPressedThisFrame) h = -1;
                if (g.dpad.right.wasPressedThisFrame) h = 1;
                var s = g.leftStick.ReadValue();
                navCool -= Time.unscaledDeltaTime;
                if (navCool <= 0f && v == 0 && h == 0)
                {
                    if (s.y > 0.6f) v = -1; else if (s.y < -0.6f) v = 1;
                    else if (s.x < -0.6f) h = -1; else if (s.x > 0.6f) h = 1;
                    if (v != 0 || h != 0) navCool = 0.24f;
                }
                if (s.sqrMagnitude < 0.09f) navCool = 0f;
            }
        }

        // =============================================================== per frame

        void Update()
        {
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float want = open ? 1f : 0f;
            alpha = Mathf.MoveTowards(alpha, want, udt / (open ? 0.5f : 0.42f));
            if (group != null) group.alpha = MenuUi.Ease(alpha);
            if (!open)
            {
                if (canvas != null && canvas.enabled && alpha <= 0f) canvas.enabled = false;
                return;
            }

            bool ready = Time.unscaledTime - openedAt > 0.3f && !StampBusy;
            if (ready && BackPressed() && UiInput.TakeBack()) { Close(); return; }   // one layer: never the pause page too

            switch (session.Now)
            {
                case DeskSession.Phase.Review: TickReview(ready); break;
                case DeskSession.Phase.Seal: TickSeal(ready, udt); break;
                default:
                    if (ready && ConfirmPressed()) Confirm();
                    break;
            }
            TickLines(udt);
            TickStamp(udt);
            TickRoom(udt);
        }

        /// <summary>One step on (a key or a click): finish the line being written, or go on to the next.</summary>
        public void Confirm()
        {
            if (!open || session == null) return;
            if (Revealing) { FinishLine(); return; }
            if (session.Now == DeskSession.Phase.End) { Close(); return; }
            if (session.Now == DeskSession.Phase.Review || session.Now == DeskSession.Phase.Seal || StampBusy) return;
            if (session.Next()) { Drain(); Follow(); }
        }

        /// <summary>A click on the cellar or the vellum: one step on, never in the first moment of the visit.</summary>
        void ClickConfirm() { if (Time.unscaledTime - openedAt > 0.3f) Confirm(); }

        /// <summary>Show whatever the session moved to: a new line in the column, a new phase's page.</summary>
        void Follow()
        {
            var now = session.Now;
            bool newPhase = now != lastPhase || lastIndex < 0;
            if (newPhase)
            {
                if (now == DeskSession.Phase.Review || now == DeskSession.Phase.Answer || now == DeskSession.Phase.Seal) transcript.Clear();
                if (now == DeskSession.Phase.Review) { selRow = FirstUndecided(); selAct = 0; nudge = false; if (Tracing) BeginTrace(); }
                if (now == DeskSession.Phase.Seal) { hold = 0f; stampAt = -1f; holdArmed = false; }
            }
            if (session.Current != null && (newPhase || session.LineIndex != lastIndex)) Append(session.Current);
            lastPhase = now; lastIndex = session.LineIndex;
            Layout();
        }

        // =============================================================== the column

        bool Revealing
        {
            get
            {
                if (transcript.Count == 0) return false;
                var v = pool[Mathf.Min(transcript.Count, MaxLines) - 1];
                return v.Line != null && v.T.maxVisibleCharacters < v.Total;
            }
        }

        void Append(DeskLine l)
        {
            transcript.Add(l);
            if (transcript.Count > MaxLines) transcript.RemoveAt(0);
            if (l.Who == Who.Frame) plateLit = Mathf.Max(plateLit, 0.001f);
            BindColumn();
        }

        void BindColumn()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                var v = pool[i];
                var l = i < transcript.Count ? transcript[i] : null;
                if (v.Line == l) continue;
                bool newest = i == transcript.Count - 1;
                v.Line = l;
                v.Rt.gameObject.SetActive(l != null);
                if (l == null) continue;
                Style(v, l);
                v.T.ForceMeshUpdate();
                v.Total = v.T.textInfo.characterCount;
                bool quiet = SettingsService.Current.ReducedMotion;
                v.ShownAt = newest ? Time.unscaledTime : Time.unscaledTime - 10f;   // an older line moved up a place is not new
                v.Rate = quiet || !newest ? 0f : l.Typed ? 34f : l.Who == Who.Desk ? 46f : 0f;
                v.T.maxVisibleCharacters = v.Rate > 0f ? Mathf.Min(v.Total, (int)v.Start) : v.Total;
            }
        }

        void Style(LineView v, DeskLine l)
        {
            var t = v.T;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.characterSpacing = 0f; t.fontStyle = FontStyles.Normal;
            v.Start = 0f;
            float indent = 0f;
            v.Bar.enabled = false;
            switch (l.Who)
            {
                case Who.Room:
                    t.font = italic; t.fontSize = 24f; t.color = Ink.A(Ink.Brown, 0.92f); t.text = l.Text;
                    break;
                case Who.Ishia:
                case Who.Kai:
                    string name = l.Who == Who.Ishia ? "Ishia" : "Kai";
                    if (l.Typed)
                    {
                        string label = name + " writes:  ";
                        t.font = serif; t.fontSize = 25f; t.characterSpacing = 2f; t.color = Ink.A(Ink.Black, 0.92f);
                        t.text = $"<color={RubricHex}><i>{label}</i></color>{l.Text}";
                        v.Start = label.Length;
                    }
                    else
                    {
                        t.font = italic; t.fontSize = 26f; t.color = Ink.A(Ink.Black, 0.94f);
                        t.text = $"<color={RubricHex}>{name}:</color> {l.Text}";
                    }
                    break;
                case Who.Desk:
                    t.font = serif; t.fontSize = 26f; t.color = DeskInk; t.text = l.Text;
                    indent = 30f; v.Bar.enabled = true;
                    break;
                case Who.Frame:
                    t.font = serif; t.fontSize = 22f; t.characterSpacing = 14f; t.color = Ink.Rubric;
                    t.alignment = TextAlignmentOptions.Top; t.text = l.Text.ToUpperInvariant();
                    break;
            }
            var tr = (RectTransform)t.transform;
            tr.anchoredPosition = new Vector2(indent, 0f);
            tr.sizeDelta = new Vector2(CW - indent, 10f);
            v.H = t.GetPreferredValues(t.text, CW - indent, 0f).y + 4f;
            tr.sizeDelta = new Vector2(CW - indent, v.H);
            v.Rt.sizeDelta = new Vector2(CW, v.H);
            ((RectTransform)v.Bar.transform).sizeDelta = new Vector2(3f, v.H - 6f);
        }

        void FinishLine()
        {
            for (int i = 0; i < pool.Count; i++) if (pool[i].Line != null) pool[i].T.maxVisibleCharacters = pool[i].Total;
        }

        /// <summary>The column's top and bottom on the vellum for the phase (the page and the seal take the top in some).</summary>
        void ColumnBand(out float top, out float bottom)
        {
            bottom = -CH;
            switch (session.Now)
            {
                case DeskSession.Phase.Answer: top = -214f; break;
                case DeskSession.Phase.Sealed: top = -300f; break;
                default: top = 0f; break;
            }
        }

        void TickLines(float udt)
        {
            if (transcript.Count == 0) return;
            float top, bottom; ColumnBand(out top, out bottom);
            bool showColumn = session.Now != DeskSession.Phase.Review && session.Now != DeskSession.Phase.Seal;
            float y = bottom;
            const float Gap = 14f;
            for (int i = Mathf.Min(transcript.Count, MaxLines) - 1; i >= 0; i--)
            {
                var v = pool[i];
                if (v.Line == null) continue;
                if (v.Rate > 0f && v.T.maxVisibleCharacters < v.Total)
                    v.T.maxVisibleCharacters = Mathf.Min(v.Total, (int)(v.Start + (Time.unscaledTime - v.ShownAt) * v.Rate));
                y += v.H;
                v.Rt.anchoredPosition = new Vector2(0f, y);
                float age = Time.unscaledTime - v.ShownAt;
                float fade = v.Rate > 0f ? 1f : Mathf.Clamp01(age / (SettingsService.Current.ReducedMotion ? 0.15f : 0.35f));
                // older lines dim a little, and anything climbing past the band's top goes
                int fromNewest = transcript.Count - 1 - i;
                float dim = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(fromNewest / 6f));
                float over = y > top ? 0f : 1f;
                float a = showColumn ? fade * dim * over : 0f;
                if (Mathf.Abs(v.G.alpha - a) > 0.002f) v.G.alpha = a;
                y += Gap;
            }
        }

        // =============================================================== the room around the page

        void TickRoom(float udt)
        {
            float t = Time.unscaledTime;
            bool calm = SettingsService.Current.ReducedMotion;
            if (lamp != null) lamp.color = Ink.A(Ink.Gold, 0.20f + (calm ? 0f : 0.025f * Mathf.Sin(t * 1.7f) + 0.015f * Mathf.Sin(t * 4.3f + 1f)));
            if (plateLit > 0f) plateLit = Mathf.MoveTowards(plateLit, 1f, udt / 1.4f);
            if (plateGlow != null) plateGlow.color = Ink.A(Ink.Gold, 0.32f * MenuUi.Ease(plateLit) * (calm ? 1f : 0.85f + 0.15f * Mathf.Sin(t * 1.1f)));
            if (plateText != null) plateText.color = Ink.A(new Color32(0x3A, 0x26, 0x10, 0xFF), 0.35f + 0.6f * MenuUi.Ease(plateLit));
            // Comma: asleep on the roll when they come down, off it at Ishia's word, back on it at the end of the visit
            if (commaImg != null && commaImg.sprite != null)
            {
                // (Chapter 1 only: from then on she keeps to the press, and the Desk is the children's)
                bool one = session.Lesson == DeskLessons.One;
                bool want = one && ((session.Now == DeskSession.Phase.Arrival && session.LineIndex < 3)
                            || (session.Now == DeskSession.Phase.Orphan && session.LineIndex >= 8)
                            || (session.Now == DeskSession.Phase.End && StoryService.Has(StoryBeats.ChapterDone) && lastOrphan));
                commaA = Mathf.MoveTowards(commaA, want ? 1f : 0f, udt / 0.6f);
                var c = commaImg.color; if (Mathf.Abs(c.a - commaA) > 0.002f) { c.a = commaA; commaImg.color = c; }
                commaImg.enabled = commaA > 0.002f;
            }
            if (session.Now == DeskSession.Phase.Orphan) lastOrphan = true;
            else if (session.Now != DeskSession.Phase.End) lastOrphan = false;
            if (shakeRt != null)
            {
                float s = t < shakeUntil && !calm ? (shakeUntil - t) / 0.28f : 0f;
                shakeRt.anchoredPosition = s > 0f ? new Vector2(Mathf.Sin(t * 91f) * 5f * s, Mathf.Cos(t * 77f) * 4f * s) : Vector2.zero;
            }
            // the keys' line, written only when what it says changes (never a new string per frame)
            int hk = ((int)session.Now * 2 + (StampBusy ? 1 : 0)) * 2 + (Tracing ? 1 : 0);
            if (hk == hintKey) return;
            hintKey = hk;
            string k = KeyName();
            hint.text = session.Now switch
            {
                DeskSession.Phase.Review => Tracing ? $"UP, DOWN  ·  LINE      LEFT, RIGHT  ·  COMPARE      {k}  ·  WRITE IT BESIDE      ESC  ·  CLIMB BACK UP"
                                                    : $"ARROWS  ·  CHOOSE      {k}  ·  DO IT      ESC  ·  CLIMB BACK UP",
                DeskSession.Phase.Seal => StampBusy ? "" : $"HOLD {k}  ·  PRESS THE SEAL      ESC  ·  CLIMB BACK UP",
                DeskSession.Phase.End => $"{k}  ·  CLIMB BACK UP",
                _ => $"{k}  ·  GO ON      ESC  ·  CLIMB BACK UP",
            };
        }
        bool lastOrphan;

        static string KeyName()
        {
            string k = GameControls.KeyShort("interact");
            return string.IsNullOrEmpty(k) ? "E" : k;
        }

        // =============================================================== the reading

        int FirstUndecided()
        {
            if (Tracing) return FirstUntraced();
            var r = session.Review;
            for (int i = 0; i < r.Count; i++) if (r.MarkOf(i) == Review.Mark.Unread) return i;
            return r.Count;
        }

        void TickReview(bool ready)
        {
            if (Tracing) { TickTrace(ready); return; }
            if (!ready) return;
            Nav(out int v, out int h);
            int n = session.Review.Count;
            bool moved = false;
            if (v != 0) { selRow = Mathf.Clamp(selRow + v, 0, n); moved = true; }
            if (h != 0 && selRow < n) { selAct = Mathf.Clamp(selAct + h, 0, 2); moved = true; }
            if (moved) Layout();
            if (ConfirmPressed()) Act();
        }

        /// <summary>Do the chosen thing in the reading: ask, press or strike the chosen change, or send the page back.</summary>
        void Act()
        {
            var r = session.Review;
            if (selRow >= r.Count) { Send(); return; }
            Do(selRow, selAct);
        }

        /// <summary>QA and the pointer: act on one change (0 ask where from, 1 press, 2 strike).</summary>
        public void Do(int row, int act)
        {
            if (session == null || session.Now != DeskSession.Phase.Review) return;
            if (Tracing) { DoTrace(row, act); return; }
            var r = session.Review;
            if (row < 0 || row >= r.Count) return;
            selRow = row; selAct = act;
            if (act == 0) r.Ask(row);
            else
            {
                if (act == 1) r.Press(row);
                else r.Strike(row);
                // on to the next change still to decide, ready to ask about it
                int next = FirstUndecided();
                if (next != selRow) { selRow = next; selAct = 0; }
            }
            Layout();
        }

        /// <summary>QA and the pointer: hand the page back (only once every change is pressed or struck).</summary>
        public bool Send()
        {
            if (session == null || session.Now != DeskSession.Phase.Review) return false;
            if (Tracing ? !session.Trace.AllTraced : !session.Review.AllDecided)
            {
                selRow = FirstUndecided(); selAct = 0; nudge = true;
                Layout();
                return false;
            }
            bool ok = session.Submit();
            Debug.Log($"[Ochrebound] desk: the page goes back ({session.LastVerdict}, reading {(Tracing ? session.Trace.Readings : session.Review.Readings)})");
            Drain(); Follow();
            return ok;
        }

        // =============================================================== the seal

        bool StampBusy => stampAt >= 0f && Time.unscaledTime - stampAt < 0.9f;

        void TickSeal(bool ready, float udt)
        {
            bool held = ready && ConfirmHeld();
            if (!held) holdArmed = true;            // the key that brought the seal up has to be let go first
            held &= holdArmed;
            hold = Mathf.MoveTowards(hold, held ? 1f : 0f, udt / (held ? 0.85f : 0.4f));
            if (sealRing != null) sealRing.fillAmount = hold;
            if (hold >= 1f) PressSeal();
        }

        /// <summary>QA: press the seal at once (in play it is held down until the print goes in).</summary>
        public bool PressSeal()
        {
            if (session == null || session.Now != DeskSession.Phase.Seal || StampBusy) return false;
            hold = 0f;
            stampAt = Time.unscaledTime;
            shakeUntil = Time.unscaledTime + 0.28f;
            session.PressSeal();
            Drain();
            Debug.Log("[Ochrebound] desk: the Proof-Seal goes down on a true page");
            Follow();
            return true;
        }

        void TickStamp(float udt)
        {
            if (sealPrint == null) return;
            var now = session.Now;
            bool sealed_ = session.SealPressed || StoryService.Has(session.Lesson.Done);
            bool showSeal = now == DeskSession.Phase.Seal || ((now == DeskSession.Phase.Sealed || now == DeskSession.Phase.Orphan || now == DeskSession.Phase.Revisit || now == DeskSession.Phase.End) && sealed_);
            sealRt.gameObject.SetActive(showSeal);
            if (!showSeal) return;
            float t = Time.unscaledTime;
            bool calm = SettingsService.Current.ReducedMotion;
            // the print presses in: a little large, then down onto the vellum, and it stays
            float u = stampAt >= 0f ? Mathf.Clamp01((t - stampAt) / (calm ? 0.12f : 0.34f)) : (sealed_ ? 1f : 0f);
            float e = 1f - (1f - u) * (1f - u);
            sealPrint.color = Ink.A(Color.white, 0.94f * e);
            float sc = Mathf.Lerp(calm ? 1f : 1.5f, 1f, e);
            sealPrint.rectTransform.localScale = new Vector3(sc, sc, 1f);
            sealGhost.color = Ink.A(Ink.Brown, now == DeskSession.Phase.Seal && !session.SealPressed ? 0.14f + 0.08f * hold : 0f);
            sealRing.enabled = now == DeskSession.Phase.Seal && !session.SealPressed;
            float words = stampAt >= 0f ? Mathf.Clamp01((t - stampAt - 0.3f) / 0.5f) : (sealed_ ? 1f : 0f);
            bool corner = now == DeskSession.Phase.Orphan || now == DeskSession.Phase.Revisit || now == DeskSession.Phase.End;
            sealTitle.color = Ink.A(Ink.Rubric, corner ? 0f : words);
            sealLine.color = Ink.A(Ink.Brown, corner ? 0f : 0.92f * words);
            // after the seal it moves up out of the way of the words, and to the vellum's corner for the rest of the visit
            Vector2 at = now == DeskSession.Phase.Seal ? sealHome : now == DeskSession.Phase.Sealed ? new Vector2(0f, -36f) : new Vector2(CW * 0.5f - 46f, 8f);
            float scale = now == DeskSession.Phase.Seal ? 1f : now == DeskSession.Phase.Sealed ? 0.72f : 0.42f;
            float k = calm || snapSeal ? 1f : 1f - Mathf.Exp(-udt * 6f);
            snapSeal = false;
            sealRt.anchoredPosition = Vector2.Lerp(sealRt.anchoredPosition, at, k);
            float cs = Mathf.Lerp(sealRt.localScale.x, scale, k);
            sealRt.localScale = new Vector3(cs, cs, 1f);
        }

        // =============================================================== layout of the page for the phase

        void Layout()
        {
            if (!built || session == null) return;
            var now = session.Now;
            bool review = now == DeskSession.Phase.Review;
            bool page = review || now == DeskSession.Phase.Answer || now == DeskSession.Phase.Seal;
            reviewRt.gameObject.SetActive(page);
            if (!page) return;
            if (Tracing) { LayoutTrace(review); return; }
            var r = session.Review;
            var p = r.Proposal;
            pageTitle.text = p.Title;
            if (sendWord.text != SendWords) sendWord.text = SendWords;

            // the page: as written while it is read; as it came back afterwards (what was pressed in the Desk's ink, and
            // the line behind a wrong verdict underlined in rubric)
            var sb = new System.Text.StringBuilder(256);
            var lines = review ? p.Page : r.Result();
            int culprit = review ? -1 : r.Culprit();
            int culpritLine = culprit >= 0 ? System.Array.IndexOf(p.Page, p.Changes[culprit].Before) : -1;
            var pressed = r.Pressed();
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                bool changed = false;
                if (!review) foreach (var c in p.Changes) if (pressed.Contains(c.Id) && lines[i] == c.After) changed = true;
                if (i == culpritLine) sb.Append("<u><color=").Append(RubricHex).Append('>').Append(lines[i]).Append("</color></u>");
                else if (changed) sb.Append("<color=#221D2B>").Append(lines[i]).Append("</color>");
                else sb.Append(lines[i]);
            }
            pageLines.text = sb.ToString();
            pageLines.color = review ? Ink.A(Ink.Black, 0.86f) : Ink.A(Ink.Brown, 0.95f);
            // four changes (Chapter 4 on) under a five-line page: the same vellum, set a little closer
            bool dense = r.Count > 3;
            pageLines.lineSpacing = dense ? 3f : 10f;
            float ph = pageLines.GetPreferredValues(pageLines.text, CW - 80f, 0f).y;
            var plr = (RectTransform)pageLines.transform; plr.sizeDelta = new Vector2(CW - 80f, ph);
            ((RectTransform)pageRule.transform).sizeDelta = new Vector2(2f, ph);
            float y = -40f - ph - 14f;

            reviewHint.gameObject.SetActive(review);
            for (int i = 0; i < rows.Count; i++) rows[i].Rt.gameObject.SetActive(review && i < r.Count);
            sendWord.gameObject.SetActive(review);
            sendNote.gameObject.SetActive(review);
            if (!review) return;

            reviewHint.text = r.Readings == 1 ? session.Lesson.ReviewHint : "The same changes again. What you asked is still answered.";
            ((RectTransform)reviewHint.transform).anchoredPosition = new Vector2(0f, y);
            y -= dense ? 34f : 40f;
            for (int i = 0; i < rows.Count && i < r.Count; i++) y = LayoutRow(i, y) - (dense ? 5f : 10f);
            var sr = (RectTransform)sendWord.transform;
            sr.anchoredPosition = new Vector2(48f, y - 6f);
            bool sendSel = selRow >= r.Count;
            sendWord.color = r.AllDecided ? (sendSel ? Ink.Rubric : Ink.A(Ink.Black, 0.85f)) : Ink.A(Ink.Brown, sendSel ? 0.7f : 0.42f);
            sendWord.ForceMeshUpdate();
            ((RectTransform)sendRule.transform).sizeDelta = new Vector2(sendSel ? sendWord.preferredWidth : 0f, 8f);
            if (r.AllDecided) nudge = false;
            sendNote.text = r.AllDecided ? "The page goes back with only what you pressed." : nudge ? "Press or strike every change first." : "";
            ((RectTransform)sendNote.transform).anchoredPosition = new Vector2(48f, y - 42f);
        }

        float LayoutRow(int i, float y)
        {
            var r = session.Review;
            var c = r.Proposal.Changes[i];
            var v = rows[i];
            bool sel = i == selRow;
            var mark = r.MarkOf(i);
            v.Rt.anchoredPosition = new Vector2(0f, y);
            float ry = 0f;
            v.Sel.enabled = sel;
            v.After.text = c.After;
            v.After.color = mark == Review.Mark.Struck ? Ink.A(Ink.Brown, 0.5f) : DeskInk;
            float ah = v.After.GetPreferredValues(c.After, CW - 150f, 0f).y;
            ((RectTransform)v.After.transform).anchoredPosition = new Vector2(48f, ry);
            ((RectTransform)v.After.transform).sizeDelta = new Vector2(CW - 150f, ah);
            v.After.ForceMeshUpdate();
            var strk = (RectTransform)v.Strike.transform;
            v.Strike.enabled = mark == Review.Mark.Struck;
            strk.anchoredPosition = new Vector2(44f, ry - ah * 0.55f);
            strk.sizeDelta = new Vector2(v.After.preferredWidth + 10f, 8f);
            v.Print.enabled = mark == Review.Mark.Pressed;
            ((RectTransform)v.Print.transform).anchoredPosition = new Vector2(CW - 70f, ry + 8f);
            ry -= ah + 4f;
            v.Before.gameObject.SetActive(sel); v.Why.gameObject.SetActive(sel);
            v.From.gameObject.SetActive(sel && r.Asked(i));
            for (int a = 0; a < 3; a++) v.Acts[a].gameObject.SetActive(sel);
            if (sel)
            {
                v.Before.text = "As written: " + c.Before;
                float bh = v.Before.GetPreferredValues(v.Before.text, CW - 100f, 0f).y;
                Place(v.Before, 48f, ry, CW - 100f, bh); ry -= bh + 4f;
                v.Why.text = c.Why;
                float wh = v.Why.GetPreferredValues(c.Why, CW - 100f, 0f).y;
                Place(v.Why, 48f, ry, CW - 100f, wh); ry -= wh + 4f;
                if (r.Asked(i))
                {
                    v.From.text = "Where from: " + c.From;
                    float fh = v.From.GetPreferredValues(v.From.text, CW - 100f, 0f).y;
                    Place(v.From, 48f, ry, CW - 100f, fh); ry -= fh + 6f;
                }
                ry -= 6f;
                float ax = 48f;
                for (int a = 0; a < 3; a++)
                {
                    var t = v.Acts[a];
                    if (t.text != ActWords[a]) t.text = ActWords[a];
                    bool on = a == selAct;
                    bool done = (a == 0 && r.Asked(i)) || (a == 1 && mark == Review.Mark.Pressed) || (a == 2 && mark == Review.Mark.Struck);
                    t.color = on ? Ink.Rubric : done ? Ink.A(Ink.Brown, 0.62f) : Ink.A(Ink.Black, 0.8f);
                    t.ForceMeshUpdate();
                    float w = t.preferredWidth;
                    Place(t, ax, ry, w + 6f, 30f);
                    var rr = (RectTransform)v.ActRules[a].transform;
                    rr.sizeDelta = new Vector2(on ? w : 0f, 8f);
                    ax += w + 54f;
                }
                ry -= 36f;
            }
            v.Rt.sizeDelta = new Vector2(CW, -ry);
            ((RectTransform)v.Sel.transform).sizeDelta = new Vector2(3f, -ry - 6f);
            return y + ry;
        }

        static void Place(TextMeshProUGUI t, float x, float y, float w, float h)
        {
            var rt = (RectTransform)t.transform;
            rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        }

        // =============================================================== building the cellar

        void Build()
        {
            built = true;
            var style = MenuStyle.Load();
            serif = style != null ? style.Serif : null;
            italic = style != null ? style.SerifItalic : null;

            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 415;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            gameObject.layer = 5;

            var root = MenuUi.Stretch(MenuUi.Rect("Cellar", transform));
            group = root.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f;

            var dark = MenuUi.Stretch((RectTransform)MenuUi.Raw(root, "Dark", Texture2D.whiteTexture, Ink.A(Ink.Night, 0.97f)).transform);
            MenuUi.HitArea(dark, null, ClickConfirm);
            var stone = MenuUi.Raw(root, "Stone", Ink.Paper(), new Color(0.42f, 0.30f, 0.20f, 0.10f));
            MenuUi.Stretch((RectTransform)stone.transform); stone.uvRect = new Rect(0, 0, 1920f / 256f * 0.5f, 1080f / 256f * 0.5f);
            lamp = MenuUi.Raw(root, "Lamp", Ink.Radial(), Ink.A(Ink.Gold, 0.2f));
            MenuUi.At((RectTransform)lamp.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(2100f, 1500f));
            var shadow = MenuUi.Raw(root, "Desk shadow", Ink.Radial(), Ink.A(Color.black, 0.55f));
            MenuUi.At((RectTransform)shadow.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(VW + 420f, VH + 360f));

            shakeRt = MenuUi.Stretch(MenuUi.Rect("Desk", root));
            var desk = shakeRt;
            var brass = BrassTexture();
            // the posts either side of the roll, the two rollers, their knobs
            for (int s = -1; s <= 1; s += 2)
            {
                var post = MenuUi.Raw(desk, s < 0 ? "Left post" : "Right post", brass, Color.white);
                var pr = MenuUi.At((RectTransform)post.transform, new Vector2(0.5f, 0.5f), new Vector2(s * (VW * 0.5f + 22f), 18f), new Vector2(VH + 110f, 26f));
                pr.pivot = new Vector2(0.5f, 0.5f); pr.anchoredPosition = new Vector2(s * (VW * 0.5f + 22f), 18f);
                pr.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            vellum = MenuUi.At(MenuUi.Rect("Vellum", desk), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(VW, VH));
            vellum.pivot = new Vector2(0.5f, 0.5f); vellum.anchoredPosition = new Vector2(0f, 18f);
            var paper = MenuUi.Stretch((RectTransform)MenuUi.Raw(vellum, "Paper", Ink.Paper(), Ink.A(Ink.Vellum, 0.985f)).transform);
            paper.GetComponent<RawImage>().uvRect = new Rect(0, 0, VW / 256f, VH / 256f);
            var warm = MenuUi.Raw(vellum, "Warmth", Ink.Radial(), Ink.A(Ink.Gold, 0.16f));
            MenuUi.Stretch((RectTransform)warm.transform);
            for (int s = -1; s <= 1; s += 2)
            {
                var roller = MenuUi.Raw(desk, s > 0 ? "Top roller" : "Bottom roller", brass, Color.white);
                var rr = MenuUi.At((RectTransform)roller.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(VW + 96f, 50f));
                rr.pivot = new Vector2(0.5f, 0.5f); rr.anchoredPosition = new Vector2(0f, 18f + s * (VH * 0.5f + 12f));
                for (int e = -1; e <= 1; e += 2)
                {
                    var knob = MenuUi.Raw(desk, "Knob", Ink.Radial(), Brass);
                    var kr = MenuUi.At((RectTransform)knob.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f));
                    kr.pivot = new Vector2(0.5f, 0.5f); kr.anchoredPosition = new Vector2(e * (VW * 0.5f + 60f), 18f + s * (VH * 0.5f + 12f));
                }
            }

            // Comma, asleep on the top roller (her own resting drawing from the street's flipbook)
            var cat = CommaCat.Day;
            if (cat != null && cat.Frames != null && cat.LoopStarts != null && cat.Frames.Length > 0 && cat.LoopStarts.Length > cat.SleepLoop)
            {
                var sp = cat.Frames[Mathf.Clamp(cat.LoopStarts[cat.SleepLoop], 0, cat.Frames.Length - 1)];
                if (sp != null)
                {
                    var cr = MenuUi.Rect("Comma", desk);
                    commaImg = cr.gameObject.AddComponent<Image>(); commaImg.sprite = sp; commaImg.preserveAspect = true; commaImg.raycastTarget = false;
                    float aspect = sp.rect.width / Mathf.Max(1f, sp.rect.height);
                    float h = 150f;
                    cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f); cr.pivot = new Vector2(0.5f, 0f);
                    cr.sizeDelta = new Vector2(h * aspect, h);
                    cr.anchoredPosition = new Vector2(VW * 0.5f - 190f, 18f + VH * 0.5f + 22f);
                    commaImg.color = new Color(1f, 1f, 1f, 0f); commaImg.enabled = false;
                }
            }

            // the brass plate under the roll, with Idris's line cut into it
            var plate = MenuUi.Raw(desk, "Plate", brass, Color.white);
            var plr = MenuUi.At((RectTransform)plate.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 48f));
            plr.pivot = new Vector2(0.5f, 0.5f); plr.anchoredPosition = new Vector2(0f, 18f - VH * 0.5f - 74f);
            plateGlow = MenuUi.Raw(desk, "Plate glow", Ink.Radial(), Ink.A(Ink.Gold, 0f));
            var pgr = MenuUi.At((RectTransform)plateGlow.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 150f));
            pgr.pivot = new Vector2(0.5f, 0.5f); pgr.anchoredPosition = plr.anchoredPosition;
            plateGlow.transform.SetSiblingIndex(plate.transform.GetSiblingIndex());
            plateText = MenuUi.Text(plate.transform, "Engraving", serif, TypeRole.Label, Ink.A(Ink.Black, 0.5f), TextAlignmentOptions.Center);
            plateText.characterSpacing = 10f;
            string frameLine = "";
            foreach (var l in DeskChapter.Arrival) if (l.Who == Who.Frame) frameLine = l.Text;
            plateText.text = frameLine.ToUpperInvariant();
            MenuUi.Stretch((RectTransform)plateText.transform);

            heading = MenuUi.Text(root, "Heading", serif, TypeRole.Label, Ink.A(Ink.Gold, 0.72f), TextAlignmentOptions.Center);
            heading.characterSpacing = 26f;
            MenuUi.At((RectTransform)heading.transform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(900f, 30f));
            hint = MenuUi.Text(root, "Hint", serif, TypeRole.Label, Ink.A(Ink.Vellum, 0.62f), TextAlignmentOptions.BottomRight);
            hint.characterSpacing = 14f;
            MenuUi.At((RectTransform)hint.transform, new Vector2(1f, 0f), new Vector2(-44f, 26f), new Vector2(1400f, 24f));

            content = MenuUi.Rect("Writing", vellum);
            content.anchorMin = content.anchorMax = new Vector2(0f, 1f); content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = new Vector2(PadX, -PadTop); content.sizeDelta = new Vector2(CW, CH);

            for (int i = 0; i < MaxLines; i++)
            {
                var rt = MenuUi.Rect("Line " + i, content);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
                var g = rt.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f;
                var t = MenuUi.Text(rt, "Text", italic, TypeRole.Body, Ink.Black, TextAlignmentOptions.TopLeft);
                t.textWrappingMode = TextWrappingModes.Normal; t.lineSpacing = -2f;
                var tr = (RectTransform)t.transform; tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f); tr.pivot = new Vector2(0f, 1f);
                var bar = MenuUi.Raw(rt, "Ochre rule", Texture2D.whiteTexture, Ink.A(Ink.Ochre, 0.75f));
                var br = (RectTransform)bar.transform; br.anchorMin = br.anchorMax = new Vector2(0f, 1f); br.pivot = new Vector2(0f, 1f); br.anchoredPosition = new Vector2(8f, -4f);
                rt.gameObject.SetActive(false);
                pool.Add(new LineView { Rt = rt, G = g, T = t, Bar = bar });
            }

            BuildReview();
            BuildSeal();
            canvas.enabled = false;
        }

        void BuildReview()
        {
            reviewRt = MenuUi.Rect("Reading", content);
            reviewRt.anchorMin = reviewRt.anchorMax = new Vector2(0f, 1f); reviewRt.pivot = new Vector2(0f, 1f);
            reviewRt.anchoredPosition = Vector2.zero; reviewRt.sizeDelta = new Vector2(CW, CH);

            pageTitle = MenuUi.Text(reviewRt, "Title", italic, TypeRole.Body, Ink.Rubric, TextAlignmentOptions.Top);
            Place(pageTitle, 0f, 0f, CW, 30f); Anchor(pageTitle.rectTransform);
            pageRule = MenuUi.Raw(reviewRt, "Page rule", Texture2D.whiteTexture, Ink.A(Ink.Black, 0.22f));
            var prr = (RectTransform)pageRule.transform; Anchor(prr); prr.anchoredPosition = new Vector2(48f, -40f);
            pageLines = MenuUi.Text(reviewRt, "Page", serif, TypeRole.Body, Ink.Black, TextAlignmentOptions.TopLeft);
            pageLines.textWrappingMode = TextWrappingModes.Normal; pageLines.lineSpacing = 10f;
            Anchor(pageLines.rectTransform); pageLines.rectTransform.anchoredPosition = new Vector2(66f, -40f);

            reviewHint = MenuUi.Text(reviewRt, "How to read", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.9f), TextAlignmentOptions.TopLeft);
            reviewHint.textWrappingMode = TextWrappingModes.Normal; Anchor(reviewHint.rectTransform);
            reviewHint.rectTransform.sizeDelta = new Vector2(CW, 30f);

            var thumb = Ink.Thumbprint();
            int most = 0;
            foreach (var l in DeskLessons.All)
                most = Mathf.Max(most, l.Proposal != null ? l.Proposal.Changes.Length : l.Provenance != null ? l.Provenance.Lines.Length : 0);
            for (int i = 0; i < most; i++)
            {
                var v = new RowView();
                v.Rt = MenuUi.Rect("Change " + i, reviewRt); Anchor(v.Rt);
                int row = i;
                v.Sel = MenuUi.Raw(v.Rt, "Chosen", Texture2D.whiteTexture, Ink.A(Ink.Rubric, 0.7f));
                Anchor((RectTransform)v.Sel.transform); ((RectTransform)v.Sel.transform).anchoredPosition = new Vector2(26f, -2f);
                v.After = Txt(v.Rt, "Proposed", serif, TypeRole.Body, DeskInk);
                MenuUi.HitArea((RectTransform)v.After.transform, () => { if (selRow != row) { selRow = row; Layout(); } }, () => { selRow = row; Layout(); });
                v.Before = Txt(v.Rt, "As written", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.72f));
                v.Why = Txt(v.Rt, "Why", italic, TypeRole.Secondary, Ink.A(Ink.Black, 0.86f));
                v.From = Txt(v.Rt, "Where from", italic, TypeRole.Secondary, Ink.Rubric);
                for (int a = 0; a < 3; a++)
                {
                    var t = Txt(v.Rt, ActNames[a], serif, TypeRole.Label, Ink.Black);
                    t.textWrappingMode = TextWrappingModes.NoWrap; t.characterSpacing = 12f; t.text = ActNames[a].ToUpperInvariant();
                    v.Acts[a] = t;
                    var rule = MenuUi.Raw(t.transform, "Rule", Ink.Hairline(), Ink.A(Ink.Rubric, 0.9f));
                    var rr = (RectTransform)rule.transform; rr.anchorMin = rr.anchorMax = new Vector2(0f, 0f); rr.pivot = new Vector2(0f, 0.5f); rr.anchoredPosition = new Vector2(-2f, 2f); rr.sizeDelta = new Vector2(0f, 8f);
                    v.ActRules[a] = rule;
                    int act = a;
                    MenuUi.HitArea((RectTransform)t.transform, () => { if (selRow != row || selAct != act) { selRow = row; selAct = act; Layout(); } }, () => Do(row, act));
                }
                v.Strike = MenuUi.Raw(v.Rt, "Struck", Ink.Hairline(), Ink.A(Ink.Rubric, 0.85f));
                var sr = (RectTransform)v.Strike.transform; sr.anchorMin = sr.anchorMax = new Vector2(0f, 1f); sr.pivot = new Vector2(0f, 0.5f);
                v.Print = MenuUi.Raw(v.Rt, "Pressed", thumb, Ink.A(Color.white, 0.88f));
                var pr = (RectTransform)v.Print.transform; Anchor(pr); pr.sizeDelta = new Vector2(40f, 49f); pr.localRotation = Quaternion.Euler(0f, 0f, -9f + 8f * i);
                rows.Add(v);
            }

            sendWord = MenuUi.Text(reviewRt, "Send", serif, TypeRole.Label, Ink.Black, TextAlignmentOptions.TopLeft);
            sendWord.characterSpacing = 16f; sendWord.text = SendWords;
            Anchor(sendWord.rectTransform); sendWord.rectTransform.sizeDelta = new Vector2(400f, 30f);
            sendRule = MenuUi.Raw(sendWord.transform, "Rule", Ink.Hairline(), Ink.A(Ink.Rubric, 0.9f));
            var sdr = (RectTransform)sendRule.transform; sdr.anchorMin = sdr.anchorMax = new Vector2(0f, 0f); sdr.pivot = new Vector2(0f, 0.5f); sdr.anchoredPosition = new Vector2(-2f, 2f); sdr.sizeDelta = new Vector2(0f, 8f);
            MenuUi.HitArea(sendWord.rectTransform, () => { int n = Tracing ? session.Trace.Count : session.Review.Count; if (selRow != n) { selRow = n; Layout(); } }, () => Send());
            sendNote = MenuUi.Text(reviewRt, "Send note", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.85f), TextAlignmentOptions.TopLeft);
            Anchor(sendNote.rectTransform); sendNote.rectTransform.sizeDelta = new Vector2(CW - 60f, 28f);
            reviewRt.gameObject.SetActive(false);
        }

        TextMeshProUGUI Txt(RectTransform parent, string name, TMP_FontAsset f, TypeRole size, Color c)
        {
            var t = MenuUi.Text(parent, name, f, size, c, TextAlignmentOptions.TopLeft);
            t.textWrappingMode = TextWrappingModes.Normal; t.lineSpacing = -2f;
            Anchor(t.rectTransform);
            return t;
        }

        static void Anchor(RectTransform rt) { rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); }

        void BuildSeal()
        {
            sealRt = MenuUi.Rect("Proof-Seal", content);
            sealRt.anchorMin = sealRt.anchorMax = new Vector2(0.5f, 1f); sealRt.pivot = new Vector2(0.5f, 1f);
            sealHome = new Vector2(0f, -236f);
            sealRt.anchoredPosition = sealHome; sealRt.sizeDelta = new Vector2(CW, 330f);

            var ringTex = RingTexture(160);
            var ringSp = Sprite.Create(ringTex, new Rect(0, 0, ringTex.width, ringTex.height), new Vector2(0.5f, 0.5f));
            ringSp.hideFlags = HideFlags.HideAndDontSave; owned.Add(ringSp);
            var ringRt = MenuUi.Rect("Hold", sealRt);
            sealRing = ringRt.gameObject.AddComponent<Image>(); sealRing.sprite = ringSp; sealRing.raycastTarget = false;
            sealRing.type = Image.Type.Filled; sealRing.fillMethod = Image.FillMethod.Radial360; sealRing.fillOrigin = (int)Image.Origin360.Top; sealRing.fillClockwise = true; sealRing.fillAmount = 0f;
            sealRing.color = Ink.A(Ink.Ochre, 0.85f);
            MenuUi.At(ringRt, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(236f, 236f));

            sealGhost = MenuUi.Raw(sealRt, "Where it goes", Ink.Thumbprint(), Ink.A(Ink.Brown, 0.14f));
            var gr = MenuUi.At((RectTransform)sealGhost.transform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(154f, 188f));
            gr.localRotation = Quaternion.Euler(0f, 0f, -6f);
            sealPrint = MenuUi.Raw(sealRt, "Print", Ink.Thumbprint(), Ink.A(Color.white, 0f));
            var spr = MenuUi.At((RectTransform)sealPrint.transform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(154f, 188f));
            spr.pivot = new Vector2(0.5f, 0.5f); spr.anchoredPosition = new Vector2(0f, -124f);
            spr.localRotation = Quaternion.Euler(0f, 0f, -6f);

            sealTitle = MenuUi.Text(sealRt, "Seal", serif, TypeRole.Label, Ink.Rubric, TextAlignmentOptions.Top);
            sealTitle.characterSpacing = 18f; sealTitle.text = DeskLessons.One.SealTitle.ToUpperInvariant();
            MenuUi.At(sealTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(CW, 30f));
            sealLine = MenuUi.Text(sealRt, "Why", italic, TypeRole.Secondary, Ink.Brown, TextAlignmentOptions.Top);
            sealLine.text = DeskLessons.One.SealLine;
            MenuUi.At(sealLine.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -288f), new Vector2(CW, 30f));
            sealRt.gameObject.SetActive(false);
        }

        // =============================================================== textures

        Texture2D BrassTexture()
        {
            const int H = 64;
            var t = new Texture2D(1, H, TextureFormat.RGBA32, false) { name = "Desk brass", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[H];
            Color dark = new Color32(0x3E, 0x28, 0x0E, 0xFF), mid = new Color32(0xA6, 0x77, 0x31, 0xFF), hi = new Color32(0xF8, 0xDE, 0x9A, 0xFF);
            for (int y = 0; y < H; y++)
            {
                float u = (y + 0.5f) / H;
                float round = Mathf.Sin(u * Mathf.PI);                                   // a cylinder, lit from above
                float spec = Mathf.Exp(-Mathf.Pow((u - 0.70f) / 0.075f, 2f));
                Color c = Color.Lerp(dark, mid, Mathf.Pow(round, 0.7f));
                c = Color.Lerp(c, hi, spec * 0.85f);
                c.a = Mathf.Clamp01(round * 7f);
                px[y] = c;
            }
            t.SetPixels32(px); t.Apply(false, true);
            owned.Add(t);
            return t;
        }

        Texture2D RingTexture(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Desk hold ring", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.9f) / 0.045f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * a));
                }
            t.SetPixels32(px); t.Apply(false, true);
            owned.Add(t);
            return t;
        }
    }
}
