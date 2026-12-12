using System.Collections.Generic;
using Ochrebound.Core.Progress;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ochrebound.Game
{
    /// <summary>
    /// The Atelier: a quiet paper slip listing the character's garments and dyes. Moving the selection tries an item on
    /// the live character at once (the dye recolours every drawing, so it moves exactly like the original); Confirm
    /// buys it with Inkmarks actually earned and wears it, through the ledger; items that need a Proof-Seal say so
    /// plainly and cannot be had in Stage 0. Keyboard (arrows / W S, Enter, Esc) and controller (d-pad / stick,
    /// South, East). In character select the model also walks, looks about and leans on a wall through the colour.
    /// </summary>
    public sealed class Atelier : MonoBehaviour
    {
        public TMP_FontAsset Display, Text, UI;   // UI: the purse and the key hints
        public SpriteRenderer Paper;
        public int SortingOrder = 60;
        public float Width = 4.1f;                 // inner width of the slip (the paper is drawn a little wider)
        public bool IsOpen { get; private set; }
        public int ClosedFrame { get; private set; } = -1;   // hosts ignore input on the frame it closed
        int openedFrame = -1;
        static readonly string[] Showcase = { "idle", "walk", "walk_look", "wall_push" };   // walk only (owner, 26 Nov 2026)
        DyeApplier target; FrameAnimator showcase; string character;
        List<AtelierRow> rows = new List<AtelierRow>();
        readonly List<TextMeshPro> names = new List<TextMeshPro>(), notes = new List<TextMeshPro>(), heads = new List<TextMeshPro>();
        TextMeshPro title, purse, footer, marker;
        int sel; float showClock; int showIndex; string message = ""; float messageUntil;

        public void Open(string who, DyeApplier dye, FrameAnimator modelForShowcase = null)
        {
            character = who; target = dye; showcase = modelForShowcase;
            IsOpen = true; sel = 0; message = ""; showClock = 0f; showIndex = 0; openedFrame = Time.frameCount;
            Refresh();
            gameObject.SetActive(true);
        }

        public void Close()
        {
            if (target != null) target.Preview.Clear();
            if (showcase != null) showcase.Play("idle", true);
            IsOpen = false; ClosedFrame = Time.frameCount;
            gameObject.SetActive(false);
        }

        TextMeshPro Line(string name, TMP_FontAsset f, float size, Vector3 pos, TextAlignmentOptions align, float width, float pivotX = 0.5f)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = f; t.fontSize = size; Menu.TypeScale.World(t); t.alignment = align; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.pivot = new Vector2(pivotX, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(width, 0.5f);
            go.transform.localPosition = pos;
            t.color = InkPalette.Ink;
            t.sortingOrder = SortingOrder + 1;
            return t;
        }

        void Refresh()
        {
            var svc = ProgressService.Instance;
            Render(svc.Catalog, svc.State, character);
        }

        /// <summary>Lay the slip out for a catalog and state (the type audit calls this in the editor).</summary>
        public void Render(Catalog catalog, State state, string who)
        {
            character = who;
            rows = AtelierModel.Rows(catalog, state, who);
            var ui = UI != null ? UI : Text;
            if (title == null)
            {
                title = Line("Title", Display, 3.0f, new Vector3(0, 1.4f, 0), TextAlignmentOptions.Center, Width);
                purse = Line("Purse", ui, 1.3f, new Vector3(0, 1.08f, 0), TextAlignmentOptions.Center, Width);
                purse.color = InkPalette.Soft;
                footer = Line("Footer", ui, 1.15f, new Vector3(0, -1.66f, 0), TextAlignmentOptions.Center, Width);
                footer.color = InkPalette.Soft;
                marker = Line("Marker", Text, 1.6f, Vector3.zero, TextAlignmentOptions.MidlineLeft, 0.3f, 0f);
                marker.text = "·";
            }
            title.text = "The Atelier";
            purse.text = $"{state.Inkmarks} Inkmarks";
            int slots = 0; string last = null;
            foreach (var r in rows) if (r.Item.Slot != last) { slots++; last = r.Item.Slot; }
            while (heads.Count < slots)
            {
                var h = Line($"Slot {heads.Count}", ui, 1.0f, Vector3.zero, TextAlignmentOptions.MidlineLeft, Width, 0f);
                h.characterSpacing = 8f; h.color = InkPalette.Soft; heads.Add(h);
            }
            while (names.Count < rows.Count)
            {
                names.Add(Line($"Item {names.Count}", Text, 1.6f, Vector3.zero, TextAlignmentOptions.MidlineLeft, Width - 1.7f, 0f));
                notes.Add(Line($"Note {notes.Count}", ui, 1.15f, Vector3.zero, TextAlignmentOptions.MidlineRight, 1.6f, 1f));
            }
            for (int i = 0; i < heads.Count; i++) heads[i].gameObject.SetActive(i < slots);
            for (int i = 0; i < names.Count; i++) { names[i].gameObject.SetActive(i < rows.Count); notes[i].gameObject.SetActive(i < rows.Count); }
            Layout();
        }

        void Layout()
        {
            float left = -Width / 2f, right = Width / 2f, y = 0.74f;
            string lastSlot = null; int h = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.Item.Slot != lastSlot)
                {
                    if (lastSlot != null) y -= 0.06f;
                    heads[h].text = r.Item.Slot.ToUpperInvariant();
                    heads[h].transform.localPosition = new Vector3(left, y, 0); h++;
                    y -= 0.25f; lastSlot = r.Item.Slot;
                }
                bool on = i == sel, locked = r.Status == AtelierStatus.NeedsSeal;
                var n = names[i]; var note = notes[i];
                n.transform.localPosition = new Vector3(left + 0.24f, y, 0);
                note.transform.localPosition = new Vector3(right, y, 0);
                n.text = r.Item.Name;
                n.fontStyle = FontStyles.Normal; // the margin mark carries selection without switching to a fallback font
                n.color = locked ? InkPalette.Muted : InkPalette.Ink;
                note.text = r.Note;
                note.color = locked ? InkPalette.Muted : InkPalette.Soft;
                if (on) marker.transform.localPosition = new Vector3(left, y, 0);
                y -= 0.28f;
            }
            marker.gameObject.SetActive(rows.Count > 0);
            footer.text = Time.time < messageUntil ? message
                : InputGlyphs.Resolve(InputGlyphs.Current == InputGlyphs.Scheme.Touch ? "Tap to try on, tap again to wear   \u00B7   tap outside to close"
                                                                                       : "{nav}  try on     \u00B7     {confirm}  wear     \u00B7     {back}  close");
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        void Update()
        {
            if (!IsOpen) return;
            if (Time.frameCount == openedFrame) { Layout(); return; }    // the key that opened it is not a choice
            var k = Keyboard.current; var g = Gamepad.current;
            int nav = 0; bool confirm = false, back = false;
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) nav = -1;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) nav = 1;
                confirm |= k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
                back |= k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
            }
            if (g != null)
            {
                if (g.dpad.up.wasPressedThisFrame) nav = -1;
                if (g.dpad.down.wasPressedThisFrame) nav = 1;
                confirm |= g.buttonSouth.wasPressedThisFrame;
                back |= g.buttonEast.wasPressedThisFrame;
            }
            if (PointerUi.Pressed(Camera.main, out var tap))              // tap or click: a row tries it on, the same row again wears it
            {
                int hit = PointerUi.Hit(names, tap); if (hit < 0) hit = PointerUi.Hit(notes, tap);
                if (hit >= 0 && hit < rows.Count) { if (hit == sel) confirm = true; else sel = hit; }
                else if (!PointerUi.Inside(Paper, tap)) back = true;
            }
            if (back) { Close(); return; }
            if (nav != 0 && rows.Count > 0) sel = (sel + nav + rows.Count) % rows.Count;
            if (rows.Count > 0)
            {
                var r = rows[sel];
                if (target != null) { target.Preview.Clear(); target.Preview[r.Item.Slot] = r.Item.Id; }   // try it on, now
                if (confirm) Choose(r);
            }
            if (showcase != null)
            {
                showClock += Time.deltaTime;
                if (showClock > 2.4f) { showClock = 0f; showIndex = (showIndex + 1) % Showcase.Length; }
                string clip = showcase.Art != null && showcase.Art.Get(Showcase[showIndex]) != null ? Showcase[showIndex] : "idle";
                showcase.Play(clip); showcase.Rate = 1f; showcase.Tick(Time.deltaTime);
            }
            Layout();
        }

        void Choose(AtelierRow r)
        {
            var evs = AtelierModel.Choose(r, character);
            if (evs.Count == 0)
            {
                message = r.Status == AtelierStatus.NeedsSeal ? "This one waits for a Proof-Seal. Not in this build."
                        : r.Status == AtelierStatus.TooDear ? "Not enough Inkmarks yet. The town hides a few more."
                        : "Already worn.";
            }
            else
            {
                string failed = null;
                foreach (var e in evs) if (!ProgressService.Instance.Record(e, out var why)) { failed = why; break; }
                message = failed != null ? Cap(failed) + "." : evs.Count > 1 ? "Bought, and worn." : "Worn.";
            }
            messageUntil = Time.time + 2.6f;
            Refresh();
        }
    }
}
