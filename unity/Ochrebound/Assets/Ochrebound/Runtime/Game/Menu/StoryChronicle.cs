using System;
using System.Collections.Generic;
using Ochrebound.Game.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ochrebound.Game.Menu
{
    /// <summary>
    /// STORY's chronicle (owner, 28 Nov 2026): a quiet illuminated-manuscript layer drawn from
    /// docs/lore/OCHREBOUND_Master_Narrative.txt (Resources/Story/chronicle_act1.json). The act's title page opens the
    /// story; then, as Ishia reaches a landmark (the bridge, the Palimpsest Arch, Artisans' Lane, the well, Old Kiln
    /// Square, the walled-up arch) or a giant first laughs, one short margin note fades in at the foot of the page and
    /// fades away by itself (E or Enter turns it sooner). Each note is read once (Session keeps them). Never in WANDER,
    /// never over a menu, never two at once.
    /// Every beat names a cinematic slot ("cinematic" in the table): BeatOpened carries it, so animated scenes can later
    /// play at exactly these moments without touching this class.
    /// </summary>
    public sealed class StoryChronicle : MonoBehaviour
    {
        [Serializable] public sealed class Beat { public string id, trigger, name, text, cinematic; public float x; }
        [Serializable] public sealed class Table { public string act, title, line; public Beat[] beats; }

        /// <summary>A beat opened (its id and its cinematic slot, "" while none is made).</summary>
        public static event Action<string, string> BeatOpened;

        Table table;
        readonly Queue<Beat> queue = new Queue<Beat>();
        CanvasGroup actGroup, slipGroup;
        TextMeshProUGUI actNum, actTitle, actLine, slipName, slipText, slipHint;
        RectTransform slip;
        float actUntil = -1f, slipUntil = -1f, nextAllowed, actAt = -1f;
        bool slipOn, actOn;
        public bool Reading => slipOn || actOn;

        public void Init(RectTransform canvas, MenuStyle style)
        {
            var src = style != null && style.Chronicle != null ? style.Chronicle : Resources.Load<TextAsset>("Story/chronicle_act1");
            if (src != null) table = JsonUtility.FromJson<Table>(src.text);
            var serif = style != null ? style.Serif : null; var italic = style != null ? style.SerifItalic : null;

            var act = MenuUi.At(MenuUi.Rect("Act", canvas), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(1300f, 280f));
            actGroup = MenuUi.Group(act);
            MenuUi.Stretch((RectTransform)MenuUi.Raw(act, "Light", Ink.Paper(), Ink.Vellum).transform);
            actNum = MenuUi.Text(act, "Act", serif, TypeRole.Label, Ink.Rubric, TextAlignmentOptions.Center); actNum.characterSpacing = 34f;
            MenuUi.At((RectTransform)actNum.transform, new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(900f, 30f));
            actTitle = MenuUi.Text(act, "Title", serif, TypeRole.Display, Ink.Black, TextAlignmentOptions.Center); actTitle.characterSpacing = 4f;
            MenuUi.At((RectTransform)actTitle.transform, new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(1100f, 76f));
            actLine = MenuUi.Text(act, "Line", italic, TypeRole.Body, Ink.Brown, TextAlignmentOptions.Center);
            MenuUi.At((RectTransform)actLine.transform, new Vector2(0.5f, 1f), new Vector2(0f, -176f), new Vector2(1100f, 40f));

            slip = MenuUi.At(MenuUi.Rect("Margin note", canvas), new Vector2(0f, 0f), new Vector2(60f, 66f), new Vector2(600f, 170f));
            slipGroup = MenuUi.Group(slip);
            var paper = MenuUi.Stretch((RectTransform)MenuUi.Raw(slip, "Paper", Ink.Paper(), Ink.Parchment).transform);
            paper.GetComponent<RawImage>().uvRect = new Rect(0, 0, 600f / 256f, 170f / 256f);
            var edge = MenuUi.Raw(slip, "Rule", Texture2D.whiteTexture, Ink.Rubric);
            var er = (RectTransform)edge.transform; er.anchorMin = new Vector2(0, 0); er.anchorMax = new Vector2(0, 1); er.offsetMin = new Vector2(14f, 16f); er.offsetMax = new Vector2(15.5f, -16f);
            slipName = MenuUi.Text(slip, "Name", serif, TypeRole.Label, Ink.Rubric, TextAlignmentOptions.TopLeft); slipName.characterSpacing = 16f;
            MenuUi.At((RectTransform)slipName.transform, new Vector2(0, 1), new Vector2(36f, -18f), new Vector2(540f, 26f));
            slipText = MenuUi.Text(slip, "Text", italic, TypeRole.Body, Ink.Black, TextAlignmentOptions.TopLeft);
            slipText.textWrappingMode = TextWrappingModes.Normal; slipText.lineSpacing = -6f;
            MenuUi.At((RectTransform)slipText.transform, new Vector2(0, 1), new Vector2(36f, -48f), new Vector2(540f, 110f));
            slipHint = MenuUi.Text(slip, "Hint", serif, TypeRole.Label, Ink.Brown, TextAlignmentOptions.TopLeft); slipHint.characterSpacing = 8f;
            RefreshHint();
            MenuUi.At((RectTransform)slipHint.transform, new Vector2(1, 0), new Vector2(-18f, 10f), new Vector2(300f, 20f));

            GiantDirector.LaughBegan += OnLaugh;
            SettingsService.Changed += OnSettingsDomains;
        }

        void OnDestroy() { GiantDirector.LaughBegan -= OnLaugh; SettingsService.Changed -= OnSettingsDomains; }

        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d)
        {
            if ((d & Ochrebound.Core.Settings.SettingsDomain.Controls) != 0) RefreshHint();
        }

        void RefreshHint()
        {
            if (slipHint != null) slipHint.text = $"{GameControls.KeyShort("interact")}  \u00B7  TURN THE PAGE";
        }

        void OnLaugh(GiantActor g, Transform who)
        {
            if (table == null || Session.Mode != PlayMode.Story || g == null) return;
            string trig = g.Titan ? "titan_laugh" : "royal_laugh";
            foreach (var b in table.beats) if (b.trigger == trig && !Session.BeatSeen(b.id) && !queue.Contains(b)) { queue.Enqueue(b); break; }
        }

        /// <summary>Clear whatever is showing or waiting (a new mode, a new story).</summary>
        public void Restart(bool fresh)
        {
            queue.Clear(); slipOn = actOn = false; actAt = -1f;
            slipGroup.alpha = 0f; actGroup.alpha = 0f;
            nextAllowed = Time.unscaledTime + 2f;
        }

        /// <summary>The act's title page, a moment after the street is on screen.</summary>
        public void Opening(bool fresh, float delay = 1.0f)
        {
            if (table == null) return;
            actNum.text = (table.act ?? "").ToUpperInvariant(); actTitle.text = table.title; actLine.text = table.line;
            actAt = Time.unscaledTime + delay;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f), now = Time.unscaledTime;
            bool story = Session.Mode == PlayMode.Story && table != null;
            bool blocked = MenuRoot.Blocking || StreetInspections.SlipVisible || ViewfinderMode.Active;
            var k = Keyboard.current;
            bool turn = !blocked && ((GameControls.Interact != null && GameControls.Interact.WasPressedThisFrame())
                        || (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)));

            if (story && !blocked && actAt > 0f && now >= actAt) { actOn = true; actAt = -1f; actUntil = now + 5.5f; }
            if (actOn && (now > actUntil || turn || !story)) { actOn = false; nextAllowed = now + 3f; turn = false; }
            actGroup.alpha = Mathf.MoveTowards(actGroup.alpha, actOn && !blocked ? 1f : 0f, dt * (actOn ? 0.75f : 0.6f));

            if (story && !blocked && !actOn && actGroup.alpha < 0.01f)
            {
                var lead = Session.Lead();
                if (lead != null)
                {
                    float x = lead.transform.position.x;
                    foreach (var b in table.beats)
                        if (b.trigger == "x" && x >= b.x && !Session.BeatSeen(b.id) && !queue.Contains(b)) queue.Enqueue(b);
                }
                if (!slipOn && queue.Count > 0 && now >= nextAllowed) Open(queue.Dequeue(), lead != null ? lead.transform.position.x : 0f);
            }
            if (slipOn && (now > slipUntil || turn || !story)) { slipOn = false; nextAllowed = now + 4f; }
            slipGroup.alpha = blocked ? 0 : Mathf.MoveTowards(slipGroup.alpha, slipOn ? 1f : 0f, dt * (slipOn ? 1.1f : 0.8f));
        }

        void SetSlip(Beat b)
        {
            slipName.text = (b.name ?? "").ToUpperInvariant();
            slipText.text = b.text;
            float y = TypeScale.Stack(slipName, 36, 20, 528);
            y = TypeScale.Stack(slipText, 36, y, 528, TypeScale.Inset);
            float h = TypeScale.Stack(slipHint, 36, y, 528, TypeScale.Inset);
            slip.sizeDelta = new Vector2(600f, h);
            slip.GetComponentInChildren<RawImage>().uvRect = new Rect(0, 0, 600f / 256f, h / 256f);
        }

        void Open(Beat b, float x)
        {
            if (Session.BeatSeen(b.id)) return;
            SetSlip(b);
            slipOn = true;
            slipUntil = Time.unscaledTime + Mathf.Clamp(4.5f + b.text.Length * 0.055f, 6f, 12f);
            Session.MarkBeat(b.id, x);
            BeatOpened?.Invoke(b.id, b.cinematic ?? "");
            Debug.Log($"[Ochrebound] chronicle: {b.id} at x {x:0.0}");
        }
    }
}
