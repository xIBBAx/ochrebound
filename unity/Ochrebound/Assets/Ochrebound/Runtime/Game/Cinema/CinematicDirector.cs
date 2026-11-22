using System;
using Ochrebound.Core.Cinema;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace Ochrebound.Game.Cinema
{
    /// <summary>What a cinematic does with its time: the director owns the clock, input, skip, captions and handback;
    /// a scene only poses the world for a time (pure: the same t always gives the same frame).</summary>
    public interface ICinematicScene
    {
        double Length { get; }
        Caption[] SoundCaptions { get; }
        void Begin(MotionProfile profile);
        void Pose(double t, MotionProfile profile);
        void HandBack();          // the last frame is the gameplay frame: hand the camera, light and sound back
    }

    /// <summary>
    /// The reusable CinematicDirector (docs/research/cinematic-direction-research.md 3.3.2). One deterministic clock (CinematicSession) drives
    /// a Timeline in Manual mode and the scene's pose; the player's controls are locked from the first frame and returned
    /// after the handback settles, with a short quarantine; skip is hold 1 s or press twice (Esc, Enter or Backspace;
    /// Start, Select or East on a pad), never jump or move; Reduced Motion picks the scene's still variant; sound
    /// captions appear on a plate when enabled. Plays when the flow asks for it (character select sets ochre.opening),
    /// or with -ochre-opening on the command line.
    /// </summary>
    public sealed class CinematicDirector : MonoBehaviour
    {
        public MonoBehaviour SceneBehaviour;            // an ICinematicScene
        public PlayableDirector Timeline;               // Manual time: evaluated at the session's time every frame
        public TextMeshPro Caption, SkipHint;
        public SpriteRenderer CaptionPlate, SkipBar;
        public string FlowKey = "ochre.opening";
        public float Quarantine = 0.15f;

        public CinematicSession Session { get; private set; }
        public bool Playing => Session != null && Session.Phase != SessionPhase.Done && Session.Phase != SessionPhase.Idle;
        public MotionProfile Profile { get; private set; }
        public bool TestSkipHeld, TestSkipPressed;      // PlayMode tests drive the skip gesture without a device
        public static bool AnyPlaying { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { AnyPlaying = false; }
        float captionBase = -1f;
        ICinematicScene scene;
        bool handedBack;
        float hintUntil;

        /// <summary>Set false for a director that is started on demand by Play() (the prologue, from the title).</summary>
        public bool AutoStart = true;
        public string ForceArg = "ochre-opening";
        /// <summary>The scene's session has finished and handed back (also true after a skip).</summary>
        public bool Finished { get; private set; }

        void Start()
        {
            scene = SceneBehaviour as ICinematicScene;
            if (!AutoStart) { if (Session == null) { Hide(); enabled = false; } return; }
            bool asked = PlayerPrefs.GetInt(FlowKey, 0) == 1 || LaunchArgs.Has(ForceArg);
            if (scene == null || !asked) { Hide(); enabled = false; return; }
            PlayerPrefs.SetInt(FlowKey, 0);           // once per arrival from the select screen
            Play();
        }

        /// <summary>Start the scene now (the title starts the prologue this way).</summary>
        public void Play()
        {
            scene ??= SceneBehaviour as ICinematicScene;
            if (scene == null) return;
            enabled = true; Finished = false; handedBack = false; AnyPlaying = true;
            Profile = PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 1 ? MotionProfile.Reduced : MotionProfile.Full;
            bool sound = PlayerPrefs.GetInt("ochre.sound_captions", 0) == 1;
            Session = new CinematicSession(scene.Length, sound ? scene.SoundCaptions : null);
            PlayerInput2D.Lock(this);
            if (Timeline != null) { Timeline.timeUpdateMode = DirectorUpdateMode.Manual; Timeline.time = 0; Timeline.Evaluate(); }
            scene.Begin(Profile);
            Session.Play();
            scene.Pose(0, Profile);
            SetCaption(null);
            SetHint(0f, 0f);
        }

        void Update()
        {
            if (Session == null) return;
            bool held = TestSkipHeld, pressed = TestSkipPressed; TestSkipPressed = false;
            var k = Keyboard.current; var g = Gamepad.current;
            if (k != null)
            {
                held |= k.escapeKey.isPressed || k.enterKey.isPressed || k.backspaceKey.isPressed;
                pressed |= k.escapeKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
                if (k.anyKey.wasPressedThisFrame) hintUntil = Time.time + 2.5f;
            }
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null) { held |= ts.primaryTouch.press.isPressed; pressed |= ts.primaryTouch.press.wasPressedThisFrame; }
            if (g != null)
            {
                held |= g.startButton.isPressed || g.selectButton.isPressed || g.buttonEast.isPressed;
                pressed |= g.startButton.wasPressedThisFrame || g.selectButton.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame;
                if (g.wasUpdatedThisFrame && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) hintUntil = Time.time + 2.5f;
            }
            if (held || pressed) hintUntil = Time.time + 2.5f;

            AnyPlaying = Session.Phase != SessionPhase.Done;
            Session.Tick(Time.deltaTime, held, pressed);
            double t = Session.Time;
            if (Timeline != null) { Timeline.time = Math.Min(t, Timeline.duration); Timeline.Evaluate(); }
            scene.Pose(t, Profile);
            SetCaption(Session.Phase == SessionPhase.Playing ? Session.CaptionAt(t) : null);
            bool showHint = Session.Phase == SessionPhase.Playing && Time.time < hintUntil;
            SetHint(showHint ? 1f : 0f, (float)Math.Max(Session.SkipProgress, Session.Skip.HoldProgress));

            if (!handedBack && (Session.Phase == SessionPhase.HandingBack || Session.Phase == SessionPhase.Done))
            {
                handedBack = true;
                scene.Pose(Session.Length, Profile);   // a skip lands on exactly the played-through end state
                scene.HandBack();
            }
            if (Session.Phase == SessionPhase.Done)
            {
                PlayerInput2D.Unlock(this, Quarantine);
                AnyPlaying = false;
                Finished = true;
                Hide();
                enabled = false;
            }
        }

        void OnDisable() { PlayerInput2D.Unlock(this); }
        // a scene unloaded in the middle of a cinematic must not leave the whole game believing one still plays (found by
        // the first-run PlayMode test: the pause menu could never open again after leaving the opening mid-way)
        void OnDestroy() { if (Session != null && Session.Phase != SessionPhase.Done) AnyPlaying = false; }

        void SetCaption(string text)
        {
            bool on = !string.IsNullOrEmpty(text);
            if (Caption != null)
            {
                if (captionBase < 0f) captionBase = Caption.fontSize;
                Caption.fontSize = captionBase * SettingsService.Current.CaptionScale;      // 100-200 %, from Settings
                Caption.text = on ? string.Join("\n", CaptionLayout.Break(text)) : ""; Caption.alpha = on ? 1f : 0f;
            }
            if (CaptionPlate != null && Caption != null) { var sc = CaptionPlate.transform.localScale; if (plateBase.x < 0f) plateBase = sc; CaptionPlate.transform.localScale = new Vector3(plateBase.x, plateBase.y * SettingsService.Current.CaptionScale, 1f); }
            if (CaptionPlate != null) { var c = CaptionPlate.color; c.a = on ? 0.82f : 0f; CaptionPlate.color = c; }
        }

        void SetHint(float alpha, float progress)
        {
            if (SkipHint != null) SkipHint.alpha = Mathf.MoveTowards(SkipHint.alpha, alpha, Time.deltaTime * 4f);
            if (SkipBar != null)
            {
                var c = SkipBar.color; c.a = SkipHint != null ? SkipHint.alpha : alpha; SkipBar.color = c;
                var s = SkipBar.transform.localScale; s.x = Mathf.Max(0.0001f, progress) * barWidth; SkipBar.transform.localScale = s;
                float w = SkipBar.sprite != null ? SkipBar.sprite.bounds.size.x * s.x : 0f;           // grow from the left end
                SkipBar.transform.localPosition = new Vector3(w / 2f, SkipBar.transform.localPosition.y, SkipBar.transform.localPosition.z);
            }
        }

        float barWidth = -1f;
        Vector3 plateBase = new Vector3(-1f, -1f, 1f);
        void Awake() { if (SkipBar != null) barWidth = SkipBar.transform.localScale.x; }

        void Hide()
        {
            SetCaption(null);
            if (SkipHint != null) SkipHint.alpha = 0f;
            if (SkipBar != null) { var c = SkipBar.color; c.a = 0f; SkipBar.color = c; }
        }
    }
}
