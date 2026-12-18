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
    /// The collider under the planted foot resolves the surface for particles and for sound.
    /// 28 Nov 2026 (owner: "damp cobbles near the well ... fallen fig leaves under the fig tree"): two street zones by x
    /// add to the ground's own motes: Damp round the well (micro droplets and a damp fleck) and Leaves under the Door's
    /// fig (now and then a dry leaf stirs off the boot). Every plant is also published (Planted), so the Door's grass
    /// (GrassField) parts under the exact boot.
    /// </summary>
    [DefaultExecutionOrder(-34)]
    public sealed class FootstepSurfaceFX : MonoBehaviour
    {
        public enum Surface { Stone, Grass, Stairs }
        public enum Contact { Step, Jump, Land }
        [Flags] public enum Extra { None = 0, Damp = 1, Leaves = 2, Wood = 4, Chalk = 8 }

        [Serializable] public struct Zone { public float X0, X1; public Extra Adds; }

        /// <summary>A boot came down (or a jump left or landed): the body, where, the surface, how hard (0..1), the body's
        /// horizontal speed (m/s).</summary>
        public static event Action<PlatformerController, Vector2, Surface, float, float> Planted;
        /// <summary>Extended footstep event including street surface extras (Damp, Leaves, Wood, Chalk) for reactive foley.</summary>
        public static event Action<PlatformerController, Vector2, Surface, Extra, float, Contact> PlantedDetailed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Planted = null; PlantedDetailed = null; }

        [Tooltip("Street zones by x: hollow wood at Presshouse & Carpenter, fallen leaves under the Door fig, damp round the well, pale chalk dust toward the Scar")]
        public Zone[] Zones =
        {
            new Zone { X0 = 2.0f, X1 = 6.5f, Adds = Extra.Wood },
            new Zone { X0 = 12.6f, X1 = 15.8f, Adds = Extra.Leaves },
            new Zone { X0 = 22.6f, X1 = 26.6f, Adds = Extra.Wood },
            new Zone { X0 = 31.8f, X1 = 35.0f, Adds = Extra.Damp },
            new Zone { X0 = 47.0f, X1 = 61.5f, Adds = Extra.Chalk },
        };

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
            if (!surfaceOf.TryGetValue(hit.collider, out s))
            {   // read each collider's name once: Object.name builds a new string on every call (garbage on every footfall)
                string n = hit.collider.name;
                s = Surface.Stone;
                foreach (var g in StairNames) if (!string.IsNullOrEmpty(g) && n.Contains(g)) { s = Surface.Stairs; break; }
                if (s == Surface.Stone) foreach (var g in GrassNames) if (!string.IsNullOrEmpty(g) && n.Contains(g)) { s = Surface.Grass; break; }
                surfaceOf[hit.collider] = s;
            }
            return true;
        }
        readonly System.Collections.Generic.Dictionary<Collider2D, Surface> surfaceOf = new System.Collections.Generic.Dictionary<Collider2D, Surface>(32);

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
                if (SurfaceAt(Body.Position.x, out var su, out float gy)) Emit(new Vector2(Body.Position.x, gy + Body.DepthY), 0.45f, su, Contact.Jump);
            }
            if (m.LandCount != seenLands)
            {
                seenLands = m.LandCount;
                float impact = Mathf.Clamp01(m.LandingImpact / 12f);
                if (SurfaceAt(Body.Position.x, out var su, out float gy))
                {
                    var at = new Vector2(Body.Position.x, gy + Body.DepthY);
                    if (impact > 0.15f) Emit(at, Mathf.Lerp(0.5f, 1f, impact), su, Contact.Land);
                    else PlantedDetailed?.Invoke(Body, at, su, ExtrasAt(at.x), impact, Contact.Land);
                }
            }
        }

        void Plant(float x, float strength)
        {
            if (SurfaceAt(x, out var s, out float gy)) Emit(new Vector2(x, gy + Body.DepthY), strength, s, Contact.Step);
        }

        public Extra ExtrasAt(float x)
        {
            var e = Extra.None;
            if (Zones != null) foreach (var z in Zones) if (x >= z.X0 && x <= z.X1) e |= z.Adds;
            return e;
        }

        void Emit(Vector2 at, float strength, Surface s, Contact contact)
        {
            bool wide = contact != Contact.Step;
            var e = ExtrasAt(at.x);
            Fx.Burst(at, strength, Driver.VisualFacing, s, wide, e);
            if ((e & Extra.Damp) != 0) Fx.Damp(at, strength, Driver.VisualFacing, wide);
            if ((e & Extra.Leaves) != 0) Fx.Leaves(at, strength, Driver.VisualFacing, wide);
            Planted?.Invoke(Body, at, s, strength, Body.Model != null ? Body.Model.Velocity.X : 0f);
            PlantedDetailed?.Invoke(Body, at, s, e, strength, contact);
        }
    }
}
