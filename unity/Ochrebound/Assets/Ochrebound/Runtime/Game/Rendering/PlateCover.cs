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
        [SerializeField] bool ridge;
        int property;

#if UNITY_EDITOR
        public void Bake(SpriteRenderer source, Rect opaque, bool isRidge)
        {
            plate = source;
            art = source.sprite;
            order = source.sortingOrder;
            interior = opaque;
            ridge = isRidge;
        }
#endif

        void OnEnable()
        {
            property = Shader.PropertyToID(ridge ? "_OchreRidge" : "_OchreTown");
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }

        void OnDisable()
        {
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

            var min = transform.TransformPoint(interior.min);
            var max = transform.TransformPoint(interior.max);
            return new Vector4(min.x, min.y, max.x, max.y);
        }
    }
}
