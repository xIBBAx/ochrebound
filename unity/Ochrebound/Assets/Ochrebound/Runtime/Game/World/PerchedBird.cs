using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A pigeon on a cornice (Panel 3's roofs and ledges): it pecks in short bursts, bobs its head, ruffles its wings,
    /// now and then hops a step along the ledge and back; if a child sprints past below it takes off on the ink flap
    /// cycle, wheels away over the roofs and comes back to land a while later. Idle life is a function of the clock
    /// (seeded); the scare is the one remembered thing, stepped in order like everything else.
    /// </summary>
    [ExecuteAlways]
    public sealed class PerchedBird : MonoBehaviour, ILiveStep
    {
        public Sprite[] FlapFrames;                 // the painting's own ink bird, wings up to level
        public float FlapScale = 1f;
        public float ScareRadius = 2.2f, ScareSpeed = 3.2f, AwaySeconds = 9f;
        public int Seed = 1;
        public Transform[] Watch;                   // Ishia, Kai
        SpriteRenderer sr; Sprite perched; Vector3 p0, s0; Quaternion r0; bool have;
        float scaredAt = -999f; Vector3 lastW0, lastW1; bool haveLast; float lastT = -1f;

        void OnEnable() { sr = GetComponent<SpriteRenderer>(); if (!have) { p0 = transform.localPosition; s0 = transform.localScale; r0 = transform.localRotation; perched = sr != null ? sr.sprite : null; have = true; } }
        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }
        public void LiveReset() { if (!have) return; scaredAt = -999f; haveLast = false; lastT = -1f; transform.localPosition = p0; transform.localScale = s0; transform.localRotation = r0; if (sr != null) sr.sprite = perched; }

        /// <summary>True while sitting on its ledge (OchreShadowSystem skips airborne birds so they never cast mid-air shadows).</summary>
        public bool Perched => !(lastT - scaredAt >= 0f && lastT - scaredAt < AwaySeconds && FlapFrames != null && FlapFrames.Length > 0);

        /// <summary>Wheel off the cornice on a child's call or seismic laugh.</summary>
        public void Startle()
        {
            float now = LiveClock.Time;
            if (now - scaredAt > AwaySeconds * 0.85f) scaredAt = now;
        }

        static float H(int a, int b) { unchecked { uint h = (uint)a * 374761393u + (uint)b * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f; } }

        public void LiveStep(float t, float dt)
        {
            if (!have) OnEnable();
            if (sr == null) return;
            // a sprinting child close below: away
            if (Watch != null && t > lastT && lastT >= 0f && haveLast && t - scaredAt > AwaySeconds + 3f)
            {
                float step = t - lastT;
                for (int k = 0; k < Watch.Length && k < 2; k++)
                {
                    if (Watch[k] == null) continue;
                    var w = Watch[k].position; var last = k == 0 ? lastW0 : lastW1;
                    float v = Mathf.Abs(w.x - last.x) / Mathf.Max(1e-3f, step);
                    if (v > ScareSpeed && Vector2.Distance(w, transform.parent != null ? transform.parent.TransformPoint(p0) : p0) < ScareRadius + 2.5f) scaredAt = t;
                }
            }
            if (Watch != null && Watch.Length > 0 && Watch[0] != null) lastW0 = Watch[0].position;
            if (Watch != null && Watch.Length > 1 && Watch[1] != null) lastW1 = Watch[1].position;
            haveLast = true; lastT = t;

            float since = t - scaredAt;
            if (since >= 0f && since < AwaySeconds && FlapFrames != null && FlapFrames.Length > 0)
            {
                // up and away over the roofs, a long arc out and back, landing where it sat
                float u = since / AwaySeconds;
                float outK = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                var off = new Vector3(2.6f * outK + 0.6f * Mathf.Sin(u * 6.2831f * 2f) * outK, 1.6f * Mathf.Pow(outK, 0.6f), 0f);
                transform.localPosition = p0 + off;
                bool landing = u > 0.9f;
                sr.sprite = landing ? perched : FlapFrames[(int)(since * 11f) % FlapFrames.Length];
                float dirX = u < 0.5f ? 1f : -1f;
                transform.localScale = landing ? s0 : new Vector3(Mathf.Abs(s0.x) * FlapScale * dirX * Mathf.Sign(s0.x == 0 ? 1 : s0.x), s0.y * FlapScale, s0.z);
                transform.localRotation = r0;
                return;
            }
            sr.sprite = perched; transform.localScale = s0;
            // idle: bursts of pecks, head bobs, a ruffle, an occasional hop along the ledge
            int beat = Mathf.FloorToInt(t / 2.4f); float bu = t / 2.4f - beat;
            float kind = H(beat, Seed);
            float pitch = 0f, sy = 1f, sx = 1f, hop = 0f, hy = 0f;
            if (kind < 0.42f)
            {   // two or three pecks
                int n = 2 + (int)(H(beat, Seed + 9) * 2f);
                float pu = bu * 1.6f * n; int pk = (int)pu; float f = pu - pk;
                if (pk < n) pitch = -24f * Mathf.Sin(Mathf.Clamp01(f / 0.55f) * Mathf.PI);
            }
            else if (kind < 0.72f) { pitch = -5f * Mathf.Sin(bu * Mathf.PI * 6f) * (1f - bu); sy = 1f + 0.015f * Mathf.Sin(bu * Mathf.PI * 6f); }
            else if (kind < 0.86f) { float r = Mathf.Sin(Mathf.Clamp01(bu / 0.35f) * Mathf.PI); sx = 1f + 0.07f * r; sy = 1f + 0.04f * r; }
            else
            {   // a hop along the ledge and, a beat later, back
                float side = H(beat, Seed + 3) < 0.5f ? -1f : 1f;
                float f = Mathf.Clamp01(bu / 0.28f), g = Mathf.Clamp01((bu - 0.6f) / 0.28f);
                hop = side * 0.1f * (Mathf.SmoothStep(0, 1, f) - Mathf.SmoothStep(0, 1, g));
                hy = 0.05f * (Mathf.Sin(f * Mathf.PI) + Mathf.Sin(g * Mathf.PI));
            }
            transform.localPosition = p0 + new Vector3(hop, hy, 0f);
            transform.localRotation = r0 * Quaternion.Euler(0f, 0f, pitch * Mathf.Sign(s0.x == 0 ? 1 : s0.x));
            transform.localScale = new Vector3(s0.x * sx, s0.y * sy, s0.z);
        }
    }
}
