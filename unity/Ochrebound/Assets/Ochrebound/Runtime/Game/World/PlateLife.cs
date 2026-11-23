using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Quiet life for a figure or object cut from the painted plate (Hero Frame: the pressman at the press, the woman
    /// reading, the pairs on the balcony and at the market, the sky-ships). The painting is never redrawn: the cut-out
    /// breathes about its feet, leans into its work with a slow pull and a held recovery, or drifts and bobs, each on its
    /// own period and phase so nothing moves in step.
    /// </summary>
    public sealed class PlateLife : MonoBehaviour
    {
        public enum Mode { Breathe, Work, Drift }
        public Mode Kind = Mode.Breathe;
        public float Period = 4.2f;          // seconds per breath / per work stroke / per drift swing
        public float Amount = 1f;
        public int Seed = 1;
        Vector3 basePos, baseScale;
        Quaternion baseRot;
        float phase;

        void Start()
        {
            basePos = transform.localPosition; baseScale = transform.localScale; baseRot = transform.localRotation;
            phase = (Seed * 0.618f) % 1f;
        }

        void Update()
        {
            float t = LiveClock.Time / Mathf.Max(0.1f, Period) + phase;
            switch (Kind)
            {
                case Mode.Breathe:
                {
                    float b = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f);
                    transform.localScale = new Vector3(baseScale.x * (1f - 0.003f * b * Amount), baseScale.y * (1f + 0.007f * b * Amount), baseScale.z);
                    transform.localRotation = baseRot * Quaternion.Euler(0, 0, 0.35f * Amount * Mathf.Sin(t * Mathf.PI * 2f * 0.37f));
                    break;
                }
                case Mode.Work:
                {
                    // a pull and a recovery: lean in over a third of the stroke, hold, ease back, rest
                    float u = t % 1f;
                    float k = u < 0.32f ? Mathf.SmoothStep(0, 1, u / 0.32f) : u < 0.5f ? 1f : u < 0.78f ? 1f - Mathf.SmoothStep(0, 1, (u - 0.5f) / 0.28f) : 0f;
                    transform.localRotation = baseRot * Quaternion.Euler(0, 0, -2.4f * Amount * k);
                    transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f - 0.012f * Amount * k), baseScale.z);
                    break;
                }
                case Mode.Drift:
                {
                    transform.localPosition = basePos + new Vector3(0.22f * Amount * Mathf.Sin(t * Mathf.PI * 2f), 0.05f * Amount * Mathf.Sin(t * Mathf.PI * 2f * 2.3f + 1f), 0f);
                    transform.localRotation = baseRot * Quaternion.Euler(0, 0, 0.8f * Amount * Mathf.Sin(t * Mathf.PI * 2f * 1.7f));
                    break;
                }
            }
        }
    }
}
