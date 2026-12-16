using System;
using Ochrebound.Core.Settings;
using Ochrebound.Core.Soundtrack;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Soundtrack;
using Ochrebound.Game.Story;
using Ochrebound.Game.World;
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
    ///     plays the original lo-fi track (Resources/Audio/lofi_again, through the WebMusic source, both untouched);
    ///     Off is silence. A change crosses over in CrossSeconds while playing; nothing ever doubles.
    ///   * The opening teaser carries its own score, cut dead on the Door's burst; the street's choice then rises cleanly
    ///     (RiseSeconds) as the street appears. WANDER and CONTINUE rise the same way.
    ///   * Pause: the same music keeps playing, muffled: a real low-pass (desktop: AudioLowPassFilter on each music source,
    ///     driven in unscaled time; web: a Web Audio BiquadFilterNode in front of the page's destination, OchreAudio.jslib)
    ///     eases from 22 kHz to MuffledHz with a -2.5 dB trim, and back over ~250 ms on Resume.
    ///   * The title over the street (desktop) holds the street's music; it comes back when play resumes.
    ///   * The hour (10 Dec 2026): the Original Score is two themes, the day's and the night's (OCHRE-02 and OCHRE-03, both in
    ///     E flat minor). Dusk lays a warm low-pass over the day's; when the night falls the two cross at constant power in
    ///     five seconds, starting on a bar line (Core/Soundtrack/ScoreClimate). At night the theme plays through, leaves the
    ///     crickets alone for a while and comes back at another phrase (NightCycle). Morning takes the day's theme up from
    ///     the bar it stopped in. The two sit at one loudness, so the old night hush is now the Lo-Fi choice's alone.
    ///   * A page of the story laid over the street (the Listening Desk, a folio) takes the music down 4 dB; the title and
    ///     the Sound Folio stop it where it is, and whoever closes last gives it back (ScoreFloor).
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
        /// <summary>Night of the Basin (5 Dec 2026): under the curfew the lo-fi track is hushed, eased with the night itself
        /// (SceneLighting's weight, about a second), so H never jumps the level. The score has a night theme of its own
        /// instead (10 Dec 2026), which is not hushed.</summary>
        public const float NightTrimDb = -7f;
        public const float MuffleDownSeconds = 0.45f, MuffleUpSeconds = 0.25f;

        AudioSource lofi, theme, night;
        WebMusic web;
        AudioLowPassFilter lofiLp, themeLp, nightLp;
        readonly ScoreClimate climate = new ScoreClimate();
        readonly ScoreFloor floor = new ScoreFloor();
        readonly SoundtrackTrack dayTrack = SoundtrackCatalog.ById("street"), nightTrack = SoundtrackCatalog.ById("night");
        NightCycle cycle;
        ScoreRecordings recordings;
        float dayGain = 1f, nightGain, nightLevel = 1f;   // the two themes' own gains; nightLevel brings the night's master up to the day's
        bool nightTried, nightMissing, nightOn;                          // its recording has been asked for, could not be had, is under way
        float dayAt, nightFrom;                            // where the day's theme stopped when the night took over; when the night's last came in
        bool scoreUp; float scoreWait;                     // a theme has sounded since the start of play; how long the night's has been waited for
        float level = 0.7f;
        float lofiVol, themeVol;            // where each source is now (0..1 of level)
        float muffle, muffleTarget;         // 0 open .. 1 paused muffled
        float intimacy;                     // 0 open .. 1 intimate warm filter (Rest R or Viewfinder Freeze)
        bool started, parked;              // parked: the sources are paused for the title or the Sound Folio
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
        void OnDestroy() { if (Instance == this) Instance = null; SettingsService.Changed -= OnSettingsDomains; recordings?.LetGo(); }

        void Start()
        {
            // runs before WebMusic.Start (execution order): the lo-fi never starts on its own any more (no page hand-over,
            // no 45 s fallback); this component decides what sounds
            if (web != null) web.WebFallbackSeconds = 0f;
            if (lofi != null && !started) { lofi.volume = 0f; if (lofi.isPlaying) lofi.Pause(); }
            SettingsService.Changed += OnSettingsDomains;
        }

        static int Choice => SettingsService.Current.Soundtrack;

        // A dark street needs the separate night recording. Prepare on the held title,
        // before Restart asks for its first note. FetchNight deduplicates the request.
        internal void PrimeTitle()
        {
            if (!nightTried && Choice == GameSettings.SoundtrackOriginal && Darkness() > 0f) FetchNight();
#if UNITY_WEBGL && !UNITY_EDITOR
            // WebGL defers creation of its first long Web Audio voice until Play.
            // Schedule once under the loading paper and cancel on the next tick,
            // before any note can sound. Never use a playing, held or muted score.
            if (preparing != null) FinishPreparation();
            if (started || prepared || AudioListener.pause || SettingsService.Current.Master <= 0f) return;
            var voice = Choice == GameSettings.SoundtrackLoFi ? lofi :
                Choice == GameSettings.SoundtrackOriginal ? (Darkness() >= 1f ? night : theme) : null;
            if (voice == null || voice.isPlaying || voice.clip == null || voice.clip.loadState != AudioDataLoadState.Loaded) return;
            prepared = true;
            preparing = voice;
            voice.volume = 0f;
            voice.PlayDelayed(5f);
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        bool prepared;
        AudioSource preparing;

        void FinishPreparation()
        {
            preparing.Stop();
            preparing = null;
        }
#endif

        /// <summary>A new start of play (the menu's choice, after the teaser if it played): the chosen soundtrack rises.</summary>
        public void Restart(bool afterFilm)
        {
            StartScore(afterFilm);
            Debug.Log($"[Ochrebound] street music: {Name(Choice)} rises over {RiseSeconds:0.0} s{(afterFilm ? " after the teaser" : "")}");
        }

        internal void StartScore(bool afterFilm)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (preparing != null) FinishPreparation();
#endif
            FilmLead = afterFilm; Known = true; floor.Set(ScoreFloor.Ask.Title, false); parked = false; started = true;
            lofiVol = themeVol = 0f; lofi.volume = 0f; theme.volume = 0f;
            if (lofi.isPlaying) lofi.Stop();
            if (theme.isPlaying) theme.Stop();
            if (night != null) { night.Stop(); night.volume = 0f; }
            nightOn = scoreUp = false; dayAt = scoreWait = 0f;
            if (Darkness() > 0f) FetchNight();
            climate.Snap(Darkness());
            playing = -1;
            Begin(Choice, true);
        }

        // A seek on WebGL can start a second voice. Stop already rewinds to zero.
        static void PlayAt(AudioSource source, float at)
        {
            source.Stop();
            if (at > 0f) source.time = at;
            source.Play();
        }

        static string Name(int c) => c == GameSettings.SoundtrackLoFi ? "Lo-Fi Ambient" : c == GameSettings.SoundtrackOff ? "silence (Soundtrack Off)" : "Original Score";

        void Begin(int choice, bool fromTop)
        {
            playing = choice;
            if (choice == GameSettings.SoundtrackOriginal) { if (fromTop) dayAt = 0f; if (themeVol <= 0f) climate.Snap(Darkness()); return; }   // StepScore brings its two themes in
            var src = choice == GameSettings.SoundtrackLoFi ? lofi : null;
            if (src == null) return;
            if (src.clip != null && src.clip.loadState == AudioDataLoadState.Unloaded) src.clip.LoadAudioData();
            if (fromTop || !src.isPlaying) PlayAt(src, 0f);
        }

        /// <summary>Settings changed: acts only when its own domains did (the volumes and the soundtrack).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.Audio)) != 0) OnSettings(); }

        void OnSettings()
        {
            if (!started || floor.Paused) return;
            if (Choice != playing) { Debug.Log($"[Ochrebound] street music: {Name(playing)} -> {Name(Choice)}"); Begin(Choice, false); }
        }

        /// <summary>The title is over the street (desktop), or the page's own title is: hold the street's music where it is (it
        /// comes back with play).</summary>
        public void Hold(bool on) => Park(ScoreFloor.Ask.Title, on);

        /// <summary>The Sound Folio has the floor: the street's music stands aside, and comes back exactly where it was unless
        /// something else still holds it.</summary>
        public void FolioHold(bool on) => Park(ScoreFloor.Ask.Folio, on);

        void Park(ScoreFloor.Ask who, bool on)
        {
            floor.Set(who, on);
            if (floor.Paused || !parked) return;             // still held, or never stopped: Update fades it either way
            parked = false;
            if (!started) return;
            if (Choice != playing) { Begin(Choice, false); return; }
            if (lofiVol > 0f || playing == GameSettings.SoundtrackLoFi) lofi.UnPause();
            if (themeVol > 0f || playing == GameSettings.SoundtrackOriginal) { theme.UnPause(); if (night != null && nightOn) night.UnPause(); }
        }

        void PauseSources()
        {
            if (lofi.isPlaying) lofi.Pause();
            if (theme.isPlaying) theme.Pause();
            if (night != null && night.isPlaying) night.Pause();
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
                float veilHz = playing == GameSettings.SoundtrackOriginal && !floor.Paused ? climate.VeilHz : OpenHz;
                return Mathf.Min(Mathf.Min(pauseHz, restHz), veilHz);
            }
        }
        public float MuffleAmount => muffle;
        public float IntimacyAmount => intimacy;
        public int Playing => playing;
        public float ThemeVolume => theme != null ? theme.volume : 0f;
        public float LofiVolume => lofi != null ? lofi.volume : 0f;
        public float NightVolume => night != null ? night.volume : 0f;
        /// <summary>QA and tests: the hour's blend, the night theme's breathing, and who has the floor.</summary>
        public ScoreClimate Climate => climate;
        public ScoreFloor Floor => floor;
        public bool NightReady => night != null;
        public bool NightResting => nightOn && cycle != null && cycle.Resting;

        /// <summary>How dark the quarter's hour is, as the score hears it.</summary>
        static float Darkness()
        {
            var light = SceneLighting.Instance;
            int hour = light != null ? light.CurrentHour : SettingsService.Current.SunHour;
            return hour == GameSettings.SunNight ? 1f : hour == GameSettings.SunDusk ? ScoreClimate.Dusk : 0f;
        }

        /// <summary>The night theme is asked for at dusk (or when the night itself comes first) and decoded in the background.
        /// Without it the day's theme simply plays on through the night.</summary>
        void FetchNight()
        {
            if (nightTried) return;
            nightTried = true;
            recordings = new ScoreRecordings(this);
            recordings.Ask("night", clip =>
            {
                if (clip == null) { nightMissing = true; Debug.LogWarning("[Ochrebound] street music: no night theme; the day's theme plays through the night"); return; }
                night = new GameObject("Night theme").AddComponent<AudioSource>();
                night.transform.SetParent(transform, false);
                night.clip = clip; night.loop = false; night.playOnAwake = false; night.volume = 0f; night.spatialBlend = 0f;
                night.outputAudioMixerGroup = theme.outputAudioMixerGroup; night.priority = theme.priority;
                nightLevel = SoundtrackCatalog.PlayGain(nightTrack) / SoundtrackCatalog.PlayGain(dayTrack);
                cycle = new NightCycle(nightTrack.BarSeconds, nightTrack.Length);
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
#if !(UNITY_WEBGL && !UNITY_EDITOR)
                nightLp = Filter(night.gameObject);
#endif
            });
        }

        /// <summary>The night theme is on its way: being fetched, or being decoded.</summary>
        bool NightComing => nightTried && (night != null ? night.clip.loadState != AudioDataLoadState.Failed : !nightMissing);

        static float ToBar(AudioSource src, float bar) => src != null && src.isPlaying ? bar - Mathf.Repeat(src.time, bar) : 0f;

        /// <summary>The Original Score's two themes: which the hour calls for, the cross between them, and the night's
        /// breathing. Sets the two gains; Update sets the volumes.</summary>
        void StepScore(float dt)
        {
            if (AudioListener.pause) return;                                     // the tab is hidden: nothing is really playing
            float dark = Darkness();
            if (dark > 0f) FetchNight();
            bool ready = night != null && night.clip.loadState == AudioDataLoadState.Loaded;
            if (!scoreUp)
            {   // play begins at night: the night's theme is waited for a moment, so the first note heard is the right one
                if (dark >= 1f && !ready && NightComing && (scoreWait += dt) < 4f) { dayGain = nightGain = 0f; return; }
                climate.Snap(ready ? dark : Mathf.Min(dark, ScoreClimate.Dusk));
                scoreUp = true;
            }
            if (!ready) dark = Mathf.Min(dark, ScoreClimate.Dusk);               // no night theme yet (or at all): dusk's veil, the day's theme
            bool wasNight = climate.Mix > 0f;
            climate.Tick(dark, dt, climate.Night ? (nightOn && !cycle.Resting ? ToBar(night, nightTrack.BarSeconds) : 0f) : ToBar(theme, dayTrack.BarSeconds));
            climate.Gains(out dayGain, out nightGain);

            if (dayGain > 0.001f)
            {
                if (!theme.isPlaying && theme.clip.loadState == AudioDataLoadState.Loaded)
                {   // up from the bar it stopped in
                    float bar = dayTrack.BarSeconds;
                    PlayAt(theme, theme.clip.length > 1f ? Mathf.Clamp(Mathf.Floor(dayAt / bar) * bar, 0f, theme.clip.length - 1f) : 0f);
                }
                if (theme.isPlaying) dayAt = theme.time;
            }
            else if (theme.isPlaying) theme.Pause();

            if (climate.Mix > 0f && ready)
            {
                if (!wasNight || !nightOn) { cycle.Begin(); StartNight(); }
                // a long stall (a hidden tab) can run past the end between two frames: the recording has stopped by itself
                float at = night.isPlaying ? night.time : Time.unscaledTime - nightFrom < 1f ? cycle.EntryAt : nightTrack.Length;
                var step = cycle.Tick(at, dt);
                if (step == NightCycle.Step.Enter) StartNight();
                else if (step == NightCycle.Step.Rest) night.Stop();
                nightGain *= cycle.Gain;
            }
            else if (nightOn) { night.Stop(); nightOn = false; }
        }

        void StartNight()
        {
            nightOn = true; nightFrom = Time.unscaledTime;
            PlayAt(night, Mathf.Clamp(cycle.EntryAt, 0f, Mathf.Max(0f, night.clip.length - 1f)));
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);   // the pause stops the world, never the music; clamped against tab-switch spikes
            floor.Set(ScoreFloor.Ask.Reading, StoryOverlay.Open);
            floor.Tick(dt);
            if (floor.Paused && (parked || floor.Duck <= 0.001f || !started)) { PauseSources(); parked = true; return; }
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
            float trim = Mathf.Min(pauseTrim, restTrim) * MenuUi.Ease(floor.Duck);
            if (themeVol > 0f || wantTheme > 0f) StepScore(dt);
            theme.volume = level * MenuUi.Ease(themeVol) * trim * dayGain;
            if (night != null) night.volume = Mathf.Min(1f, level * nightLevel) * MenuUi.Ease(themeVol) * trim * nightGain;
            lofi.volume = level * MenuUi.Ease(lofiVol) * trim * nightTrim;
            if (themeVol <= 0f && wantTheme <= 0f)
            {
                if (theme.isPlaying) { dayAt = theme.time; theme.Stop(); }
                if (nightOn) { night.Stop(); nightOn = false; }
            }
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
            if (nightLp != null) nightLp.cutoffFrequency = hz;
#endif
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        float lastWebHz = OpenHz;
#endif
    }
}
