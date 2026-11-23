using Unity.Cinemachine;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The living Old Quarter's framing: the painting is exactly one screen tall and runs on to the right for three
    /// panels, so the view only slides sideways. The follow camera's composer (look-ahead, dead zone, damping) decides
    /// where it wants to be; this keeps that inside the street, using the real aspect of the window (a wide monitor sees
    /// more street, never past its ends), and pins the height to the painting's own middle. A CinemachineConfiner2D
    /// cannot do this here: a box exactly as tall as the view leaves it no room and collapses to the box's centre.
    /// </summary>
    [ExecuteAlways]
    public sealed class StreetFraming : CinemachineExtension
    {
        public float Left, Right, Y;     // the street's ends and the painting's middle (world m)

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Body) return;
            float half = state.Lens.OrthographicSize * Mathf.Max(0.1f, state.Lens.Aspect);
            var p = state.RawPosition;
            p.x = Right - Left <= 2f * half ? (Left + Right) * 0.5f : Mathf.Clamp(p.x, Left + half, Right - half);
            p.y = Y;
            state.RawPosition = p;
        }
    }
}
