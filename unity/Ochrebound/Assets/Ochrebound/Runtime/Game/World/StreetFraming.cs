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
    /// When ViewfinderMode is open, zooms gently inward (never past baseOrtho) and clamps both X and Y strictly inside
    /// the painted world bounds so zero empty void can ever appear.
    /// </summary>
    [ExecuteAlways]
    public sealed class StreetFraming : CinemachineExtension
    {
        public float Left, Right, Y;     // the street's ends and the painting's middle (world m)

        /// <summary>Optional Painter's Frame / Viewfinder framing override (zoom <= 1.0, pan clamped strictly inside bounds).</summary>
        public static bool ViewfinderActive;
        public static float ViewfinderZoom = 1f;       // 0.76 .. 1.0 (never > 1.0)
        public static Vector2 ViewfinderFocus;          // desired world camera centre while in Viewfinder
        public static float LastBaseOrtho { get; private set; } = 3.8069f;
        public static StreetFraming Instance { get; private set; }
        /// <summary>How far the title page is holding the camera to one side of where the street put it (m).</summary>
        public static float TitleAside { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ViewfinderActive = false; ViewfinderZoom = 1f; ViewfinderFocus = Vector2.zero; LastBaseOrtho = 3.8069f; TitleAside = 0f; Instance = null; }

        protected override void OnEnable() { base.OnEnable(); Instance = this; }
        protected override void OnDestroy() { if (Instance == this) Instance = null; base.OnDestroy(); }

        /// <summary>Clamp a desired viewfinder focus point strictly inside the painted bounds (street or High Parapet).</summary>
        public static void ClampViewfinder(ref Vector2 focus, float baseOrtho, float zoom, float aspect)
        {
            var inst = Instance;
            float z = Mathf.Clamp(zoom, 0.74f, 1f);
            float ortho = baseOrtho * z;
            float safeAspect = Mathf.Max(0.1f, aspect);
            float half = ortho * safeAspect;
            float maxYShift = Mathf.Max(0f, baseOrtho - ortho);
            float baseY = inst != null ? inst.Y : focus.y;
            var vista = VistaOverlookZone.Instance;
            if (vista != null && vista.OnParapet)
            {
                float maxXShift = 0.62f + Mathf.Max(0f, baseOrtho - ortho) * safeAspect;
                focus.x = Mathf.Clamp(focus.x, vista.RefCameraX - maxXShift, vista.RefCameraX + maxXShift);
            }
            else if (inst != null)
            {
                focus.x = inst.Right - inst.Left <= 2f * half
                    ? (inst.Left + inst.Right) * 0.5f
                    : Mathf.Clamp(focus.x, inst.Left + half, inst.Right - half);
            }
            focus.y = Mathf.Clamp(focus.y, baseY - maxYShift, baseY + maxYShift);
        }

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Body) return;
            float baseOrtho = state.Lens.OrthographicSize;
            LastBaseOrtho = baseOrtho;
            float aspect = Mathf.Max(0.1f, state.Lens.Aspect);
            var p = state.RawPosition;
            if (ViewfinderActive && Application.isPlaying)
            {
                float z = Mathf.Clamp(ViewfinderZoom, 0.74f, 1f);
                var lens = state.Lens; lens.OrthographicSize = baseOrtho * z; state.Lens = lens;
                ClampViewfinder(ref ViewfinderFocus, baseOrtho, z, aspect);
                p.x = ViewfinderFocus.x;
                p.y = ViewfinderFocus.y;
            }
            else
            {
                float half = baseOrtho * aspect;
                p.x = Right - Left <= 2f * half ? (Left + Right) * 0.5f : Mathf.Clamp(p.x, Left + half, Right - half);
                p.y = Y;
            }
            // Apply after gameplay clamping. The print shop occupies the covered left fifth.
            // Cinemachine writes the clean state each frame, so a stationary camera cannot accumulate drift.
            TitleAside = 0f;
            if (Application.isPlaying && Menu.TitleWindow.Active)
            {
                TitleAside = 2f * baseOrtho * aspect * Menu.TitleWindow.Offset;
                p.x += TitleAside;
                p.y += baseOrtho * Menu.TitleWindow.Rise;
            }
            state.RawPosition = p;
        }
    }
}
