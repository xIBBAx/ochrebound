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
            if (!src.isPlaying) src.Play();
            try { src.time = Mathf.Repeat(Mathf.Max(0f, t), src.clip.length); } catch { /* a player that cannot seek: from the top */ }
            Debug.Log($"Ochrebound music: carried on at {t:0.0} s");
        }
    }
}
