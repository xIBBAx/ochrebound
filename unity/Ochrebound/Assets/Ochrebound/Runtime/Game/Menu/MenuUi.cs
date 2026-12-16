using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ochrebound.Game.Menu
{
    /// <summary>Small builders for the manuscript pages (UGUI + TextMeshPro, made in code; no prefabs, no scene edits).</summary>
    public static class MenuUi
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;   // UI
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; return rt; }

        /// <summary>Anchored at a corner/edge point (anchor + pivot the same), at a position in canvas units.</summary>
        public static RectTransform At(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size; return rt;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, TypeRole size, Color c, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            TypeScale.Apply(t, size); t.color = c; t.alignment = align; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            t.extraPadding = true;
            t.canvasRenderer.cullTransparentMesh = true;     // a line faded to nothing by its colour is not drawn at all
            return t;
        }

        public static RawImage Raw(Transform parent, string name, Texture tex, Color c)
        {
            var rt = Rect(name, parent);
            var r = rt.gameObject.AddComponent<RawImage>(); r.texture = tex; r.color = c; r.raycastTarget = false;
            r.canvasRenderer.cullTransparentMesh = true;     // the gold veil, rules and marks at alpha 0 cost no fill
            return r;
        }

        /// <summary>An invisible hit area (mouse hover and click) over a row.</summary>
        public static Hit HitArea(RectTransform rt, Action enter, Action click, Action<int> wheel = null)
        {
            // a GameObject holds one Graphic: over a text (or any drawn thing) the hit area is a child of the same size
            var host = rt.GetComponent<Graphic>() != null ? Stretch(Rect("Hit area", rt)) : rt;
            var img = host.gameObject.AddComponent<Image>();
            img.color = new Color(0, 0, 0, 0); img.raycastTarget = true;
            img.canvasRenderer.cullTransparentMesh = true;   // hit only: it still takes the pointer, it is never drawn
            var h = host.gameObject.AddComponent<Hit>(); h.Enter = enter; h.Click = click; h.Wheel = wheel;
            return h;
        }

        /// <summary>A page: a CanvasGroup on its own nested Canvas, which is switched off while the page is fully hidden.
        /// A CanvasGroup at alpha 0 still sends every element under it to the GPU (Unity UI draws them, invisibly); a disabled
        /// Canvas sends nothing (29 Nov 2026, Stage B frame-cost audit: the title, pause, options and chronicle pages sat at
        /// alpha 0 over the street through the whole game). The nested Canvas keeps the parent's sorting and draw order; its
        /// own GraphicRaycaster keeps the page's pointer rows working.</summary>
        public static CanvasGroup Group(RectTransform rt)
        {
            var g = rt.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f; g.interactable = false; g.blocksRaycasts = false;
            if (rt.GetComponent<Canvas>() == null && rt.parent != null)
            {
                var c = rt.gameObject.AddComponent<Canvas>();
                rt.gameObject.AddComponent<GraphicRaycaster>();
                var gate = rt.gameObject.AddComponent<GroupGate>(); gate.Group = g; gate.Canvas = c;
                c.enabled = false;
            }
            return g;
        }

        public static void Show(CanvasGroup g, bool on) { g.blocksRaycasts = on; g.interactable = on; }

        /// <summary>A page's card catches every press on its own paper (11 Dec 2026): the drawn paper is no raycast target, so a
        /// press on an empty part of the card would reach the backdrop behind it and close the page.</summary>
        public static RectTransform Card(RectTransform rt)
        {
            var host = rt.GetComponent<Graphic>() != null ? Stretch(Rect("Card catch", rt)) : rt;
            if (host != rt) host.SetAsFirstSibling();
            var img = host.GetComponent<Image>() ?? host.gameObject.AddComponent<Image>();
            img.color = new Color(0, 0, 0, 0); img.raycastTarget = true; img.canvasRenderer.cullTransparentMesh = true;
            return rt;
        }

        /// <summary>A page's backdrop (11 Dec 2026): a full-screen catch behind the page's card that takes every press meant
        /// for what lies beneath (nothing behind a page can be clicked through it), and closes the page when a press begins
        /// and ends on it, with either button (Core.Ui.OutsideDismiss: a drag from the card that ends outside never closes).
        /// The backdrop must be a sibling drawn before the card, never its parent. <paramref name="enabled"/> false: it still
        /// takes the press, and closes nothing.</summary>
        public static Backdrop Backdrop(RectTransform rt, Action dismiss, Func<bool> enabled = null)
        {
            var host = rt.GetComponent<Graphic>() != null ? Stretch(Rect("Backdrop", rt)) : rt;
            var g = host.GetComponent<Graphic>();
            if (g == null) { var img = host.gameObject.AddComponent<Image>(); img.color = new Color(0, 0, 0, 0); img.canvasRenderer.cullTransparentMesh = true; g = img; }
            g.raycastTarget = true;
            var b = host.gameObject.AddComponent<Backdrop>(); b.Dismiss = dismiss; b.Enabled = enabled;
            return b;
        }

        public static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }

    /// <summary>Switches a page's nested Canvas on only while its CanvasGroup shows anything (see MenuUi.Group).</summary>
    public sealed class GroupGate : MonoBehaviour
    {
        public CanvasGroup Group; public Canvas Canvas;
        void LateUpdate()
        {
            if (Group == null || Canvas == null) return;
            bool on = Group.alpha > 0f;
            if (Canvas.enabled != on) Canvas.enabled = on;
        }
    }

    /// <summary>Mouse hover / click / wheel relay for a row. Hover takes the focus only from a pointer that has moved since a
    /// key or the pad last moved it (UiInput.Hover): a page rebuilt or slid under a resting pointer never steals the focus.
    /// A pointer that moves inside a row it had entered while the keys held the focus takes it then.</summary>
    public sealed class Hit : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerClickHandler, IScrollHandler
    {
        public Action Enter, Click; public Action<int> Wheel;
        bool over, taken;
        public void OnPointerEnter(PointerEventData e) { over = true; taken = false; TryTake(); }
        public void OnPointerExit(PointerEventData e) { over = false; taken = false; }
        public void OnPointerMove(PointerEventData e) { if (over && !taken) TryTake(); }
        void TryTake() { UiInput.TrackPointer(); if (!UiInput.Hover.Accepts) return; taken = true; Enter?.Invoke(); }   // the pointer read first: the UI's events can run before MenuRoot's frame
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Click?.Invoke(); }
        public void OnScroll(PointerEventData e) { if (Mathf.Abs(e.scrollDelta.y) > 0.01f) Wheel?.Invoke(e.scrollDelta.y > 0 ? 1 : -1); }
    }

    // Cell numbers and top-to-bottom row order match Resources/Menu/press-cuts.json.
    internal enum PressCut
    {
        None = -1,
        Wander = 0, Play = 1, Viewfinder = 2, Postcard = 3, Seal = 4,
        Performance = 5, DisplaySound = 6, Controls = 7, Apply = 8, Discard = 9,
        Change = 10, Rebind = 11, Restore = 12, Previous = 13, Pause = 14,
        Next = 15, Mute = 16, Unmute = 17, Keyboard = 18, Share = 19
    }

    internal static class PressCuts
    {
        static Texture2D page;

        internal static Rect Uv(PressCut glyph)
        {
            const float side = 48f / 256f;
            int cell = (int)glyph;
            return new Rect(cell % 5 * side, 1f - (cell / 5 + 1) * side, side, side);
        }

        internal static RawImage Create(Transform parent, PressCut glyph, Color ink)
        {
            if (glyph == PressCut.None) return null;
            if (page == null) page = Resources.Load<Texture2D>("Menu/press-cuts");
            if (page == null) return null;
            var mark = MenuUi.Raw(parent, glyph.ToString(), page, ink);
            mark.uvRect = Uv(glyph);
            return mark;
        }

        internal const float Inset = 28f;

        // Set against the actual capitals. Reflow only when TMP rebuilds the line
        // (e.g. PLAY becomes PAUSE), without moving or intercepting the hit area.
        internal static RawImage Beside(TextMeshProUGUI label, PressCut glyph)
        {
            var mark = Create(label.transform, glyph, label.color);
            if (mark == null) return null;
            label.margin = new Vector4(Inset, 0, 0, 0);
            var rt = MenuUi.At(mark.rectTransform, label.rectTransform.pivot, Vector2.zero, new Vector2(22f, 22f));
            rt.pivot = new Vector2(0f, 0.5f);
            label.OnPreRenderText += info =>
            {
                if (info.characterCount == 0) return;
                var first = info.characterInfo[0];
                float middle = first.baseLine + first.fontAsset.faceInfo.capLine * first.scale * 0.5f;
                rt.anchoredPosition = new Vector2(first.origin - Inset, middle);
            };
            return mark;
        }
    }

    /// <summary>A column of words in letter-spaced capitals: the chosen one turns rubric red and a hand-inked rule draws
    /// itself beneath it; one italic line below says what it does (the Pentiment cue, kept quiet).</summary>
    public sealed class WordList
    {
        // Rows of tools/web/menu/presshouse.svg, rasterised at 96 px per cell.
        public enum Cut { None = -1, Wander, Lock, Sound, Tuning, Resume, Ledger, Viewfinder, Letter, Seal, Door, Quill, Film }
        const float MarkSize = 28f, Indent = MarkSize + 12f;
        Texture2D cuts;
        public sealed class Item
        {
            public string Label, Note;
            public Action Do;
            public Func<bool> Visible;
            public TextMeshProUGUI Text;
            public RawImage Rule, Mark;
            public RectTransform Row;
            public float Lit;
        }
        public readonly List<Item> Items = new List<Item>();
        public int Sel;
        public RectTransform Root;
        public TextMeshProUGUI Note;
        readonly MenuStyle style;
        readonly float step;
        readonly TypeRole size;
        public Action Moved;
        public Color Rest = Ink.A(Ink.Black, 0.80f), Chosen = Ink.Rubric;   // the words at rest and the chosen one
        public float Spacing = 14f;                                         // letter-spacing (em / 100)
        public float NoteWidth = 440f;

        public WordList(RectTransform parent, MenuStyle style, TypeRole size = TypeRole.Body, float step = 56f)
        {
            this.style = style; this.size = size; this.step = step;
            Root = MenuUi.Rect("Words", parent); MenuUi.Stretch(Root);
        }

        public Item Add(string label, string note, Action act, Func<bool> visible = null, Cut cut = Cut.None)
        {
            var it = new Item { Label = label, Note = note, Do = act, Visible = visible };
            it.Row = MenuUi.Rect(label, Root);
            it.Text = MenuUi.Text(it.Row, "Word", style != null ? style.Serif : null, size, Rest, TextAlignmentOptions.Left);
            it.Text.text = label.ToUpperInvariant(); it.Text.characterSpacing = Spacing;
            MenuUi.Stretch((RectTransform)it.Text.transform);
            it.Rule = MenuUi.Raw(it.Row, "Rule", Ink.Hairline(), Ink.A(Ink.Rubric, 0.9f));
            var rr = (RectTransform)it.Rule.transform; rr.anchorMin = rr.anchorMax = new Vector2(0, 0); rr.pivot = new Vector2(0, 0.5f); rr.anchoredPosition = new Vector2(-2f, 4f); rr.sizeDelta = new Vector2(0f, 9f);
            if (cut != Cut.None)
            {
                var glyph = cut switch
                {
                    Cut.Wander => PressCut.Wander,
                    Cut.Resume => PressCut.Play,
                    Cut.Viewfinder => PressCut.Viewfinder,
                    Cut.Letter => PressCut.Postcard,
                    Cut.Seal => PressCut.Seal,
                    _ => PressCut.None
                };
                it.Mark = PressCuts.Create(it.Row, glyph, Rest);
                if (it.Mark == null)
                {
                    if (cuts == null) cuts = Resources.Load<Texture2D>("Menu/presshouse");
                    if (cuts != null)
                    {
                        int cell = (int)cut;
                        it.Mark = MenuUi.Raw(it.Row, cut.ToString(), cuts, Rest);
                        it.Mark.uvRect = new Rect(cell % 4 / 4f, (2 - cell / 4) / 3f, 1f / 4, 1f / 3);
                    }
                }
                if (it.Mark != null)
                {
                    // The new cells are optically centered. The original sheet needs its one-unit lift.
                    var offset = glyph == PressCut.None ? Vector2.up : Vector2.zero;
                    MenuUi.At(it.Mark.rectTransform, new Vector2(0f, 0.5f), offset, new Vector2(MarkSize, MarkSize));
                    it.Text.rectTransform.offsetMin = new Vector2(Indent, 0);
                    rr.anchoredPosition += new Vector2(Indent, 0);
                }
                else if (cut == Cut.Lock) it.Text.text += " \u00b7 LOCKED";
            }
            int index = Items.Count;
            // A word with no action is a printed status. It still takes a full row.
            if (act != null) MenuUi.HitArea(it.Row, () => { if (Sel != index) { Sel = index; Moved?.Invoke(); } }, () => { Sel = index; it.Do?.Invoke(); });
            Items.Add(it);
            return it;
        }

        /// <summary>Lay the visible words out downwards from the top-left of Root.</summary>
        public void Layout(float x, float top)
        {
            float y = top; int firstVisible = -1;
            for (int i = 0; i < Items.Count; i++)
            {
                var it = Items[i]; bool vis = it.Visible == null || it.Visible();
                it.Row.gameObject.SetActive(vis);
                if (!vis) continue;
                if (firstVisible < 0 && it.Do != null) firstVisible = i;
                it.Text.ForceMeshUpdate();
                float w = Mathf.Max(80f, it.Text.preferredWidth + 8f) + (it.Mark != null ? Indent : 0f);
                MenuUi.At(it.Row, new Vector2(0, 1), new Vector2(x, y), new Vector2(w, TypeScale.Size(size) * 1.5f));
                y -= step;
            }
            if (Sel < 0 || Sel >= Items.Count || Items[Sel].Do == null || !Items[Sel].Row.gameObject.activeSelf) Sel = Mathf.Max(0, firstVisible);
            if (Note != null)
            {   // never wider than the bare paper the words stand on; a long note takes a second line
                Note.textWrappingMode = TextWrappingModes.Normal;
                MenuUi.At((RectTransform)Note.transform, new Vector2(0, 1), new Vector2(x, y - 10f), new Vector2(NoteWidth, 70f));
            }
        }

        public void Move(int d)
        {
            if (Items.Count == 0) return;
            int i = Sel;
            for (int k = 0; k < Items.Count; k++)
            {
                i = (i + d + Items.Count) % Items.Count;
                if (Items[i].Do != null && Items[i].Row.gameObject.activeSelf) { Sel = i; Moved?.Invoke(); return; }
            }
        }

        public void Confirm() { if (Sel >= 0 && Sel < Items.Count) Items[Sel].Do?.Invoke(); }

        public void Tick(float dt)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                var it = Items[i];
                it.Lit = Mathf.MoveTowards(it.Lit, i == Sel ? 1f : 0f, dt * 4.5f);
                float e = MenuUi.Ease(it.Lit);
                it.Text.color = it.Do == null ? Ink.A(Rest, 0.78f) : Color.Lerp(Rest, Chosen, e);
                if (it.Mark != null) it.Mark.color = Color.Lerp(it.Text.color, Ink.Rubric, e);
                float w = it.Text.preferredWidth * 0.96f;
                ((RectTransform)it.Rule.transform).sizeDelta = new Vector2(w * e, 9f);
                it.Rule.uvRect = new Rect(0, 0, Mathf.Max(0.001f, e), 1);
            }
            if (Note != null && Sel >= 0 && Sel < Items.Count) Note.text = Items[Sel].Note ?? "";
        }
    }

    /// <summary>
    /// Contextual Drift (owner, 28 Nov 2026): a page's elements leave one by one and return in reverse, each slipping a few
    /// pixels sideways as it fades, as if the page were turning between two realities. 280-450 ms for a whole page, a
    /// 20-30 ms stagger between elements. Never locks input: every frame moves each element toward the page's current
    /// wish, so a new key simply turns the motion around from wherever it is. Reduced Motion and the Eco tier get a quiet
    /// crossfade instead (no stagger, no travel). Alpha and a small offset only: no materials, no render textures.
    /// </summary>
    public sealed class Drift
    {
        sealed class El { public RectTransform Rt; public CanvasGroup G; public Func<float> Rank; public float P = 1f, Start, Off, AppliedP = -1f; public Vector2 Last; public bool AppliedQuiet; }
        readonly List<El> els = new List<El>();
        float clock;
        bool on = true;
        public float Stagger = 0f, Each = 0.17f, Travel = 0f;
        public static bool Quiet => Ochrebound.Game.SettingsService.Current.ReducedMotion
                                    || Ochrebound.Game.Performance.PerformanceGovernor.ActiveTier == Ochrebound.Core.Performance.QualityTier.Eco;

        /// <summary>Add an element; lower rank leaves first (and returns last).</summary>
        public Drift Add(RectTransform rt, Func<float> rank = null)
        {
            if (rt == null) return this;
            var g = rt.GetComponent<CanvasGroup>(); if (g == null) g = rt.gameObject.AddComponent<CanvasGroup>();
            float r = els.Count;
            els.Add(new El { Rt = rt, G = g, Rank = rank ?? (() => r), P = on ? 1f : 0f, Last = rt.anchoredPosition });
            g.alpha = on ? 1f : 0f;
            return this;
        }

        public void Clear()
        {
            foreach (var e in els) if (e.Rt != null && (e.Rt.anchoredPosition - e.Last).sqrMagnitude <= 0.0001f) { e.Rt.anchoredPosition -= new Vector2(e.Off, 0f); e.Off = 0f; }
            els.Clear();
        }

        public bool Shown => on;
        /// <summary>True once every element has arrived where the page wants it.</summary>
        public bool Settled { get { foreach (var e in els) if (Mathf.Abs(e.P - (on ? 1f : 0f)) > 0.001f) return false; return true; } }

        /// <summary>Show or hide the page's elements, after <paramref name="delay"/> seconds (interruptible at any time).</summary>
        public void Set(bool show, float delay = 0f)
        {
            on = show;
            bool quiet = Quiet;
            var order = new List<El>(els);
            order.Sort((a, b) => a.Rank().CompareTo(b.Rank()));
            if (show) order.Reverse();                       // the last to leave is the first to return
            for (int i = 0; i < order.Count; i++) order[i].Start = clock + delay + (quiet ? 0f : i * Stagger);
        }

        /// <summary>Jump straight to the end state (no motion): a page built while hidden.</summary>
        public void Snap(bool show)
        {
            on = show;
            foreach (var e in els) { e.P = show ? 1f : 0f; Apply(e, false); }
        }

        public void Tick(float dt)
        {
            clock += dt;
            bool quiet = Quiet;
            float each = quiet ? 0.15f : Each;
            for (int i = 0; i < els.Count; i++)
            {
                var e = els[i];
                if (e.Rt == null) continue;
                float want = on ? 1f : 0f;
                if (clock >= e.Start) e.P = Mathf.MoveTowards(e.P, want, dt / each);
                // at rest and untouched since the last write: nothing to write (no canvas rebuild for a still page)
                if (e.P == e.AppliedP && e.AppliedQuiet == quiet && (e.Rt.anchoredPosition - e.Last).sqrMagnitude <= 0.0001f) continue;
                Apply(e, quiet);
            }
        }

        void Apply(El e, bool quiet)
        {
            if (e.Rt == null) return;
            float k = MenuUi.Ease(e.P);
            e.G.alpha = k;
            float off = quiet ? 0f : -Travel * (1f - k) * (on ? 1f : -1f);   // arrives from the left, leaves to the right
            if ((e.Rt.anchoredPosition - e.Last).sqrMagnitude > 0.0001f) e.Off = 0f;   // laid out again meanwhile: that is home now
            e.Rt.anchoredPosition += new Vector2(off - e.Off, 0f);
            e.Off = off; e.Last = e.Rt.anchoredPosition;
            e.AppliedP = e.P; e.AppliedQuiet = quiet;
        }
    }

    /// <summary>See MenuUi.Backdrop.</summary>
    public sealed class Backdrop : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Action Dismiss; public Func<bool> Enabled;
        readonly Ochrebound.Core.Ui.OutsideDismiss rule = new Ochrebound.Core.Ui.OutsideDismiss();
        bool On => Enabled == null || Enabled();
        public void OnPointerDown(PointerEventData e) => rule.Down(On && e.pointerPressRaycast.gameObject == gameObject);
        public void OnPointerUp(PointerEventData e)
        {
            if (rule.Up(e.pointerCurrentRaycast.gameObject == gameObject) && On) Dismiss?.Invoke();
        }
        public void OnPointerClick(PointerEventData e) { }   // the click is the backdrop's: nothing under it hears it
        void OnDisable() => rule.Cancel();
    }

    /// <summary>
    /// The pages' shared input rules (11 Dec 2026): one Back per key-down (Core.Ui.BackLatch), a pointer that must move before
    /// it takes the focus from the keys (Core.Ui.HoverGate), and the world's one clock holder (Core.Ui.TimeHolds).
    /// </summary>
    public static class UiInput
    {
        public static readonly Ochrebound.Core.Ui.HoverGate Hover = new Ochrebound.Core.Ui.HoverGate();
        static readonly Ochrebound.Core.Ui.BackLatch back = new Ochrebound.Core.Ui.BackLatch();
        static int pointerFrame = -1;

        /// <summary>Take this frame's Back press. True for the first page that asks; every later page in the frame gets false.</summary>
        public static bool TakeBack() => back.TryTake(Time.frameCount);
        /// <summary>Some page has already acted on this frame's Back.</summary>
        public static bool BackTaken => back.TakenOn(Time.frameCount);
        /// <summary>A key or the pad moved a page's focus: hover waits for the pointer to move.</summary>
        public static void Keyed() => Hover.Keyed();

        /// <summary>Once a frame (MenuRoot.Update): where the pointer is.</summary>
        public static void TrackPointer()
        {
            if (pointerFrame == Time.frameCount) return;
            pointerFrame = Time.frameCount;
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m != null) { var p = m.position.ReadValue(); Hover.Pointer(p.x, p.y); }
        }

        /// <summary>A Back pressed on this frame (Esc, Backspace outside a text field, the pad's East).</summary>
        public static bool BackPressed()
        {
            var k = UnityEngine.InputSystem.Keyboard.current; var g = UnityEngine.InputSystem.Gamepad.current;
            return (k != null && (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)) || (g != null && g.buttonEast.wasPressedThisFrame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() { back.Reset(); Hover.Reset(); pointerFrame = -1; }
    }

    /// <summary>
    /// The world's clock (11 Dec 2026): the only writer of Time.timeScale. A page that freezes the world holds it; the
    /// world runs again only when every holder has let go (a holder that was destroyed lets go by itself).
    /// </summary>
    public static class WorldTime
    {
        static readonly Func<object, bool> OwnerGone = Gone;
        static readonly Ochrebound.Core.Ui.TimeHolds holds = new Ochrebound.Core.Ui.TimeHolds();
        public static bool Frozen => holds.Frozen;
        public static bool Holds(object owner) => holds.Holds(owner);

        public static void Hold(object owner, bool on)
        {
            holds.Prune(OwnerGone);
            holds.Set(owner, on);
            Sync();
        }

        /// <summary>Let go of every holder that no longer exists, and make the clock agree with who is left.</summary>
        public static void Sync()
        {
            holds.Prune(OwnerGone);
            float want = holds.Frozen ? 0f : 1f;
            if (Time.timeScale != want) Time.timeScale = want;
        }

        static bool Gone(object o) => o is UnityEngine.Object u && u == null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() { holds.Clear(); }

        /// <summary>Tests: nobody holds the clock, and it runs.</summary>
        public static void Clear() { holds.Clear(); Time.timeScale = 1f; }
    }
}
