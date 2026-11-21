using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>A little dust where a foot or a landing meets the stone: a soft painted blot that swells, drifts on
    /// the one WindField and fades in about 0.6 s. Small, pooled, and never on the bridge's timber.</summary>
    public sealed class DustPuffs : MonoBehaviour
    {
        public Sprite Blot;
        public int Pool = 10;
        public int SortingOrder = 11;
        SpriteRenderer[] srs; float[] age; Vector2[] vel; float[] size;
        int next;

        void Awake()
        {
            srs = new SpriteRenderer[Pool]; age = new float[Pool]; vel = new Vector2[Pool]; size = new float[Pool];
            for (int i = 0; i < Pool; i++)
            {
                var go = new GameObject("dust"); go.transform.SetParent(transform, false);
                srs[i] = go.AddComponent<SpriteRenderer>(); srs[i].sprite = Blot; srs[i].sortingOrder = SortingOrder; srs[i].enabled = false;
                age[i] = 99f;
            }
        }

        /// <summary>strength 0..1: a running step ~0.4, a hard landing 1.</summary>
        public void Emit(Vector2 at, float strength, int facing)
        {
            if (Blot == null || strength < 0.05f) return;
            int n = strength > 0.7f ? 2 : 1;
            for (int k = 0; k < n; k++)
            {
                int i = next; next = (next + 1) % Pool;
                age[i] = 0f; size[i] = Mathf.Lerp(0.18f, 0.42f, strength) * (k == 0 ? 1f : 0.8f);
                vel[i] = new Vector2((k == 0 ? -facing : facing) * Mathf.Lerp(0.15f, 0.6f, strength), 0.12f);
                srs[i].transform.position = new Vector3(at.x + (k == 0 ? -0.08f : 0.08f) * facing, at.y + 0.03f, 0);
                srs[i].enabled = true;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var ws = WindService.Instance;
            for (int i = 0; i < Pool; i++)
            {
                if (age[i] > 0.7f) { if (srs[i].enabled) srs[i].enabled = false; continue; }
                age[i] += dt;
                var p = (Vector2)srs[i].transform.position;
                Vector2 wind = Vector2.zero;
                if (ws != null) { var w = ws.Field.Sample(new Ochrebound.Core.Vec2(p.x, p.y), ws.SimTime); wind = new Vector2(w.X, w.Y) * 0.25f; }
                vel[i] = Vector2.Lerp(vel[i], wind, dt * 2.5f);
                srs[i].transform.position = p + vel[i] * dt;
                float u = age[i] / 0.7f;
                float s = size[i] * (0.6f + 0.9f * Mathf.Sqrt(u));
                srs[i].transform.localScale = new Vector3(s, s * 0.6f, 1f) / Mathf.Max(0.01f, Blot.bounds.size.x);
                srs[i].color = new Color(1, 1, 1, 0.55f * (1f - u) * (1f - u));
            }
        }
    }
}
