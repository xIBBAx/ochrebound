using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// A character's contact shadow lying on the ground beneath it, never on its feet in the air (owner, 25 Nov 2026: the
    /// shadow rose with Ishia and Kai when they jumped). Every rendered frame the street's or the stair's walkable surface
    /// straight below the body is found (a ray down through the world's solid colliders, the same ones the body stands on)
    /// and the shadow is laid there; the higher the body above it, the smaller and fainter it gets, as a soft sun shadow
    /// does. Standing or walking it sits exactly where it always sat (under the drawn feet, which ease up a stair's riser a
    /// little after the body has stepped).
    /// </summary>
    [DefaultExecutionOrder(-35)]   // after PlatformerController (-50) and CharacterAnimationDriver (-40) have placed & foot-locked the drawn body
    public sealed class GroundShadow : MonoBehaviour
    {
        public PlatformerController Body;
        /// <summary>Where the shadow sits from the feet (world m): a hair toward the afternoon sun's far side.</summary>
        public Vector2 Offset = new Vector2(0.02f, 0.015f);
        /// <summary>Height (m) at which the shadow has shrunk and faded most.</summary>
        public float FullHeight = 1.05f;                // the kids' jump apex: ~1 m, a human jump (owner, 26 Nov 2026; was 2.4 m)
        [Range(0f, 1f)] public float MinScale = 0.74f;   // subtle: the shadow stays a clear mark on the stones at the apex
        [Range(0f, 1f)] public float MinAlpha = 0.6f;
        /// <summary>How far down a surface is looked for (m); with nothing below, the shadow is not drawn.</summary>
        public float Reach = 12f;
        /// <summary>False while OchreShadowSystem draws this shadow (merged with every other one, 29 Nov 2026): the oval is
        /// still placed, sized and faded here every frame, only its own sprite is not drawn.</summary>
        public bool Draw = true;
        /// <summary>Opacity from a scripted path (World.HomeArch: the shadow goes with a drawing walking into the shade).</summary>
        [System.NonSerialized] public float Fade = 1f;

        SpriteRenderer sr;
        Vector3 baseScale;
        Color baseColor;
        ContactFilter2D solids;
        static readonly RaycastHit2D[] hits = new RaycastHit2D[8];

        /// <summary>The body's height above the ground under it on the last frame (m); QA reads it.</summary>
        public float Height { get; private set; }
        /// <summary>The ground's height under the body on the last frame (world y).</summary>
        public float GroundY { get; private set; }
        /// <summary>A surface was found below on the last frame (else the shadow is not shown).</summary>
        public bool Grounded { get; private set; }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            baseScale = transform.localScale;
            baseColor = sr != null ? sr.color : Color.white;
            if (Body == null) Body = GetComponentInParent<PlatformerController>();
            solids = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = Body != null ? Body.WorldMask : (LayerMask)~0 };
        }

        void LateUpdate()
        {
            if (Body == null) return;
            // the drawn feet this frame (interpolated between physics steps, eased up a riser): what the eye follows
            Vector2 feet = Body.Visual != null ? (Vector2)Body.Visual.position : Body.RenderPosition;
            // the surface straight below: cast from the physics body's own feet (always outside every collider) plus a
            // little, so a tread the drawn feet have not quite reached yet still counts as the one beneath
            Vector2 from = new Vector2(feet.x, Mathf.Max(feet.y, Body.Position.y) + 0.25f);
            int n = Physics2D.Raycast(from, Vector2.down, solids, hits, Reach);
            float ground = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider == null || hits[i].collider.transform.IsChildOf(Body.transform)) continue;
                ground = hits[i].point.y; break;                 // the first hit going down is the highest surface below
            }
            if (float.IsNegativeInfinity(ground))
            {
                if (sr != null) sr.enabled = false;
                Grounded = false;
                return;
            }
            Grounded = true;
            if (sr != null && sr.enabled != Draw) sr.enabled = Draw;
            // never above the drawn feet: on a riser the body has already stepped onto the next tread while the drawing is
            // still easing up to it, and the shadow stays under the drawing
            // (walking up the paving behind a prop, World.StreetDepthLane: the floor under the drawn feet is that far up too)
            ground += Body.DepthY;
            float y = Mathf.Min(ground, feet.y);
            float h = Mathf.Max(0f, feet.y - y);
            Height = h; GroundY = y;
            float k = h / Mathf.Max(0.01f, FullHeight);
            k = Mathf.Clamp01(k); k = k * k * (3f - 2f * k);
            float s = Mathf.Lerp(1f, MinScale, k);
            transform.position = new Vector3(feet.x + Offset.x, y + Offset.y, transform.position.z);
            // the parent never scales (the kids' roots are unit scale); the shadow's own scale is set in world terms
            // a drawing walked away from the body (the stair, the parapet, the way home) is drawn smaller: so is its shadow
            float ds = Body.DrawOverride != null ? Body.DepthScale : 1f;
            transform.localScale = new Vector3(baseScale.x * s * ds, baseScale.y * Mathf.Lerp(1f, MinScale * 0.9f, k) * ds, baseScale.z);
            if (sr != null)
            {
                var c = baseColor; c.a = baseColor.a * Mathf.Lerp(1f, MinAlpha, k) * Mathf.Clamp01(Fade);
                sr.color = c;
            }
        }
    }
}
