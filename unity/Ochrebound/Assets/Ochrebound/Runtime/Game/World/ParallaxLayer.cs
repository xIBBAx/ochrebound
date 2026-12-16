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
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("Factor")] float authoredFactor;
        float? projectedDepth;
        bool bound;

        // Plane factors are material cache keys. Only the offline scene builders author them.
        public float Factor
        {
            get => projectedDepth ?? authoredFactor;
#if UNITY_EDITOR
            set
            {
                if (Application.isPlaying) throw new System.InvalidOperationException("Plane authoring is editor-only.");
                authoredFactor = value;
            }
#endif
        }

        // Mist and the vista fit their projection once, before Start binds the plane materials.
        public void InitializeDepth(float depth)
        {
            if (bound || projectedDepth.HasValue)
                throw new System.InvalidOperationException("This plane already has a fixed projection.");
            projectedDepth = depth;
            VerticalFactor = depth;
        }

        public float VerticalFactor = -1f;   // -1: same as Factor
        public float Scale = 1f;
        public Vector2 Offset;
        /// <summary>How much of a Giant's ground tremor this plane carries (SeismicEmpowerment sets it at run time on the
        /// human-scale town only: the street and the near planes 1, the mid-town less; the sky, the far planes, the King,
        /// the Queen and both Titans keep 0 and never move by a pixel). Never serialised.</summary>
        [System.NonSerialized] public float TremorWeight;
        /// <summary>The High Parapet's reveal (VistaOverlookZone): the plane is drawn VistaScale times its size about the
        /// point (camera x, VistaPivotY) and lowered by VistaDrop metres. 1 / 0 / 0 in the street. Never serialised.</summary>
        [System.NonSerialized] public float VistaScale = 1f, VistaPivotY, VistaDrop;
        float shownScale = -1f;
        Transform cam;

        void Start()
        {
            cam = Camera.main != null ? Camera.main.transform : null;
            transform.localScale = new Vector3(Scale, Scale, 1f);
            EnsureUltrawideLeftBackstop();
            bound = true;
            BindPlaneMaterials();
        }

        static readonly Dictionary<(Material, float, float), Material> variants = new Dictionary<(Material, float, float), Material>();
        static readonly int ParallaxFId = Shader.PropertyToID("_ParallaxF");
        static readonly int BackdropId = Shader.PropertyToID("_BackdropCover");
        static readonly int MipBiasGLId = Shader.PropertyToID("_MipBiasGL");
        /// <summary>The painted planes' big textures read half a mip sharper (trilinear): see BindPlaneMaterials.</summary>
        public const float PlateMipBias = -0.5f;
        static MaterialPropertyBlock biasBlock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ClearVariants();
            Application.quitting -= ClearVariants;
            Application.quitting += ClearVariants;
        }

        static void ClearVariants()
        {
            foreach (var v in variants.Values) if (v != null) Destroy(v);
            variants.Clear();
        }

        /// <summary>Ultrawide (up to 21:9) left-edge seam guard: Plane L1 (Factor 0.88) and Plane L2 (Factor 0.76) stop 26 cm
        /// and 11 cm inside the left viewport edge at 21:9, exposing L0 sky. Mirror the leftmost panel sprite once to the
        /// west (matching SkyBackstopParts on L0) so no vertical edge ever appears at any composed aspect ratio.</summary>
        void EnsureUltrawideLeftBackstop()
        {
            if (!Application.isPlaying || Factor < 0.70f || Factor > 0.92f) return;
            if (name != "Plane L1" && name != "Plane L2") return;
            if (transform.Find(name + " (left backstop)") != null) return;
            SpriteRenderer leftmost = null;
            float minX = float.PositiveInfinity;
            for (int i = 0; i < transform.childCount; i++)
            {
                var sr = transform.GetChild(i).GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                if (sr.sprite.bounds.size.x < 4f) continue;
                float lx = sr.transform.localPosition.x + sr.sprite.bounds.min.x * sr.transform.localScale.x;
                if (lx < minX) { minX = lx; leftmost = sr; }
            }
            if (leftmost == null) return;
            var go = new GameObject(name + " (left backstop)");
            go.transform.SetParent(transform, false);
            float w = leftmost.sprite.bounds.size.x * Mathf.Abs(leftmost.transform.localScale.x);
            var lp = leftmost.transform.localPosition;
            go.transform.localPosition = new Vector3(lp.x - w + 0.02f, lp.y, lp.z);
            go.transform.localScale = leftmost.transform.localScale;
            var bsr = go.AddComponent<SpriteRenderer>();
            bsr.sprite = leftmost.sprite;
            bsr.sharedMaterial = leftmost.sharedMaterial;
            bsr.color = leftmost.color;
            bsr.flipX = !leftmost.flipX;
            bsr.sortingLayerID = leftmost.sortingLayerID;
            bsr.sortingOrder = leftmost.sortingOrder - 1;
        }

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
                if (r is SpriteRenderer sr && sr.sprite != null && sr.sprite.texture is Texture2D t)
                {
                    if (t.width >= 2048 && t.mipmapCount > 1 && t.filterMode != FilterMode.Trilinear)
                    { t.filterMode = FilterMode.Trilinear; t.mipMapBias = PlateMipBias; }
                    // WebGL and GLES have no sampler bias (Unity drops Texture.mipMapBias there): WorldLit applies the
                    // texture's own bias by gradient instead, so the web draws the painting as sharp as the editor
                    if (t.mipMapBias != 0f && sr.sharedMaterial != null && sr.sharedMaterial.HasProperty(MipBiasGLId))
                    {
                        sr.GetPropertyBlock(biasBlock ??= new MaterialPropertyBlock());
                        biasBlock.SetFloat(MipBiasGLId, t.mipMapBias);
                        // Only full-size backgrounds sorted strictly behind a verified
                        // opaque plane may reject fragments. Decor shares the material.
                        if (sr.sortingLayerID == 0 && t.width == 4096 && t.height == 2048 &&
                            sr.sharedMaterial.HasProperty(BackdropId))
                            biasBlock.SetFloat(BackdropId, sr.sortingOrder < -93 ? 2f : sr.sortingOrder < -83 ? 1f : 0f);
                        sr.SetPropertyBlock(biasBlock);
                    }
                }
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
            if (cam == null) { var m = Camera.main; if (m == null) return; cam = m.transform; }
            float fy = VerticalFactor < 0 ? Factor : VerticalFactor;
            var shake = TremorWeight > 0f ? SeismicEmpowerment.Tremor * TremorWeight : Vector2.zero;
            float px = cam.position.x * Factor + Offset.x + shake.x, py = cam.position.y * fy + Offset.y + shake.y;
            if (VistaScale != 1f) { px = cam.position.x + (px - cam.position.x) * VistaScale; py = VistaPivotY + (py - VistaPivotY) * VistaScale; }
            py -= VistaDrop;
            // the breathing camera is a dolly: this plane's own perspective share about the lens (CameraBreath.PlaneShare)
            float share = Factor == 0f ? 1f : CameraBreath.PlaneShare(Factor);
            if (share != 1f) { px = cam.position.x + (px - cam.position.x) * share; py = cam.position.y + (py - cam.position.y) * share; }
            transform.position = new Vector3(px, py, transform.position.z);
            float shown = VistaScale * share;
            if (shownScale != shown) { shownScale = shown; transform.localScale = new Vector3(Scale * shown, Scale * shown, 1f); }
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
