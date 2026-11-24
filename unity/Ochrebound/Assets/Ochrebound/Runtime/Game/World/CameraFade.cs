using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A painted plane that belongs to one stretch of the street only (Panel 1's mid-town block, L3: Panels 2 and 3 have
    /// no plane at that depth, so past them it would drift over their roofs on its own parallax). It is fully there while
    /// the camera is short of <see cref="From"/>, gone past <see cref="To"/>, and fades smoothly between them, where the
    /// nearer houses already hide most of it. Drawn through WorldLit, whose _Color reaches the shader (Unity 6 sprite
    /// colour does not reach SRP shaders, so the alpha goes in a property block).
    /// </summary>
    [ExecuteAlways, DefaultExecutionOrder(110)]       // after Cinemachine and the parallax layers have moved this frame
    public sealed class CameraFade : MonoBehaviour, ILiveStep
    {
        public float From = 18f, To = 24f;      // camera x (m)
        SpriteRenderer sr;
        MaterialPropertyBlock mpb;
        float last = -1f;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void OnEnable() { sr = GetComponent<SpriteRenderer>(); mpb ??= new MaterialPropertyBlock(); last = -1f; Apply(); }

        void LateUpdate() => Apply();

        public void LiveStep(float t, float dt) => Apply();

        public void LiveReset() { last = -1f; Apply(); }

        void Apply()
        {
            var cam = Camera.main;
            if (cam == null || sr == null) return;
            float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(From, To, cam.transform.position.x));
            if (Mathf.Abs(a - last) < 0.002f) return;
            last = a;
            sr.GetPropertyBlock(mpb);
            mpb.SetColor(ColorId, new Color(1f, 1f, 1f, a));
            sr.SetPropertyBlock(mpb);
            sr.enabled = a > 0.003f;
        }
    }
}
