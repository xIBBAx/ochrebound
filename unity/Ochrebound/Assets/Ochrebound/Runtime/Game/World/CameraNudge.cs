using Ochrebound.Game;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The camera micro-shake of a distant footfall (Painterly revamp): a few millimetres of decaying offset added
    /// after Cinemachine has placed the camera, felt more than seen, and nothing at all when Reduced motion is on.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class CameraNudge : MonoBehaviour
    {
        static float amp, dur, t0 = -10f;

        public static void Kick(float amplitude, float duration)
        {
            if (SettingsService.Current != null && SettingsService.Current.ReducedMotion) return;
            amp = Mathf.Max(amp * Decay(Time.time), amplitude); dur = duration; t0 = Time.time;
        }

        static float Decay(float now) => dur <= 0f ? 0f : Mathf.Clamp01(1f - (now - t0) / dur);

        void LateUpdate()
        {
            float k = Decay(Time.time);
            if (k <= 0f) return;
            float a = amp * k * k;
            float tm = Time.time * 31f;
            transform.position += new Vector3(Mathf.Sin(tm) * a * 0.4f, Mathf.Sin(tm * 1.3f + 1.1f) * a, 0f);
        }
    }
}
