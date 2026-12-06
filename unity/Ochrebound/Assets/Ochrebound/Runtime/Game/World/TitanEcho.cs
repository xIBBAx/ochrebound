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
        [Header("When it shifts (a helping move begins): a smaller echo")]
        [Tooltip("Share of the birds that start up")] public float ShiftBirds = 0.45f;
        // 25 Nov 2026: its helping loops are calm now (it hums, listens, watches the road, shelters the pass with its
        // shoulders; never a hand thrown out over the town), so a helping move no longer kicks up dust or birds: 0
        [Tooltip("Alpha of the shift's birds and dust against the laugh's (0 = only its laughs are echoed)")] public float ShiftStrength = 0f;
        [Header("Dread: the far range loses its sun while the Titan laughs; the town stays warm")]
        public float DreadBrightness = 0.13f, DreadSaturation = 0.24f, DreadIn = 1.4f, DreadOut = 4.5f;

        float anchoredFor = float.NaN, laughDur = 8f;
        Renderer[] dreadPlanes; float[] baseB, baseS; MaterialPropertyBlock dmpb; bool dreadOn;
        static readonly int BrightId = Shader.PropertyToID("_Brightness"), SatId = Shader.PropertyToID("_Saturation");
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

        void Dread(float t)
        {
            if (!Application.isPlaying || Titan == null) return;
            if (dreadPlanes == null)
            {   // the range the Titan rises out of: its own plane's panels, drawn just behind it
                var layer = Titan.GetComponentInParent<ParallaxLayer>();
                var tsr = Titan.GetComponent<SpriteRenderer>();
                var list = new System.Collections.Generic.List<Renderer>();
                if (layer != null && tsr != null)
                    foreach (var r in layer.GetComponentsInChildren<SpriteRenderer>(true))
                        if (r != tsr && r.sortingOrder < tsr.sortingOrder && r.sortingOrder >= tsr.sortingOrder - 8 && r.sharedMaterial != null
                            && r.sharedMaterial.HasProperty(BrightId) && r.sharedMaterial.HasProperty(SatId)) list.Add(r);
                dreadPlanes = list.ToArray(); baseB = new float[dreadPlanes.Length]; baseS = new float[dreadPlanes.Length];
                dmpb = new MaterialPropertyBlock();
            }
            float d = 0f;
            if (Titan.LaughAt > -900f)
            {
                float e = t - Titan.LaughAt;
                if (e >= 0f)
                {
                    float rise = Mathf.SmoothStep(0f, 1f, e / DreadIn);
                    float fall = 1f - Mathf.SmoothStep(0f, 1f, (e - laughDur) / DreadOut);
                    d = Mathf.Clamp01(Mathf.Min(rise, fall));
                }
            }
            if (d <= 0.001f)
            {
                if (dreadOn)
                {   // back to the material's own values, in the same block: clearing it (SetPropertyBlock(null)) also took
                    // away what other systems keep there (ParallaxLayer's web mip bias: the far range drew half a mip softer
                    // on the web after the Titan's first laugh)
                    for (int i = 0; i < dreadPlanes.Length; i++)
                    {
                        var r = dreadPlanes[i]; if (r == null) continue;
                        r.GetPropertyBlock(dmpb); dmpb.SetFloat(BrightId, baseB[i]); dmpb.SetFloat(SatId, baseS[i]); r.SetPropertyBlock(dmpb);
                    }
                    dreadOn = false;
                }
                return;
            }
            for (int i = 0; i < dreadPlanes.Length; i++)
            {
                var r = dreadPlanes[i]; if (r == null) continue;
                if (!dreadOn) { baseB[i] = r.sharedMaterial.GetFloat(BrightId); baseS[i] = r.sharedMaterial.GetFloat(SatId); }
                r.GetPropertyBlock(dmpb);
                dmpb.SetFloat(BrightId, baseB[i] * (1f - DreadBrightness * d));
                dmpb.SetFloat(SatId, baseS[i] * (1f - DreadSaturation * d));
                r.SetPropertyBlock(dmpb);
            }
            dreadOn = true;
        }

        /// <summary>The far range under the Titan's laugh right now (0 = full sun, 1 = the laugh's whole shadow).</summary>
        public bool DreadActive => dreadOn;

        public void Step(float t)
        {
            if (Titan == null) { Hide(); return; }
            Dread(t);
            // the latest of its laugh and its last shift (a helping move beginning) sets the echo off
            bool shift = Titan.ShiftAt > Titan.LaughAt && t >= Titan.ShiftAt;
            if (shift && ShiftStrength <= 0f) { Hide(); anchoredFor = float.NaN; return; }
            float at = shift ? Titan.ShiftAt : Titan.LaughAt;
            float e = t - at;
            float life = Mathf.Max(BirdLife, DustLife);
            if (at < -900f || e < 0f || e > life) { Hide(); anchoredFor = float.NaN; return; }
            float k_ = shift ? ShiftStrength : 1f;
            int birdsNow = Birds == null ? 0 : shift ? Mathf.Max(1, Mathf.RoundToInt(Birds.Length * ShiftBirds)) : Birds.Length;
            if (!(anchoredFor == at))
            {   // the ridge under the Titan at the moment it laughs (its drawing changes loop to loop: hold this one)
                var tsr = Titan.GetComponent<SpriteRenderer>();
                if (tsr == null || tsr.sprite == null) { Hide(); return; }
                var b = tsr.bounds;
                var w = new Vector3(Mathf.Lerp(b.min.x, b.max.x, 0.5f * (RidgeU.x + RidgeU.y)), b.min.y + RidgeV * b.size.y, b.center.z);
                anchor = transform.InverseTransformPoint(w);
                span = (RidgeU.y - RidgeU.x) * b.size.x / Mathf.Max(1e-4f, transform.lossyScale.x);
                anchoredFor = at;
                if (!shift) laughDur = Titan.Duration(Titan.Current);
            }
            int nb = Birds != null ? Birds.Length : 0;
            for (int k = 0; k < nb; k++)
            {
                var sr = Birds[k]; if (sr == null) continue;
                if (k >= birdsNow) { if (sr.enabled) sr.enabled = false; continue; }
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
                float al = k_ * BirdAlpha * Mathf.Clamp01(a / 0.25f) * Mathf.Clamp01((BirdLife - a) / 2f);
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
                float al = k_ * DustAlpha * Mathf.SmoothStep(0f, 1f, a / 1.6f) * Mathf.SmoothStep(0f, 1f, (DustLife - a) / (DustLife * 0.6f));
                var c = DustColor; c.a = al; sr.color = c;
                if (!sr.enabled) sr.enabled = true;
            }
        }
    }
}
