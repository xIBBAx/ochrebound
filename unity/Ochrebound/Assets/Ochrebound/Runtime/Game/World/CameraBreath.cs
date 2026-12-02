using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The frame's breath when a larger place names itself (PlaceLedger): a 2.5 % push-in, eased in and out, applied after
    /// Cinemachine has framed the shot. The street's camera already shows the painted plates' full height, so the breath
    /// leans in, never out (no unpainted edge can appear). Off under Reduced Motion (PlaceLedger.Breath stays 0).
    /// Composes with the rig: when nothing re-frames the camera between two frames, the previous breath is taken back first.
    /// It is a dolly, not a zoom (2 Dec 2026, owner: "a mixture of an actual 2d and 3d blend so that it realistically looks
    /// like 2.5D"): a camera that moves forward by e of the street's distance sees a plane of parallax factor f grow by
    /// 1 / (1 - e (1 - f)). The ortho size gives the street its push-in; every ParallaxLayer takes its own share on top
    /// (Dolly), so the near planes lean in, the far valley barely, the sky not at all, and the depth opens as the frame
    /// breathes. Every plane ends at least its unbreathed size on screen, so no unpainted edge can appear.
    /// </summary>
    [DefaultExecutionOrder(10001)]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraBreath : MonoBehaviour
    {
        public const float Depth = 0.03f;
        Camera cam; float written = -1f, factor = 1f;
        static CameraBreath live;

        /// <summary>This frame's push-in e as a share of the street's distance (0 when no breathing camera is live, in the
        /// viewfinder, or at rest). Read by ParallaxLayer before this camera writes its size: same inputs, same value.</summary>
        public static float Dolly
        {
            get
            {
                if (live == null || !live.isActiveAndEnabled || ViewfinderMode.Active) return 0f;
                float k = Mathf.Clamp01(Mathf.Max(PlaceLedger.Breath, StreetExpression.RestBreath));
                return Depth * k * k * (3f - 2f * k);
            }
        }

        /// <summary>How much more (or less) than the street a plane of parallax factor f grows when the camera breathes in.</summary>
        public static float PlaneShare(float f)
        {
            float e = Dolly;
            return e <= 0f ? 1f : (1f - e) / (1f - e * (1f - f));
        }

        void Awake() { cam = GetComponent<Camera>(); }
        void OnEnable() { live = this; }
        void OnDisable() { if (live == this) live = null; }

        void LateUpdate()
        {
            if (cam == null || !cam.orthographic) return;
            if (ViewfinderMode.Active) { written = -1f; factor = 1f; return; }
            float size = cam.orthographicSize;
            if (written > 0f && Mathf.Abs(size - written) < 1e-5f) size /= factor;   // nobody re-framed: undo our last breath
            factor = 1f - Dolly;
            cam.orthographicSize = size * factor;
            written = cam.orthographicSize;
        }
    }
}
