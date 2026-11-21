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
    /// South, East). In character select the model also walks, runs and crouches through the colour.
    /// </summary>
    public sealed class Atelier : MonoBehaviour
    {
        public TMP_FontAsset Display, Text;
        public SpriteRenderer Paper;
        public int SortingOrder = 60;
        public float Width = 3.4f;
        public bool IsOpen { get; private set; }
        public int ClosedFrame { get; private set; } = -1;   // hosts ignore input on the frame it closed
        int openedFrame = -1;
        static readonly string[] Showcase = { "idle", "walk", "run", "crouch_walk", "wall_push" };
        DyeApplier target; FrameAnimator showcase; string character;
        List<AtelierRow> rows = new List<AtelierRow>();
        readonly List<TextMeshPro> lines = new List<TextMeshPro>();
        TextMeshPro title, purse, footer;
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

        TextMeshPro Line(string name, TMP_FontAsset f, float size, Vector3 pos, TextAlignmentOptions align, float width)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.localPosition = pos;
            var t = go.AddComponent<TextMeshPro>();
            t.font = f; t.fontSize = size; t.alignment = align; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(width, 0.5f);
            t.color = new Color(0.17f, 0.11f, 0.09f);
            t.sortingOrder = SortingOrder + 1;
            return t;
        }

        void Refresh()
        {
            var svc = ProgressService.Instance;
            rows = AtelierModel.Rows(svc.Catalog, svc.State, character);
            if (title == null)
            {
                title = Line("Title", Display, 3.2f, new Vector3(0, 1.45f, 0), TextAlignmentOptions.Center, Width);
                purse = Line("Purse", Text, 1.8f, new Vector3(0, 1.08f, 0), TextAlignmentOptions.Center, Width);
                footer = Line("Footer", Text, 1.5f, new Vector3(0, -1.75f, 0), TextAlignmentOptions.Center, Width);
            }
            title.text = "The Atelier";
            purse.text = $"{svc.State.Inkmarks} Inkmarks";
            while (lines.Count < rows.Count) lines.Add(Line($"Row {lines.Count}", Text, 1.9f, Vector3.zero, TextAlignmentOptions.Left, Width - 0.4f));
            for (int i = 0; i < lines.Count; i++) lines[i].gameObject.SetActive(i < rows.Count);
            Layout();
        }

        void Layout()
        {
            string lastSlot = null; float y = 0.72f;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.Item.Slot != lastSlot) { y -= lastSlot == null ? 0f : 0.14f; lastSlot = r.Item.Slot; }
                var t = lines[i];
                t.transform.localPosition = new Vector3(0.05f, y, 0);
                bool on = i == sel;
                string mark = on ? "— " : "   ";
                string name = r.Status == AtelierStatus.NeedsSeal ? $"<color=#8a7a6a>{r.Item.Name}</color>" : r.Item.Name;
                t.text = $"{mark}<b>{Cap(r.Item.Slot)}</b>  {name}   <size=75%><i>{r.Note}</i></size>";
                t.alpha = on ? 1f : 0.82f;
                y -= 0.27f;
            }
            footer.text = Time.time < messageUntil ? message : "Try on with ↑ ↓   ·   Enter to wear   ·   Esc to close";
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
