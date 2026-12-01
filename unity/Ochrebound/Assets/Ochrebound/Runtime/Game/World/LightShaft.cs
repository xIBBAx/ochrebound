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
        /// <summary>World y where the beam is whole (x) and where it has gone (y): a beam is sun caught by the street's
        /// dusty air, so against open sky it should not show (owner, 24 Nov 2026: bright streaks sliding over the far
        /// sky as the children walk read as "burn"). x >= y: no fade (the Sunlit Margin's beams).</summary>
        public Vector2 SkyFade;
        static readonly int ColorId = Shader.PropertyToID("_Color"), SkyFadeId = Shader.PropertyToID("_SkyFade");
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
            var sl = SceneLighting.Instance;
            Color tint = sl != null ? Color.Lerp(Warm, sl.ShaftTint, 0.65f) : Warm;
            float hourScale = sl != null ? sl.ShaftStrength : 1f;
            float hourTilt = sl != null ? sl.ShaftAngleBias : 0f;
            mpb ??= new MaterialPropertyBlock(); sr.GetPropertyBlock(mpb);
            mpb.SetColor(ColorId, new Color(tint.r, tint.g, tint.b, Alpha * hourScale * (1f - Breath + Breath * (0.6f * u + 0.4f * v))));
            mpb.SetVector(SkyFadeId, new Vector4(SkyFade.x, SkyFade.y, 0f, 0f)); sr.SetPropertyBlock(mpb);
            transform.localRotation = Quaternion.Euler(0, 0, baseAngle + hourTilt + (v - 0.5f) * 1.2f);
        }
    }
}
