using Ochrebound.Core.Camera;
using Ochrebound.Core.Movement;
using Unity.Cinemachine;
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
        /// <summary>A scripted x for the frame (the High Parapet's glide across the basin, the stair's way back down); null:
        /// follow the body. The height is still the body's platform.</summary>
        public static float? XOverride;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { XOverride = null; }

        bool hadOverride;
        float smoothX;
        bool gliding;
        /// <summary>A stitch: the frame glides to the body's new place (about 0.1 s e-folding) instead of jumping with it,
        /// so Cinemachine's look-ahead sees a quick move, never a one-frame spike.</summary>
        public void Glide() { gliding = true; }
        bool hasSmoothX;

        void Start()
        {
            if (Body == null) return;
            Model.Reset(Body.Position.y);
            hasSmoothX = false;
            Place(true);
        }

        void LateUpdate() { if (Body != null) Place(false); }

        void Place(bool instant)
        {
            var p = Body.RenderPosition;
            float anchor = Model.Step(p.y, Body.Model.Phase == MovePhase.Grounded);
            float targetX = XOverride ?? p.x;
            if (!hasSmoothX || instant)
            {
                smoothX = targetX;
                hasSmoothX = true;
                hadOverride = XOverride.HasValue;
            }
            else if (XOverride.HasValue)
            {
                // Ease smoothly into a newly applied XOverride (e.g. climbing to the High Parapet) so Cinemachine's
                // Lookahead predictor never receives a single-frame teleport velocity spike and slingshots past RefCameraX.
                float dt = Mathf.Min(Time.deltaTime, 0.05f);
                if (!hadOverride || Mathf.Abs(targetX - smoothX) > 0.002f)
                    smoothX = Mathf.Lerp(smoothX, targetX, 1f - Mathf.Exp(-dt * 9f));
                else
                    smoothX = targetX;
                hadOverride = true;
            }
            else if (gliding)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.05f);
                smoothX = Mathf.Lerp(smoothX, targetX, 1f - Mathf.Exp(-dt * 10f));
                if (Mathf.Abs(targetX - smoothX) <= 0.01f) { smoothX = targetX; gliding = false; }
                hadOverride = false;
            }
            else
            {
                if (hadOverride && Mathf.Abs(targetX - smoothX) > 0.002f)
                {
                    float dt = Mathf.Min(Time.deltaTime, 0.05f);
                    smoothX = Mathf.Lerp(smoothX, targetX, 1f - Mathf.Exp(-dt * 12f));
                    if (Mathf.Abs(targetX - smoothX) <= 0.002f) { smoothX = targetX; hadOverride = false; }
                }
                else
                {
                    smoothX = targetX;
                    hadOverride = false;
                }
            }
            transform.position = new Vector3(smoothX, anchor + FocusHeight, 0f);
        }

        /// <summary>After a respawn or teleport: forget the old ground, settle on the new one, and warp Cinemachine so
        /// Lookahead and damping never sweep or slingshot across the street.</summary>
        public void Snap()
        {
            if (Body == null) return;
            var prev = transform.position;
            Model.Reset(Body.Position.y);
            gliding = false;
            Place(true);
            var delta = transform.position - prev;
            if (delta.sqrMagnitude > 1e-6f)
            {
                foreach (var vcam in FindObjectsByType<CinemachineVirtualCameraBase>(FindObjectsSortMode.None))
                    if (vcam != null && vcam.isActiveAndEnabled) vcam.OnTargetObjectWarped(transform, delta);
            }
        }
    }
}
