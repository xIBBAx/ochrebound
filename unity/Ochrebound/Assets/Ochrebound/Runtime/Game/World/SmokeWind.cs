using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>A chimney's smoke bending with the street's air: the particle system's sideways force follows the wind
    /// above its base wind where the chimney stands, so a gust passing down the street leans each plume in turn.</summary>
    [ExecuteAlways, RequireComponent(typeof(ParticleSystem))]
    public sealed class SmokeWind : MonoBehaviour, ILiveStep
    {
        public float Gain = 0.18f;
        ParticleSystem ps;
        void OnEnable() { ps = GetComponent<ParticleSystem>(); var f = ps.forceOverLifetime; f.enabled = true; f.space = ParticleSystemSimulationSpace.World; }
        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }
        public void LiveReset() { }
        public void LiveStep(float t, float dt)
        {
            if (ps == null) OnEnable();
            var air = GlobalWindField.AirAt((Vector2)transform.position + new Vector2(0f, 0.8f)) - GlobalWindField.BaseAir * 0.6f;
            var f = ps.forceOverLifetime; f.x = new ParticleSystem.MinMaxCurve(air.x * Gain); f.y = new ParticleSystem.MinMaxCurve(Mathf.Max(0f, air.y) * Gain * 0.5f);
        }
    }
}
