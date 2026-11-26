using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Chalk-Moths (the Master Narrative's pale insects drawn to high-frequency resonance; they cluster at hidden
    /// Palimpsest joints, a clue with no arrow). Two or three flutter in the Door's warm air: erratic, never on a loop,
    /// now and then settling on the frame with their wings folded before lifting off again. Play only, and only after
    /// the first seconds, so the opening frame is the painting's own.
    /// </summary>
    public sealed class ChalkMoths : MonoBehaviour
    {
        public Sprite[] Frames;                        // wings open, folded
        public Vector2 Centre;                         // world: the Door
        public Vector2 Box = new Vector2(0.9f, 0.8f);  // where they flutter (around the centre)
        public int Count = 3;
        public float Span = 0.065f;
        public int SortingOrder = -19;
        public float AppearAfter = 5f;
        public int Seed = 77;

        sealed class Moth { public SpriteRenderer Sr; public float[] F, P; public float RestUntil, NextRest, FlapPhase, Hz; public Vector2 Perch, At; }
        Moth[] moths;
        System.Random rng;
        float t0;

        float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Start()
        {
            rng = new System.Random(Seed);
            t0 = Time.time;
            moths = new Moth[Mathf.Max(1, Count)];
            for (int i = 0; i < moths.Length; i++)
            {
                var go = new GameObject("chalk-moth"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sortingOrder = SortingOrder; sr.enabled = false;
                if (Frames != null && Frames.Length > 0) sr.sprite = Frames[0];
                var m = new Moth { Sr = sr, F = new float[6], P = new float[6] };
                for (int k = 0; k < 6; k++) { m.F[k] = U(0.25f, 1.6f) * (k < 3 ? 1f : 1.3f); m.P[k] = U(0f, 6.28f); }
                m.NextRest = Time.time + U(6f, 14f); m.Hz = U(13f, 18f);
                moths[i] = m;
            }
        }

        void Update()
        {
            if (!Application.isPlaying || moths == null || Frames == null || Frames.Length < 2) return;
            float now = Time.time, t = now - t0;
            float appear = Mathf.Clamp01((t - AppearAfter) / 1.5f);
            foreach (var m in moths)
            {
                if (appear <= 0f) { m.Sr.enabled = false; continue; }
                Vector2 target;
                bool resting = now < m.RestUntil;
                if (!resting && now >= m.NextRest)
                {   // settle on the frame for a moment
                    m.RestUntil = now + U(1.5f, 4f); m.NextRest = m.RestUntil + U(6f, 14f);
                    m.Perch = Centre + new Vector2(U(-Box.x, Box.x) * 0.5f, U(-Box.y, Box.y) * 0.5f);
                    resting = true;
                }
                if (resting) target = m.Perch;
                else
                {
                    float x = 0f, y = 0f;
                    for (int k = 0; k < 3; k++) { x += Mathf.Sin(t * m.F[k] + m.P[k]) / 3f; y += Mathf.Sin(t * m.F[k + 3] + m.P[k + 3]) / 3f; }
                    target = Centre + new Vector2(x * Box.x * 0.5f, y * Box.y * 0.5f);
                }
                m.At = Vector2.Lerp(m.At == Vector2.zero ? target : m.At, target, Time.deltaTime * (resting ? 3f : 6f));
                var tr = m.Sr.transform;
                tr.position = new Vector3(m.At.x, m.At.y, 0f);
                m.FlapPhase += Time.deltaTime * (resting ? 0.6f : m.Hz);
                int f = resting ? (Mathf.Sin(m.FlapPhase * 6.28f) > 0.85f ? 0 : 1) : (Mathf.FloorToInt(m.FlapPhase * 2f) % 2);
                m.Sr.sprite = Frames[f];
                float w = Mathf.Max(0.001f, Frames[0].bounds.size.x);
                tr.localScale = Vector3.one * (Span / w);
                m.Sr.color = new Color(1f, 1f, 1f, 0.92f * appear);
                m.Sr.enabled = true;
            }
        }
    }
}
