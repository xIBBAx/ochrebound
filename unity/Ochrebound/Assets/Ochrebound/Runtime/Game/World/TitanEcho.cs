using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The Titan's laugh, felt at its size (owner's steer, 24 Nov 2026: "scale echoes on its laugh: far dust off the
    /// ridge, distant birds scatter"). The moment the Titan starts to laugh, a flock of the painting's own ink birds
    /// bursts off the ridge it leans on and scatters outward and up, each flapping at its own beat, smaller and fainter
    /// as it flies off; slow dust rolls up from behind the ridge where its weight shifts. Everything here is a pure
    /// function of the time since the laugh began (GiantActor.LaughAt), stepped by the GiantDirector right after the
    /// giants, so a still at any time shows exactly what play shows. Visual only: no sound.
    /// </summary>
    [ExecuteAlways]
    public sealed class TitanEcho : MonoBehaviour
    {
        public GiantActor Titan;
        public SpriteRenderer[] Birds;
        public Sprite[] BirdFrames;              // one flap cycle (wings up -> down -> up)
        public SpriteRenderer[] Dust;
        [Tooltip("Where the ridge crosses the Titan: fraction of its drawing's height from the bottom")] public float RidgeV = 0.3f;
        [Tooltip("The stretch of ridge the birds rise from: fractions of its drawing's width")] public Vector2 RidgeU = new Vector2(0.2f, 0.8f);
        public float BirdScale = 0.75f, BirdLife = 6.5f, BirdAlpha = 0.7f;
        public float DustLife = 10f, DustAlpha = 0.34f, DustWidth = 1.6f;
        public Color DustColor = new Color(0.93f, 0.85f, 0.74f, 1f);
        public int Seed = 5;

        float anchoredFor = float.NaN;
        Vector3 anchor; float span = 1f;           // in this layer's local metres, captured when the laugh begins

        static float H(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393) ^ (uint)(b * 668265263) ^ 0x27d4eb2du;
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        void Hide()
        {
            if (Birds != null) foreach (var b in Birds) if (b != null && b.enabled) b.enabled = false;
            if (Dust != null) foreach (var d in Dust) if (d != null && d.enabled) d.enabled = false;
        }

        public void Step(float t)
        {
            if (Titan == null) { Hide(); return; }
            float e = t - Titan.LaughAt;
            float life = Mathf.Max(BirdLife, DustLife);
            if (Titan.LaughAt < -900f || e < 0f || e > life) { Hide(); anchoredFor = float.NaN; return; }
            if (!(anchoredFor == Titan.LaughAt))
            {   // the ridge under the Titan at the moment it laughs (its drawing changes loop to loop: hold this one)
                var tsr = Titan.GetComponent<SpriteRenderer>();
                if (tsr == null || tsr.sprite == null) { Hide(); return; }
                var b = tsr.bounds;
                var w = new Vector3(Mathf.Lerp(b.min.x, b.max.x, 0.5f * (RidgeU.x + RidgeU.y)), b.min.y + RidgeV * b.size.y, b.center.z);
                anchor = transform.InverseTransformPoint(w);
                span = (RidgeU.y - RidgeU.x) * b.size.x / Mathf.Max(1e-4f, transform.lossyScale.x);
                anchoredFor = Titan.LaughAt;
            }
            int nb = Birds != null ? Birds.Length : 0;
            for (int k = 0; k < nb; k++)
            {
                var sr = Birds[k]; if (sr == null) continue;
                float delay = 0.2f + 0.9f * H(Seed, k * 7 + 1);           // the roar reaches them one tree at a time
                float a = e - delay;
                if (a < 0f || a > BirdLife || BirdFrames == null || BirdFrames.Length == 0) { if (sr.enabled) sr.enabled = false; continue; }
                float u = H(Seed, k * 7 + 2) - 0.5f;                        // along the ridge
                float side = u < 0f ? -1f : 1f;
                float ang = Mathf.Deg2Rad * (90f - side * (28f + 44f * H(Seed, k * 7 + 3)));   // up and away from the Titan's middle
                float speed = 0.55f + 0.5f * H(Seed, k * 7 + 4);
                // a startled burst that settles into steady flight, the heading wandering a little
                float d = speed * (a + 1.4f * (1f - Mathf.Exp(-a * 1.8f)));
                float wob = 0.25f * Mathf.Sin(a * (0.9f + 0.5f * H(Seed, k * 7 + 5)) + k);
                var dir = new Vector2(Mathf.Cos(ang + wob * 0.35f), Mathf.Sin(ang + wob * 0.35f));
                var p = anchor + new Vector3(u * span, 0.05f * H(Seed, k * 7 + 6), 0f) + (Vector3)(dir * d);
                sr.transform.localPosition = new Vector3(p.x, p.y, 0f);
                float shrink = Mathf.Lerp(1f, 0.6f, a / BirdLife);                 // flying off into the distance
                float s = BirdScale * (0.8f + 0.35f * H(Seed, k * 7 + 8)) * shrink;
                sr.transform.localScale = new Vector3(dir.x >= 0f ? s : -s, s, 1f);
                float fps = 10f + 4f * H(Seed, k * 7 + 9);
                int f = Mathf.FloorToInt(a * fps + k * 3) % BirdFrames.Length;
                if (a > 2.5f && Mathf.Repeat(a + k * 0.7f, 2.6f) < 0.7f) f = 0;   // a glide now and then, once clear
                sr.sprite = BirdFrames[f];
                float al = BirdAlpha * Mathf.Clamp01(a / 0.25f) * Mathf.Clamp01((BirdLife - a) / 2f);
                sr.color = new Color(1f, 1f, 1f, al);
                if (!sr.enabled) sr.enabled = true;
            }
            int nd = Dust != null ? Dust.Length : 0;
            for (int m = 0; m < nd; m++)
            {
                var sr = Dust[m]; if (sr == null || sr.sprite == null) continue;
                float delay = 0.4f + 1.2f * H(Seed + 1, m * 5 + 1);
                float a = e - delay;
                if (a < 0f || a > DustLife) { if (sr.enabled) sr.enabled = false; continue; }
                float u = (m + 0.5f) / Mathf.Max(1, nd) - 0.5f + 0.12f * (H(Seed + 1, m * 5 + 2) - 0.5f);
                float rise = 0.18f * a + 0.25f * (1f - Mathf.Exp(-a * 0.8f));
                float drift = 0.05f * a * (H(Seed + 1, m * 5 + 3) - 0.3f);       // the wind takes it, mostly one way
                sr.transform.localPosition = new Vector3(anchor.x + u * span * 1.1f + drift, anchor.y - 0.15f + rise, 0f);
                float grow = Mathf.Lerp(0.55f, 1.35f, 1f - Mathf.Exp(-a * 0.35f));
                float wpx = sr.sprite.bounds.size.x;
                float sc = DustWidth * grow / Mathf.Max(1e-4f, wpx) * (0.8f + 0.4f * H(Seed + 1, m * 5 + 4));
                sr.transform.localScale = new Vector3(H(Seed + 1, m * 5 + 6) < 0.5f ? sc : -sc, sc * 0.62f, 1f);
                float al = DustAlpha * Mathf.SmoothStep(0f, 1f, a / 1.6f) * Mathf.SmoothStep(0f, 1f, (DustLife - a) / (DustLife * 0.6f));
                var c = DustColor; c.a = al; sr.color = c;
                if (!sr.enabled) sr.enabled = true;
            }
        }
    }
}
