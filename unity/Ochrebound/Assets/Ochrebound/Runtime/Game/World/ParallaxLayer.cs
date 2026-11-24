using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A painted depth layer. Factor 0 = the play plane, 1 = fixed to the camera (sky). Distant layers are also drawn
    /// smaller (Scale): a layer that moves at Factor f needs only ((1 - f) * camera travel + view width) metres of
    /// art, so its art, modelled at play-plane size, is scaled down to exactly that and offset so it covers the view
    /// across the whole level. world = Factor * camera + Offset + Scale * local.
    /// The same formula drives gameplay layers and cinematic tableaux (CinematicSession.ParallaxOffset).
    /// </summary>
    // After Cinemachine has placed the camera this frame. The CinemachineBrain runs in LateUpdate at execution order 100
    // (its script meta sets it; not 0 as first assumed), so a layer at 100 tied with it and Unity ran the layers first:
    // every plane was placed from the previous frame's camera and trailed it by Factor x its step, the sky by 0.96 of
    // it, a tremble that changed with every frame time (measured live 24 Nov: residual = 0.96 x the camera's step on
    // every moving frame). Owner, 24 Nov: "when walking ahead the background is getting torn".
    [DefaultExecutionOrder(120)]
    public sealed class ParallaxLayer : MonoBehaviour
    {
        public float Factor;
        public float VerticalFactor = -1f;   // -1: same as Factor
        public float Scale = 1f;
        public Vector2 Offset;
        Transform cam;

        void Start()
        {
            cam = Camera.main != null ? Camera.main.transform : null;
            transform.localScale = new Vector3(Scale, Scale, 1f);
            BindPlaneMaterials();
        }

        static readonly Dictionary<(Material, float, float), Material> variants = new Dictionary<(Material, float, float), Material>();
        static readonly int ParallaxFId = Shader.PropertyToID("_ParallaxF");

        /// <summary>
        /// What is painted ON this plane must travel with it. A cloud's shadow worked out in world space stood still
        /// while a far plane slid beneath it, so every step swept dark blotches across the hills and the far city at
        /// street speed, and stopped dead when the children stopped (owner, 24 Nov 2026: "when walking ahead the
        /// background is getting torn ... that burn effect or blur effect"). Every renderer under this plane whose
        /// shader knows the plane (WorldLit: _ParallaxF) gets a copy of its material carrying this plane's factor,
        /// one copy per (material, plane), so the SRP batcher still batches each plane. The distance's haze also
        /// softens a far shadow (sqrt of the plane's scroll). The painted planes' big textures blend their mip levels
        /// (trilinear, bias -0.5): a view smaller than the painting (the editor's Game view, 1080p) no longer drops to
        /// the next half-size mip whole, and the street stays as sharp as its paint.
        /// </summary>
        void BindPlaneMaterials()
        {
            float fy = VerticalFactor < 0 ? Factor : VerticalFactor;
            float fade = Mathf.Clamp01(1f - Mathf.Sqrt(Mathf.Max(0f, 1f - Factor)));
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is SpriteRenderer sr && sr.sprite != null && sr.sprite.texture is Texture2D t && t.width >= 2048
                    && t.mipmapCount > 1 && t.filterMode != FilterMode.Trilinear)
                { t.filterMode = FilterMode.Trilinear; t.mipMapBias = -0.5f; }
                if (Factor == 0f && fy == 0f) continue;                 // the street itself: world space is its space
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty(ParallaxFId)) continue;
                var key = (m, Factor, fy);
                if (!variants.TryGetValue(key, out var v) || v == null)
                {
                    v = new Material(m) { name = $"{m.name} (plane {Factor:0.##})", hideFlags = HideFlags.DontSave };
                    v.SetVector(ParallaxFId, new Vector4(Factor, fy, fade, 0f));
                    variants[key] = v;
                }
                r.sharedMaterial = v;
            }
        }

        void LateUpdate()
        {
            if (cam == null) return;
            float fy = VerticalFactor < 0 ? Factor : VerticalFactor;
            transform.position = new Vector3(cam.position.x * Factor + Offset.x, cam.position.y * fy + Offset.y, transform.position.z);
        }

        /// <summary>Scale and offset for a layer whose art spans [artX0, artX1] and whose reference height artY should
        /// sit at targetY when the camera is at (camX0..camX1, camYRef).</summary>
        public static (float scale, Vector2 offset) Fit(float factor, float artX0, float artX1, float camX0, float camX1,
                                                       float halfView, float artY, float targetY, float camYRef)
        {
            float s = Mathf.Min(1f, ((1f - factor) * (camX1 - camX0) + 2f * halfView) / (artX1 - artX0));
            float dx = (1f - factor) * camX0 - halfView - s * artX0;
            float dy = targetY - factor * camYRef - s * artY;
            return (s, new Vector2(dx, dy));
        }
    }
}
