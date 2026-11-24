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
    // After Cinemachine has placed the camera this frame (CinemachineBrain updates in LateUpdate at order 0): with no
    // order the layers could read last frame's camera and trail it by Factor x its step, a jitter that grows with the
    // walk's speed and the frame time (owner, 24 Nov: "when walking ahead the background is getting torn").
    [DefaultExecutionOrder(100)]
    public sealed class ParallaxLayer : MonoBehaviour
    {
        public float Factor;
        public float VerticalFactor = -1f;   // -1: same as Factor
        public float Scale = 1f;
        public Vector2 Offset;
        Transform cam;

        void Start() { cam = Camera.main != null ? Camera.main.transform : null; transform.localScale = new Vector3(Scale, Scale, 1f); }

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
