using Ochrebound.Game.Performance;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Real grass at the Door (owner, 28 Nov 2026: "grass sways softly in ambient breeze AND visibly parts, bends away and
    /// springs back as their boots step or land through it"). Painted tufts (tools/art/grass_tufts.py, in the painting's
    /// own olive and gold) are laid along the top of the grass colliders (the Door's landing and its slope) in two rows:
    /// one behind the children's feet and a sparser one in front of them, so a boot goes INTO the grass. They draw with
    /// Shaders/GrassTuft (the town's wind + GrassPart.hlsl). Every frame this sets the two parting points:
    ///   _OchreFootPosA = Ishia's latest planted foot, _OchreFootPosB = Kai's: (x, y, press, foot velocity x),
    /// press being a damped spring that jumps toward 1 at the plant and falls back with a small overshoot, so the blades
    /// bend away, swing a little past upright and settle. The tufts are created once (no per-frame allocation); how many
    /// is scaled by the quality tier's ground-FX density (Eco keeps half and no front row).
    /// </summary>
    public sealed class GrassField : MonoBehaviour
    {
        public Sprite[] Tufts;
        public Material Material;
        public string[] GrassNames = { "landing", "slope" };
        public float Spacing = 0.17f;
        public int BackOrder = 6, FrontOrder = 11;
        public float Height = 0.30f;

        static readonly int FootA = Shader.PropertyToID("_OchreFootPosA"), FootB = Shader.PropertyToID("_OchreFootPosB");
        PlatformerController ishia, kai;
        Vector4 a, b; float va, vb;           // press springs (value in a.z / b.z, their velocities)
        float holdA = -1f, holdB = -1f;
        Vector3 basePos;

        void Start()
        {
            basePos = transform.position;
            foreach (var c in FindObjectsByType<Companion>(FindObjectsSortMode.None)) { ishia = c.Leader; kai = c.Body; }
            Build();
            FootstepSurfaceFX.Planted += OnPlant;
            PerformanceGovernor.Changed += ApplyDensity;
            ApplyDensity();
            a = b = new Vector4(-999f, -999f, 0f, 0f);
            Shader.SetGlobalVector(FootA, a); Shader.SetGlobalVector(FootB, b);
        }

        void OnDestroy() { FootstepSurfaceFX.Planted -= OnPlant; PerformanceGovernor.Changed -= ApplyDensity; }

        void Build()
        {
            if (Tufts == null || Tufts.Length == 0 || Material == null) { Debug.LogWarning("[Ochrebound] GrassField has no tufts or material"); return; }
            var mask = ishia != null ? ishia.WorldMask : (LayerMask)~0;
            uint seed = 977u;
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
            foreach (var col in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
            {
                bool grass = false;
                foreach (var g in GrassNames) if (!string.IsNullOrEmpty(g) && col.name.Contains(g)) { grass = true; break; }
                if (!grass) continue;
                var bnd = col.bounds;
                for (float x = bnd.min.x + 0.04f; x < bnd.max.x - 0.02f; x += Spacing * (0.75f + 0.5f * R()))
                    for (int row = 0; row < 2; row++)
                    {
                        float xx = x + (row == 1 ? Spacing * 0.5f : 0f);
                        var hit = Physics2D.Raycast(new Vector2(xx, bnd.max.y + 0.5f), Vector2.down, 2f, mask);
                        if (hit.collider != col) continue;
                        var go = new GameObject(row == 0 ? "Grass tuft" : "Grass tuft (front)");
                        go.transform.SetParent(transform, false);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = Tufts[(int)(R() * Tufts.Length) % Tufts.Length];
                        sr.sharedMaterial = Material;
                        sr.sortingOrder = row == 0 ? BackOrder : FrontOrder;
                        sr.flipX = R() < 0.5f;
                        float h = Height * (row == 0 ? 1f : 0.72f) * (0.8f + 0.4f * R());
                        float s = h / Mathf.Max(0.01f, sr.sprite.bounds.size.y);
                        go.transform.position = new Vector3(xx, hit.point.y - 0.015f - (row == 1 ? 0.03f : 0f), 0f);
                        go.transform.localScale = new Vector3(s, s, 1f);
                    }
            }
        }

        void ApplyDensity()
        {
            float k = PerformanceGovernor.GroundFxDensity;
            int backIdx = 0;
            foreach (Transform t in transform)
            {
                var sr = t.GetComponent<SpriteRenderer>(); if (sr == null) continue;
                bool isFront = t.name.EndsWith("(front)");
                // Eco (0.5): every other back tuft, no front row; Laptop Cool (0.75): three in four, front row kept
                bool keep = isFront ? k >= 0.7f : (k >= 0.99f || (backIdx++ % 4) < Mathf.RoundToInt(4f * k));
                sr.enabled = keep;
            }
        }

        void OnPlant(PlatformerController body, Vector2 at, FootstepSurfaceFX.Surface s, float strength, float footVx)
        {
            if (s != FootstepSurfaceFX.Surface.Grass) return;
            float kick = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(strength));
            if (body == ishia || (kai == null && body != kai)) { a = new Vector4(at.x, at.y, Mathf.Max(a.z, 0f), footVx); va = 9f * kick; holdA = 0.18f; }
            else { b = new Vector4(at.x, at.y, Mathf.Max(b.z, 0f), footVx); vb = 9f * kick; holdB = 0.18f; }
        }

        // an underdamped spring toward the target (1 while the boot is down, then 0): substepped so 30 fps Eco matches 144 Hz
        static void Spring(ref float x, ref float v, float target, float dt)
        {
            const float w = 13f, z = 0.38f, maxSub = 1f / 60f;
            float rem = dt;
            while (rem > 1e-5f)
            {
                float h = Mathf.Min(rem, maxSub);
                v += (-2f * z * w * v - w * w * (x - target)) * h;
                x += v * h;
                rem -= h;
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            var tr = SeismicEmpowerment.Tremor;
            transform.position = new Vector3(basePos.x + tr.x, basePos.y + tr.y, basePos.z);
            holdA -= dt; holdB -= dt;
            Spring(ref a.z, ref va, holdA > 0f ? 1f : 0f, dt);
            Spring(ref b.z, ref vb, holdB > 0f ? 1f : 0f, dt);
            float damp = Mathf.Exp(-3f * dt);
            a.w *= damp; b.w *= damp;
            Shader.SetGlobalVector(FootA, a); Shader.SetGlobalVector(FootB, b);
        }
    }
}
