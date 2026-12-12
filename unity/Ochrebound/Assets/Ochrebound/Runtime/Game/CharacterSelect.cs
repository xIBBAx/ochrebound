using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game
{
    /// <summary>
    /// Choosing who walks the Margin. Two people stand on the terrace in morning light, each in their own idle.
    /// The one you point at steps into the light (their lamp warms, their name inks in full); the other waits
    /// in the shade. Confirm, and the chosen one sets off along the terrace while the page washes to paper and
    /// the Gate opens. No menu chrome: light, posture and type do the work.
    /// Keyboard (A/D, arrows, Enter/Space) and controller (stick/d-pad, South) both drive it.
    /// </summary>
    public sealed class CharacterSelect : MonoBehaviour
    {
        [Serializable]
        public sealed class Candidate
        {
            public string Id;
            public Transform Root;
            public FrameAnimator Anim;
            public SpriteRenderer Sprite;
            public Light2D Lamp;
            public TextMeshPro Name, Epithet, Line;
            public float WalkDirection = 1f;
            public DyeApplier Dye;
            [NonSerialized] public float Lit, LitVel;
        }

        public Candidate[] Candidates = Array.Empty<Candidate>();
        public Atelier Atelier;   // W / Tab / controller North on the chosen one: try dyes on before setting off
        public SpriteRenderer Wash;               // full-screen paper sheet for the dissolve
        public TextMeshPro Prompt;                // the key hints: hidden while the Atelier (with its own hints) is open
        float promptAlpha = -1f;
        TextMeshPro independence, version;
        // the Title: the name over the cast standing in shade; any key brings the choice in (Core.Cinema.GameFlow)
        public TextMeshPro TitleText, Question, PressKey;
        public TextMeshPro AtelierTab;            // touch screens: tap to open the Atelier for the focused character
        public Camera Cam;
        public float TitleRestY = 3.05f, TitleOpenY = 2.32f, TitleOpenScale = 1.22f;   // the name in the open sky above the two, never across them (OB-21)
        readonly Ochrebound.Core.Cinema.GameFlow flow = new Ochrebound.Core.Cinema.GameFlow();
        float titleT = -1f;
        bool titlePhase;
        /// <summary>The illustrated prologue's director (title -> prologue -> choice, first run; -ochre-prologue forces it).</summary>
        public Cinema.CinematicDirector Prologue;
        bool inPrologue; float quietUntil = -1f;
        public string NextScene = "SunlitMargin";
        public float LitIntensity = 1.15f, ShadeIntensity = 0.32f;

        int index;
        bool confirmed;
        /// <summary>The chosen traveller is setting off (walk, wash, scene change): nothing else opens over it, so an Esc
        /// meant to skip the opening that follows never opens the pause slip over the choice (found in the repair's
        /// baseline playtest).</summary>
        public static bool SettingOff { get; private set; }
        void OnDisable() { SettingOff = false; }
        float confirmT, navCooldown, t;
        bool demo;

        // The bookplate belongs to the opening alone. Both lines in the serialized
        // scene were below the lower camera edge, and competed with the Atelier.
        public void PrepareType()
        {
            foreach (var text in FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include))
            {
                if (text.gameObject.scene != gameObject.scene) continue;
                Menu.TypeScale.World(text);
                if (text.name == "Independence") independence = text;
                if (text.TryGetComponent<VersionLabel>(out _)) version = text;
            }
            if (independence != null)
            {
                independence.text = "An independent personal project by Ibrahim Sultan.";
                independence.transform.position = new Vector3(0, -.80f, 0);
            }
            if (version != null)
            {
                version.alignment = TextAlignmentOptions.Center;
                version.transform.position = new Vector3(0, -1.08f, 0);
                version.rectTransform.sizeDelta = new Vector2(6f, .3f);
            }
            if (Prompt != null) Prompt.transform.position = new Vector3(0, -1.34f, 0);
        }

        void Start()
        {
            PrepareType();
            // capture switch: -ochre-spawn X (with -ochre-character) goes straight into the town, standing at x
            if (LaunchArgs.Has("ochre-spawn") && Application.CanStreamedLevelBeLoaded(NextScene)) { SceneManager.LoadScene(NextScene); return; }
            var script = LaunchArgs.Value("ochre-script");
            if (script != null)   // captures and performance runs skip the menu: gate scripts use the Gate room
            {
                SceneManager.LoadScene(script.StartsWith("gate") || script == "camtest" || !Application.CanStreamedLevelBeLoaded(NextScene) ? "GateRoom" : NextScene);
                return;
            }
            demo = LaunchArgs.Has("ochre-select-demo");
            string saved = PlayerPrefs.GetString(CharacterRoster.PrefKey, "ishia");
            index = Mathf.Max(0, Array.FindIndex(Candidates, c => c.Id == saved));
            foreach (var c in Candidates) c.Anim.Play("idle", true);
            for (int i = 0; i < Candidates.Length; i++) Candidates[i].Lit = i == index ? 1f : 0f;
            if (Wash != null) Wash.color = new Color(1, 1, 1, 0);
            if (Prompt != null) promptAlpha = Prompt.alpha;
            titlePhase = !demo && TitleText != null;
            if (titlePhase) { PoseTitle(0f); foreach (var c in Candidates) c.Lit = 0f; }
            else { PoseTitle(1f); flow.Begin(); }
        }

        /// <summary>k = 0: the title alone; 1: the select screen.</summary>
        void PoseTitle(float k)
        {
            bool reduced = PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 1;
            float m = reduced ? 1f : k;                                   // reduced: no travel, a crossfade only
            if (TitleText != null)
            {
                TitleText.transform.position = new Vector3(TitleText.transform.position.x, Mathf.Lerp(TitleOpenY, TitleRestY, reduced ? (k < 0.5f ? 0f : 1f) : m), TitleText.transform.position.z);
                TitleText.transform.localScale = Vector3.one * Mathf.Lerp(TitleOpenScale, 1f, reduced ? (k < 0.5f ? 0f : 1f) : m);
            }
            float fade = Mathf.Clamp01((k - 0.35f) / 0.65f);
            if (Question != null) Question.alpha = fade;
            if (Prompt != null) Prompt.alpha = promptAlpha * fade;
            float credit = 1f - Mathf.Clamp01(k / .3f);
            if (PressKey != null) PressKey.alpha = credit;
            if (independence != null) independence.alpha = credit;
            if (version != null) version.alpha = credit;
            foreach (var c in Candidates)
            {
                if (c.Name != null) c.Name.alpha = fade;
                if (c.Epithet != null) c.Epithet.alpha = fade;
                if (c.Line != null) c.Line.alpha = 0f;
            }
        }

        // The Atelier opens beside the selected character. Its paper replaces the name
        // and epithet on the far side, even while the paper is still coming into view.
        public void ShowCandidateLabels(Candidate beside)
        {
            bool narrow = (float)Screen.width / Screen.height < 1.74f;
            if (beside != null && Atelier != null)
            {
                // Five world units high. Leave the torn edge and a small clear margin on the sheet.
                float x = Mathf.Clamp(2.5f * Screen.width / Screen.height - 2.3f, 0f, 2.05f);
                Atelier.transform.position = new Vector3(beside.Root.position.x < 0 ? x : -x, .4f, -.5f);
                if (Prompt != null) Prompt.alpha = 0;
                if (AtelierTab != null) AtelierTab.alpha = 0;
            }
            foreach (var c in Candidates)
            {
                bool draw = beside == null || (!narrow && c == beside);
                if (c.Name != null) c.Name.enabled = draw;
                if (c.Line != null) c.Line.enabled = draw && beside == null;
                if (c.Epithet != null) c.Epithet.enabled = draw;
            }
        }

        int ReadNav(out bool confirm)
        {
            confirm = false;
            if (demo)   // scripted for capture: look at Kai, back to Ishia, choose
            {
                float dt = Time.deltaTime;
                int nav = (t < 1.4f && t + dt >= 1.4f) ? 1 : (t < 3.4f && t + dt >= 3.4f) ? -1 : 0;
                confirm = t < 5.2f && t + dt >= 5.2f;
                return nav;
            }
            int n = 0;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) n = -1;
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) n = 1;
                confirm |= k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
            }
            var g = Gamepad.current;
            if (g != null)
            {
                float x = g.leftStick.x.ReadValue() + g.dpad.x.ReadValue();
                if (navCooldown <= 0f && Mathf.Abs(x) > 0.6f) { n = x > 0 ? 1 : -1; navCooldown = 0.28f; }
                if (Mathf.Abs(x) < 0.3f) navCooldown = 0f;
                confirm |= g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame;
            }
            return n;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            navCooldown -= dt;
            if (titlePhase)
            {
                var kb = Keyboard.current; var gp = Gamepad.current;
                if (PauseMenu.AnyOpen || PauseMenu.ClosedFrame == Time.frameCount) { t += dt; return; }
                bool tapped = PointerUi.Pressed(Cam != null ? Cam : Camera.main, out _);
                bool any = (kb != null && kb.anyKey.wasPressedThisFrame && !kb.escapeKey.wasPressedThisFrame) || tapped ||
                           (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame
                                           || gp.buttonNorth.wasPressedThisFrame || gp.buttonWest.wasPressedThisFrame));
                if (inPrologue)
                {
                    // the opening owns the input until it hands back; the key that skipped it must not also choose.
                    // The film plays first; if it cannot (no file, a browser that refuses it), the painted prologue does.
                    if (usePainted ? (Prologue == null || Prologue.Finished) : filmDone)
                    {
                        inPrologue = false; quietUntil = Time.time + 0.45f;
                        PlayerPrefs.SetInt("ochre.prologue_seen", 1); PlayerPrefs.Save(); WebSync.Sync();
                        flow.PrologueDone(); titleT = 0f;
                    }
                    t += dt; return;
                }
                if (titleT < 0f && any)
                {
                    bool wantPrologue = !demo && (PlayerPrefs.GetInt("ochre.prologue_seen", 0) == 0 || LaunchArgs.Has("ochre-prologue"));
                    if (wantPrologue && flow.BeginPrologue())
                    {
                        inPrologue = true; filmDone = false; usePainted = false;
                        Cinema.FilmPlayer.Play(Ochrebound.Core.Cinema.Films.Opening, ok =>
                        {
                            if (ok) { filmDone = true; return; }
                            usePainted = Prologue != null;
                            if (usePainted) Prologue.Play(); else filmDone = true;
                        });
                        t += dt; return;
                    }
                    titleT = 0f; flow.Begin();
                }
                if (titleT >= 0f)
                {
                    titleT += dt / (PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 1 ? 0.35f : 0.9f);
                    float e = Mathf.Clamp01(titleT); e = e * e * (3f - 2f * e);
                    PoseTitle(e);
                    if (titleT >= 1f) titlePhase = false;
                }
                t += dt;
                return;
            }
            if (Time.time < quietUntil) { t += dt; return; }
            if (Prompt != null)
            {
                if (promptAlpha < 0f) promptAlpha = Prompt.alpha;
                Prompt.alpha = Mathf.MoveTowards(Prompt.alpha, Atelier != null && Atelier.IsOpen ? 0f : promptAlpha, dt * 5f);
            }
            if (Atelier != null && !Atelier.IsOpen && Atelier.ClosedFrame == Time.frameCount) ShowCandidateLabels(null);
            if (Atelier != null && (Atelier.IsOpen || Atelier.ClosedFrame == Time.frameCount)) { t += dt; return; }
            if (PauseMenu.AnyOpen || PauseMenu.ClosedFrame == Time.frameCount) { t += dt; return; }
            if (AtelierTab != null) AtelierTab.alpha = Mathf.MoveTowards(AtelierTab.alpha, InputGlyphs.Current == InputGlyphs.Scheme.Touch && !confirmed ? 1f : 0f, dt * 5f);
            if (!confirmed && !demo && PointerUi.Pressed(Cam != null ? Cam : Camera.main, out var tap))
            {
                if (AtelierTab != null && AtelierTab.alpha > 0.5f && PointerUi.Hit(new[] { AtelierTab }, tap) == 0 && Atelier != null)
                {
                    var c0 = Candidates[index];
                    ShowCandidateLabels(c0);
                    Atelier.Open(c0.Id, c0.Dye, c0.Anim);
                    return;
                }
                int side = tap.x < 0f ? 0 : Mathf.Min(1, Candidates.Length - 1);     // tap a character: choose; tap again: set off
                if (side == index) Confirm(); else index = side;
            }
            if (!confirmed && Atelier != null && !demo)
            {
                var kb = Keyboard.current; var gp = Gamepad.current;
                bool wardrobe = (kb != null && (kb.wKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) || (gp != null && gp.buttonNorth.wasPressedThisFrame);
                if (wardrobe)
                {
                    var c = Candidates[index];
                    // beside the one trying the dye on, never over them
                    ShowCandidateLabels(c);
                    Atelier.Open(c.Id, c.Dye, c.Anim);
                    return;
                }
            }
            if (!confirmed)
            {
                int nav = ReadNav(out bool confirm);
                if (nav != 0) index = Mathf.Clamp(index + nav, 0, Candidates.Length - 1);
                if (confirm) Confirm();
            }
            t += dt;
            bool reduced = PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 1;
            for (int i = 0; i < Candidates.Length; i++)
            {
                var c = Candidates[i];
                c.Lit = Mathf.SmoothDamp(c.Lit, i == index ? 1f : 0f, ref c.LitVel, reduced ? 0.05f : 0.24f);
                if (c.Lamp != null) c.Lamp.intensity = Mathf.Lerp(ShadeIntensity, LitIntensity, c.Lit);
                c.Sprite.color = Color.Lerp(new Color(0.80f, 0.79f, 0.80f), Color.white, c.Lit);
                // focus is carried by ink, at full opacity (alpha washes dark ink out in linear light)
                SetInk(c.Name, Color.Lerp(InkPalette.Muted, InkPalette.Ink, c.Lit), 1f);
                SetInk(c.Epithet, Color.Lerp(InkPalette.Muted, InkPalette.Soft, c.Lit), 1f);
                SetInk(c.Line, InkPalette.Soft, c.Lit);
            }
            if (confirmed)
            {
                confirmT += dt;
                var c = Candidates[index];
                if (!reduced && confirmT < 1.6f) c.Root.position += new Vector3(1.25f * c.WalkDirection * dt, 0, 0);
                float a = Mathf.Clamp01((confirmT - (reduced ? 0.1f : 0.7f)) / 0.7f);
                if (Wash != null) Wash.color = new Color(1, 1, 1, a * a * (3 - 2 * a));
                if (a >= 1f && !demo && !branchStarted)
                {
                    // the chosen one's own film the first time they are chosen (Recollections keeps it after); it ends on
                    // the Copyhouse window, where "The Unchecked Page" begins
                    branchStarted = true;
                    string id = Candidates[index].Id, key = "ochre.branch_seen_" + id;
                    if (PlayerPrefs.GetInt(key, 0) == 0 || LaunchArgs.Has("ochre-branch"))
                    {
                        PlayerPrefs.SetInt(key, 1); PlayerPrefs.Save(); WebSync.Sync();
                        Cinema.FilmPlayer.Play(Ochrebound.Core.Cinema.Films.BranchFor(id), _ => LoadNext());
                    }
                    else LoadNext();
                }
            }
        }

        bool filmDone, usePainted, branchStarted;

        void LoadNext() => SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(NextScene) ? NextScene : "GateRoom");

        void Confirm()
        {
            confirmed = true; SettingOff = true;
            flow.Choose();
            PlayerPrefs.SetInt("ochre.opening", 1);            // the Sunlit Margin opens with "The Unchecked Page"
            var c = Candidates[index];
            PlayerPrefs.SetString(CharacterRoster.PrefKey, c.Id);
            ProgressService.Instance.Record(new Ochrebound.Core.Progress.LedgerEvent(Ochrebound.Core.Progress.EventKind.CharacterChosen, c.Id));
            PlayerPrefs.Save();
            if (PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 0) c.Anim.Play("walk", true);
        }

        static void SetInk(TextMeshPro t, Color ink, float a)
        {
            if (t == null) return;
            t.color = new Color(ink.r, ink.g, ink.b, a);
        }
    }
}
