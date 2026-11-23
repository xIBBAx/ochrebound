using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game.Audio
{
    /// <summary>
    /// The protagonist's own sounds, caused by what the body does on screen:
    ///  * a footstep on the exact drawing where a foot touches down (the drawings record which foot is planted),
    ///    on stone or timber depending on the ground under her (bridge deck colliders are named "bridge");
    ///  * a landing thump scaled by the fall speed; a soft scuff when a skid starts.
    /// Same rules for Ishia and Kai (Kai's steps a little lower and heavier through pitch only).
    /// </summary>
    [DefaultExecutionOrder(-35)]
    public sealed class FoleyPlayer : MonoBehaviour
    {
        public SoundBank Bank;
        public PlatformerController Body;
        public FrameAnimator Anim;
        public CharacterAnimationDriver Driver;
        public float PitchBias = 1f;            // Kai: 0.93
        public float StepVolume = 0.55f, LandVolume = 0.8f;
        public Ochrebound.Game.World.DustPuffs Dust;   // a little dust on stone (never on the bridge timber)
        AudioSource src;
        readonly System.Random rng = new System.Random(4242);
        int lastPlanted, seenLands;
        bool skidding;

        void Awake()
        {
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0f;
        }

        void Start() { if (Body != null) seenLands = Body.Model.LandCount; AudioReady.Warm(Bank); }

        void LateUpdate()
        {
            if (Bank == null || Body == null || Anim == null) return;
            var m = Body.Model;
            var d = Anim.CurrentDrawing;
            int planted = d != null ? d.Planted : 0;
            bool travelling = Driver != null && (Driver.Mode == "run" || Driver.Mode == "walk" || Driver.Mode == "crouch_walk");
            if (m.Phase == MovePhase.Grounded && travelling)
            {
                int down = planted & ~lastPlanted;          // a foot that was not planted last frame
                if (down != 0)
                {
                    float speed = Mathf.Abs(m.Velocity.X);
                    float v = StepVolume * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(speed / m.T.RunSpeed)) * (Driver.Mode == "crouch_walk" ? 0.5f : 1f);
                    string surf = Surface();
                    Play(surf + "_step", v, 1f);
                    if (Dust != null && surf == "stone" && speed > m.T.RunSpeed * 0.6f && Driver.Mode == "run")
                        Dust.Emit(Body.Position, 0.35f, Driver.VisualFacing);
                }
            }
            lastPlanted = planted;
            if (m.LandCount != seenLands)
            {
                seenLands = m.LandCount;
                float impact = Mathf.Clamp01(m.LandingImpact / 14f);
                if (impact > 0.15f) Play("land", LandVolume * Mathf.Lerp(0.35f, 1f, impact), Mathf.Lerp(1.05f, 0.92f, impact));
                if (Dust != null && impact > 0.3f && Surface() == "stone") Dust.Emit(Body.Position, impact, Driver != null ? Driver.VisualFacing : 1);
                Play(Surface() + "_step", StepVolume * 0.7f, 0.95f);
            }
            bool sk = m.Skidding;
            if (sk && !skidding) Play(Surface() + "_step", StepVolume * 0.8f, 0.85f);
            skidding = sk;
        }

        string Surface()
        {
            var hit = Physics2D.Raycast(Body.Position + Vector2.up * 0.05f, Vector2.down, 0.3f, Body.WorldMask);
            return hit.collider != null && hit.collider.name.Contains("bridge") ? "wood" : "stone";
        }

        void Play(string cat, float volume, float pitch)
        {
            var clip = Bank.Pick(cat, rng, out var c);
            if (clip == null || !AudioReady.Ready(clip)) return;
            src.pitch = PitchBias * pitch * (1f + ((float)rng.NextDouble() * 2f - 1f) * c.PitchJitter);
            // [AMBIENCE-FOCUS-MUTE] src.PlayOneShot(clip, volume * c.Volume * AudioBus.Gain(Bus.World) * (1f + ((float)rng.NextDouble() * 2f - 1f) * c.VolumeJitter));
        }
    }
}
