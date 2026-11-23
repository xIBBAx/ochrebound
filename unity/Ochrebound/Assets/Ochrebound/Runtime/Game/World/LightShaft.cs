using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>A shaft of sun through the town's gaps: it breathes slowly (thin cloud passing high up) and leans a
    /// little with the hour, never flickers. Each shaft has its own phase, so the street never pulses in unison.</summary>
    [ExecuteAlways]
    public sealed class LightShaft : MonoBehaviour, ILiveStep
    {
        public float Alpha = 0.16f, Breath = 0.35f, Period = 11f, Phase;
        public Color Warm = new Color(1f, 0.88f, 0.66f);
        SpriteRenderer sr; float baseAngle; MaterialPropertyBlock mpb;   // sprite colour does not reach SRP shaders in Unity 6: the tint goes by block

        bool have;
        void Start() { sr = GetComponent<SpriteRenderer>(); if (!have) { baseAngle = transform.localEulerAngles.z; have = true; } }

        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }
        public void LiveReset() { }
        public void LiveStep(float t, float dt)
        {
            if (sr == null) Start();
            if (sr == null) return;
            float u = Mathf.Sin((t / Period + Phase) * Mathf.PI * 2f) * 0.5f + 0.5f;
            float v = Mathf.Sin((t / (Period * 2.7f) + Phase * 1.7f) * Mathf.PI * 2f) * 0.5f + 0.5f;
            mpb ??= new MaterialPropertyBlock(); sr.GetPropertyBlock(mpb);
            mpb.SetColor("_Color", new Color(Warm.r, Warm.g, Warm.b, Alpha * (1f - Breath + Breath * (0.6f * u + 0.4f * v)))); sr.SetPropertyBlock(mpb);
            transform.localRotation = Quaternion.Euler(0, 0, baseAngle + (v - 0.5f) * 1.2f);
        }
    }
}
