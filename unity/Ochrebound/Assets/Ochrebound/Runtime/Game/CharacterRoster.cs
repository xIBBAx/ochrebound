using System;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>The playable characters and how the game presents them. Gameplay is identical for all of
    /// them (one MovementTuning); only art, acting and the cloth they wear differ.</summary>
    [CreateAssetMenu(menuName = "Ochrebound/Character Roster")]
    public sealed class CharacterRoster : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string Id;            // "ishia", "kai": the saved choice
            public string DisplayName;   // "Ishia Sahar"
            public string Epithet;       // "the archivist's daughter"
            public string Line;          // one canon line from docs/STORY.md
            public CharacterArt Art;
            public bool ScarfTail;       // Ishia's knitted scarf tails are simulated in the engine
        }

        public Entry[] Entries = Array.Empty<Entry>();

        public Entry Find(string id)
        {
            foreach (var e in Entries) if (e.Id == id) return e;
            return Entries.Length > 0 ? Entries[0] : null;
        }

        public const string PrefKey = "ochre.character";

        /// <summary>The chosen character: command line (captures) first, then the saved choice.</summary>
        public static string ChosenId()
        {
            var forced = LaunchArgs.Value("ochre-character");             // command line, or ?ochre-character=kai on the web
            if (forced == "ishia" || forced == "kai") return forced;
            return PlayerPrefs.GetString(PrefKey, "ishia");
        }
    }
}
