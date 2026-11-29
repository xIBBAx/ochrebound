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

        public static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, float size, Color c, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size; t.color = c; t.alignment = align; t.raycastTarget = false;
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

    /// <summary>Mouse hover / click / wheel relay for a row.</summary>
    public sealed class Hit : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, IScrollHandler
    {
        public Action Enter, Click; public Action<int> Wheel;
        public void OnPointerEnter(PointerEventData e) => Enter?.Invoke();
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Click?.Invoke(); }
        public void OnScroll(PointerEventData e) { if (Mathf.Abs(e.scrollDelta.y) > 0.01f) Wheel?.Invoke(e.scrollDelta.y > 0 ? 1 : -1); }
    }

    /// <summary>A column of words in letter-spaced capitals: the chosen one turns rubric red and a hand-inked rule draws
    /// itself beneath it; one italic line below says what it does (the Pentiment cue, kept quiet).</summary>
    public sealed class WordList
    {
        public sealed class Item { public string Label, Note; public Action Do; public Func<bool> Visible; public TextMeshProUGUI Text; public RawImage Rule; public RectTransform Row; public float Lit; }
        public readonly List<Item> Items = new List<Item>();
        public int Sel;
        public RectTransform Root;
        public TextMeshProUGUI Note;
        readonly MenuStyle style;
        readonly float size, step;
        public Action Moved;
        public Color Rest = Ink.A(Ink.Black, 0.80f), Chosen = Ink.Rubric;   // the words at rest and the chosen one
        public float Spacing = 14f;                                         // letter-spacing (em / 100)
        public float NoteWidth = 440f;

        public WordList(RectTransform parent, MenuStyle style, float size = 30f, float step = 56f)
        {
            this.style = style; this.size = size; this.step = step;
            Root = MenuUi.Rect("Words", parent); MenuUi.Stretch(Root);
        }

        public Item Add(string label, string note, Action act, Func<bool> visible = null)
        {
            var it = new Item { Label = label, Note = note, Do = act, Visible = visible };
            it.Row = MenuUi.Rect(label, Root);
            it.Text = MenuUi.Text(it.Row, "Word", style != null ? style.Serif : null, size, Rest, TextAlignmentOptions.Left);
            it.Text.text = label.ToUpperInvariant(); it.Text.characterSpacing = Spacing;
            MenuUi.Stretch((RectTransform)it.Text.transform);
            it.Rule = MenuUi.Raw(it.Row, "Rule", Ink.Hairline(), Ink.A(Ink.Rubric, 0.9f));
            var rr = (RectTransform)it.Rule.transform; rr.anchorMin = rr.anchorMax = new Vector2(0, 0); rr.pivot = new Vector2(0, 0.5f); rr.anchoredPosition = new Vector2(-2f, 4f); rr.sizeDelta = new Vector2(0f, 9f);
            int index = Items.Count;
            MenuUi.HitArea(it.Row, () => { if (Sel != index) { Sel = index; Moved?.Invoke(); } }, () => { Sel = index; it.Do?.Invoke(); });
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
                if (firstVisible < 0) firstVisible = i;
                it.Text.ForceMeshUpdate();
                float w = Mathf.Max(80f, it.Text.preferredWidth + 8f);
                MenuUi.At(it.Row, new Vector2(0, 1), new Vector2(x, y), new Vector2(w, size * 1.5f));
                y -= step;
            }
            if (Sel < 0 || Sel >= Items.Count || !Items[Sel].Row.gameObject.activeSelf) Sel = Mathf.Max(0, firstVisible);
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
                if (Items[i].Row.gameObject.activeSelf) { Sel = i; Moved?.Invoke(); return; }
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
                it.Text.color = Color.Lerp(Rest, Chosen, e);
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
        public float Stagger = 0.026f, Each = 0.17f, Travel = 12f;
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
}
