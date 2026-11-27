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
        AudioSource src;
        float started;

        void Awake() { src = GetComponent<AudioSource>(); src.playOnAwake = false; }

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
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            while ((clip.loadState == AudioDataLoadState.Loading || clip.loadState == AudioDataLoadState.Unloaded)
                   && Time.realtimeSinceStartup - asked < 10f)
                yield return null;
            float waited = Time.realtimeSinceStartup - asked, at = t + waited;
            if (!src.isPlaying) src.Play();
            if (clip.loadState == AudioDataLoadState.Loaded && clip.length > 0f)
                src.time = Mathf.Repeat(at, clip.length);
            Debug.Log($"Ochrebound music: carried on at {at:0.0} s (page {t:0.0} s, data ready after {waited:0.00} s, {clip.loadState})");
        }
    }
}
