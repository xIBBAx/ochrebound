using UnityEngine;
using UnityEngine.Rendering;

namespace Ochrebound.Game.Rendering
{
    /// A build-time proof of opaque paint on an otherwise translucent parallax plane.
    /// Publish the interior in world space after the camera, tremor and all planes move.
    /// Off-screen captures, replacement art and holds must fall back to drawing everything.
    [DisallowMultipleComponent]
    public sealed class PlateCover : MonoBehaviour
    {
        [SerializeField] SpriteRenderer plate;
        [SerializeField] Sprite art;
        [SerializeField] Rect interior;
        [SerializeField] int order;
        // An earlier background can be hidden by the press as well as by
        // the plane immediately in front of it. Zero always means draw.
        public enum Plane { None, Press, Town, Ridge }
        [SerializeField] Plane plane;
        [SerializeField] Rect sourceUv;
        int property;
        MaterialPropertyBlock block;
        static readonly int Ink = Shader.PropertyToID("_OpaquePlate");
        static readonly int Warp = Shader.PropertyToID("_Warp");
        static readonly int[] Cuts =
        {
            Shader.PropertyToID("_NightCut0"), Shader.PropertyToID("_NightCut1"),
            Shader.PropertyToID("_NightCut2"), Shader.PropertyToID("_ReliefRect")
        };

        public static Plane InFrontOf(int sortingOrder) =>
            sortingOrder < -93 ? Plane.Ridge : sortingOrder < -83 ? Plane.Town :
            sortingOrder < -33 ? Plane.Press : Plane.None;

#if UNITY_EDITOR
        public static bool IsOpaque(Color32[] pixels, int width, RectInt box)
        {
            if (width <= 0 || pixels == null || box.width <= 0 || box.height <= 0 ||
                box.xMin < 0 || box.yMin < 0 || box.xMax > width || box.yMax > pixels.Length / width) return false;
            for (int y = box.yMin; y < box.yMax; ++y)
            for (int x = box.xMin; x < box.xMax; ++x)
                if (pixels[y * width + x].a != 255) return false;
            return true;
        }

        public void Bake(SpriteRenderer source, Rect opaque, Plane screen, Rect uv)
        {
            plate = source;
            art = source.sprite;
            order = source.sortingOrder;
            interior = opaque;
            plane = screen;
            MarkPlate();
            sourceUv = uv;
        }
#endif

        // The material is shared across panels. Only the exact sprite whose
        // original pixels were checked may undo a compressed alpha round-off.
        void MarkPlate()
        {
            block ??= new MaterialPropertyBlock();
            plate.GetPropertyBlock(block);
            block.SetFloat(Ink, (float)plane);
            plate.SetPropertyBlock(block);
        }

        void OnEnable()
        {
            if (plane == Plane.None || !plate) return;
            property = Shader.PropertyToID(plane == Plane.Ridge ? "_OchreRidge" :
                plane == Plane.Town ? "_OchreTown" : "_OchrePress");
            MarkPlate();
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }

        void OnDisable()
        {
            if (block == null) return;
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            Shader.SetGlobalVector(property, Vector4.zero);
        }

        void BeforeCamera(ScriptableRenderContext context, Camera view)
        {
            Shader.SetGlobalVector(property, InteriorFor(view));
        }

        public Vector4 InteriorFor(Camera view)
        {
            if (!RenderHolds.Drawn(plate) || !art || plate.sprite != art ||
                plate.sortingLayerID != 0 || plate.drawMode != SpriteDrawMode.Simple ||
                plate.flipX || plate.flipY || plate.color.a < 1f || plate.sortingOrder != order ||
                !view.orthographic || view.cameraType != CameraType.Game || view.targetTexture != null ||
                (view.cullingMask & (1 << gameObject.layer)) == 0 || transform.rotation != Quaternion.identity)
                return Vector4.zero;

            var scale = transform.lossyScale;
            // Never approach the mip tail. Even the most defocused title at two texels
            // per pixel uses at most level 2, far inside the padded BC7 border.
            if (scale.x <= 0f || scale.y <= 0f ||
                art.pixelsPerUnit * view.orthographicSize > view.scaledPixelHeight * Mathf.Min(scale.x, scale.y))
                return Vector4.zero;

            // A night opening, a relief map or a heat patch may replace source
            // texels after the scene has loaded. Reject even a partial overlap.
            plate.GetPropertyBlock(block);
            if (block.GetFloat(Ink) != (float)plane || block.GetFloat(Warp) != 0f) return Vector4.zero;
            for (int i = 0; i < Cuts.Length; ++i)
            {
                Vector4 cut = block.GetVector(Cuts[i]);
                if (cut.z > cut.x && cut.w > cut.y &&
                    cut.x < sourceUv.xMax && cut.z > sourceUv.xMin &&
                    cut.y < sourceUv.yMax && cut.w > sourceUv.yMin) return Vector4.zero;
            }

            var min = transform.TransformPoint(interior.min);
            var max = transform.TransformPoint(interior.max);
            return new Vector4(min.x, min.y, max.x, max.y);
        }
    }
}
