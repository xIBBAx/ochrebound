using Ochrebound.Game.Audio;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A piece of someone's work that repeats with human irregularity: Orrin pulling the press lever, Hesper's
    /// mallet on a plank, Comma's tail. Rest, an accelerating down-stroke, the hit (its sound plays on that frame,
    /// so the sound is caused by what is seen), a slower recovery. An optional follower moves with it (Orrin's
    /// body leans into the pull). Trigger() starts a stroke on demand (the sunbeam flicks Comma's tail).
    /// </summary>
    public sealed class RhythmicProp : MonoBehaviour
    {
        public float RestAngle, HitAngle;
        public float DownTime = 0.2f, UpTime = 0.55f, PeriodMin = 2.5f, PeriodMax = 4.5f;
        public bool Automatic = true;
        public Transform Follower; public Vector3 FollowerShift; public float FollowerTilt;
        public SoundBank Bank; public string Category; public float Volume = 0.5f, Radius = 11f;
        public Transform Listener;
        float clock, next; int stage;   // 0 rest, 1 down, 2 up
        Vector3 followerBase; Quaternion followerRot;
        AudioSource src;
        System.Random rng;

        void Start()
        {
            rng = new System.Random(Animator.StringToHash(name) ^ Mathf.RoundToInt(transform.position.x * 100f));   // deterministic per prop
            next = Mathf.Lerp(PeriodMin, PeriodMax, (float)rng.NextDouble());
            if (Follower != null) { followerBase = Follower.localPosition; followerRot = Follower.localRotation; }
            if (Bank != null && !string.IsNullOrEmpty(Category)) { src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0f; }
            Apply(0f);
        }

        public void Trigger() { if (stage == 0) { stage = 1; clock = 0f; } }

        void Update()
        {
            clock += Time.deltaTime;
            float k = 0f;
            if (stage == 0)
            {
                if (Automatic && clock >= next) { stage = 1; clock = 0f; }
            }
            else if (stage == 1)
            {
                float u = Mathf.Clamp01(clock / DownTime);
                k = u * u;                                     // accelerates into the hit
                if (u >= 1f) { Hit(); stage = 2; clock = 0f; }
            }
            else
            {
                float u = Mathf.Clamp01(clock / UpTime);
                k = 1f - u * u * (3f - 2f * u);                // eases back up
                if (u >= 1f) { stage = 0; clock = 0f; next = Mathf.Lerp(PeriodMin, PeriodMax, (float)rng.NextDouble()); }
            }
            Apply(k);
        }

        void Apply(float k)
        {
            transform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(RestAngle, HitAngle, k));
            if (Follower != null)
            {
                Follower.localPosition = followerBase + FollowerShift * k;
                Follower.localRotation = followerRot * Quaternion.Euler(0, 0, FollowerTilt * k);
            }
        }

        void Hit()
        {
            if (src == null) return;
            var lt = Listener != null ? Listener : (Camera.main != null ? Camera.main.transform : null);
            float dx = lt != null ? transform.position.x - lt.position.x : 0f;
            float near = Mathf.Clamp01(1f - Mathf.Abs(dx) / Radius); near *= near;
            if (near < 0.01f) return;
            var clip = Bank.Pick(Category, rng, out var c);
            if (clip == null || !Ochrebound.Game.Audio.AudioReady.Ready(clip)) return;
            src.panStereo = Mathf.Clamp(dx / 9f, -0.8f, 0.8f);
            src.pitch = 1f + ((float)rng.NextDouble() * 2f - 1f) * c.PitchJitter;
            // [AMBIENCE-FOCUS-MUTE] src.PlayOneShot(clip, Volume * near * c.Volume * Ochrebound.Game.Audio.AudioBus.Gain(Ochrebound.Game.Audio.Bus.World));
        }
    }
}
