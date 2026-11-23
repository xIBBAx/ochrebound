using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The blow on the anvil (Panel 2, the smith): when the hammer channel of a CutoutMotion reaches its strike, a burst of
    /// sparks leaves the hot iron and the forge light jumps, then settles. Reads the same clock as the hammer, so the
    /// sparks never fire out of step with the fall.
    /// </summary>
    public sealed class StrikeSparks : MonoBehaviour
    {
        public CutoutMotion Motion;
        public int Channel;
        public ParticleSystem Sparks;
        public Light2D Flash;
        public int Count = 12;
        float lastU = -1f, flash, flashBase;

        void Start() { if (Flash != null) flashBase = Flash.intensity; }

        void Update()
        {
            if (Motion == null || Motion.Channels == null || Channel >= Motion.Channels.Length) return;
            var c = Motion.Channels[Channel];
            float u = Mathf.Repeat(LiveClock.Time / Mathf.Max(0.1f, c.Period) + c.Phase, 1f), at = CutoutMotion.StrikeAt;
            bool hit = lastU >= 0f && (u >= lastU ? lastU < at && u >= at : lastU < at || u >= at);
            if (hit) { if (Sparks != null) Sparks.Emit(Count); flash = 1f; }
            lastU = u;
            if (Flash != null)
            {
                flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime / 0.18f);
                Flash.intensity = Mathf.Max(Flash.intensity, flashBase * (1f + 0.9f * flash));
            }
        }
    }
}
