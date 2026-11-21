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
        public float Hold = 1;         // 24 fps frames (fractional for densely drawn cycles)
        public Vector2 ScarfKnot;
        public float Yaw;
        public float T;                // timeline position the drawing was sampled at (air clips: 0..12)
        public Vector4 Feet;           // ground-contact x of (left heel, left ball, right heel, right ball), metres from the pivot
        public int Planted;            // bit 0 left, bit 1 right: which foot is on the ground in this drawing
    }

    [Serializable]
    public sealed class AnimClip
    {
        public string Name;
        public bool Loop;
        public float SpeedMps;        // ground speed the drawings were made for (0 = not travelling)
        public float StrideM;         // screen metres the body travels per cycle (distance-indexed cycles)
        public string Index = "time"; // "time": played by the clock; "distance": by distance travelled; "air": by vertical speed
        public List<Drawing> Drawings = new List<Drawing>();
        public float Length { get { float n = 0; foreach (var d in Drawings) n += d.Hold; return n; } }
    }

    /// <summary>Everything the game needs to draw one protagonist, built from the art pipeline's atlases.</summary>
    [CreateAssetMenu(menuName = "Ochrebound/Character Art")]
    public sealed class CharacterArt : ScriptableObject
    {
        public string CharacterId;
        public float PixelsPerMetre = 256f;
        [Serializable] public sealed class PaintClass { public string Name; public int Id; public Color Srgb; }
        public List<PaintClass> Classes = new List<PaintClass>();   // ids in the _ClassTex mask; flat colours for dyes
        public Color Ink = new Color(0.165f, 0.11f, 0.09f);          // the line colour (art/spec/style.json): dyes never touch it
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
