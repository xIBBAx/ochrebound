using Ochrebound.Game;
using Unity.Cinemachine;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// The gameplay camera, built the same way in every playable scene (Rayman Legends / Ori standard):
    ///  * CM_Gameplay_Wide (priority 10): a fixed orthographic size for the whole level. Nothing in ordinary
    ///    play changes it: walking, running, jumping, falling and landing all keep the same lens.
    ///  * CinemachinePositionComposer: horizontal look-ahead that ignores vertical motion, a small dead zone
    ///    so stick taps cannot nudge the frame, responsive horizontal and calmer vertical damping.
    ///  * It follows CameraFocus, whose height snaps to the platform she stands on, so a jump on flat ground
    ///    cannot move the camera at all; it rises or drops only when she lands higher or falls below.
    ///  * CinemachineConfiner2D keeps the view inside the painted level.
    /// Authored shots (Pillar framing, the opening) are separate CinemachineCameras at priority 20+, live only
    /// while a CameraZone or the CinematicDirector says so; the brain blends to them and back.
    /// </summary>
    public static class CameraRigBuilder
    {
        public const float BaseOrtho = 4.2f;   // the wide platformer shot: ~129 px per metre at 1080p, the world above her

        public static CinemachineCamera Build(Camera cam, PlatformerController body, Rect bounds, out CameraFocus focus)
        {
            cam.orthographic = true;
            cam.orthographicSize = BaseOrtho;
            var brain = cam.gameObject.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;           // the body interpolates in LateUpdate
            brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1.4f);

            focus = new GameObject("Camera focus").AddComponent<CameraFocus>();
            focus.Body = body;
            focus.transform.position = new Vector3(body.transform.position.x, body.transform.position.y + focus.FocusHeight, 0f);

            var vcam = Shot("CM_Gameplay_Wide", 10, BaseOrtho, focus.transform);
            var comp = vcam.gameObject.AddComponent<CinemachinePositionComposer>();
            comp.CameraDistance = 10f;
            comp.Damping = new Vector3(0.30f, 0.65f, 0f);
            comp.Lookahead = new LookaheadSettings { Enabled = true, Time = 0.30f, Smoothing = 10f, IgnoreY = true };
            var compSet = ScreenComposerSettings.Default;
            // the focus (her chest) sits a little BELOW centre: more sky than ground, room for the full jump.
            // Cinemachine 3 measures this with +y down the screen (measured: -0.08 put her head out of frame)
            compSet.ScreenPosition = new Vector2(0f, 0.26f);   // low in the wide frame: the street at the bottom, the town and sky above
            compSet.DeadZone = new ScreenComposerSettings.DeadZoneSettings { Enabled = true, Size = new Vector2(0.05f, 0.08f) };
            compSet.HardLimits = new ScreenComposerSettings.HardLimitSettings { Enabled = true, Size = new Vector2(0.7f, 0.8f) };
            comp.Composition = compSet;

            var boundsGo = new GameObject("Camera bounds") { layer = 2 };   // Ignore Raycast: the body never collides with it
            var poly = boundsGo.AddComponent<PolygonCollider2D>();
            poly.isTrigger = true;
            poly.points = new[]
            {
                new Vector2(bounds.xMin, bounds.yMin), new Vector2(bounds.xMax, bounds.yMin),
                new Vector2(bounds.xMax, bounds.yMax), new Vector2(bounds.xMin, bounds.yMax),
            };
            var confiner = vcam.gameObject.AddComponent<CinemachineConfiner2D>();
            confiner.BoundingShape2D = poly;
            confiner.Damping = 0.25f;
            return vcam;
        }

        /// <summary>An authored framing shot, inactive until a CameraZone enables it.</summary>
        public static CameraZone AuthoredZone(string name, PlatformerController body, Vector2 framePoint, float ortho, Rect area)
        {
            var target = new GameObject(name + " target").transform;
            target.position = new Vector3(framePoint.x, framePoint.y, 0f);
            var vcam = Shot(name, 20, ortho, target);
            var comp = vcam.gameObject.AddComponent<CinemachinePositionComposer>();
            comp.CameraDistance = 10f;
            comp.Damping = new Vector3(0.5f, 0.5f, 0f);
            comp.Composition = ScreenComposerSettings.Default;
            var zone = new GameObject(name + " zone").AddComponent<CameraZone>();
            zone.Body = body;
            zone.Shot = vcam.gameObject;
            zone.Area = area;
            zone.Target = target; zone.FramePoint = framePoint;
            return zone;
        }

        static CinemachineCamera Shot(string name, int priority, float ortho, Transform follow)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(follow.position.x, follow.position.y, -10f);
            var vcam = go.AddComponent<CinemachineCamera>();
            vcam.Priority = new PrioritySettings { Enabled = true, Value = priority };
            var lens = LensSettings.Default;
            lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            lens.OrthographicSize = ortho;
            lens.NearClipPlane = 0.1f;
            lens.FarClipPlane = 60f;
            vcam.Lens = lens;
            vcam.Follow = follow;
            return vcam;
        }
    }
}
