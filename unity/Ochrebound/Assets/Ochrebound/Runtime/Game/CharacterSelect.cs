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
        public string NextScene = "SunlitMargin";
        public float LitIntensity = 1.15f, ShadeIntensity = 0.32f;

        int index;
        bool confirmed;
        float confirmT, navCooldown, t;
        bool demo;

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            int si = Array.IndexOf(args, "-ochre-script");
            if (si >= 0 && si + 1 < args.Length)   // captures skip the menu: gate scripts use the Gate room
            {
                SceneManager.LoadScene(args[si + 1].StartsWith("gate") || args[si + 1] == "camtest" || !Application.CanStreamedLevelBeLoaded(NextScene) ? "GateRoom" : NextScene);
                return;
            }
            demo = Array.IndexOf(args, "-ochre-select-demo") >= 0;
            string saved = PlayerPrefs.GetString(CharacterRoster.PrefKey, "ishia");
            index = Mathf.Max(0, Array.FindIndex(Candidates, c => c.Id == saved));
            foreach (var c in Candidates) c.Anim.Play("idle", true);
            for (int i = 0; i < Candidates.Length; i++) Candidates[i].Lit = i == index ? 1f : 0f;
            if (Wash != null) Wash.color = new Color(1, 1, 1, 0);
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
            if (Prompt != null)
            {
                if (promptAlpha < 0f) promptAlpha = Prompt.alpha;
                Prompt.alpha = Mathf.MoveTowards(Prompt.alpha, Atelier != null && Atelier.IsOpen ? 0f : promptAlpha, dt * 5f);
            }
            if (Atelier != null && (Atelier.IsOpen || Atelier.ClosedFrame == Time.frameCount)) { t += dt; return; }
            if (!confirmed && Atelier != null && !demo)
            {
                var kb = Keyboard.current; var gp = Gamepad.current;
                bool wardrobe = (kb != null && (kb.wKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) || (gp != null && gp.buttonNorth.wasPressedThisFrame);
                if (wardrobe)
                {
                    var c = Candidates[index];
                    // beside the one trying the dye on, never over them
                    Atelier.transform.position = new Vector3(c.Root.position.x < 0f ? 2.05f : -2.05f, 0.4f, -0.5f);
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
                if (a >= 1f && !demo) SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(NextScene) ? NextScene : "GateRoom");
            }
        }

        void Confirm()
        {
            confirmed = true;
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
