using Ochrebound.Game.Audio;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A townsperson at work, drawing by drawing (tools/blender/workers.py, art/spec/world/workers.json): the dyer dips,
    /// wrings and hangs; Orrin lays a sheet, pulls the press and reads the print; Hesper lifts, strikes and listens; the
    /// joiner planes and sights; the drafter turns and pins a sheet. Each drawing is held for its own time (pose to pose:
    /// quick into a contact, a held beat on it, a slower recovery), and every cycle ends with a pause of human length
    /// that is never the same twice, so the town does not tick like a clock. A drawing may carry a sound (the contact that
    /// makes it, so the sound is caused by what is seen), heard by horizontal distance and panned by place, and a lever
    /// angle (Orrin's press arm follows his hands). Reduced Motion keeps the work, at a calmer pace.
    /// </summary>
    public sealed class WorkerAnimation : MonoBehaviour
    {
        [System.Serializable] public sealed class Drawing { public Sprite Sprite; public float Hold; public string Sound; public bool HasLever; public float Lever; }
        public Drawing[] Drawings;
        public float PauseMin = 0.6f, PauseMax = 2.4f;
        public SoundBank Bank; public float Volume = 0.55f, Radius = 11f;
        public Transform Listener;
        public Transform Lever;                 // optional: rotated to the drawings' lever angles (interpolated)
        public int Seed = 1;
        SpriteRenderer sr; AudioSource src; System.Random rng;
        int index; float clock, extra; float lastLever;
        // living between the drawings (pivot at the feet, so nothing lifts off the ground): breathing, a slow shift of
        // weight, and a small settle as each new pose lands (weight arriving, then recovering), never a frozen statue
        public float Breath = 0.011f, Sway = 0.7f, Settle = 0.03f;
        Vector3 baseScale; float settle, phase;

        void Start()
        {
            sr = GetComponent<SpriteRenderer>();
            rng = new System.Random(Seed);
            baseScale = transform.localScale; phase = (float)rng.NextDouble() * 10f;
            if (Bank != null) { src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0f; }
            index = rng.Next(Drawings != null && Drawings.Length > 0 ? Drawings.Length : 1);   // the town was already at work
            lastLever = FindLever(index);
            Show();
        }

        float FindLever(int from)
        {
            for (int k = 0; k < Drawings.Length; k++) { var d = Drawings[(from - k + Drawings.Length) % Drawings.Length]; if (d.HasLever) return d.Lever; }
            return 18f;
        }

        void Show()
        {
            if (Drawings == null || Drawings.Length == 0 || sr == null) return;
            sr.sprite = Drawings[index].Sprite;
        }

        void Update()
        {
            if (Drawings == null || Drawings.Length == 0) return;
            bool reduced = PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 1;
            clock += Time.deltaTime * (reduced ? 0.8f : 1f);
            var d = Drawings[index];
            float hold = d.Hold + (index == Drawings.Length - 1 ? extra : 0f);
            if (clock >= hold)
            {
                clock -= hold;
                index = (index + 1) % Drawings.Length;
                if (index == Drawings.Length - 1) extra = Mathf.Lerp(PauseMin, PauseMax, (float)rng.NextDouble());
                Show(); settle = 1f;
                if (!string.IsNullOrEmpty(Drawings[index].Sound)) Play(Drawings[index].Sound);
            }
            {
                float k = reduced ? 0.5f : 1f, t = Time.time + phase;
                settle = Mathf.MoveTowards(settle, 0f, Time.deltaTime / 0.24f);
                float s = Mathf.Sin(settle * Mathf.PI) * settle;                                   // in, then out
                float breathe = Mathf.Sin(t * Mathf.PI * 2f / 3.6f) * Breath * k;
                float sy = 1f + breathe - Settle * s * k, sx = 1f - breathe * 0.35f + Settle * 0.5f * s * k;
                transform.localScale = new Vector3(baseScale.x * sx, baseScale.y * sy, baseScale.z);
                transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * Mathf.PI * 2f / 7.3f) * Sway * k);
            }
            if (Lever != null)
            {
                // the lever eases between the angles its drawings give it
                float target = FindLever(index);
                lastLever = Mathf.MoveTowards(lastLever, target, Time.deltaTime * 160f);
                Lever.localRotation = Quaternion.Euler(0, 0, lastLever);
            }
        }

        void Play(string category)
        {
            if (src == null || Bank == null) return;
            var lt = Listener != null ? Listener : (Camera.main != null ? Camera.main.transform : null);
            float dx = lt != null ? transform.position.x - lt.position.x : 0f;
            float near = Mathf.Clamp01(1f - Mathf.Abs(dx) / Radius); near *= near;
            if (near < 0.01f) return;
            var clip = Bank.Pick(category, rng, out var c);
            if (clip == null || !AudioReady.Ready(clip)) return;
            src.panStereo = Mathf.Clamp(dx / 9f, -0.8f, 0.8f);
            src.pitch = 1f + ((float)rng.NextDouble() * 2f - 1f) * c.PitchJitter;
            // [AMBIENCE-FOCUS-MUTE] src.PlayOneShot(clip, Volume * near * c.Volume * AudioBus.Gain(Bus.World));
        }
    }
}
