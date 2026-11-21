using Ochrebound.Core.Camera;
using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// The point CM_Gameplay_Wide follows: the player's interpolated x, and a vertical anchor that snaps to the
    /// platform they stand on (CameraFocusModel). Runs after the body interpolates and the animation has
    /// placed the sprite, and before the CinemachineBrain (execution order 100), so the camera, the sprite and
    /// the parallax layers are all computed from the same frame's position: no stutter between them.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class CameraFocus : MonoBehaviour
    {
        public PlatformerController Body;
        public float FocusHeight = 1.05f;    // m above the anchor: roughly her chest, so the frame sits on her
        public readonly CameraFocusModel Model = new CameraFocusModel();

        void Start()
        {
            if (Body == null) return;
            Model.Reset(Body.Position.y);
            Place();
        }

        void LateUpdate() { if (Body != null) Place(); }

        void Place()
        {
            var p = Body.RenderPosition;
            float anchor = Model.Step(p.y, Body.Model.Phase == MovePhase.Grounded);
            transform.position = new Vector3(p.x, anchor + FocusHeight, 0f);
        }

        /// <summary>After a respawn or teleport: forget the old ground and settle on the new one.</summary>
        public void Snap() { if (Body != null) { Model.Reset(Body.Position.y); Place(); } }
    }
}
