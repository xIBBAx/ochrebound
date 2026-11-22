using Ochrebound.Core.Cinema;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.Cinema
{
    /// <summary>
    /// "The Unchecked Page" posed in the Sunlit Margin (Core: UncheckedPage). A dedicated Cinemachine shot holds high on
    /// the cliffs and the Copyhouse's dark window, a smooth page slips out at 2.4 s and is carried downwind across the
    /// frame, and the shot comes down to the street, arriving with zero velocity on the gameplay camera's own pose, so
    /// the handback is a cut between two identical frames. Light and sound come up with the morning.
    /// </summary>
    public sealed class UncheckedPageOpening : MonoBehaviour, ICinematicScene
    {
        public CinemachineCamera Shot, Gameplay;
        public CinemachineBrain Brain;
        public Light2D Sun;
        public Transform Window;                       // the Copyhouse's open shutter (a child of the far layer)
        public SpriteRenderer Page, Wash;
        public TextMeshPro Title;
        public float PageWidth = 0.40f;   // one distinct sheet the eye follows down (OB-13)
        public SpriteRenderer Lanterns, Mist;           // depth: a defocused lantern line crossing the lens; morning mist

        public double Length => UncheckedPage.Length;
        public Caption[] SoundCaptions => UncheckedPage.SoundCaptions;
        public Vector2 ReleaseOnScreen { get; private set; }   // where the page left the window, relative to the view centre
        float sunBase = 1f, pageScale = 1f;
        Vector3 releaseScreen; bool released;
        CinemachineBlendDefinition savedBlend;

        public void Begin(MotionProfile profile)
        {
            if (Sun != null) sunBase = Sun.intensity;
            if (Gameplay != null) Gameplay.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;
            if (Shot != null) { Shot.Priority = 40; Shot.gameObject.SetActive(true); }
            if (Page != null) { pageScale = PageWidth / Mathf.Max(0.001f, Page.sprite != null ? Page.sprite.bounds.size.x : 1f); Page.enabled = false; }
        }

        (Vector2 pos, float ortho) GameplayPose()
        {
            if (Gameplay == null) return (Vector2.zero, 2.8f);
            var st = Gameplay.State;
            var p = st.GetFinalPosition();
            return (new Vector2(p.x, p.y), Gameplay.Lens.OrthographicSize);
        }

        public void Pose(double t, MotionProfile profile)
        {
            var (end, ortho) = GameplayPose();
            var pose = UncheckedPage.Camera(t, profile, end.x, end.y, ortho);
            if (Shot != null)
            {
                Shot.transform.position = new Vector3((float)pose.X, (float)pose.Y, Shot.transform.position.z);
                var lens = Shot.Lens; lens.OrthographicSize = (float)pose.Ortho; Shot.Lens = lens;
            }
            if (Sun != null) Sun.intensity = sunBase * (float)UncheckedPage.Light(t);
            Ochrebound.Game.Audio.AudioBus.CinematicFade = (float)UncheckedPage.Ambience(t);
            if (Wash != null) { var c = Wash.color; c.a = (float)UncheckedPage.Wash(t, profile); Wash.color = c; }
            if (Title != null) Title.alpha = (float)UncheckedPage.Title(t);

            // depth (Full motion only for the lanterns): the near lantern line rides a strong foreground parallax and crosses
            // the frame around 6.3 s; the mist sits low in the high frame and burns off as the view comes down
            if (Lanterns != null)
            {
                const float factor = -1.5f;
                double yc = UncheckedPage.Camera(6.3, profile, 0, 0, 1).Y;          // the camera's rise at the crossing
                var g = GameplayPose();
                float camRise = (float)(pose.Y - g.pos.y), crossRise = (float)yc;
                float screenY = (factor - 1f) * (camRise - crossRise) + 0.7f;
                bool on = profile == MotionProfile.Full && Mathf.Abs(screenY) < (float)pose.Ortho + 2.5f && t > UncheckedPage.TravelStart && t < UncheckedPage.Arrive;
                Lanterns.enabled = on;
                if (on) Lanterns.transform.position = new Vector3((float)pose.X + 0.9f, (float)pose.Y + screenY, 0f);
            }
            if (Mist != null)
            {
                float a = 0.85f * (1f - Mathf.Clamp01((float)((t - UncheckedPage.TravelStart) / 2.6)));
                var mc = Mist.color; mc.a = a * (1f - (float)UncheckedPage.Wash(t, profile)); Mist.color = mc;
                float drift = profile == MotionProfile.Full ? -0.08f * (float)t : 0f;
                Mist.transform.position = new Vector3((float)pose.X + drift, (float)pose.Y - 0.9f, 0f);
            }

            // the page: leaves the window's place on screen, carried downwind (screen-relative, so it crosses the frame
            // as the camera comes down beside it)
            var (dx, dy, tumble, visible) = UncheckedPage.Page(t);
            Vector3 cam = Shot != null ? Shot.transform.position : Vector3.zero;
            if (!released && t >= UncheckedPage.PageRelease && Window != null)
            {
                releaseScreen = Window.position - cam;
                ReleaseOnScreen = new Vector2(releaseScreen.x, releaseScreen.y);
                released = true;
            }
            if (Page != null)
            {
                bool show = released && visible;
                Page.enabled = show;
                if (show)
                {
                    Page.transform.position = new Vector3(cam.x + releaseScreen.x + (float)dx, cam.y + releaseScreen.y + (float)dy, 0f);
                    Page.transform.localScale = new Vector3(pageScale * Mathf.Max(0.12f, Mathf.Abs((float)tumble)) * Mathf.Sign((float)tumble + 1e-4f), pageScale, 1f);
                }
            }
        }

        public void HandBack()
        {
            if (Brain != null) { savedBlend = Brain.DefaultBlend; Brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f); }
            if (Shot != null) Shot.Priority = 0;
            if (Gameplay != null) Gameplay.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.RoundRobin;
            if (Sun != null) Sun.intensity = sunBase;
            Ochrebound.Game.Audio.AudioBus.CinematicFade = 1f;
            if (Page != null) Page.enabled = false;
            if (Lanterns != null) Lanterns.enabled = false;
            if (Mist != null) { var mc = Mist.color; mc.a = 0f; Mist.color = mc; }
            if (Wash != null) { var c = Wash.color; c.a = 0f; Wash.color = c; }
            if (Title != null) Title.alpha = 0f;
            restoreBlendFrame = Time.frameCount + 3;
        }

        int restoreBlendFrame = -1;
        void LateUpdate()
        {
            if (restoreBlendFrame > 0 && Time.frameCount >= restoreBlendFrame && Brain != null)
            {
                Brain.DefaultBlend = savedBlend; restoreBlendFrame = -1;
                if (Shot != null) Shot.gameObject.SetActive(false);
            }
        }
    }
}
