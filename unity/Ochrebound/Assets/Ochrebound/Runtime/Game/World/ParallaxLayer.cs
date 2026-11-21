using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>A painted depth layer. Factor 0 = the play plane, 1 = fixed to the camera (sky).
    /// The same formula drives gameplay layers and cinematic tableaux (CinematicSession.ParallaxOffset).</summary>
    public sealed class ParallaxLayer : MonoBehaviour
    {
        public float Factor;
        public float VerticalFactor = -1f;   // -1: same as Factor
        Transform cam;

        void Start() { cam = Camera.main != null ? Camera.main.transform : null; }

        void LateUpdate()
        {
            if (cam == null) return;
            float fy = VerticalFactor < 0 ? Factor : VerticalFactor;
            transform.position = new Vector3(cam.position.x * Factor, cam.position.y * fy, transform.position.z);
        }
    }
}
