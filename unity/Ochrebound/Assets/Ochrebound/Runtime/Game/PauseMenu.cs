using System;
using System.Collections.Generic;
using System.Linq;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Cinema;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game
{
    /// <summary>
    /// The pause slip (Esc, Start/Options, or the Pause tab on a phone): Resume, Settings, Controls, Back to the title,
    /// Quit. Settings: Reduced motion, Sound captions, Caption size, four volumes, Full screen and Resolution (desktop).
    /// Controls: every play key, rebindable (Esc keeps the old key), reset to the defaults. In play the world stops
    /// (time and sound pause); on the title screen it opens over the cast. Keyboard (arrows, Enter, Esc), controller
    /// (d-pad, A, B), mouse and touch (tap a row, tap outside to go back). Never opens over a cinematic (Esc skips it)
    /// or the Atelier (Esc closes it).
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public TMP_FontAsset Display, Text, UI;
        public Transform Panel;
        public SpriteRenderer Paper;
        public Camera Cam;
        public int SortingOrder = 420;
        public bool InTitleScene;
        public float Width = 5.0f;
        public string TitleScene = "CharacterSelect";

        public enum Page { Main, Settings, Controls, Recollections }
        public bool IsOpen { get; private set; }
        public static bool AnyOpen => open != null;
        public Page CurrentPage => page;
        public string TitleText => title != null ? title.text : "";
        public static int ClosedFrame { get; private set; } = -1;
        static PauseMenu open;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { open = null; ClosedFrame = -1; }

        sealed class Row { public string Label; public Func<string> Value; public Action<int> Change; public Action Confirm; }
        Page page; int sel; bool listening; float navCooldown; string note = ""; float noteUntil;
        List<Row> rows = new List<Row>();
        readonly List<TextMeshPro> labels = new List<TextMeshPro>(), values = new List<TextMeshPro>();
        TextMeshPro title, footer, version, marker;

        bool OpenPressed()
        {
            var k = Keyboard.current; var g = Gamepad.current;
            return (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.startButton.wasPressedThisFrame) || TouchInput.PausePressed;
        }

        bool CanOpen()
        {
            if (CinematicDirector.AnyPlaying || Ochrebound.Game.Cinema.FilmPlayer.Playing || CharacterSelect.SettingOff) return false;
            if (Ochrebound.Game.Story.StoryOverlay.Holding) return false;       // the Listening Desk or a folio is up (or just shut)
            foreach (var a in FindObjectsByType<Atelier>(FindObjectsSortMode.None)) if (a.IsOpen || a.ClosedFrame == Time.frameCount) return false;
            return Time.frameCount != ClosedFrame;
        }

        void Update()
        {
            if (!IsOpen) { if (OpenPressed() && CanOpen()) Open(); return; }
            if (listening) return;
            var k = Keyboard.current; var g = Gamepad.current;
            int nav = 0, change = 0; bool confirm = false, back = false;
            navCooldown -= Time.unscaledDeltaTime;
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) nav = -1;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) nav = 1;
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) change = -1;
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) change = 1;
                confirm |= k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                back |= k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
            }
            if (g != null)
            {
                var d = g.dpad.ReadValue() + g.leftStick.ReadValue();
                if (navCooldown <= 0f && Mathf.Abs(d.y) > 0.6f) { nav = d.y > 0 ? -1 : 1; navCooldown = 0.22f; }
                if (navCooldown <= 0f && Mathf.Abs(d.x) > 0.6f) { change = d.x > 0 ? 1 : -1; navCooldown = 0.22f; }
                if (d.sqrMagnitude < 0.09f) navCooldown = 0f;
                confirm |= g.buttonSouth.wasPressedThisFrame;
                back |= g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame;
            }
            if (TouchInput.PausePressed) back = true;
            if (PointerUi.Pressed(Cam, out var w))
            {
                int hit = PointerUi.Hit(labels, w); if (hit < 0) hit = PointerUi.Hit(values, w);
                if (hit >= 0 && hit < rows.Count) { sel = hit; confirm = true; }
                else if (!PointerUi.Inside(Paper, w)) back = true;
            }
            if (back) { if (page == Page.Main) Close(); else Show(Page.Main); return; }
            if (nav != 0 && rows.Count > 0) sel = (sel + nav + rows.Count) % rows.Count;
            if (rows.Count > 0)
            {
                var r = rows[sel];
                if (change != 0 && r.Change != null) r.Change(change);
                if (confirm) { if (r.Confirm != null) r.Confirm(); else r.Change?.Invoke(1); }
            }
            if (IsOpen) Layout();
        }

        public void Open()
        {
            IsOpen = true; open = this;
            PlayerInput2D.Lock(this);
            if (!InTitleScene) { Ochrebound.Game.Menu.WorldTime.Hold(this, true); AudioPause.Set(this, true); }
            Show(Page.Main);
        }

        public void Close()
        {
            IsOpen = false; if (open == this) open = null; ClosedFrame = Time.frameCount;
            if (Panel != null) Panel.gameObject.SetActive(false);
            Ochrebound.Game.Menu.WorldTime.Hold(this, false); AudioPause.Set(this, false);   // its own hold only
            PlayerInput2D.Unlock(this, 0.15f);
        }

        void OnDisable() { if (IsOpen) Close(); }

        /// <summary>Lay a page out (also called by the type audit in the editor).</summary>
        public void Show(Page p)
        {
            page = p; sel = 0;
            if (Panel != null) Panel.gameObject.SetActive(true);
            rows = Build(p);
            Ensure();
            Layout();
        }

        List<Row> Build(Page p)
        {
            var s = SettingsService.Current;
            var r = new List<Row>();
            bool web = Application.platform == RuntimePlatform.WebGLPlayer, desktop = !web && !Application.isEditor;
            string onOff(bool b) => b ? "On" : "Off";
            string pct(float v) => Mathf.RoundToInt(v * 100f) + " %";
            switch (p)
            {
                case Page.Main:
                    r.Add(new Row { Label = InTitleScene ? "Back to the choice" : "Resume", Confirm = Close });
                    r.Add(new Row { Label = "Settings", Confirm = () => Show(Page.Settings) });
                    r.Add(new Row { Label = "Controls", Confirm = () => Show(Page.Controls) });
                    if (PlayerPrefs.GetInt("ochre.prologue_seen", 0) == 1)
                        r.Add(new Row { Label = "Recollections", Confirm = () => Show(Page.Recollections) });
                    if (!InTitleScene) r.Add(new Row { Label = "Back to the title", Confirm = () => { Close(); SceneManager.LoadScene(TitleScene); } });
                    if (!web) r.Add(new Row { Label = "Quit the game", Confirm = Application.Quit });
                    break;
                case Page.Recollections:
                    // the opening, both mornings, and the other takes: each plays full screen and returns here
                    foreach (var f in Ochrebound.Core.Cinema.Films.Recollections)
                    {
                        var film = f;
                        r.Add(new Row { Label = film.Title, Confirm = () =>
                        {
                            Close();
                            Ochrebound.Game.Cinema.FilmPlayer.Play(film, _ => { Open(); Show(Page.Recollections); });
                        } });
                    }
                    r.Add(new Row { Label = "Back", Confirm = () => Show(Page.Main) });
                    break;
                case Page.Settings:
                    r.Add(new Row { Label = "Reduced motion", Value = () => onOff(SettingsService.Current.ReducedMotion), Change = _ => SettingsService.Set(x => x.ReducedMotion = !x.ReducedMotion) });
                    r.Add(new Row { Label = "Sound captions", Value = () => onOff(SettingsService.Current.SoundCaptions), Change = _ => SettingsService.Set(x => x.SoundCaptions = !x.SoundCaptions) });
                    r.Add(new Row { Label = "Caption size", Value = () => pct(SettingsService.Current.CaptionScale), Change = d => SettingsService.Set(x => x.CaptionScale = GameSettings.Step(GameSettings.CaptionScales, x.CaptionScale, d)) });
                    r.Add(new Row { Label = "Volume", Value = () => pct(SettingsService.Current.Master), Change = d => SettingsService.Set(x => x.Master = GameSettings.StepVolume(x.Master, d)) });
                    r.Add(new Row { Label = "Town and wind", Value = () => pct(SettingsService.Current.Ambience), Change = d => SettingsService.Set(x => x.Ambience = GameSettings.StepVolume(x.Ambience, d)) });
                    r.Add(new Row { Label = "Footsteps and things", Value = () => pct(SettingsService.Current.World), Change = d => SettingsService.Set(x => x.World = GameSettings.StepVolume(x.World, d)) });
                    r.Add(new Row { Label = "Menus", Value = () => pct(SettingsService.Current.Interface), Change = d => SettingsService.Set(x => x.Interface = GameSettings.StepVolume(x.Interface, d)) });
                    if (desktop)
                    {
                        r.Add(new Row { Label = "Full screen", Value = () => onOff(SettingsService.Current.Fullscreen), Change = _ => SettingsService.Set(x => x.Fullscreen = !x.Fullscreen) });
                        var res = Screen.resolutions.Select(z => (z.width, z.height)).Distinct().OrderBy(z => z.width * z.height).ToList();
                        r.Add(new Row
                        {
                            Label = "Resolution",
                            Value = () => SettingsService.Current.Width > 0 ? $"{SettingsService.Current.Width} × {SettingsService.Current.Height}" : "The display's own",
                            Change = d =>
                            {
                                if (res.Count == 0) return;
                                int i = res.FindIndex(z => z.width == SettingsService.Current.Width && z.height == SettingsService.Current.Height);
                                i = i < 0 ? (d > 0 ? 0 : res.Count - 1) : Mathf.Clamp(i + d, 0, res.Count - 1);
                                SettingsService.Set(x => { x.Width = res[i].width; x.Height = res[i].height; });
                            },
                        });
                    }
                    if (web)   // the page asks the browser (this key press is the user activation it needs); a refusal keeps play inline
                        r.Add(new Row { Label = "Full screen", Value = () => WebSync.Fullscreen ? "On" : "Off", Confirm = WebSync.RequestFullscreen, Change = _ => WebSync.RequestFullscreen() });
                    r.Add(new Row { Label = "Back", Confirm = () => Show(Page.Main) });
                    break;
                case Page.Controls:
                    foreach (var c in GameControls.Rows)
                    {
                        var row = c;
                        r.Add(new Row
                        {
                            Label = c.Label,
                            Value = () => $"{GameControls.KeyName(row)}  ·  {GameControls.PadName(row.Action)}",
                            Confirm = () =>
                            {
                                listening = true; Say($"Press a key for “{row.Label}”. Esc keeps the old one.", 60f); Layout();
                                GameControls.Rebind(row, () => { listening = false; SettingsService.Set(x => x.Bindings = GameControls.SaveOverrides()); Say("Saved.", 1.6f); Layout(); });
                            },
                        });
                    }
                    r.Add(new Row { Label = "Reset to the defaults", Confirm = () => { SettingsService.Set(x => x.Bindings = ""); Say("Back to the defaults.", 1.6f); } });
                    r.Add(new Row { Label = "Back", Confirm = () => Show(Page.Main) });
                    break;
            }
            return r;
        }

        void Say(string text, float seconds) { note = text; noteUntil = Time.unscaledTime + seconds; }

        TextMeshPro Line(string name, TMP_FontAsset f, float size, TextAlignmentOptions align, float width, float pivotX, Color c)
        {
            var go = new GameObject(name); go.transform.SetParent(Panel, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = f; t.fontSize = size; Menu.TypeScale.World(t); t.alignment = align; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.pivot = new Vector2(pivotX, 0.5f); t.rectTransform.sizeDelta = new Vector2(width, 0.5f);
            t.color = c; t.sortingOrder = SortingOrder + 1;
            return t;
        }

        void Ensure()
        {
            var ui = UI != null ? UI : Text;
            if (title == null)
            {
                title = Line("Title", Display, 3.0f, TextAlignmentOptions.Center, Width, 0.5f, InkPalette.Ink);
                footer = Line("Footer", ui, 1.05f, TextAlignmentOptions.Center, Width, 0.5f, InkPalette.Soft);
                version = Line("Version", ui, 1.0f, TextAlignmentOptions.Center, Width, 0.5f, InkPalette.Soft);
                marker = Line("Marker", Text, 1.6f, TextAlignmentOptions.MidlineLeft, 0.3f, 0f, InkPalette.Ink);
                marker.text = "·";
            }
            while (labels.Count < rows.Count)
            {
                labels.Add(Line($"Item {labels.Count}", Text, 1.6f, TextAlignmentOptions.MidlineLeft, Width * 0.55f, 0f, InkPalette.Ink));
                values.Add(Line($"Value {values.Count}", ui, 1.25f, TextAlignmentOptions.MidlineRight, Width * 0.45f, 1f, InkPalette.Soft));
            }
            for (int i = 0; i < labels.Count; i++) { labels[i].gameObject.SetActive(i < rows.Count); values[i].gameObject.SetActive(i < rows.Count); }
        }

        void Layout()
        {
            title.text = page == Page.Main ? (InTitleScene ? "Ochrebound" : "Paused") : page == Page.Settings ? "Settings" : page == Page.Recollections ? "Recollections" : "Controls";
            title.transform.localPosition = new Vector3(0, 1.95f, 0);
            float left = -Width / 2f + 0.25f, right = Width / 2f - 0.05f, y = 1.44f;
            // The bindings leaf has fifteen rows. Hold the top and bottom of the column
            // independently of the number of bindings, keeping two lines for the footer.
            float step = Mathf.Min(.4f, 3.2f / Mathf.Max(1, rows.Count - 1));
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i]; bool on = i == sel;
                labels[i].text = r.Label; labels[i].fontStyle = FontStyles.Normal;
                labels[i].transform.localPosition = new Vector3(left + 0.22f, y, 0);
                values[i].text = r.Value != null ? r.Value() : "";
                values[i].transform.localPosition = new Vector3(right, y, 0);
                if (on) marker.transform.localPosition = new Vector3(left, y, 0);
                y -= step;
            }
            footer.text = Time.unscaledTime < noteUntil ? note
                : InputGlyphs.Resolve(page == Page.Settings ? "{nav} choose   ·   Left / Right change   ·   {back} back" : "{nav} choose   ·   {confirm} select   ·   {back} back");
            footer.transform.localPosition = new Vector3(0, -2.08f, 0);
            version.text = BuildInfo.Label;
            version.transform.localPosition = new Vector3(0, -2.36f, 0);
        }
    }
}
