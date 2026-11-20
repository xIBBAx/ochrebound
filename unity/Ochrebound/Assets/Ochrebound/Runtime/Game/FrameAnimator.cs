using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Plays hand-timed drawings: each drawing holds for its own number of 24 fps frames (ones, twos,
    /// holds), whatever the game's frame rate. Playback is decoupled from physics: the controller only
    /// says which clip and how fast.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class FrameAnimator : MonoBehaviour
    {
        public CharacterArt Art;
        public float Rate = 1f;
        public string Current { get; private set; }
        public bool Finished { get; private set; }
        public Drawing CurrentDrawing { get; private set; }
        public int LoopsCompleted { get; private set; }
        SpriteRenderer sr;
        AnimClip clip;
        float t; // in 24 fps frames

        void Awake() { sr = GetComponent<SpriteRenderer>(); }

        public void Play(string name, bool restart = false, float startFrame = 0f)
        {
            if (!restart && name == Current) return;
            var c = Art != null ? Art.Get(name) : null;
            if (c == null || c.Drawings.Count == 0) { Debug.LogWarning($"No clip {name}"); return; }
            clip = c;
            Current = name;
            t = startFrame;
            Finished = false;
            LoopsCompleted = 0;
            Apply();
        }

        public float NormalizedTime => clip == null ? 0f : Mathf.Clamp01(t / Mathf.Max(1, clip.Length));

        public void Tick(float dt)
        {
            if (clip == null) return;
            t += dt * 24f * Rate;
            int len = clip.Length;
            if (t >= len)
            {
                if (clip.Loop) { while (t >= len) { t -= len; LoopsCompleted++; } }
                else { t = len - 0.001f; Finished = true; }
            }
            Apply();
        }

        void Apply()
        {
            int f = Mathf.FloorToInt(t);
            int acc = 0;
            foreach (var d in clip.Drawings)
            {
                acc += d.Hold;
                if (f < acc) { Set(d); return; }
            }
            Set(clip.Drawings[clip.Drawings.Count - 1]);
        }

        void Set(Drawing d)
        {
            if (CurrentDrawing == d) return;
            CurrentDrawing = d;
            sr.sprite = d.Sprite;
        }
    }
}
