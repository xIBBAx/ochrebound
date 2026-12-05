using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.World
{
    /// <summary>A flame's light: intensity and reach wander on two slow noises, never a strobe.</summary>
    public sealed class LightFlicker : MonoBehaviour
    {
        public Light2D Light;
        public float Base = 0.6f, Depth = 0.12f, Speed = 1.3f;
        /// <summary>The night's share (NightOfTheBasin, for the street's lanterns): exactly 1 by day.</summary>
        [System.NonSerialized] public float NightGain = 1f, NightReach = 1f;
        float r0;

        void Start() { if (Light == null) Light = GetComponent<Light2D>(); if (Light != null) r0 = Light.pointLightOuterRadius; }

        void Update()
        {
            if (Light == null) return;
            float t = LiveClock.Time * Speed;
            float n = Mathf.PerlinNoise(t, 0.37f) * 0.7f + Mathf.PerlinNoise(t * 3.1f, 4.2f) * 0.3f;
            Light.intensity = Base * NightGain * (1f - Depth + 2f * Depth * n);
            Light.pointLightOuterRadius = r0 * NightReach * (0.97f + 0.06f * n);
        }
    }
}
