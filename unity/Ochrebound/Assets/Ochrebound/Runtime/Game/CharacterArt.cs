using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>One drawing of an animation: the sprite, how many 24 fps frames it is held, and where the
    /// runtime cloth attaches on it (metres from the sprite pivot, which sits on the ground between the feet).</summary>
    [Serializable]
    public sealed class Drawing
    {
        public Sprite Sprite;
        public int Hold = 1;
        public Vector2 ScarfKnot;
        public float Yaw;
    }

    [Serializable]
    public sealed class AnimClip
    {
        public string Name;
        public bool Loop;
        public float SpeedMps;        // ground speed the drawings were made for (0 = not travelling)
        public List<Drawing> Drawings = new List<Drawing>();
        public int Length { get { int n = 0; foreach (var d in Drawings) n += d.Hold; return n; } }
    }

    /// <summary>Everything the game needs to draw one protagonist, built from the art pipeline's atlases.</summary>
    [CreateAssetMenu(menuName = "Ochrebound/Character Art")]
    public sealed class CharacterArt : ScriptableObject
    {
        public string CharacterId;
        public float PixelsPerMetre = 256f;
        public List<AnimClip> Clips = new List<AnimClip>();
        Dictionary<string, AnimClip> map;

        public AnimClip Get(string name)
        {
            if (map == null || map.Count != Clips.Count)
            {
                map = new Dictionary<string, AnimClip>();
                foreach (var c in Clips) map[c.Name] = c;
            }
            return map.TryGetValue(name, out var clip) ? clip : null;
        }
    }
}
