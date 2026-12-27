using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Something crossing the sky or a far deck on its own (a sky-ship gliding the horizon, a wisp of cloud, a cart on the
    /// high aqueduct): it travels at a steady speed through its plane, bobs on the air and rolls a little, and wraps from
    /// one end of the street's whole sky to the other where no camera can see it (it fades in and out over FadeEdge).
    /// A pure function of the clock, so it starts exactly where the painting put it (t = 0) and every still is exact.
    /// </summary>
    [ExecuteAlways]
    public sealed class SkyDrift : MonoBehaviour, ILiveStep
    {
        public float Speed = 0.12f;                 // m/s, plane-local
        public float MinX = -2f, MaxX = 30f;        // the wrap span, plane-local (beyond what any camera sees)
        public float Bob = 0.04f, BobPeriod = 5.2f, Roll = 0.6f, FadeEdge = 1.5f;
        public bool FlipWithDirection;
        public int Seed = 1;
        /// <summary>The menu's camera can turn and see where a route ends. While it does, whatever has no fade of its own thins out over this many
        /// metres there instead of being gone at once (MenuCameraRig). 0 in the street's own picture, which never sees an end.</summary>
        public static float Ends;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => Ends = 0f;
        Vector3 start; Quaternion rot0; Vector3 scale0; bool have; SpriteRenderer sr; float alpha0 = 1f; bool thinned;

        void OnEnable()
        {
            sr = GetComponent<SpriteRenderer>();
            if (!have)
            {
                start = transform.localPosition; rot0 = transform.localRotation; scale0 = transform.localScale;
                if (sr != null) alpha0 = sr.color.a;
                have = true;
            }
        }
        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }
        public void LiveReset() { if (have) { transform.localPosition = start; transform.localRotation = rot0; } }

        public void LiveStep(float t, float dt)
        {
            if (!have) OnEnable();
            float span = Mathf.Max(0.5f, MaxX - MinX);
            float x = MinX + Mathf.Repeat(start.x - MinX + Speed * t, span);
            float ph = Seed * 1.37f, w = 2f * Mathf.PI / Mathf.Max(0.5f, BobPeriod);
            float y = start.y + Bob * (0.7f * Mathf.Sin(t * w + ph) + 0.3f * Mathf.Sin(t * w * 2.3f + ph * 1.9f));
            transform.localPosition = new Vector3(x, y, start.z);
            transform.localRotation = rot0 * Quaternion.Euler(0f, 0f, Roll * Mathf.Sin(t * w * 0.8f + ph + 0.7f));
            if (FlipWithDirection) transform.localScale = new Vector3(Mathf.Abs(scale0.x) * Mathf.Sign(Speed == 0 ? 1 : Speed), scale0.y, scale0.z);
            float edge = Mathf.Max(FadeEdge, Ends);
            if (sr != null && (edge > 0f || thinned))
            {
                float e = edge > 0f ? Mathf.Min(x - MinX, MaxX - x) / edge : 1f; thinned = edge > FadeEdge;
                var c = sr.color; c.a = alpha0 * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e)); sr.color = c;
            }
        }
    }
}
