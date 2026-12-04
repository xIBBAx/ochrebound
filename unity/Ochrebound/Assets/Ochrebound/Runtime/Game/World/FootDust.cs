using System;
using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A breath of the ground under Ishia's and Kai's feet (owner, 24 Nov 2026: "surface-matched footstep dust for Kai
    /// and Ishia"): when a foot plants on the run (and, smaller, on the walk) or a landing comes down, a puff of the
    /// ground they stand on lifts and drifts on the wind: pale limestone dust off the bridge deck, the stairs and the
    /// cobbles, a faint green-gold pollen off the grass by the Door. Visual only; the footfall is read the way the foley
    /// reads it (a foot planted in this drawing that was not in the last one), never through any sound.
    /// </summary>
    [DefaultExecutionOrder(-34)]
    public sealed class FootDust : MonoBehaviour
    {
        [Serializable]
        public struct Ground
        {
            public string NameContains;
            public Color Tint;              // colour of the lifted dust; alpha scales the puff
            public float Strength;          // 0 = nothing lifts here
        }

        public DustPuffs Dust;
        public PlatformerController Body;
        public FrameAnimator Anim;
        public CharacterAnimationDriver Driver;
        [Tooltip("The first ground whose collider name contains the text decides the dust; otherwise Stone")]
        public Ground[] Grounds =
        {
            new Ground { NameContains = "slope", Tint = new Color(0.80f, 0.80f, 0.56f, 0.55f), Strength = 0.55f },
            new Ground { NameContains = "landing", Tint = new Color(0.80f, 0.80f, 0.56f, 0.55f), Strength = 0.55f },
        };
        public Color Stone = new Color(0.88f, 0.78f, 0.62f, 1f);
        [Tooltip("Walking steps lift this much (running ~0.38)")] public float WalkStrength = 0.16f;
        int lastPlanted, seenLands;

        void Start()
        {
            if (Body == null) Body = GetComponent<PlatformerController>();
            if (Driver == null) Driver = GetComponent<CharacterAnimationDriver>();
            if (Anim == null) Anim = GetComponentInChildren<FrameAnimator>();
            if (Body != null && Body.Model != null) seenLands = Body.Model.LandCount;
        }

        bool GroundAt(out Color tint, out float strength)
        {
            tint = Stone; strength = 1f;
            var hit = Physics2D.Raycast(Body.Position + Vector2.up * 0.05f, Vector2.down, 0.3f, Body.WorldMask);
            if (hit.collider == null) return false;
            string n = hit.collider.name;
            if (Grounds != null)
                foreach (var g in Grounds)
                    if (!string.IsNullOrEmpty(g.NameContains) && n.Contains(g.NameContains)) { tint = g.Tint; strength = g.Strength; break; }
            return strength > 0f;
        }

        /// <summary>A stitch sets the body down (World.StitchInk): the ground's own dust, kicked back the way it came
        /// (toward: +1 it landed going right). strength 0..1 (above 0.7, a puff each side).</summary>
        public void Kick(float strength, int toward)
        {
            if (Dust == null || Body == null) return;
            if (GroundAt(out var tint, out float s)) Dust.Emit(Body.Position + new Vector2(0f, Body.DepthY), Mathf.Clamp01(strength) * s, toward >= 0 ? 1 : -1, tint);
        }

        void LateUpdate()
        {
            if (Dust == null || Body == null || Body.Model == null || Anim == null || Driver == null) return;
            var m = Body.Model;
            var d = Anim.CurrentDrawing;
            int planted = d != null ? d.Planted : 0;
            string mode = Driver.Mode;
            if (m.Phase == MovePhase.Grounded && (mode == "run" || mode == "walk"))
            {
                int down = planted & ~lastPlanted;
                float speed = Mathf.Abs(m.Velocity.X);
                if (down != 0 && speed > 0.6f && GroundAt(out var tint, out float s))
                {
                    float run = Mathf.Clamp01((speed - 1.2f) / Mathf.Max(0.1f, m.T.RunSpeed - 1.2f));
                    Dust.Emit(Body.Position + new Vector2(0f, Body.DepthY), Mathf.Lerp(WalkStrength, 0.38f, run) * s, Driver.VisualFacing, tint);
                }
            }
            lastPlanted = planted;
            if (m.LandCount != seenLands)
            {
                seenLands = m.LandCount;
                float impact = Mathf.Clamp01(m.LandingImpact / 14f);
                if (impact > 0.2f && GroundAt(out var tint, out float s)) Dust.Emit(Body.Position + new Vector2(0f, Body.DepthY), impact * s, Driver.VisualFacing, tint);
            }
        }
    }
}
