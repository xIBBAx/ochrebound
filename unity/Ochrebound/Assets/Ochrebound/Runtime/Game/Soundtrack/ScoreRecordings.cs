using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Ochrebound.Core.Soundtrack;
using UnityEngine;
using UnityEngine.Networking;

namespace Ochrebound.Game.Soundtrack
{
    /// <summary>
    /// The score's recordings, by piece. In the editor and on the desktop every one is an imported clip (Resources/Audio). The
    /// web build leaves out the five that are not heard on the way in (Editor/SoundtrackImport.WebHold), so the first
    /// download does not grow by a note; the player fetches them when they are first wanted, from
    /// StreamingAssets/soundtrack/music (tools/audio/web_recordings.py).
    /// </summary>
    public sealed class ScoreRecordings
    {
        /// <summary>The pieces the web fetches when they are wanted. The street's two are in the build: they start the play.</summary>
        public static readonly string[] OnDemand = { "menu", "night", "citadel", "arch", "guide" };

        public static string ResourcePath(string id) => id switch
        {
            "menu" => "Audio/menu_theme", "street" => "Audio/street_theme", "night" => "Audio/night_theme", "citadel" => "Audio/cloud_citadel",
            "arch" => "Audio/film_score", "guide" => "Audio/ochre_and_stone", "lofi" => "Audio/lofi_again", _ => null,
        };

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string OchreMenuMusicUrl();
#endif

        /// <summary>Canonical fetch URL on WebGL: for "menu", reuses the page shell's exact URL so both share one HTTP cache entry.</summary>
        public static string ResolveWebUrl(string id, string streamingAssetsPath, string version, string pageMenuUrl, string absoluteUrl)
        {
            if (id == "menu" && !string.IsNullOrWhiteSpace(pageMenuUrl))
            {
                if (pageMenuUrl.Contains("://")) return pageMenuUrl;
                if (!string.IsNullOrWhiteSpace(absoluteUrl) && Uri.TryCreate(absoluteUrl, UriKind.Absolute, out var baseUri)
                    && Uri.TryCreate(baseUri, pageMenuUrl, out var resolved))
                    return resolved.AbsoluteUri;
                return pageMenuUrl;
            }
            return streamingAssetsPath + "/soundtrack/music/" + id + ".m4a?v=" + version;
        }

        static string PageMenuMusicUrl()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return OchreMenuMusicUrl(); } catch { return ""; }
#else
            return "";
#endif
        }

        readonly MonoBehaviour host;
        readonly Dictionary<string, AudioClip> fetched = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, List<Action<AudioClip>>> waiting = new Dictionary<string, List<Action<AudioClip>>>();
        int era;

        public ScoreRecordings(MonoBehaviour host) { this.host = host; }

        /// <summary>The recording, at once where it is in the build, otherwise when it lands; null if it cannot be had (logged
        /// here, once).</summary>
        public void Ask(string id, Action<AudioClip> got)
        {
            if (fetched.TryGetValue(id, out var held) && held != null) { got(held); return; }
            string path = ResourcePath(id);
            var clip = path != null ? Resources.Load<AudioClip>(path) : null;
            if (clip != null) { got(clip); return; }
            if (Array.IndexOf(OnDemand, id) < 0 || !Application.streamingAssetsPath.Contains("://"))
            {
                Debug.LogWarning($"[Ochrebound] score: no recording for '{id}' (Resources/{path})"); got(null); return;
            }
            if (waiting.TryGetValue(id, out var line)) { line.Add(got); return; }
            waiting[id] = new List<Action<AudioClip>> { got };
            host.StartCoroutine(Fetch(id, era));
        }

        IEnumerator Fetch(string id, int mine)
        {
            AudioClip clip = null; string problem = null;
            string url = ResolveWebUrl(id, Application.streamingAssetsPath, SoundFolioArt.Version, PageMenuMusicUrl(), Application.absoluteURL);
            using (var r = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.ACC))
            {
                ((DownloadHandlerAudioClip)r.downloadHandler).compressed = true;      // the browser plays it as it is: never a minute of raw samples in memory
                yield return r.SendWebRequest();
                if (r.result == UnityWebRequest.Result.Success) clip = DownloadHandlerAudioClip.GetContent(r); else problem = r.error;
            }
            if (clip == null) Debug.LogWarning($"[Ochrebound] score: '{id}' could not be fetched ({problem ?? "not a recording"})");
            if (mine != era) { if (clip != null) UnityEngine.Object.Destroy(clip); yield break; }
            if (clip != null) { clip.name = id; fetched[id] = clip; }
            if (waiting.TryGetValue(id, out var line)) { waiting.Remove(id); foreach (var got in line) got(clip); }
        }

        /// <summary>Every fetched recording goes back (the imported ones belong to the build).</summary>
        public void LetGo()
        {
            era++; waiting.Clear();
            foreach (var c in fetched.Values) if (c != null) UnityEngine.Object.Destroy(c);
            fetched.Clear();
        }
    }
}
