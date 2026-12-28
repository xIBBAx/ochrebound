using Ochrebound.Core.Ui;
using Ochrebound.Game.Audio;
using Ochrebound.Game.Performance;
using UnityEngine;

namespace Ochrebound.Game.Menu
{
    /// One window onto the existing street. No second camera, render texture or player scene.
    internal static class TitleWindow
    {
        static TitleExposure exposure;
        static TitleClock clock;
        static readonly int FocusId = Shader.PropertyToID("_OchreTitleFocus");
        static readonly int BreezeId = Shader.PropertyToID("_OchrePressWind");
        static float focus, breeze;
        public static float Paper => Active ? exposure.Paper : 1f;
        public static float PageAge => Active ? exposure.Leaf : -1f;
        public static float RoomAge => Active ? exposure.Window : -1f;
        public static bool Active { get; private set; }
        // The loader is opaque until InputGuard signals the fourth frame. Draw the unshifted
        // street under that paper first, so the outbound edge (including both grass passes)
        // has already been rendered with the actual camera, lighting, MSAA and vertex format.
        static bool Priming => Time.frameCount <= 2;
        public static float Offset => Priming ? 0f : exposure.Offset;
        public static float Rise => Priming ? 0f : exposure.Rise;
        public static float IdleSeconds { get; private set; }
        public static float Mist => exposure.Mist;
        /// <summary>How far the menu's paper lies over the left of the picture, 0..1 (it lifts off when a page opens).</summary>
        public static float Margin => Active ? exposure.Veil : 0f;
        public static TitleState State => exposure.State;
        public static bool Entering => exposure.State == TitleState.TransitionOut || exposure.State == TitleState.Wander;
        public static bool ScoreStarted { get; private set; }
        public static bool Drifting { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Close()
        {
            if (breeze != 0f) { breeze = 0f; Shader.SetGlobalFloat(BreezeId, 0f); }
            if (focus != 0f) Shader.SetGlobalFloat(FocusId, 0f);
            Active = Drifting = ScoreStarted = false;
            IdleSeconds = focus = 0f;
            exposure = default;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern float OchreWindowRead(int field);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void OchreWindowState(int state);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void OchreWindowPose(float offset, float rise, float beat);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void OchreWindowFrame(float seconds, float offset, float rise);
#endif
        public static void Open()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (OchreWindowRead(0) < 0f) return;
            exposure = TitleExposure.Opened(World.PresshouseUIChoreographer.Home);
            clock = default;
            Active = true;
            Tick();
#endif
        }

        public static void Tick()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var before = exposure.State;
            int tier = (int)PerformanceGovernor.ActiveTier;
            bool calm = SettingsService.Current.ReducedMotion || OchreWindowRead(5) > 0f;
            Drifting = !calm && tier > 0;
            IdleSeconds = OchreWindowRead(1);
            var intent = (TitleIntent)OchreWindowRead(0);
            bool moving = Entering || intent == TitleIntent.Wander;
            float dt = Mathf.Min(Time.unscaledDeltaTime, TitleClock.MaxStep);
            // Read the browser timestamp only for the fraction of the first frame after input.
            float phase = moving ? clock.Advance(dt, Entering ? 0f : OchreWindowRead(2)) : 0f;
            World.PresshouseUIChoreographer.Tick(calm, tier);
            exposure.Sample(intent, dt, IdleSeconds, phase, OchreWindowRead(3), OchreWindowRead(4), tier, calm, World.PresshouseUIChoreographer.Home);
            if (!moving && StreetMusic.Instance != null) StreetMusic.Instance.PrimeTitle();
            // Start the street under the fading page theme while PageHold still owns input.
            if (Entering && !ScoreStarted && StreetMusic.Instance != null)
            {
                StreetMusic.Instance.StartScore(false);
                ScoreStarted = true;
            }
            float next = tier < 2 ? 0f : exposure.Veil * World.PresshouseUIChoreographer.Home;      // (the soft far planes are the street's own frame's alone)
            if (focus != next) { focus = next; Shader.SetGlobalFloat(FocusId, next); }
            float gust = SettingsService.Current.WindMood == 0 ? 0f : Mathf.Max(0f, exposure.Breeze);
            if (breeze != gust) { breeze = gust; Shader.SetGlobalFloat(BreezeId, gust); }
            if (!moving && !Priming) OchreWindowPose(Offset, Rise, exposure.AttractTime);
            if (before != exposure.State) OchreWindowState((int)exposure.State);
            if (moving) OchreWindowFrame(phase, Offset, Rise);
#endif
        }
    }
}
