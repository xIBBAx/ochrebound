using System;
using System.Collections.Generic;
using Ochrebound.Game.Story;
using UnityEngine;

namespace Ochrebound.Game.Menu
{
    /// <summary>How the street is being played (owner, 28 Nov 2026): STORY (the opening film, then the chronicle's quiet
    /// beats at the landmarks) or WANDER (free roam: no captions, no interruptions).</summary>
    public enum PlayMode { Wander = 0, Story = 1 }

    /// <summary>
    /// The session: the mode, and the story's progress (which chronicle beats have been read, and the last landmark
    /// reached), kept in PlayerPrefs. On the web PlayerPrefs live in IndexedDB; every write is flushed there at once
    /// (WebSync.Sync), so progress survives a closed tab.
    /// </summary>
    public static class Session
    {
        const string StartedKey = "ochre.story.started", BeatsKey = "ochre.story.beats", LastXKey = "ochre.story.x", ModeKey = "ochre.mode";

        public static PlayMode Mode { get; private set; } = PlayMode.Wander;
        public static event Action<PlayMode> ModeChanged;
        /// <summary>Where Ishia stood when the street first loaded (a new story starts there).</summary>
        public static float StartX = float.NaN;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Mode = PlayMode.Wander; ModeChanged = null; StartX = float.NaN; seen = null; }

        public static void Set(PlayMode m)
        {
            if (!StoryService.ChapterAvailable) m = PlayMode.Wander;
            Mode = m;
            PlayerPrefs.SetInt(ModeKey, (int)m);
            if (m == PlayMode.Story && PlayerPrefs.GetInt(StartedKey, 0) == 0) PlayerPrefs.SetInt(StartedKey, 1);
            Flush();
            ModeChanged?.Invoke(m);
        }

        /// <summary>A story has been begun on this machine (the menu offers CONTINUE STORY).</summary>
        public static bool HasStory => PlayerPrefs.GetInt(StartedKey, 0) == 1;

        static HashSet<string> seen;
        static HashSet<string> Seen
        {
            get
            {
                if (seen != null) return seen;
                seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var s in PlayerPrefs.GetString(BeatsKey, "").Split(',')) if (s.Length > 0) seen.Add(s);
                return seen;
            }
        }
        public static bool BeatSeen(string id) => Seen.Contains(id);
        public static int BeatsSeen => Seen.Count;

        public static void MarkBeat(string id, float x)
        {
            if (!StoryService.ChapterAvailable || !Seen.Add(id)) return;
            PlayerPrefs.SetString(BeatsKey, string.Join(",", Seen));
            PlayerPrefs.SetFloat(LastXKey, x);
            Flush();
            WebOptions.StoryProgress(Seen.Count);
        }

        /// <summary>Where CONTINUE STORY puts the children (the last landmark they reached), or NaN.</summary>
        public static float LastX => PlayerPrefs.HasKey(LastXKey) ? PlayerPrefs.GetFloat(LastXKey) : float.NaN;

        /// <summary>STORY from the start: the chronicle is read again from its first page.</summary>
        public static void NewStory()
        {
            if (!StoryService.ChapterAvailable) return;
            seen = new HashSet<string>(StringComparer.Ordinal);
            PlayerPrefs.SetString(BeatsKey, "");
            PlayerPrefs.DeleteKey(LastXKey);
            PlayerPrefs.SetInt(StartedKey, 1);
            Flush();
            WebOptions.StoryProgress(0);
        }

        static void Flush() { PlayerPrefs.Save(); WebSync.Sync(); }

        /// <summary>Stand Ishia at x on the ground and Kai just behind her (the -ochre-spawn mechanism, both children).</summary>
        public static bool Place(float x)
        {
            PlatformerController lead = null, comp = null;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Companion>(FindObjectsSortMode.None)) { lead = c.Leader; comp = c.Body; }
            if (lead == null) lead = UnityEngine.Object.FindAnyObjectByType<PlatformerController>();
            if (lead == null) return false;
            bool ok = Drop(lead, x);
            if (comp != null) Drop(comp, x - 0.95f);
            return ok;
        }

        static bool Drop(PlatformerController body, float x)
        {
            var hit = Physics2D.Raycast(new Vector2(x, 14f), Vector2.down, 30f, body.WorldMask);
            if (hit.collider == null) return false;
            body.Teleport(new Vector2(x, hit.point.y));
            return true;
        }

        /// <summary>Ishia (the one the player walks), or null.
        /// The place ledger and the chronicle ask every frame, and FindObjectsByType builds a new array on each call (29 Nov
        /// 2026, Stage B GC audit: the street's one steady per-frame allocation). The companion found is kept and its Leader
        /// read live, so a change of leader is followed at once; the scene is searched again only when that companion is gone
        /// (a new scene), and at most once a second while none exists.</summary>
        public static PlatformerController Lead()
        {
            if (leadComp != null && leadComp.Leader != null) return leadComp.Leader;
            if (leadSearchedAt >= 0f && Time.unscaledTime - leadSearchedAt < 1f) return leadAlone;   // searched within the second
            leadSearchedAt = Time.unscaledTime; leadComp = null; leadAlone = null;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Companion>())
                if (c.Leader != null) { leadComp = c; return c.Leader; }
            leadAlone = UnityEngine.Object.FindAnyObjectByType<PlatformerController>();
            return leadAlone;
        }

        static Companion leadComp; static PlatformerController leadAlone; static float leadSearchedAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLead() { leadComp = null; leadAlone = null; leadSearchedAt = -1f; UnityEngine.SceneManagement.SceneManager.sceneLoaded -= ForgetLead; UnityEngine.SceneManagement.SceneManager.sceneLoaded += ForgetLead; }
        static void ForgetLead(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) { leadComp = null; leadAlone = null; leadSearchedAt = -1f; }
    }
}
