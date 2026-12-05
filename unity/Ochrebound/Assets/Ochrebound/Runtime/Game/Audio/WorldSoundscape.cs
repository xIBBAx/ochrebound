using System;
using System.Runtime.InteropServices;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Menu;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.Audio
{
    /// <summary>
    /// Real-time reactive soundscape mixing for Ochrebound's living freedoms (Dec 2026, zero external audio assets added):
    ///   * Basin Wind: modulates filtered ambient mountain air & subtle cloth/banner rustle across Still -> Gentle -> Brisk -> Mountain Gusts;
    ///   * Hour of the Quarter (H): subtle acoustic shift per mood (crisp distant morning birds in Early Morning, warm dusk hearth
    ///     glow near Door/Forge/Oven in Amber Dusk, hushed soft air in Silver Overcast);
    ///   * Contemplative Rest (R) & Viewfinder Freeze (V + Space): gently softens and warms ambient air alongside StreetMusic's intimacy filter;
    ///   * Surface-Aware Footstep Foley: ultra-subtle filtered organic boot impulse varied across stone, stair masonry, grass,
    ///     hollow wood, damp cobble/puddle, and dry quarry chalk.
    /// WebGL runs natively in the browser's Web Audio graph (OchreAudio.jslib); desktop synthesizes a tiny cached procedural bed.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class WorldSoundscape : MonoBehaviour
    {
        public static WorldSoundscape Instance { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OchreSoundscapeUpdate(float windLevel, int hourIndex, float intimacy, float hearthNear, float masterGain, int paused);
        [DllImport("__Internal")] static extern void OchreFoleyStep(int surfaceId, float strength, float gain);
#else
        AudioSource windSrc;
        AudioLowPassFilter windLp;
        AudioClip windClip;
#endif

        float nextPush;
        float intimacy;
        // Night of the Basin (5 Dec 2026): the night's air (Resources/Audio/night_bed.ogg, tools/audio/night_bed.py: a lone
        // cricket, far water down the channel, a soft breeze; CC0 field recordings, -30 LUFS), loaded when the night first
        // falls and faded with SceneLighting's night weight, so it rises and goes with the light and never jumps
        AudioSource nightBed;
        bool nightBedTried;
        public const float NightBedGain = 0.9f;
        /// <summary>QA: the night bed's volume now (0 by day).</summary>
        public float NightBedVolume => nightBed != null ? nightBed.volume : 0f;
        readonly Vector2[] hearths = { new Vector2(13.54f, 4.07f), new Vector2(18.8f, 3.0f), new Vector2(30.8f, 3.0f) };
        bool hearthsFound;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            var go = new GameObject("World soundscape");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<WorldSoundscape>();
        }

        void Awake()
        {
            Instance = this;
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            BuildDesktopBed();
#endif
        }

        void OnEnable() { FootstepSurfaceFX.PlantedDetailed += OnStep; }
        void OnDisable() { FootstepSurfaceFX.PlantedDetailed -= OnStep; }

        void OnDestroy()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { OchreSoundscapeUpdate(0f, 0, 0f, 0f, 0f, 1); }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("soundscape teardown", e); }
#else
            if (windClip != null) { Destroy(windClip); windClip = null; }
#endif
            if (Instance == this) Instance = null;
        }

        void BindHearths()
        {
            if (hearthsFound) return;
            hearthsFound = true;
            var d = GameObject.Find("The Door's warmth"); if (d != null) hearths[0] = d.transform.position;
            var f = GameObject.Find("Forge fire"); if (f != null) hearths[1] = f.transform.position;
            var o = GameObject.Find("Oven fire"); if (o != null) hearths[2] = o.transform.position;
        }

        float HearthProximity()
        {
            if (VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet) return 0f;
            var cam = Camera.main;
            if (cam == null) return 0f;
            float cx = cam.transform.position.x, best = 0f;
            for (int i = 0; i < hearths.Length; i++)
            {
                float k = Mathf.Clamp01(1f - Mathf.Abs(cx - hearths[i].x) / 6.5f);
                if (k > best) best = k;
            }
            return best * best;
        }

        void Update()
        {
            if (!hearthsFound) BindHearths();
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool wantIntimate = !MenuRoot.Blocking && (StreetExpression.Resting || ViewfinderMode.Frozen);
            intimacy = Mathf.MoveTowards(intimacy, wantIntimate ? 1f : 0f, udt / (wantIntimate ? 0.65f : 0.40f));
            StepNightBed();

            if (Time.unscaledTime < nextPush) return;
            nextPush = Time.unscaledTime + 0.08f;

            var s = SettingsService.Current;
            float ambVol = s != null ? s.Master * s.Ambience : 0.8f;
            int hour = s != null ? s.SunHour : GameSettings.SunAfternoon;
            float wind = GlobalWindField.Instance != null ? GlobalWindField.Instance.EffectiveCalm : 1f;
            bool paused = MenuRoot.Blocking || AudioListener.pause;
            float hearth = HearthProximity();

#if UNITY_WEBGL && !UNITY_EDITOR
            try { OchreSoundscapeUpdate(wind, hour, intimacy, hearth, ambVol, paused ? 1 : 0); }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("web soundscape update", e); }
#else
            if (windSrc != null)
            {
                float targetVol = paused ? 0f : Mathf.Min(0.055f, wind * 0.024f) * ambVol * (1f - 0.35f * intimacy);
                windSrc.volume = Mathf.MoveTowards(windSrc.volume, targetVol, 0.03f);
                if (windLp != null)
                {
                    float hourShift = hour == GameSettings.SunMorning ? 120f : hour == GameSettings.SunDusk ? -100f : hour == GameSettings.SunOvercast ? -160f : 0f;
                    windLp.cutoffFrequency = Mathf.Clamp((360f + wind * 200f + hourShift) * (1f - 0.35f * intimacy), 140f, 1600f);
                }
            }
#endif
        }

        void StepNightBed()
        {
            float night = SceneLighting.Night;
            if (nightBed == null)
            {
                if (night <= 0.001f || nightBedTried) return;
                nightBedTried = true;
                var clip = Resources.Load<AudioClip>("Audio/night_bed");
                if (clip == null) { Debug.LogWarning("[Ochrebound] night bed: Resources/Audio/night_bed is missing; the night keeps the day's air"); return; }
                nightBed = gameObject.AddComponent<AudioSource>();
                nightBed.clip = clip; nightBed.loop = true; nightBed.playOnAwake = false; nightBed.spatialBlend = 0f; nightBed.volume = 0f;
            }
            var s = SettingsService.Current;
            float ambVol = s != null ? s.Master * s.Ambience : 0.8f;
            bool paused = MenuRoot.Blocking || AudioListener.pause;
            float target = paused ? 0f : NightBedGain * ambVol * MenuUi.Ease(night) * (1f - 0.3f * intimacy);
            nightBed.volume = Mathf.MoveTowards(nightBed.volume, target, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 1.5f);
            if (nightBed.volume > 0.0005f) { if (!nightBed.isPlaying) nightBed.Play(); }
            else if (nightBed.isPlaying && target <= 0f) nightBed.Pause();
        }

        void OnStep(PlatformerController body, Vector2 at, FootstepSurfaceFX.Surface surface, FootstepSurfaceFX.Extra extra, float strength)
        {
            if (MenuRoot.Blocking || Time.timeScale <= 0f || AudioListener.pause) return;
            var s = SettingsService.Current;
            float worldGain = s != null ? s.Master * s.World : 1f;
            if (worldGain <= 0.005f) return;

            int sid = 0; // 0 stone, 1 stairs, 2 grass, 3 wood, 4 damp/puddle, 5 chalk
            if ((extra & FootstepSurfaceFX.Extra.Damp) != 0) sid = 4;
            else if (surface == FootstepSurfaceFX.Surface.Stairs) sid = 1;
            else if (surface == FootstepSurfaceFX.Surface.Grass) sid = 2;
            else if ((extra & FootstepSurfaceFX.Extra.Wood) != 0) sid = 3;
            else if ((extra & FootstepSurfaceFX.Extra.Chalk) != 0) sid = 5;

#if UNITY_WEBGL && !UNITY_EDITOR
            try { OchreFoleyStep(sid, strength, worldGain); }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("web footstep foley", e); }
#endif
        }

#if !(UNITY_WEBGL && !UNITY_EDITOR)
        void BuildDesktopBed()
        {
            const int sr = 24000, len = sr * 3;
            var samples = new float[len];
            float b0 = 0f, b1 = 0f, b2 = 0f; uint seed = 20261201u;
            for (int i = 0; i < len; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float w = (seed / 4294967296f) * 2f - 1f;
                b0 = 0.997f * b0 + w * 0.099f;
                b1 = 0.960f * b1 + w * 0.296f;
                b2 = 0.570f * b2 + w * 1.050f;
                samples[i] = (b0 + b1 + b2 + w * 0.18f) * 0.16f;
            }
            int fade = 1024;
            for (int j = 0; j < fade; j++)
            {
                float k = j / (float)fade;
                samples[j] = samples[j] * k + samples[len - fade + j] * (1f - k);
            }
            windClip = AudioClip.Create("Basin air (procedural)", len, 1, sr, false);
            windClip.SetData(samples, 0);
            windSrc = gameObject.AddComponent<AudioSource>();
            windSrc.clip = windClip; windSrc.loop = true; windSrc.playOnAwake = false; windSrc.spatialBlend = 0f; windSrc.volume = 0f;
            windLp = gameObject.AddComponent<AudioLowPassFilter>();
            windLp.cutoffFrequency = 460f; windLp.lowpassResonanceQ = 0.8f;
            windSrc.Play();
        }
#endif
    }
}
