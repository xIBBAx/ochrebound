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
            if (!StoryService.ChapterAvailable) return null;
            if (IsOpen) return Instance;
            if (Instance == null) new GameObject("Listening Desk").AddComponent<ListeningDesk>();
            Instance.Open();
            return Instance;
        }

        // ---- layout (canvas units at 1920 x 1080) ----
        const float VW = 1200f, VH = 800f, PadX = 64f, PadTop = 44f, PadBottom = 44f;
        const float Gap = TypeScale.Gap, Inset = TypeScale.Inset, Space = TypeScale.Space;
        const float Left = Space, Right = 56f;
        float columnTop, columnHeight;
        RectTransform column, actions;
        CanvasGroup writing;
        bool turning;
        RawImage edge, footRule;
        const float CW = VW - 2f * PadX, CH = VH - PadTop - PadBottom;
        const string RubricHex = "#9A3B22";
        static readonly Color DeskInk = Ink.Black;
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
        RawImage lamp;
        Image commaImg;
        float commaA;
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
        RawImage pageRule, sourceRule, sendRule;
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
            ResetColumn();
            turning = false; writing.alpha = 1f;
            lastPhase = session.Now; lastIndex = -1;
            selRow = 0; selAct = 1; hold = 0f; stampAt = -1f; nudge = false; snapSeal = true; hintKey = -1;
            open = true; closingAt = -1f; openedAt = Time.unscaledTime;
            Visits++;
            PlayerInput2D.Lock(this);
            float k = Mathf.Clamp(SettingsService.Current.UiScale, 0.9f, 1.015f);
            scaler.referenceResolution = new Vector2(1920f / k, 1080f / k);
            var lesson = session.Lesson;
            heading.text = session.Now == DeskSession.Phase.Revisit ? "THE LISTENING DESK" : "THE LISTENING DESK  ·  " + lesson.Name.ToUpperInvariant();
            sealTitle.text = lesson.SealTitle.ToUpperInvariant();
            sealLine.text = lesson.SealLine;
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

            if (turning)
            {
                var kb = Keyboard.current;
                var pad = Gamepad.current;
                bool input = (kb != null && kb.anyKey.wasPressedThisFrame) || (pad != null &&
                    (pad.dpad.ReadValue().sqrMagnitude > 0 || pad.buttonSouth.wasPressedThisFrame || pad.leftStick.ReadValue().sqrMagnitude > .36f));
                if (!input) { TickLines(udt); TickRoom(udt); return; }
                TurnLeaf();
            }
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
            if (turning) TurnLeaf();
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
            bool replace = newPhase && (now == DeskSession.Phase.Review || now == DeskSession.Phase.Answer || now == DeskSession.Phase.Seal);
            if (replace)
            {
                // Navigation belongs to the phase, even while the previous ink fades.
                if (session.Now == DeskSession.Phase.Review)
                {
                    selRow = FirstUndecided(); selAct = 0; nudge = false;
                    if (Tracing) BeginTrace();
                }
                if (session.Now == DeskSession.Phase.Seal) { hold = 0f; stampAt = -1f; holdArmed = false; }
                // Fade through blank vellum so a speaker can never share a pixel with a proposal.
                turning = !SettingsService.Current.ReducedMotion && lastIndex >= 0 && writing.alpha > 0f;
                writing.blocksRaycasts = false;
                if (!turning) TurnLeaf();
            }
            else
            {
                if (session.Current != null && (newPhase || session.LineIndex != lastIndex)) Append(session.Current);
                Layout();
            }
            lastPhase = now; lastIndex = session.LineIndex;
        }

        void TurnLeaf()
        {
            turning = false;
            writing.alpha = SettingsService.Current.ReducedMotion ? 1f : 0f;
            ResetColumn();
            if (session.Current != null) Append(session.Current);
            Layout();
            writing.blocksRaycasts = true;
        }

        void ResetColumn()
        {
            transcript.Clear();
            BindColumn(); // also retire all pooled views when there is no next line to bind
            column.gameObject.SetActive(false);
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
            // The inscription is already set in brass. Pick it out there for that story beat.
            if (l.Who == Who.Frame) return;
            column.gameObject.SetActive(true);
            transcript.Add(l);
            if (transcript.Count > MaxLines) transcript.RemoveAt(0);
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
            t.font = l.Who == Who.Room ? italic : serif;
            t.color = l.Who == Who.Room ? Ink.Brown : Ink.Black;
            v.Start = 0f;
            v.Bar.enabled = l.Who == Who.Desk;
            if (l.Who == Who.Kai || l.Who == Who.Ishia)
            {
                string label = (l.Who == Who.Ishia ? "Ishia" : "Kai") + (l.Typed ? " writes:" : ":");
                t.text = $"<color={RubricHex}>{label}</color> {l.Text.TrimStart()}";
                v.Start = label.Length + 1;
            }
            else t.text = l.Text;
            v.H = TypeScale.Stack(t, Left, 0, CW - Left - Space, 0);
            v.Rt.sizeDelta = new Vector2(CW, v.H);
            v.Bar.rectTransform.sizeDelta = new Vector2(2f, v.H - Gap);
        }

        void FinishLine()
        {
            for (int i = 0; i < pool.Count; i++) if (pool[i].Line != null) pool[i].T.maxVisibleCharacters = pool[i].Total;
        }

        void TickLines(float udt)
        {
            if (turning)
            {
                writing.alpha = Mathf.MoveTowards(writing.alpha, 0f, udt / 0.1f);
                if (writing.alpha > 0f) return;
                TurnLeaf();
            }
            writing.alpha = Mathf.MoveTowards(writing.alpha, 1f, udt / 0.16f);
            if (!column.gameObject.activeSelf) return;
            // Scroll by whole lines, from the top down. Keep the last complete page of conversation.
            float used = 0;
            int first = transcript.Count;
            while (first > 0 && used + pool[first - 1].H <= columnHeight)
                used += pool[--first].H + Inset;
            edge.enabled = first > 0;
            float y = 0;
            for (int i = 0; i < transcript.Count; ++i)
            {
                var v = pool[i];
                if (i < first) { v.G.alpha = 0f; continue; }
                float age = Time.unscaledTime - v.ShownAt;
                if (v.Rate > 0f && v.T.maxVisibleCharacters < v.Total)
                    v.T.maxVisibleCharacters = Mathf.Min(v.Total, (int)(v.Start + age * v.Rate));
                v.Rt.anchoredPosition = new Vector2(0, -y);
                v.G.alpha = v.Rate > 0f || SettingsService.Current.ReducedMotion ? 1f : MenuUi.Ease(age / 0.2f);
                y += v.H + Inset;
            }
        }

        // =============================================================== the room around the page

        void TickRoom(float udt)
        {
            float t = Time.unscaledTime;
            bool calm = SettingsService.Current.ReducedMotion;
            if (lamp != null) lamp.color = Ink.A(Ink.Gold, 0.20f + (calm ? 0f : 0.025f * Mathf.Sin(t * 1.7f) + 0.015f * Mathf.Sin(t * 4.3f + 1f)));
            bool inscription = session.Current != null && session.Current.Who == Who.Frame;
            plateText.fontStyle = inscription ? FontStyles.Underline : FontStyles.Normal;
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
                float s = t < shakeUntil && !calm ? (shakeUntil - t) / 0.28f * Ochrebound.Core.Settings.GameSettings.ShakeShare(SettingsService.Current.Shake) : 0f;   // Options: Shake
                shakeRt.anchoredPosition = s > 0f ? new Vector2(Mathf.Sin(t * 91f) * 5f * s, Mathf.Cos(t * 77f) * 4f * s) : Vector2.zero;
            }
            // the keys' line, written only when what it says changes (never a new string per frame)
            int hk = ((int)session.Now * 2 + (StampBusy ? 1 : 0)) * 2 + (Tracing ? 1 : 0);
            bool pad = InputGlyphs.Current == InputGlyphs.Scheme.Gamepad;
            hk = hk * 4 + (pad ? 1 : 0) + (InputGlyphs.PlayStation ? 2 : 0);
            if (hk == hintKey) return;
            hintKey = hk;
            string k = pad ? InputGlyphs.Token("confirm") : KeyName();
            string back = pad ? InputGlyphs.Token("back") : "Esc";
            string move = pad ? "D-pad" : "Arrows";
            hint.text = session.Now switch
            {
                DeskSession.Phase.Review => Tracing ? $"{move} to compare    ·    {k} to write    ·    {back} to leave"
                    : $"{move} to choose    ·    {k} to confirm    ·    {back} to leave",
                DeskSession.Phase.Seal => StampBusy ? "" : $"Hold {k} to press the seal    ·    {back} to leave",
                DeskSession.Phase.End => $"{k} to climb back up",
                _ => $"{k} to continue    ·    {back} to leave",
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
            if (turning) TurnLeaf();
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
            if (turning) TurnLeaf();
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
            if (turning) TurnLeaf();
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
            if (sealPrint == null || turning) return;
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
            sealLine.color = Ink.A(Ink.Brown, corner ? 0f : words);
            // after the seal it moves up out of the way of the words, and to the vellum's corner for the rest of the visit
            if (now == DeskSession.Phase.Sealed) snapSeal = true;
            Vector2 at = now == DeskSession.Phase.Seal ? sealHome : now == DeskSession.Phase.Sealed ? new Vector2(0f, 0f) : new Vector2(CW * 0.5f - 36f, 0f);
            float scale = now == DeskSession.Phase.Seal ? 1f : now == DeskSession.Phase.Sealed ? 1f : 0.32f;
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
            column.gameObject.SetActive(!review && now != DeskSession.Phase.Seal && transcript.Count > 0);
            reviewRt.gameObject.SetActive(page);
            columnTop = now == DeskSession.Phase.Orphan || now == DeskSession.Phase.Revisit || now == DeskSession.Phase.End ? 80 : 0;
            if (page)
            {
                if (Tracing) LayoutTrace(review); else LayoutProposal(review);
                LayoutPage(review);
            }
            if (now == DeskSession.Phase.Sealed)
            {
                float offset = TypeScale.Stack(sealTitle, 0, 248, CW);
                columnTop = TypeScale.Stack(sealLine, 0, offset, CW, Space);
            }
            columnHeight = CH - columnTop;
            MenuUi.At(column, Vector2.up, new Vector2(0, -columnTop), new Vector2(CW, columnHeight));
        }

        void LayoutProposal(bool review)
        {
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
                else if (changed) sb.Append("<color=#2A1C14>").Append(lines[i]).Append("</color>");
                else sb.Append(lines[i]);
            }
            pageLines.text = sb.ToString();
            if (review) reviewHint.text = r.Readings == 1 ? session.Lesson.ReviewHint
                : "Your earlier questions are still answered.";
        }

        // A proofreader's mark connects the selected change to its source, including wrapped lines.
        void MarkOriginal(bool review, float top)
        {
            sourceRule.enabled = false;
            if (!review || Tracing || selRow >= session.Review.Count) return;
            var p = session.Review.Proposal;
            int line = System.Array.IndexOf(p.Page, p.Changes[selRow].Before);
            if (line < 0) return;
            int start = 0;
            for (int i = 0; i < line; i++) start += p.Page[i].Length + 1;
            pageLines.ForceMeshUpdate();
            var info = pageLines.textInfo;
            int end = start + p.Page[line].Length - 1;
            if (end < start || end >= info.characterCount) return;
            float a = info.lineInfo[info.characterInfo[start].lineNumber].ascender;
            float b = info.lineInfo[info.characterInfo[end].lineNumber].descender;
            MenuUi.At(sourceRule.rectTransform, Vector2.up, new Vector2(Gap, a - top),
                new Vector2(TypeScale.Unit, a - b));
            sourceRule.enabled = true;
        }

        // Header, original, instructions, changes and return line occupy disjoint bands.
        // Answer uses exactly the space below the returned page for the new dialogue.
        void LayoutPage(bool review)
        {
            float width = CW - Left * 2;
            float top = TypeScale.Stack(pageTitle, Left, 0, width, Inset);
            pageLines.lineSpacing = 0f;
            pageLines.color = review ? Ink.Black : Ink.Brown;
            float next = TypeScale.Stack(pageLines, Left, top, width, Inset);
            MenuUi.At(pageRule.rectTransform, Vector2.up, new Vector2(Gap, -top),
                new Vector2(2, Mathf.Max(0, next - top - Inset)));
            MarkOriginal(review, top);
            actions.gameObject.SetActive(review);
            reviewHint.gameObject.SetActive(review);
            sendWord.gameObject.SetActive(review);
            sendNote.gameObject.SetActive(review);
            footRule.enabled = review;
            if (!review)
            {
                columnTop = next + Gap;
                sealHome = new Vector2(0, -Mathf.Max(columnTop, (CH + columnTop - 244) * .5f));
                return;
            }

            int count = Tracing ? session.Trace.Count : session.Review.Count;
            bool done = Tracing ? session.Trace.AllTraced : session.Review.AllDecided;
            if (done) nudge = false;
            bool chosen = selRow >= count;
            sendWord.color = chosen ? Ink.Rubric : done ? Ink.Black : Ink.Brown;
            sendNote.text = !nudge ? "" : Tracing ? "Give each line a source first." : "Press or strike each change first.";
            float wordW = Mathf.Ceil(sendWord.preferredWidth) + Gap;
            float noteX = Left + wordW + Space;
            float footer = CH - Mathf.Max(TypeScale.Height(sendWord, wordW), TypeScale.Height(sendNote, CW - noteX));
            TypeScale.Stack(sendWord, Left, footer, wordW);
            TypeScale.Stack(sendNote, noteX, footer, CW - noteX);
            sendRule.rectTransform.sizeDelta = new Vector2(chosen ? wordW : 0, Gap);
            MenuUi.At(footRule.rectTransform, Vector2.up, new Vector2(Left, Inset - footer), new Vector2(96, Gap));
            float start = TypeScale.Stack(reviewHint, Left, next, width, Inset);
            float available = footer - Space - start;
            MenuUi.At(actions, Vector2.up, new Vector2(0, -start), new Vector2(CW, available));

            // Measure before placing. Scroll whole rows into view if a future lesson needs more space.
            float height = 0;
            for (int i = 0; i < rows.Count; ++i)
            {
                rows[i].Rt.gameObject.SetActive(i < count);
                if (i >= count) continue;
                float h = Tracing ? LayoutTraceRow(i) : LayoutRow(i);
                rows[i].Rt.sizeDelta = new Vector2(CW, h);
                rows[i].Sel.rectTransform.sizeDelta = new Vector2(2, h - 4);
                height += h + Gap;
            }
            int first = 0;
            while (height - Gap > available && first < Mathf.Min(selRow, count - 1))
                height -= rows[first++].Rt.sizeDelta.y + Gap;
            float y = 0;
            float spacing = Mathf.Clamp(Gap + Mathf.Floor((available - height) / (4 * count)) * 4, Gap, Space);
            for (int i = 0; i < count; ++i)
            {
                var rt = rows[i].Rt;
                bool visible = i >= first && y + rt.sizeDelta.y <= available;
                rt.gameObject.SetActive(visible);
                if (!visible) continue;
                rt.anchoredPosition = new Vector2(0, -y);
                y += rt.sizeDelta.y + spacing;
            }
        }

        RowView PrepareRow(int i, string text)
        {
            var v = rows[i];
            bool sel = i == selRow;
            v.Sel.enabled = sel;
            v.Strike.enabled = v.Print.enabled = false;
            v.After.text = text;
            v.After.color = DeskInk;
            v.Why.gameObject.SetActive(sel);
            v.Before.gameObject.SetActive(sel);
            for (int a = 0; a < 3; ++a) v.Acts[a].gameObject.SetActive(sel);
            return v;
        }

        float LayoutRow(int i)
        {
            var r = session.Review;
            var c = r.Proposal.Changes[i];
            var v = PrepareRow(i, c.After);
            var mark = r.MarkOf(i);
            float width = CW - Left - Right;
            float y = TypeScale.Stack(v.After, Left, 0, width, 0);
            v.Strike.enabled = mark == Review.Mark.Struck;
            v.Strike.rectTransform.anchoredPosition = new Vector2(Left - 4, -y * .55f);
            v.Strike.rectTransform.sizeDelta = new Vector2(Mathf.Min(width, v.After.preferredWidth) + Gap, Gap);
            v.Print.enabled = mark == Review.Mark.Pressed;
            v.Print.rectTransform.anchoredPosition = new Vector2(CW - Right, Gap);
            v.From.gameObject.SetActive(i == selRow && r.Asked(i));
            if (i != selRow) return y;
            // When the original is already visible above, the margin mark makes a second copy redundant.
            bool needsOriginal = System.Array.IndexOf(r.Proposal.Page, c.Before) < 0;
            v.Before.gameObject.SetActive(needsOriginal);
            if (needsOriginal)
            {
                v.Before.text = "As written: " + c.Before;
                y = TypeScale.Stack(v.Before, Left, y + TypeScale.Unit, width, 0);
            }
            v.Why.text = c.Why;
            y = TypeScale.Stack(v.Why, Left, y + TypeScale.Unit, width, TypeScale.Unit);
            if (r.Asked(i))
            {
                v.From.color = Ink.Rubric;
                v.From.text = "Where from: " + c.From;
                y = TypeScale.Stack(v.From, Left, y, width, 4);
            }
            return ActionLine(v, Left, y + Gap, null);
        }

        float ActionLine(RowView v, float x, float top, string source)
        {
            float bottom = top;
            for (int a = 0; a < 3; ++a)
            {
                var t = v.Acts[a];
                t.text = source == null ? ActWords[a] : a == 1 ? source : TraceActs[a];
                t.color = a == selAct ? Ink.Rubric : Ink.Black;
                float w = Mathf.Ceil(t.preferredWidth) + Gap;
                bottom = Mathf.Max(bottom, TypeScale.Stack(t, x, top, w, Gap));
                v.ActRules[a].rectTransform.sizeDelta = new Vector2(a == selAct ? w - Gap : 0, Gap);
                x += w + (source == null ? Space * 2 : Inset);
            }
            return bottom;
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

            var dark = MenuUi.Stretch((RectTransform)MenuUi.Raw(root, "Dark", Texture2D.whiteTexture, Ink.Night).transform);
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
            var plr = MenuUi.At((RectTransform)plate.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(856f, 60f));
            plr.pivot = new Vector2(0.5f, 0.5f); plr.anchoredPosition = new Vector2(0f, 18f - VH * 0.5f - 76f);
            // A brushed bed between the rolled lips keeps a constant backing under the engraving.
            var bed = MenuUi.Raw(plr, "Brushed brass", Texture2D.whiteTexture, new Color32(0xDC, 0xB3, 0x6C, 0xE0));
            MenuUi.At(bed.rectTransform, Vector2.one * .5f, Vector2.zero, new Vector2(852, 44));
            foreach (float side in new[] { -1f, 1f })
            {
                var rivet = MenuUi.Raw(plr, "Pin", Ink.Radial(), Ink.Brown);
                MenuUi.At(rivet.rectTransform, Vector2.one * .5f, new Vector2(400 * side, 0), new Vector2(14, 14));
            }
            plateText = MenuUi.Text(plate.transform, "Engraving", serif, TypeRole.Label, Ink.Black, TextAlignmentOptions.Center);
            string frameLine = "";
            foreach (var l in DeskChapter.Arrival) if (l.Who == Who.Frame) frameLine = l.Text;
            plateText.text = frameLine.ToUpperInvariant();
            MenuUi.Stretch((RectTransform)plateText.transform);

            heading = MenuUi.Text(root, "Heading", serif, TypeRole.Label, Ink.Vellum, TextAlignmentOptions.Center);
            heading.characterSpacing = 18f;
            MenuUi.At(heading.rectTransform, new Vector2(.5f, 1f), new Vector2(0, -24), new Vector2(VW, 36));
            hint = MenuUi.Text(root, "Hint", serif, TypeRole.Secondary, Ink.Vellum, TextAlignmentOptions.Center);
            MenuUi.At(hint.rectTransform, new Vector2(.5f, 0), new Vector2(0, 12), new Vector2(VW, 32));

            content = MenuUi.Rect("Writing", vellum);
            content.anchorMin = content.anchorMax = new Vector2(0f, 1f); content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = new Vector2(PadX, -PadTop); content.sizeDelta = new Vector2(CW, CH);

            writing = content.gameObject.AddComponent<CanvasGroup>();
            column = MenuUi.At(MenuUi.Rect("Column", content), Vector2.up, Vector2.zero, new Vector2(CW, CH));
            edge = MenuUi.Raw(column, "Earlier lines", Ink.Hairline(), Ink.Brown);
            MenuUi.At(edge.rectTransform, Vector2.up, new Vector2(Left, 12), new Vector2(96, 8));
            edge.enabled = false;
            for (int i = 0; i < MaxLines; i++)
            {
                var rt = MenuUi.Rect("Line " + i, column);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
                var g = rt.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f;
                var t = MenuUi.Text(rt, "Text", italic, TypeRole.Body, Ink.Black, TextAlignmentOptions.TopLeft);
                t.textWrappingMode = TextWrappingModes.Normal;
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

            pageTitle = MenuUi.Text(reviewRt, "Title", italic, TypeRole.Body, Ink.Rubric);
            pageTitle.textWrappingMode = TextWrappingModes.Normal;
            Anchor(pageTitle.rectTransform);
            pageRule = MenuUi.Raw(reviewRt, "Page rule", Texture2D.whiteTexture, Ink.A(Ink.Black, 0.22f));
            var prr = (RectTransform)pageRule.transform; Anchor(prr); prr.anchoredPosition = new Vector2(48f, -40f);
            sourceRule = MenuUi.Raw(reviewRt, "Original line", Texture2D.whiteTexture, Ink.Rubric);
            sourceRule.raycastTarget = false;
            pageLines = MenuUi.Text(reviewRt, "Page", serif, TypeRole.Body, Ink.Black, TextAlignmentOptions.TopLeft);
            pageLines.textWrappingMode = TextWrappingModes.Normal; pageLines.lineSpacing = 0;
            Anchor(pageLines.rectTransform); pageLines.rectTransform.anchoredPosition = new Vector2(66f, -40f);

            reviewHint = MenuUi.Text(reviewRt, "How to read", italic, TypeRole.Secondary, Ink.Brown, TextAlignmentOptions.TopLeft);
            reviewHint.textWrappingMode = TextWrappingModes.Normal; Anchor(reviewHint.rectTransform);
            reviewHint.rectTransform.sizeDelta = new Vector2(CW, 30f);

            actions = MenuUi.Rect("Actions", reviewRt);
            footRule = MenuUi.Raw(reviewRt, "Return rule", Ink.Hairline(), Ink.Rubric);
            var thumb = Ink.Thumbprint();
            int most = 0;
            foreach (var l in DeskLessons.All)
                most = Mathf.Max(most, l.Proposal != null ? l.Proposal.Changes.Length : l.Provenance != null ? l.Provenance.Lines.Length : 0);
            for (int i = 0; i < most; i++)
            {
                var v = new RowView();
                v.Rt = MenuUi.Rect("Change " + i, actions); Anchor(v.Rt);
                int row = i;
                v.Sel = MenuUi.Raw(v.Rt, "Chosen", Texture2D.whiteTexture, Ink.A(Ink.Rubric, 0.7f));
                Anchor((RectTransform)v.Sel.transform); ((RectTransform)v.Sel.transform).anchoredPosition = new Vector2(8f, -2f);
                v.After = Txt(v.Rt, "Proposed", serif, TypeRole.Body, DeskInk);
                MenuUi.HitArea((RectTransform)v.After.transform, () => { if (selRow != row) { selRow = row; Layout(); } }, () => { selRow = row; Layout(); });
                v.Before = Txt(v.Rt, "As written", italic, TypeRole.Secondary, Ink.Brown);
                v.Why = Txt(v.Rt, "Why", italic, TypeRole.Secondary, Ink.Black);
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
            sendNote = MenuUi.Text(reviewRt, "Send note", italic, TypeRole.Secondary, Ink.Brown, TextAlignmentOptions.TopLeft);
            Anchor(sendNote.rectTransform); sendNote.rectTransform.sizeDelta = new Vector2(CW - 60f, 28f);
            reviewRt.gameObject.SetActive(false);
        }

        TextMeshProUGUI Txt(RectTransform parent, string name, TMP_FontAsset f, TypeRole size, Color c)
        {
            var t = MenuUi.Text(parent, name, f, size, c, TextAlignmentOptions.TopLeft);
            t.textWrappingMode = TextWrappingModes.Normal;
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
            sealLine.textWrappingMode = TextWrappingModes.Normal;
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
