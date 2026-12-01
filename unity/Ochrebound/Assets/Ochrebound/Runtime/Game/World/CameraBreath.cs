using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The frame's breath when a larger place names itself (PlaceLedger): a 2.5 % push-in, eased in and out, applied after
    /// Cinemachine has framed the shot. The street's camera already shows the painted plates' full height, so the breath
    /// leans in, never out (no unpainted edge can appear). Off under Reduced Motion (PlaceLedger.Breath stays 0).
    /// Composes with the rig: when nothing re-frames the camera between two frames, the previous breath is taken back first.
    /// </summary>
    [DefaultExecutionOrder(10001)]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraBreath : MonoBehaviour
    {
        public const float Depth = 0.025f;
        Camera cam; float written = -1f, factor = 1f;

        void Awake() { cam = GetComponent<Camera>(); }

        void LateUpdate()
        {
            if (cam == null || !cam.orthographic) return;
            if (ViewfinderMode.Active) { written = -1f; factor = 1f; return; }
            float size = cam.orthographicSize;
            if (written > 0f && Mathf.Abs(size - written) < 1e-5f) size /= factor;   // nobody re-framed: undo our last breath
            float k = Mathf.Max(PlaceLedger.Breath, StreetExpression.RestBreath); k = k * k * (3f - 2f * k);
            factor = 1f - Depth * k;
            cam.orthographicSize = size * factor;
            written = cam.orthographicSize;
        }
    }
}
