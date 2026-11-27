using System.Collections;
using System.Globalization;
using UnityEngine;

namespace Ochrebound.Game.Audio
{
    /// <summary>
    /// The living world's lo-fi track (the only sound, owner 23 Nov). In the editor and the desktop player it simply plays
    /// from the start. On the website the page has been playing the same track since the Play click (under the opening
    /// film), so here it waits: the page calls <c>SendMessage("Lo-fi music", "Begin", seconds)</c> at the golden crossfade
    /// and the track carries on from exactly where the page's copy is, one continuous piece of music, never two.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class WebMusic : MonoBehaviour
    {
        public float WebFallbackSeconds = 45f;   // a page that never calls (an old template): start on our own
        [Tooltip("Seconds the page's copy holds at full volume after the hand-over while this one is lined up silently")] public float Hold = 0.40f;
        [Tooltip("Seconds of the crossfade: the page's copy fades out as this one rises (webgl_living.html uses the same)")] public float Cross = 0.35f;
        AudioSource src;
        float started, level = -1f;

        void Awake() { src = GetComponent<AudioSource>(); src.playOnAwake = false; level = src.volume; }

        void Start()
        {
            started = Time.realtimeSinceStartup;
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            if (!src.isPlaying) src.Play();
#else
            // the track is imported without preload, so the browser decodes it only when first asked: ask now, under the
            // golden breath, so it is ready when the page hands over (27 Nov 2026: asked at the hand-over itself, it was
            // still decoding, the seek was lost and the track began again from 0:00 under the page's fade)
            if (src.clip != null && src.clip.loadState == AudioDataLoadState.Unloaded) src.clip.LoadAudioData();
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        void Update()
        {
            if (!src.isPlaying && WebFallbackSeconds > 0f && Time.realtimeSinceStartup - started > WebFallbackSeconds) Begin("0");
        }
#endif

        /// <summary>Called by the page (SendMessage): start at this many seconds into the track.</summary>
        public void Begin(string seconds)
        {
            if (src == null) src = GetComponent<AudioSource>();
            if (src.clip == null) return;
            float.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out float t);
            WebFallbackSeconds = 0f;
            StopAllCoroutines();
            StartCoroutine(CarryOn(Mathf.Max(0f, t), Time.realtimeSinceStartup));
        }

        /// <summary>Starts the track at <paramref name="t"/> plus however long its data took to be ready: a seek before
        /// the data is decoded is lost (the clip has no length yet) and the track would begin again from the top.</summary>
        IEnumerator CarryOn(float t, float asked)
        {
            var clip = src.clip;
            if (level < 0f) level = src.volume;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            while ((clip.loadState == AudioDataLoadState.Loading || clip.loadState == AudioDataLoadState.Unloaded)
                   && Time.realtimeSinceStartup - asked < 10f)
                yield return null;
            bool ok = clip.loadState == AudioDataLoadState.Loaded && clip.length > 0f;
            float len = ok ? clip.length : 1f;
            // where the page's copy is now: it plays on in real time from t
            float Page() => Mathf.Repeat(t + (Time.realtimeSinceStartup - asked), len);
            float waited = Time.realtimeSinceStartup - asked;
            src.volume = 0f;                                   // silent until it is lined up; the page's copy still sounds
            if (!src.isPlaying) src.Play();
            // a seek in the browser restarts the source ~10 ms later (measured in Chrome, 27 Nov 2026: a frame's delta
            // overshot by 60-70 ms): aim that far ahead, then measure and correct (at most four times) while the page's
            // copy still holds
            const float seekLag = 0.010f;
            if (ok) src.time = Mathf.Repeat(Page() + seekLag, len);
            int fixes = 0; float err = 0f;
            while (Time.realtimeSinceStartup - asked < Hold)
            {
                yield return null;
                if (!ok || !src.isPlaying) continue;
                err = Mathf.DeltaAngle(0f, (src.time - Page()) / len * 360f) / 360f * len;   // wrap-safe difference
                if (Mathf.Abs(err) > 0.005f && fixes < 4 && Time.realtimeSinceStartup - asked < Hold - 0.05f)
                {
                    src.time = Mathf.Repeat(Page() + seekLag, len); fixes++;
                }
            }
            // the cross: this copy rises as the page's fades, over the same time
            float c0 = Time.realtimeSinceStartup;
            for (float k = 0f; k < 1f; )
            {
                k = Mathf.Clamp01((Time.realtimeSinceStartup - c0) / Mathf.Max(0.01f, Cross));
                src.volume = level * k;
                if (k < 1f) yield return null;
            }
            Debug.Log($"Ochrebound music: carried on from {t:0.00} s (data ready after {waited:0.00} s, {clip.loadState}), lined up within {err * 1000f:0} ms after {fixes} correction(s)");
        }
    }
}
