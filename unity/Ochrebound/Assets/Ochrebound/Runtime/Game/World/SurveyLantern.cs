using Ochrebound.Core.Settings;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The Giant Survey Lantern (master narrative, Act I Scene 3: "a Giant Survey Lantern sweeps a warm shaft of amber light
    /// across the square's lower terraces"). Night of the Basin, round 2 (5 Dec 2026). Now and then, from the high city above
    /// the frame, a warm shaft of lantern light passes slowly across the street and is gone: the curfew's watch, felt, never
    /// shown. It lights what it crosses (a Light2D used as a cone, so stone, stalls and the children all take its warmth) and
    /// stands in the night air as a faint beam. Slow and soft, never a flash: in over a second and a half, across in about
    /// twelve, out again. Night only, never on the High Parapet or under the home film, never under Reduced Motion.
    /// </summary>
    public sealed class SurveyLantern : MonoBehaviour
    {
        public Light2D Light;
        [Tooltip("The beam in the air: a soft wedge whose pivot is at its top, the lantern")]
        public SpriteRenderer Shaft;
        [Tooltip("How far above the top of the view the lantern hangs (m)")]
        public float Above = 4.2f;
        [Tooltip("How far either side of straight down the sweep reaches (degrees)")]
        public float HalfSpan = 31f;
        public float Seconds = 12.5f, FadeSeconds = 1.6f, MinGap = 55f, MaxGap = 115f, FirstMin = 14f, FirstMax = 30f;
        public float Intensity = 0.26f, ShaftAlpha = 0.075f;

        public static SurveyLantern Instance { get; private set; }
        /// <summary>QA: sweeps since play began, whether one is crossing now, and where its light falls (world x on the street).</summary>
        public int Sweeps { get; private set; }
        public bool Sweeping => t >= 0f;
        public float FootX { get; private set; }
        /// <summary>QA: the lantern's light is on (for tests that do not reference the 2D renderer's types).</summary>
        public bool LightOn => Light != null && Light.enabled;

        float next = -1f, t = -1f, side;
        Vector3 origin;
        uint rng = 0x2545F491u;
        float Rand() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }

        void OnEnable() { Instance = this; Off(); }
        void OnDisable() { if (Instance == this) Instance = null; }

        void Off()
        {
            if (Light != null) { Light.intensity = 0f; if (Light.enabled) Light.enabled = false; }
            if (Shaft != null) { var c = Shaft.color; c.a = 0f; Shaft.color = c; if (Shaft.enabled) Shaft.enabled = false; }
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            float w = SceneLighting.Night, now = LiveClock.Time;
            bool calm = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            bool parapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            bool home = HomeFilm.Instance != null && HomeFilm.Instance.Showing;
            var cam = Camera.main;
            if (w < 0.85f || calm || parapet || home || cam == null)
            {
                if (t >= 0f) { t = -1f; Off(); }
                if (w < 0.85f) next = -1f;                                  // the first sweep comes a while after night falls
                return;
            }
            if (next < 0f) next = now + Mathf.Lerp(FirstMin, FirstMax, Rand());
            if (t < 0f)
            {
                if (now < next) return;
                // a new sweep: the lantern is somewhere above the frame, a little to one side, and its light crosses the view
                float hh = cam.orthographicSize, hw = hh * cam.aspect;
                side = Rand() < 0.5f ? -1f : 1f;
                origin = new Vector3(cam.transform.position.x + side * hw * (0.15f + 0.25f * Rand()), cam.transform.position.y + hh + Above, 0f);
                t = 0f; Sweeps++;
                next = now + Seconds + Mathf.Lerp(MinGap, MaxGap, Rand());
            }
            t += Mathf.Min(Time.deltaTime, 0.05f) / Seconds;
            if (t >= 1f) { t = -1f; Off(); return; }
            // across the view from the lantern's own side to the far side, eased at both ends as a hand turns it
            float e = t * t * (3f - 2f * t);
            float ang = Mathf.Lerp(side * HalfSpan, -side * HalfSpan, e);     // degrees from straight down, + toward +x
            float fadeIn = Mathf.Clamp01(t * Seconds / FadeSeconds), fadeOut = Mathf.Clamp01((1f - t) * Seconds / FadeSeconds);
            float env = Mathf.SmoothStep(0f, 1f, Mathf.Min(fadeIn, fadeOut)) * Mathf.Clamp01((w - 0.85f) / 0.15f);
            var rot = Quaternion.Euler(0f, 0f, 180f + ang);                   // the cone and the wedge both point along -up
            if (Light != null)
            {
                Light.transform.SetPositionAndRotation(origin, rot);
                Light.intensity = Intensity * env;
                if (!Light.enabled) Light.enabled = true;
            }
            if (Shaft != null)
            {
                Shaft.transform.SetPositionAndRotation(origin, Quaternion.Euler(0f, 0f, ang));
                var c = Shaft.color; c.a = ShaftAlpha * env; Shaft.color = c;
                if (!Shaft.enabled) Shaft.enabled = true;
            }
            float ground = 2f;
            FootX = origin.x + Mathf.Tan(ang * Mathf.Deg2Rad) * (origin.y - ground);
        }
    }
}
