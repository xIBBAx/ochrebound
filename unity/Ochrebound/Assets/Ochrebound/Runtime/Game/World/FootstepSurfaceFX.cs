using System;
using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// What a boot lifts off the ground it lands on (owner, 26 Nov 2026), on the exact drawing a foot is planted and at that
    /// foot's own place, never between steps and never as a stream:
    ///  * stone (the bridge deck, the roads' cobbles): a soft puff of warm ochre dust rolling low off the heel;
    ///  * grass (the Door's landing and its slope): two or three cut blades kicked up and a few specks of golden pollen
    ///    that drift on the wind;
    ///  * the stairs to the Door: fine pale mortar flecks sliding off the tread's edge;
    ///  * a jump's take-off and landing: the same, wider and lower, sized by the impact (the shadow is GroundShadow's).
    /// Visual only; nothing here touches sound. The surface is the collider under the planted foot (its name).
    /// </summary>
    [DefaultExecutionOrder(-34)]
    public sealed class FootstepSurfaceFX : MonoBehaviour
    {
        public enum Surface { Stone, Grass, Stairs }

        public GroundFX Fx;
        public PlatformerController Body;
        public CharacterAnimationDriver Driver;
        [Tooltip("Collider names (contains) that are grass")] public string[] GrassNames = { "landing", "slope" };
        [Tooltip("Collider names (contains) that are stone stairs")] public string[] StairNames = { "stair" };
        [Tooltip("A strolling step's strength (a hard landing is 1)")] public float StepStrength = 0.32f;
        int lastPlanted = -1, seenLands, seenJumps;

        void Start()
        {
            if (Body == null) Body = GetComponent<PlatformerController>();
            if (Driver == null) Driver = GetComponent<CharacterAnimationDriver>();
            if (Body != null && Body.Model != null) { seenLands = Body.Model.LandCount; seenJumps = Body.Model.JumpCount; }
        }

        public bool SurfaceAt(float x, out Surface s, out float groundY)
        {
            s = Surface.Stone; groundY = Body.Position.y;
            var hit = Physics2D.Raycast(new Vector2(x, Body.Position.y + 0.12f), Vector2.down, 0.4f, Body.WorldMask);
            if (hit.collider == null) return false;
            groundY = hit.point.y;
            string n = hit.collider.name;
            foreach (var g in StairNames) if (!string.IsNullOrEmpty(g) && n.Contains(g)) { s = Surface.Stairs; return true; }
            foreach (var g in GrassNames) if (!string.IsNullOrEmpty(g) && n.Contains(g)) { s = Surface.Grass; return true; }
            return true;
        }

        void LateUpdate()
        {
            if (Fx == null || Body == null || Body.Model == null || Driver == null) return;
            var m = Body.Model;
            Driver.FeetWorld(out float lx, out float rx, out int planted);
            string mode = Driver.Mode;
            bool stepping = mode == "walk" || mode.StartsWith("walk_", StringComparison.Ordinal) || mode == "crouch_walk";
            if (m.Phase == MovePhase.Grounded && stepping && lastPlanted >= 0)
            {
                int down = planted & ~lastPlanted;                  // a foot planted in this drawing that was not in the last
                float speed = Mathf.Abs(m.Velocity.X);
                if (down != 0 && speed > 0.15f)
                {
                    float s = StepStrength * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(speed / Mathf.Max(0.1f, m.T.RunSpeed)));
                    if ((down & 1) != 0) Plant(lx, s);
                    if ((down & 2) != 0) Plant(rx, s);
                }
            }
            lastPlanted = planted;
            if (m.JumpCount != seenJumps)
            {
                seenJumps = m.JumpCount;
                if (SurfaceAt(Body.Position.x, out var su, out float gy)) Fx.Burst(new Vector2(Body.Position.x, gy + Body.DepthY), 0.45f, Driver.VisualFacing, su, true);
            }
            if (m.LandCount != seenLands)
            {
                seenLands = m.LandCount;
                float impact = Mathf.Clamp01(m.LandingImpact / 12f);
                if (impact > 0.15f && SurfaceAt(Body.Position.x, out var su, out float gy))
                    Fx.Burst(new Vector2(Body.Position.x, gy + Body.DepthY), Mathf.Lerp(0.5f, 1f, impact), Driver.VisualFacing, su, true);
            }
        }

        void Plant(float x, float strength)
        {
            if (SurfaceAt(x, out var s, out float gy)) Fx.Burst(new Vector2(x, gy + Body.DepthY), strength, Driver.VisualFacing, s, false);
        }
    }
}
