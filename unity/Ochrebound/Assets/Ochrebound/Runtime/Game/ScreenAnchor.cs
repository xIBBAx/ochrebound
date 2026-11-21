using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Keeps camera-held type (the Inkmarks corner, place cards) at a fixed place and size on screen whatever the
    /// lens does: camera zones change the orthographic size and players change the window's aspect, so a fixed local
    /// offset would drift off the edge or shrink. Lives on a direct child of the camera; positions in camera space,
    /// so it never lags the camera by a frame.
    /// </summary>
    public sealed class ScreenAnchor : MonoBehaviour
    {
        public Vector2 Viewport = new Vector2(0.04f, 0.94f);   // 0..1, from the bottom-left of the view
        public float BaseOrtho = 2.8f;                          // the lens the layout was drawn for
        public float Depth = 10f;
        Camera cam;
        float lastOrtho = -1f, lastAspect = -1f;

        void LateUpdate()
        {
            if (cam == null) cam = GetComponentInParent<Camera>();
            if (cam == null || !cam.orthographic) return;
            // only when the lens or the window changed: touching the transform every frame would make every text under
            // it refresh every frame for nothing
            if (Mathf.Approximately(cam.orthographicSize, lastOrtho) && Mathf.Approximately(cam.aspect, lastAspect)) return;
            lastOrtho = cam.orthographicSize; lastAspect = cam.aspect;
            Place(cam.orthographicSize, cam.aspect);
        }

        /// <summary>Camera-space position and scale for a lens (also used by the builders and the type audit).</summary>
        public void Place(float ortho, float aspect)
        {
            float s = ortho / BaseOrtho;
            transform.localPosition = new Vector3((Viewport.x - 0.5f) * 2f * ortho * aspect, (Viewport.y - 0.5f) * 2f * ortho, Depth);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
