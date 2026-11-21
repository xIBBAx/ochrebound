using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.Audio
{
    /// <summary>Every recording the game plays, by category (built from Assets/Ochrebound/Audio/&lt;category&gt;/ by
    /// the editor; provenance in docs/ASSET_LICENSES.md). Variation comes from several takes per category plus a
    /// small pitch and level jitter, never from synthesis.</summary>
    [CreateAssetMenu(menuName = "Ochrebound/Sound Bank")]
    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public sealed class Category
        {
            public string Name;
            public List<AudioClip> Clips = new List<AudioClip>();
            [Range(0f, 1f)] public float Volume = 0.6f;
            public float PitchJitter = 0.04f;    // +- fraction
            public float VolumeJitter = 0.12f;   // +- fraction
        }

        public List<Category> Categories = new List<Category>();
        Dictionary<string, Category> map;
        readonly Dictionary<string, int> last = new Dictionary<string, int>();

        public Category Get(string name)
        {
            if (map == null || map.Count != Categories.Count)
            {
                map = new Dictionary<string, Category>();
                foreach (var c in Categories) map[c.Name] = c;
            }
            return map.TryGetValue(name, out var cat) ? cat : null;
        }

        /// <summary>A take from the category, never the same one twice in a row.</summary>
        public AudioClip Pick(string name, System.Random rng, out Category cat)
        {
            cat = Get(name);
            if (cat == null || cat.Clips.Count == 0) return null;
            int n = cat.Clips.Count, i = rng.Next(n);
            if (n > 1 && last.TryGetValue(name, out int prev) && prev == i) i = (i + 1 + rng.Next(n - 1)) % n;
            last[name] = i;
            return cat.Clips[i];
        }
    }
}
