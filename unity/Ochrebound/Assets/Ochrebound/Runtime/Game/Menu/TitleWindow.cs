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
        static readonly int FocusId = Shader.PropertyToID("_OchreTitleFocus");
        static float focus;
        public static bool Active { get; private set; }
        public static float Offset => exposure.Offset;
        public static float Rise => exposure.Rise;
        public static float IdleSeconds { get; private set; }
        public static float Mist => exposure.Mist;
        public static TitleState State => exposure.State;
        public static bool Entering => exposure.State == TitleState.TransitionOut || exposure.State == TitleState.Wander;
        public static bool ScoreStarted { get; private set; }
        public static bool Drifting { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Close()
        {
            if (focus != 0f) Shader.SetGlobalFloat(FocusId, 0f);
            Active = Drifting = ScoreStarted = false;
            IdleSeconds = focus = 0f;
            exposure = default;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern float OchreWindowRead(int field);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void OchreWindowState(int state);
#endif
        public static void Open()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (OchreWindowRead(0) < 0f) return;
            exposure = default;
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
            exposure.Sample((TitleIntent)OchreWindowRead(0), Time.unscaledDeltaTime,
                IdleSeconds, OchreWindowRead(2), OchreWindowRead(3), OchreWindowRead(4), tier, calm);
            // Start the street under the fading page theme while PageHold still owns input.
            if (Entering && !ScoreStarted && StreetMusic.Instance != null)
            {
                StreetMusic.Instance.Restart(false);
                ScoreStarted = true;
            }
            float next = tier < 2 ? 0f : exposure.Veil;
            if (focus != next) { focus = next; Shader.SetGlobalFloat(FocusId, next); }
            if (before != exposure.State) OchreWindowState((int)exposure.State);
#endif
        }
    }
}
