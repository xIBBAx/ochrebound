using System;
using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Performance;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ochrebound.Game.Menu
{
    /// <summary>
    /// OPTIONS (owner, 28 Nov 2026): a warm manuscript ledger over the world, three leaves:
    ///   Performance (the default): this machine and the tier it was given; Quality, Frame Cap, Resolution, Film Print,
    ///   World Life, Cool Laptop.
    ///   Display &amp; Sound: Window, UI Size, Volume, Music, Sound Effects, Soundtrack, Reduced Motion.
    ///   Controls: the play keys and the gamepad as they are bound.
    /// Every change is shown at once (no reload) and kept only on SAVE (owner: "give them save option"); DISCARD returns
    /// to what was saved. Leaving with unsaved changes asks once: Save and close, Discard, Keep editing.
    /// The copy is plain and adult: one line per setting, what it does, nothing more.
    /// Keyboard / gamepad: Up/Down choose a line, Left/Right change it, Enter (A) steps it on, Tab, Q/E or the shoulder
    /// buttons turn the leaf, Esc (B) closes. Mouse: hover, click the value (or its arrow), the wheel.
    /// Rows and leaves come and go with the Contextual Drift (MenuUi.Drift).
    /// </summary>
    public sealed class OptionsLedger
    {
        sealed class Row
        {
            public string Label, Note; public Func<string> Value; public Action<int> Change; public bool Static, ActionOnly;
            public GameControls.Row Control;
            public RectTransform Rt; public TextMeshProUGUI L, V; public RawImage Rule, Right; public PressCut Glyph; public float Lit, LabelW;
        }

        public readonly CanvasGroup Group;
        public Action Closed;
        readonly MenuStyle style;
        readonly RectTransform panel, body;
        readonly TextMeshProUGUI[] tabs = new TextMeshProUGUI[3];
        readonly RawImage tabRule;
        readonly RawImage[] tabMarks = new RawImage[3], actionMarks = new RawImage[3];
        static readonly PressCut[] TabCuts = { PressCut.Performance, PressCut.DisplaySound, PressCut.Controls };
        readonly TextMeshProUGUI note, status, card, head;
        readonly TextMeshProUGUI[] actions = new TextMeshProUGUI[3];
        readonly RawImage[] actionRules = new RawImage[3];
        readonly float[] actionLit = new float[3], actionW = new float[3];
        readonly List<Row> rows = new List<Row>();
        public readonly Drift Frame = new Drift(), Leaf = new Drift();
        // the focus (11 Dec 2026): one model for keys, pad and pointer, by zone (Core.Ui.OptionsNav): the leaf names, the
        // leaf's lines, the footer. It replaces "sel" (-1 the names, rows.Count.. the footer), where the pointer's arrival on
        // a line rebuilt under it took the focus away from the names (RIGHT on PERFORMANCE then changed a value)
        readonly Ochrebound.Core.Ui.OptionsNav nav = new Ochrebound.Core.Ui.OptionsNav(3);
        int tab;
        int listeningRow = -1, listenArmedFrame = -1;
        string listenFeedback; float listenFeedbackT;
        static readonly string[] TabNames = { "Performance", "Display & Sound", "Controls" };
        const float PanelW = 1180f, PanelH = 820f, RowH = 50f;
        float rowsTop, curRowH = RowH;

        public bool Open => Group.alpha > 0.01f && Group.blocksRaycasts;
        public bool Asking => nav.Asking;
        /// <summary>Where the focus is (the tests read it).</summary>
        public Ochrebound.Core.Ui.FocusZone Zone => nav.Zone;
        public int FocusedRow => nav.Row;
        public int FooterIndex => nav.FooterIndex;
        public int RowCount => rows.Count;
        /// <summary>A line's place on the page (the tests put the pointer there).</summary>
        public RectTransform RowRect(int i) => i >= 0 && i < rows.Count ? rows[i].Rt : null;
        /// <summary>The ledger's own card (a press on it must never close the page).</summary>
        public RectTransform Card => panel;
        public bool Listening => listeningRow >= 0;
        public int Tab => tab;

        public OptionsLedger(RectTransform canvas, MenuStyle style)
        {
            this.style = style;
            var root = MenuUi.Stretch(MenuUi.Rect("Options", canvas));
            Group = MenuUi.Group(root);
            // the world stays softly visible behind a warm dimming
            var dim = MenuUi.Stretch((RectTransform)MenuUi.Raw(root, "Dim", Texture2D.whiteTexture, Ink.A(Ink.Night, 0.38f)).transform);
            MenuUi.Backdrop(dim, RequestClose);
            panel = MenuUi.Card(MenuUi.At(MenuUi.Rect("Ledger", root), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelW, PanelH)));
            var paper = MenuUi.Stretch((RectTransform)MenuUi.Raw(panel, "Parchment", Ink.Paper(), Ink.A(Ink.Parchment, 0.96f)).transform);
            paper.GetComponent<RawImage>().uvRect = new Rect(0, 0, PanelW / 256f, PanelH / 256f);
            FrameLines(panel, 14f, 1.6f, 0.55f); FrameLines(panel, 20f, 0.8f, 0.35f);
            head = MenuUi.Text(panel, "Heading", style.Serif, TypeRole.Body, Ink.Black, TextAlignmentOptions.Center);
            head.text = "OPTIONS"; head.characterSpacing = 30f;
            MenuUi.At((RectTransform)head.transform, new Vector2(0.5f, 1f), new Vector2(0, -42f), new Vector2(600f, 40f));
            for (int i = 0; i < 3; i++)
            {
                var t = MenuUi.Text(panel, "Leaf " + TabNames[i], style.Serif, TypeRole.Label, Ink.Brown, TextAlignmentOptions.Center);
                t.text = TabNames[i].ToUpperInvariant(); t.characterSpacing = 14f; tabs[i] = t;
                var rt = MenuUi.At((RectTransform)t.transform, new Vector2(0.5f, 1f), new Vector2(-300f + 300f * i, -96f), new Vector2(290f, 36f));
                tabMarks[i] = PressCuts.Beside(t, TabCuts[i]);
                int k = i;
                MenuUi.HitArea(rt, () => { }, () => { var r = nav.ClickTab(k); if (r.Kind == Ochrebound.Core.Ui.NavKind.TabSwitched) SetTab(r.Value); });
            }
            tabRule = MenuUi.Raw(panel, "Leaf rule", Ink.Hairline(), Ink.Rubric);
            var sep = MenuUi.Raw(panel, "Rule under the leaves", Texture2D.whiteTexture, Ink.A(Ink.Black, 0.18f));
            MenuUi.At((RectTransform)sep.transform, new Vector2(0.5f, 1f), new Vector2(0, -132f), new Vector2(PanelW - 120f, 1f));
            body = MenuUi.Stretch(MenuUi.Rect("Leaf", panel));
            card = MenuUi.Text(panel, "This machine", style.SerifItalic, TypeRole.Secondary, Ink.Brown, TextAlignmentOptions.TopLeft);
            card.richText = false;
            MenuUi.At((RectTransform)card.transform, new Vector2(0, 1), new Vector2(80f, -168f), new Vector2(PanelW - 160f, 36f));
            note = MenuUi.Text(panel, "Note", style.SerifItalic, TypeRole.Secondary, Ink.Brown, TextAlignmentOptions.TopLeft);
            note.textWrappingMode = TextWrappingModes.Normal;
            MenuUi.At((RectTransform)note.transform, new Vector2(0, 0), new Vector2(80f, 96f), new Vector2(PanelW - 160f, 52f));
            // the footer: SAVE · DISCARD (· KEEP EDITING when asking), with the state beside it
            string[] words = { "Save", "Discard", "Keep editing" };
            for (int i = 0; i < 3; i++)
            {
                var a = MenuUi.Text(panel, "Footer " + words[i], style.Serif, TypeRole.Label, Ink.Brown, TextAlignmentOptions.Left);
                a.text = words[i].ToUpperInvariant(); a.characterSpacing = 8f; actions[i] = a;
                a.ForceMeshUpdate(); actionW[i] = a.preferredWidth;
                var ar = MenuUi.At((RectTransform)a.transform, new Vector2(0, 0), new Vector2(80f + 184f * i, 52f), new Vector2(i == 2 ? 228f : 176f, 36f));
                ar.pivot = new Vector2(0f, 0.5f);
                if (i < 2)
                {
                    actionMarks[i] = PressCuts.Beside(a, i == 0 ? PressCut.Apply : PressCut.Discard);
                    if (actionMarks[i] != null) actionW[i] += PressCuts.Inset;
                }
                actionRules[i] = MenuUi.Raw(ar, "Rule", Ink.Hairline(), Ink.Rubric);
                var rr = (RectTransform)actionRules[i].transform; rr.anchorMin = rr.anchorMax = new Vector2(0, 0); rr.pivot = new Vector2(0, 0.5f); rr.anchoredPosition = new Vector2(-2f, 2f);
                int k = i;
                MenuUi.HitArea(ar, () => { if (Visible(k)) nav.PointFooter(k); }, () => { if (Visible(k)) Act(k); });
            }
            status = MenuUi.Text(panel, "Now", style.Serif, TypeRole.Label, Ink.Brown, TextAlignmentOptions.BottomRight);
            status.characterSpacing = 8f;
            MenuUi.At((RectTransform)status.transform, new Vector2(1, 0), new Vector2(-80f, 36f), new Vector2(360f, 32f));
            // the frame's drift: heading, leaves, the machine, the note and the footer (the rows have their own)
            Frame.Add((RectTransform)head.transform, () => 6f);
            for (int i = 0; i < 3; i++) { int k = i; Frame.Add((RectTransform)tabs[i].transform, () => 5f + k * 0.1f); }
            Frame.Add((RectTransform)tabRule.transform, () => 5.5f);
            Frame.Add((RectTransform)card.transform, () => 4.1f);
            Frame.Add((RectTransform)note.transform, () => 1f);
            for (int i = 0; i < 3; i++) { int k = i; Frame.Add((RectTransform)actions[i].transform, () => 2f + k * 0.1f); }
            Frame.Add((RectTransform)status.transform, () => 2.5f);
            Frame.Snap(false);
            nav.Open(0, true);
            SetTab(0);
            PerformanceGovernor.Changed += Refresh;
            SettingsService.Changed += OnSettingsDomains;
        }

        /// <summary>Release global event subscriptions when MenuRoot tears down.</summary>
        public void Dispose()
        {
            CancelListen();
            PerformanceGovernor.Changed -= Refresh;
            SettingsService.Changed -= OnSettingsDomains;
            GameControls.CancelRebind();
        }

        /// <summary>Abort any active key capture cleanly (on Esc, focus loss, tab switch, or menu close).</summary>
        public void CancelListen()
        {
            if (listeningRow < 0) return;
            listeningRow = -1;
            listenArmedFrame = -1;
            Refresh();
        }

        void BeginListen(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= rows.Count || rows[rowIndex].Control == null) return;
            nav.PointRow(rowIndex);
            listeningRow = rowIndex;
            listenArmedFrame = Time.frameCount;
            listenFeedback = null;
            listenFeedbackT = 0f;
            Refresh();
        }

        /// <summary>Frame-exact keyboard capture while listening for a custom keybind; called from MenuRoot before menu nav.</summary>
        public void TickListen()
        {
            if (listeningRow < 0 || listeningRow >= rows.Count) { listeningRow = -1; return; }
            if (Time.frameCount <= listenArmedFrame) return; // skip the Enter/Space frame that opened listening
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
            {
                CancelListen();
                listenFeedback = "Kept previous key."; listenFeedbackT = 2.0f;
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                CancelListen();
                listenFeedback = "Kept previous key."; listenFeedbackT = 2.0f;
                return;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                CancelListen();
                listenFeedback = "Kept previous key."; listenFeedbackT = 2.0f;
                return;
            }
            var all = kb.allKeys;
            for (int i = 0; i < all.Count; i++)
            {
                var key = all[i];
                if (key == null || !key.wasPressedThisFrame) continue;
                var gcRow = rows[listeningRow].Control;
                string path = "<Keyboard>/" + key.name;
                if (!GameControls.TryBind(gcRow, path, out string swapped, out string reject))
                {
                    listenFeedback = reject;
                    listenFeedbackT = 4.5f;
                    return;
                }
                listeningRow = -1;
                listenArmedFrame = -1;
                string newKey = GameControls.KeyName(gcRow);
                SettingsService.Preview(s => s.Bindings = GameControls.SaveOverrides());
                listenFeedback = !string.IsNullOrEmpty(swapped)
                    ? $"{gcRow.Label} set to {newKey}  \u00B7  swapped with {swapped}."
                    : $"{gcRow.Label} set to {newKey}  \u00B7  Save to keep.";
                listenFeedbackT = 3.5f;
                Refresh();
                return;
            }
        }

        static void FrameLines(RectTransform p, float inset, float w, float a)
        {
            var c = Ink.A(Ink.Black, a);
            void Line(string n, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
            {
                var r = (RectTransform)MenuUi.Raw(p, n, Texture2D.whiteTexture, c).transform;
                r.anchorMin = amin; r.anchorMax = amax; r.offsetMin = omin; r.offsetMax = omax;
            }
            Line("Frame top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(inset, -inset - w), new Vector2(-inset, -inset));
            Line("Frame bottom", new Vector2(0, 0), new Vector2(1, 0), new Vector2(inset, inset), new Vector2(-inset, inset + w));
            Line("Frame left", new Vector2(0, 0), new Vector2(0, 1), new Vector2(inset, inset), new Vector2(inset + w, -inset));
            Line("Frame right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-inset - w, inset), new Vector2(-inset, -inset));
        }

        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + " %";
        static GameSettings S => SettingsService.Current;

        static string TierName(int q) => q < 0 ? $"Auto · {HardwareClassifier.Label(HardwareProfiler.Detected)}" : HardwareClassifier.Label((QualityTier)q);
        static string PrintName(PrintMode p) => p == PrintMode.Full ? "Full" : p == PrintMode.StillGrain ? "Still grain" : "Off";
        static string LifeName(MotionDensity m) => m == MotionDensity.Minimal ? "Quiet" : m == MotionDensity.Standard ? "Lively" : "Bustling";
        static string TrackName(int t) => t == GameSettings.SoundtrackLoFi ? "Lo-Fi Ambient" : "Original Score";
        static string ShakeName(int v) => v == GameSettings.ShakeOff ? "Off" : v == GameSettings.ShakeSoft ? "Soft" : "Full";
        static TierSettings TierDefaults => HardwareClassifier.Settings(PerformanceGovernor.ActiveTier);

        static int Cycle(int[] vals, int cur, int d) { int i = Array.IndexOf(vals, cur); if (i < 0) i = 0; return vals[(i + d + vals.Length) % vals.Length]; }
        static float Cycle(float[] vals, float cur, int d)
        {
            int i = 0; float best = float.MaxValue;
            for (int k = 0; k < vals.Length; k++) { float dd = Mathf.Abs(vals[k] - cur); if (dd < best) { best = dd; i = k; } }
            return vals[(i + d + vals.Length) % vals.Length];
        }

        static void Edit(Action<GameSettings> e)
        {
            SettingsService.Preview(e);
            Audio.WorldSoundscape.Ui();
        }

        void SetTab(int t)
        {
            CancelListen();
            listenFeedback = null; listenFeedbackT = 0f;
            tab = (t + 3) % 3;
            Leaf.Clear();
            foreach (Transform c in body) { c.gameObject.SetActive(false); UnityEngine.Object.Destroy(c.gameObject); }
            rows.Clear();
            card.gameObject.SetActive(tab == 0);
            rowsTop = tab == 0 ? -228f : -152f;
            curRowH = tab == 2 ? 36f : tab == 1 ? 48f : RowH;
            if (tab == 0)
            {
                Add("Quality", "Auto lowers detail if the frame rate drops.",
                    () => TierName(S.Quality), d => Edit(s => s.Quality = Cycle(new[] { -1, 0, 1, 2, 3 }, s.Quality, d)));
                Add("Frame cap", LaunchArgs.Web
                        ? $"The highest frame rate. The browser draws on whole refreshes of this {HardwareProfiler.DisplayHz:0} Hz display."
                        : "The highest frame rate. Lower runs cooler and quieter.",
                    () => S.FpsCap < 0 ? $"Auto · {TierDefaults.FpsCap} fps" : S.FpsCap == 0 ? "Display rate (VSync)" : S.FpsCap + " fps",
                    d => Edit(s => s.FpsCap = Cycle(GameSettings.FpsCaps, s.FpsCap, d)));
                Add("Resolution", "A lower resolution can help this device run cooler.",
                    () => S.RenderScale <= 0f ? $"Auto · {Pct(TierDefaults.RenderScale)}" : Pct(S.RenderScale),
                    d => Edit(s => s.RenderScale = Cycle(GameSettings.RenderScales, s.RenderScale, d)));
                Add("Film print", "The grain and warmth of a film print over the picture.",
                    () => S.Print < 0 ? $"Auto · {PrintName(TierDefaults.Print)}" : PrintName((PrintMode)S.Print),
                    d => Edit(s => s.Print = Cycle(new[] { -1, 0, 1, 2 }, s.Print, d)));
                Add("World life", "Choose how busy the street feels.",
                    () => S.Motion < 0 ? $"Auto · {LifeName(TierDefaults.Motion)}" : LifeName((MotionDensity)S.Motion),
                    d => Edit(s => s.Motion = Cycle(new[] { -1, 0, 1, 2 }, s.Motion, d)));
                Add("Cool laptop", "Active under Eco and Laptop Cool. On higher presets, holds 45 fps, lightens effects and rests in the background.",
                    () => TierResolver.CoolLaptopLabel(S.CoolLaptop, TierDefaults.Tier), d => Edit(s => s.CoolLaptop = !s.CoolLaptop));
            }
            else if (tab == 1)
            {
                Add("Window", LaunchArgs.Web ? "Full screen in the browser. Esc returns to the page." : "Full screen, or a window you can resize.",
                    () => (LaunchArgs.Web ? WebSync.Fullscreen : S.Fullscreen) ? "Full screen" : "Windowed",
                    d => { if (LaunchArgs.Web) WebSync.RequestFullscreen(); else Edit(s => s.Fullscreen = !s.Fullscreen); });
                Add("Interface size", "The size of the menus and the words on screen.",
                    () => Pct(S.UiScale), d => Edit(s => s.UiScale = Cycle(GameSettings.UiScales, s.UiScale, d)));
                Add("Volume", "The overall loudness of the game.", () => Pct(S.Master), d => Edit(s => s.Master = GameSettings.StepVolume(s.Master, d)));
                Add("Music", "", () => S.MusicEnabled ? "On" : "Off", _ => Edit(s => s.ToggleMusic()));
                Add("Sound Effects", "", () => S.EffectsOff ? "Off" : "On", _ => Edit(s => s.EffectsOff = !s.EffectsOff));
                Add("Soundtrack", "Choose the original score or the lo-fi track.",
                    () => TrackName(S.Soundtrack), _ => Edit(s =>
                    {
                        bool enabled = s.MusicEnabled;
                        s.Soundtrack = s.Soundtrack == GameSettings.SoundtrackLoFi ? GameSettings.SoundtrackOriginal : GameSettings.SoundtrackLoFi;
                        s.MusicOff = !enabled;
                    }));
                Add("Hour of day", "Choose the light or follow your local time.",
                    () => S.HourFromClock ? "Local time" : Ochrebound.Game.World.SceneLighting.HourName(S.SunHour),
                    d => Edit(s =>
                    {
                        // the five hours, then "Local time" (index 5): the hour your own clock says, kept up to date as you play
                        int i = (s.HourFromClock ? 5 : Math.Max(0, Array.IndexOf(GameSettings.SunHours, s.SunHour))) + d;
                        i = (i % 6 + 6) % 6;
                        s.HourFromClock = i == 5;
                        s.SunHour = i == 5 ? Ochrebound.Game.World.StreetExpression.OutsideHour() : GameSettings.SunHours[i];
                    }));
                Add("Basin wind", "How briskly the mountain air carries cloth, leaves and chimney smoke.",
                    () => Ochrebound.Game.World.GlobalWindField.MoodName(S.WindMood),
                    d => Edit(s => s.WindMood = Cycle(new[] { GameSettings.WindStill, GameSettings.WindGentle, GameSettings.WindBrisk, GameSettings.WindGusts }, s.WindMood, d)));
                Add("Reduced motion", "Calmer menus and camera: no drifting, swaying or shaking.",
                    () => S.ReducedMotion ? "On" : "Off", d => Edit(s => s.ReducedMotion = !s.ReducedMotion));
                Add("Shake", "How much the street shakes when a giant laughs.",
                    () => ShakeName(S.Shake), d => Edit(s => s.Shake = Cycle(new[] { GameSettings.ShakeOff, GameSettings.ShakeSoft, GameSettings.ShakeFull }, s.Shake, d)));
                AddStatic("Framing", "Composed for 16:9 to 21:9. Other shapes get clean bars, never a cropped view.", "16:9 to 21:9");
            }
            else
            {
                var gcRows = GameControls.Rows;
                for (int i = 0; i < gcRows.Length; i++)
                {
                    int idx = i;
                    var gc = gcRows[i];
                    var row = MakeRow(gc.Label, gc.Note + " Click or press Enter to rebind.",
                        () => listeningRow == idx ? "<color=#9A3B22>Press a key\u2026</color>" : GameControls.RowValueDisplay(gc),
                        _ => BeginListen(idx), false, actionOnly: true, control: gc);
                    rows.Add(row);
                }
                rows.Add(MakeRow("Reset controls", "Restore all play keys to defaults (Pause stays on Esc \u00B7 Start).",
                    () => GameControls.AllDefault() ? "Defaults" : "Restore defaults",
                    _ =>
                    {
                        CancelListen();
                        if (GameControls.AllDefault())
                        {
                            listenFeedback = "All controls are already at defaults.";
                            listenFeedbackT = 2.4f;
                        }
                        else
                        {
                            SettingsService.Preview(s => s.Bindings = "");
                            listenFeedback = "Controls restored to defaults  \u00B7  Save to keep.";
                            listenFeedbackT = 3.2f;
                        }
                    }, false, actionOnly: true));
            }
            nav.BeginRows();
            foreach (var r in rows) nav.AddRow(!r.Static, !r.Static && !r.ActionOnly);
            nav.EndRows();
            TintTabs();
            tabs[tab].ForceMeshUpdate();
            var tr = (RectTransform)tabRule.transform; float tw = tabs[tab].preferredWidth + tabs[tab].margin.x;
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 1f); tr.pivot = new Vector2(0f, 0.5f);
            tr.sizeDelta = new Vector2(tw, 8f); tr.anchoredPosition = new Vector2(-300f + 300f * tab - tw * 0.5f, -136f);
            // the new leaf's rows sweep in, one after another (a new leaf starts hidden and drifts in)
            for (int i = 0; i < rows.Count; i++) { int k = i; Leaf.Add(rows[i].Rt, () => k); }
            Leaf.Snap(false);
            Leaf.Set(Frame.Shown, Frame.Shown ? 0.02f : 0f);
            Refresh();
        }

        void Add(string label, string noteText, Func<string> value, Action<int> change) => rows.Add(MakeRow(label, noteText, value, change, false));
        void AddStatic(string label, string noteText, string value) => rows.Add(MakeRow(label, noteText, () => value, null, true));

        Row MakeRow(string label, string noteText, Func<string> value, Action<int> change, bool isStatic, bool actionOnly = false, GameControls.Row control = null)
        {
            var r = new Row { Label = label, Note = noteText, Value = value, Change = change, Static = isStatic, ActionOnly = actionOnly, Control = control };
            int index = rows.Count;
            r.Rt = MenuUi.At(MenuUi.Rect(label, body), new Vector2(0.5f, 1f), new Vector2(0f, rowsTop - index * curRowH), new Vector2(PanelW - 160f, curRowH));
            r.L = MenuUi.Text(r.Rt, "Label", style.Serif, TypeRole.Secondary, Ink.Black, TextAlignmentOptions.Left); r.L.text = label;
            MenuUi.Stretch((RectTransform)r.L.transform);
            r.L.ForceMeshUpdate(); r.LabelW = r.L.preferredWidth;
            r.V = MenuUi.Text(r.Rt, "Value", isStatic ? style.Serif : style.SerifItalic, TypeRole.Secondary, Ink.Brown, TextAlignmentOptions.Right);
            var vr = MenuUi.Stretch((RectTransform)r.V.transform); vr.offsetMax = new Vector2(-32f, 0f);
            if (!isStatic)
            {
                var more = MenuUi.At(MenuUi.Rect("More", r.Rt), new Vector2(1, 0.5f), Vector2.zero, new Vector2(26f, curRowH));
                r.Glyph = control != null ? PressCut.Rebind : actionOnly ? PressCut.Restore : PressCut.Change;
                r.Right = PressCuts.Create(more, r.Glyph, Ink.A(Ink.Rubric, 0f));
                if (r.Right != null)
                    MenuUi.At(r.Right.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
                MenuUi.HitArea(more, () => Focus(index), () => { Focus(index); r.Change?.Invoke(1); Refresh(); });
            }
            r.Rule = MenuUi.Raw(r.Rt, "Rule", Ink.Hairline(), Ink.Rubric);
            var rr = (RectTransform)r.Rule.transform; rr.anchorMin = rr.anchorMax = new Vector2(0, 0); rr.pivot = new Vector2(0, 0.5f); rr.anchoredPosition = new Vector2(-2f, 4f);
            MenuUi.HitArea(r.Rt, () => Focus(index), () => { Focus(index); if (!r.Static) { r.Change?.Invoke(1); Refresh(); } },
                d => { Focus(index); if (!r.Static && !r.ActionOnly) { r.Change?.Invoke(d); Refresh(); } });
            return r;
        }

        void TintTabs()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].color = i == tab ? Ink.Rubric : Ink.Brown;
                if (tabMarks[i] != null) tabMarks[i].color = tabs[i].color;
            }
        }

        void Focus(int i) { if (!Listening) nav.PointRow(i); }

        bool Visible(int action) => action < 2 || nav.Asking;

        /// <summary>Settings changed: acts only when its own domains did (every value it shows).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if (d != Ochrebound.Core.Settings.SettingsDomain.None) Refresh(); }

        public void Refresh()
        {
            foreach (var r in rows) r.V.text = r.Value();
            if (tab == 0)
            {
                var gpu = GraphicsName(HardwareProfiler.Profile.GpuName);
                card.text = $"{gpu}  ·  Suggested quality: {HardwareClassifier.Label(HardwareProfiler.Detected)}";
            }
            status.text = SettingsService.Dirty ? "Unsaved changes" : "Saved";
        }

        // The raw string still belongs to the classifier. Only the product name belongs on the leaf.
        public static string GraphicsName(string renderer)
        {
            string s = (renderer ?? "").Trim();
            if (s.Length == 0 || s.IndexOf("SwiftShader", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Browser graphics";
            string Strip(string pattern) => System.Text.RegularExpressions.Regex.Replace(
                s, pattern, "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
            s = Strip(@"^ANGLE\s*\([^,]+,\s*");
            s = Strip(@"\((?:R|TM|0x[0-9a-f]+)\)|[™®]");
            s = Strip(@"^(?:ANGLE Metal Renderer:\s*|[A-Z]+ Corporation\s+)");
            s = Strip(@"(?:,|\b(?:Direct3D|D3D|OpenGL|Vulkan|vs_|ps_|Metal API|PCIe)).*$");
            s = s.TrimEnd(' ', ')', '/');
            return s.Length > 0 && s.Length <= 52 && !s.Contains("ANGLE") && s.IndexOfAny(new[] {'<','>','\n','\r'}) < 0
                ? System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ") : "Graphics processor";
        }

        public void Show(bool on)
        {
            CancelListen();
            listenFeedback = null; listenFeedbackT = 0f;
            MenuUi.Show(Group, on);
            if (on) { nav.Open(tab, false); Refresh(); }
            else if (nav.Asking) nav.EndAsk();
            Frame.Set(on, on ? 0.12f : 0f);         // after the page under it has begun to leave
            Leaf.Set(on, on ? 0.16f : 0f);
        }

        void Act(int k)
        {
            CancelListen();
            switch (k)
            {
                case 0:   // the ink mark shows only if a save ever takes > 400 ms
                    { int mark = InkMark.Begin(); SettingsService.Commit(); InkMark.End(mark); }
                    Debug.Log("[Ochrebound] options saved"); if (nav.Asking) { nav.EndAsk(); Closed?.Invoke(); } break;
                case 1: SettingsService.Revert(); Debug.Log("[Ochrebound] options discarded: back to the saved settings"); if (nav.Asking) { nav.EndAsk(); Closed?.Invoke(); } else SetTab(tab); break;
                case 2: nav.EndAsk(); break;
            }
            Refresh();
        }

        /// <summary>Close (Esc / B): straight away when nothing is unsaved, otherwise ask once.</summary>
        public void RequestClose()
        {
            if (Listening) { CancelListen(); return; }
            if (nav.Asking) { Act(2); return; }              // Esc while asking = keep editing
            if (!SettingsService.Dirty) { Closed?.Invoke(); return; }
            nav.Ask();                                       // the footer asks; SAVE is chosen
        }

        /// <summary>Keys while open (MenuRoot reads them once a frame; nothing else moves this page's focus). nav: Up / Down;
        /// change: Left / Right; leaf: -1 / +1 turns the leaf (Tab, Q / E, the shoulders).</summary>
        public void Keys(int navStep, int change, bool confirm, bool back, int leaf)
        {
            if (Listening) return;
            if (back) { RequestClose(); return; }
            if (leaf != 0) { Do(nav.TurnLeaf(leaf)); return; }
            if (navStep != 0) Do(nav.Vertical(navStep));
            else if (change != 0) Do(nav.Horizontal(change));
            else if (confirm) Do(nav.Confirm());
        }

        void Do(Ochrebound.Core.Ui.NavResult r)
        {
            switch (r.Kind)
            {
                case Ochrebound.Core.Ui.NavKind.TabSwitched: SetTab(r.Value); break;
                case Ochrebound.Core.Ui.NavKind.AdjustRow: rows[nav.Row].Change?.Invoke(r.Value); Refresh(); break;
                case Ochrebound.Core.Ui.NavKind.ActivateRow: rows[r.Value].Change?.Invoke(1); Refresh(); break;
                case Ochrebound.Core.Ui.NavKind.FooterAct: if (Visible(r.Value)) Act(r.Value); break;
            }
        }

        public void Tick(float dt, float alphaTarget)
        {
            Group.alpha = Mathf.MoveTowards(Group.alpha, alphaTarget, dt * (alphaTarget > Group.alpha ? 5f : 3.5f));
            // hidden and staying hidden (the street, the title, the pause): GroupGate has its canvas off, so nothing below is
            // drawn. Run every frame it rebuilt ~15 text meshes and serialised the settings twice (SettingsService.Dirty), the
            // street's largest garbage (~5.5 KB and 70 allocations a frame, measured 29 Nov 2026). The first frame the page
            // is asked for runs it all again before anything shows.
            if (Group.alpha <= 0f && alphaTarget <= 0f) return;
            if (listenFeedbackT > 0f) { listenFeedbackT -= dt; if (listenFeedbackT <= 0f) listenFeedback = null; }
            Frame.Tick(dt); Leaf.Tick(dt);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                bool isLit = Listening ? i == listeningRow : nav.Zone == Ochrebound.Core.Ui.FocusZone.Rows && i == nav.Row;
                r.Lit = Mathf.MoveTowards(r.Lit, isLit ? 1f : 0f, dt * 5f);
                float e = MenuUi.Ease(r.Lit);
                r.L.color = Color.Lerp(Ink.Black, Ink.Rubric, r.Static ? 0f : e);
                ((RectTransform)r.Rule.transform).sizeDelta = new Vector2(r.LabelW * e, 8f);
                r.Rule.uvRect = new Rect(0, 0, Mathf.Max(0.001f, e), 1);
                if (r.Right != null)
                {
                    bool waiting = Listening && i == listeningRow;
                    r.Right.uvRect = PressCuts.Uv(waiting ? PressCut.Keyboard : r.Glyph);
                    r.Right.color = Ink.A(Ink.Rubric, waiting ? 1f : 0.85f * e);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                bool vis = Visible(i);
                actions[i].gameObject.SetActive(vis);
                if (!vis) continue;
                bool chosen = !Listening && nav.Zone == Ochrebound.Core.Ui.FocusZone.Footer && nav.FooterIndex == i;
                actionLit[i] = Mathf.MoveTowards(actionLit[i], chosen ? 1f : 0f, dt * 5f);
                float e = MenuUi.Ease(actionLit[i]);
                actions[i].color = Color.Lerp(Ink.Brown, Ink.Rubric, e);
                if (actionMarks[i] != null) actionMarks[i].color = actions[i].color;
                ((RectTransform)actionRules[i].transform).sizeDelta = new Vector2(actionW[i] * e, 8f);
                actionRules[i].uvRect = new Rect(0, 0, Mathf.Max(0.001f, e), 1);
            }
            bool onTabs = !Listening && !nav.Asking && nav.Zone == Ochrebound.Core.Ui.FocusZone.Tabs;
            TintTabs();
            // the leaf rule shows where the focus is: full under the names while they hold it, faint otherwise
            tabRule.color = Ink.A(Ink.Rubric, onTabs ? 0.85f : 0.35f);
            note.text = Listening
                ? (!string.IsNullOrEmpty(listenFeedback) ? listenFeedback : "Esc keeps the previous key.")
                : !string.IsNullOrEmpty(listenFeedback) ? listenFeedback
                : nav.Asking ? "Keep the changes you made?"
                : nav.Zone == Ochrebound.Core.Ui.FocusZone.Rows && nav.Row >= 0 && nav.Row < rows.Count ? rows[nav.Row].Note
                : nav.Zone == Ochrebound.Core.Ui.FocusZone.Footer && nav.FooterIndex == 0 ? (SettingsService.Dirty ? "Keep these settings." : "")
                : nav.Zone == Ochrebound.Core.Ui.FocusZone.Footer && nav.FooterIndex == 1 ? (SettingsService.Dirty ? "Restore your saved settings." : "")
                : "";
        }
    }
}
