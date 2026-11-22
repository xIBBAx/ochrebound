using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.Audio
{
    /// <summary>
    /// A clip is asked for its length, given a start offset or played only once its data is loaded (audit OB-06: in the
    /// browser the decoder works asynchronously, and the old code read clip.length on beds that were still decoding).
    /// Ready() starts loading a clip that is not loaded and answers false until it is; a clip that failed to load is
    /// reported once and never played.
    /// </summary>
    public static class AudioReady
    {
        static readonly HashSet<AudioClip> reported = new HashSet<AudioClip>();
        public static int NotReadyRequests { get; private set; }
        static bool Web => Application.platform == RuntimePlatform.WebGLPlayer;

        public static bool Ready(AudioClip c)
        {
            if (c == null) return false;
            switch (c.loadState)
            {
                case AudioDataLoadState.Loaded: return true;
                case AudioDataLoadState.Unloaded:
                    // in the browser every clip is preloaded and decodes on its own; asking it to load again makes the
                    // engine read its metadata early (the very "not loaded yet" lines of OB-06), so only wait there
                    if (!Web) c.LoadAudioData();
                    NotReadyRequests++; return false;
                case AudioDataLoadState.Failed:
                    if (reported.Add(c)) Debug.LogWarning("Ochrebound: sound failed to load: " + c.name);
                    return false;
                default: NotReadyRequests++; return false;   // Loading
            }
        }

        /// <summary>Start every clip of a bank loading now (called once a scene starts), so none is first asked for while
        /// it is still decoding.</summary>
        public static void Warm(SoundBank bank)
        {
            if (bank == null || Web) return;
            foreach (var cat in bank.Categories)
                foreach (var c in cat.Clips)
                    if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { reported.Clear(); NotReadyRequests = 0; }
    }
}
