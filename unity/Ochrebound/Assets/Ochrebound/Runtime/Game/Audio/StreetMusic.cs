using System;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ochrebound.Game.Audio
{
    /// <summary>
    /// The street's music and the pause's muffle (owner, 28 Nov 2026).
    ///   * Soundtrack (Options): Original Score (default) plays the approved street theme ("audio/ost"); Lo-Fi Ambient
    ///     plays the original lo-fi track (Assets/Ochrebound/Audio/Music, through the WebMusic source, both untouched);
    ///     Off is silence. A change crosses over in CrossSeconds while playing; nothing ever doubles.
    ///   * The opening teaser carries its own score, cut dead on the Door's burst; the street's choice then rises cleanly
    ///     (RiseSeconds) as the street appears. WANDER and CONTINUE rise the same way.
    ///   * Pause: the same music keeps playing, muffled: a real low-pass (desktop: AudioLowPassFilter on each music source,
    ///     driven in unscaled time; web: a Web Audio BiquadFilterNode in front of the page's destination, OchreAudio.jslib)
    ///     eases from 22 kHz to MuffledHz with a -2.5 dB trim, and back over ~250 ms on Resume.
    ///   * The title over the street (desktop) holds the street's music; it comes back when play resumes.
    /// Automation routes keep the authored scene (no music logic).
    /// </summary>
    [DefaultExecutionOrder(-400)]
    public sealed class StreetMusic : MonoBehaviour
    {
        public static StreetMusic Instance { get; private set; }
        /// <summary>The coming play's start is known (the desktop title chose, or the web page said so). Until then the
        /// street keeps quiet: on the web the street boots before the page tells it.</summary>
        public static bool Known;
        /// <summary>Kept for the page bridge and older callers: true when the start came out of the opening film.</summary>
        public static bool FilmLead;
        public const float CrossSeconds = 4f, RiseSeconds = 2.5f;
        public const float OpenHz = 22000f, MuffledHz = 720f, IntimateHz = 2850f, MuffleQ = 1f, MuffleTrimDb = -2.5f, IntimateTrimDb = -1.1f;
        /// <summary>Night of the Basin (5 Dec 2026): under the curfew the score is hushed, eased with the night itself
        /// (SceneLighting's weight, about a second), so H never jumps the level.</summary>
        public const float NightTrimDb = -7f;
        public const float MuffleDownSeconds = 0.45f, MuffleUpSeconds = 0.25f;

        AudioSource lofi, theme;
        WebMusic web;
        AudioLowPassFilter lofiLp, themeLp;
        float level = 0.7f;
        float lofiVol, themeVol;            // where each source is now (0..1 of level)
        float muffle, muffleTarget;         // 0 open .. 1 paused muffled
        float intimacy;                     // 0 open .. 1 intimate warm filter (Rest R or Viewfinder Freeze)
        bool held, started;
        int playing = -1;                   // the Soundtrack now sounding (-1 none yet)

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int OchreMuffleInit();
        [DllImport("__Internal")] static extern void OchreMuffle(float hz, float q, float gain, float tau);
        static bool webMuffle;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Known = false; FilmLead = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void EarlyWeb()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // before any Unity sound is created: the page's destination gets the low-pass in front of it, once
            try { webMuffle = OchreMuffleInit() == 1; }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("web pause muffle (OchreMuffleInit)", e); webMuffle = false; }
            if (!webMuffle) Debug.LogWarning("[Ochrebound] the browser's audio graph could not take the pause muffle: pause keeps the music unfiltered");
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene;
            Join(SceneManager.GetActiveScene());
        }

        static void OnScene(Scene s, LoadSceneMode m) => Join(s);

        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || LaunchArgs.Automated || Instance != null) return;
            var w = UnityEngine.Object.FindAnyObjectByType<WebMusic>();
            var clip = Resources.Load<AudioClip>("Audio/street_theme");
            if (w == null || clip == null) { Debug.LogWarning($"[Ochrebound] street music: lo-fi {(w != null)}, theme {(clip != null)}: the street keeps its lo-fi only"); return; }
            var go = new GameObject("Street theme");
            SceneManager.MoveGameObjectToScene(go, s);
            var sm = go.AddComponent<StreetMusic>();
            sm.web = w; sm.lofi = w.GetComponent<AudioSource>();
            sm.level = sm.lofi.volume > 0.01f ? sm.lofi.volume : 0.7f;
            sm.theme = go.AddComponent<AudioSource>();
            sm.theme.clip = clip; sm.theme.loop = true; sm.theme.playOnAwake = false; sm.theme.volume = 0f;
            sm.theme.outputAudioMixerGroup = sm.lofi.outputAudioMixerGroup; sm.theme.spatialBlend = 0f; sm.theme.priority = sm.lofi.priority;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();       // decoded under the gold, ready when needed
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            // the desktop's real DSP: one low-pass on each music source, open (22 kHz) until the pause asks for it
            sm.lofiLp = Filter(sm.lofi.gameObject);
            sm.themeLp = Filter(go);
#endif
        }

        static AudioLowPassFilter Filter(GameObject g)
        {
            var f = g.GetComponent<AudioLowPassFilter>();
            if (f == null) f = g.AddComponent<AudioLowPassFilter>();
            f.cutoffFrequency = OpenHz; f.lowpassResonanceQ = MuffleQ; f.enabled = true;
            return f;
        }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; SettingsService.Changed -= OnSettingsDomains; }

        void Start()
        {
            // runs before WebMusic.Start (execution order): the lo-fi never starts on its own any more (no page hand-over,
            // no 45 s fallback); this component decides what sounds
            if (web != null) web.WebFallbackSeconds = 0f;
            if (lofi != null && !started) { lofi.volume = 0f; if (lofi.isPlaying) lofi.Pause(); }
            SettingsService.Changed += OnSettingsDomains;
        }

        static int Choice => SettingsService.Current.Soundtrack;

        /// <summary>A new start of play (the menu's choice, after the teaser if it played): the chosen soundtrack rises.</summary>
        public void Restart(bool afterFilm)
        {
            FilmLead = afterFilm; Known = true; held = false; started = true;
            lofiVol = themeVol = 0f; lofi.volume = 0f; theme.volume = 0f;
            if (lofi.isPlaying) lofi.Stop();
            if (theme.isPlaying) theme.Stop();
            playing = -1;
            Begin(Choice, true);
            Debug.Log($"[Ochrebound] street music: {Name(Choice)} rises over {RiseSeconds:0.0} s{(afterFilm ? " after the teaser" : "")}");
        }

        static string Name(int c) => c == GameSettings.SoundtrackLoFi ? "Lo-Fi Ambient" : c == GameSettings.SoundtrackOff ? "silence (Soundtrack Off)" : "Original Score";

        void Begin(int choice, bool fromTop)
        {
            playing = choice;
            var src = choice == GameSettings.SoundtrackOriginal ? theme : choice == GameSettings.SoundtrackLoFi ? lofi : null;
            if (src == null) return;
            if (src.clip != null && src.clip.loadState == AudioDataLoadState.Unloaded) src.clip.LoadAudioData();
            if (fromTop || !src.isPlaying) { src.time = 0f; src.Play(); }
        }

        /// <summary>Settings changed: acts only when its own domains did (the volumes and the soundtrack).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.Audio)) != 0) OnSettings(); }

        void OnSettings()
        {
            if (!started || held) return;
            if (Choice != playing) { Debug.Log($"[Ochrebound] street music: {Name(playing)} -> {Name(Choice)}"); Begin(Choice, false); }
        }

        /// <summary>The title is over the street (desktop): hold the street's music (it comes back with play).</summary>
        public void Hold(bool on)
        {
            held = on;
            if (on) { if (lofi.isPlaying) lofi.Pause(); if (theme.isPlaying) theme.Pause(); }
            else if (started)
            {
                if (Choice != playing) Begin(Choice, false);
                else { if (lofiVol > 0f || playing == GameSettings.SoundtrackLoFi) lofi.UnPause(); if (themeVol > 0f || playing == GameSettings.SoundtrackOriginal) theme.UnPause(); }
            }
        }

        /// <summary>Pause (Esc in the street): the same music keeps playing under the sketch, muffled; Resume opens it.</summary>
        public void Muffle(bool on) { muffleTarget = on ? 1f : 0f; }

        /// <summary>QA and tests: the low-pass cutoff in use now (Hz).</summary>
        public float CutoffHz
        {
            get
            {
                float pauseHz = Mathf.Exp(Mathf.Lerp(Mathf.Log(OpenHz), Mathf.Log(MuffledHz), MenuUi.Ease(muffle)));
                float restHz = Mathf.Exp(Mathf.Lerp(Mathf.Log(OpenHz), Mathf.Log(IntimateHz), MenuUi.Ease(intimacy)));
                return Mathf.Min(pauseHz, restHz);
            }
        }
        public float MuffleAmount => muffle;
        public float IntimacyAmount => intimacy;
        public int Playing => playing;
        public float ThemeVolume => theme != null ? theme.volume : 0f;
        public float LofiVolume => lofi != null ? lofi.volume : 0f;

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);   // the pause stops the world, never the music; clamped against tab-switch spikes
            if (held) { if (lofi.isPlaying) lofi.Pause(); if (theme.isPlaying) theme.Pause(); return; }
            if (!Known || !started) return;
            float rate = 1f / (playing >= 0 && (lofiVol + themeVol) < 0.001f ? RiseSeconds : CrossSeconds);
            float wantTheme = playing == GameSettings.SoundtrackOriginal ? 1f : 0f, wantLofi = playing == GameSettings.SoundtrackLoFi ? 1f : 0f;
            themeVol = Mathf.MoveTowards(themeVol, wantTheme, dt * rate);
            lofiVol = Mathf.MoveTowards(lofiVol, wantLofi, dt * rate);
            // the muffle: down a little slower than up (a soft settle into the pause, a quick clear return)
            muffle = Mathf.MoveTowards(muffle, muffleTarget, dt / (muffleTarget > muffle ? MuffleDownSeconds : MuffleUpSeconds));
            // gentle intimacy warmth while resting (R) or freezing time inside Viewfinder (V + Space)
            bool wantIntimate = !MenuRoot.Blocking && (Ochrebound.Game.World.StreetExpression.Resting || Ochrebound.Game.World.ViewfinderMode.Frozen);
            intimacy = Mathf.MoveTowards(intimacy, wantIntimate ? 1f : 0f, dt / (wantIntimate ? 0.65f : 0.40f));
            float pauseTrim = Mathf.Lerp(1f, Mathf.Pow(10f, MuffleTrimDb / 20f), MenuUi.Ease(muffle));
            float restTrim = Mathf.Lerp(1f, Mathf.Pow(10f, IntimateTrimDb / 20f), MenuUi.Ease(intimacy));
            float nightTrim = Mathf.Lerp(1f, Mathf.Pow(10f, NightTrimDb / 20f), MenuUi.Ease(Ochrebound.Game.World.SceneLighting.Night));
            float trim = Mathf.Min(pauseTrim, restTrim) * nightTrim;
            theme.volume = level * MenuUi.Ease(themeVol) * trim;
            lofi.volume = level * MenuUi.Ease(lofiVol) * trim;
            if (themeVol <= 0f && wantTheme <= 0f && theme.isPlaying) theme.Stop();
            if (lofiVol <= 0f && wantLofi <= 0f && lofi.isPlaying) lofi.Pause();
            float hz = CutoffHz;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (webMuffle && Mathf.Abs(hz - lastWebHz) > 1f)
            {   // the browser eases between our steps itself (setTargetAtTime): no zipper, no clicks
                lastWebHz = hz;
                try { OchreMuffle(hz, MuffleQ, 1f, 0.03f); }
                catch (Exception e) { Ochrebound.Core.Diag.Fallback("web pause muffle (OchreMuffle)", e); webMuffle = false; }
            }
#else
            if (lofiLp != null) lofiLp.cutoffFrequency = hz;
            if (themeLp != null) themeLp.cutoffFrequency = hz;
#endif
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        float lastWebHz = OpenHz;
#endif
    }
}
