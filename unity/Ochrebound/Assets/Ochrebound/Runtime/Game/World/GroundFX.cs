using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// One small pool of painted ground motes for the children's footsteps (FootstepSurfaceFX): ochre dust puffs (the
    /// painted dust blot), mortar flecks and pollen specks (a gouache dab, tinted) and cut grass blades (a painted blade).
    /// Each mote is a sprite with a short, simple life: it leaves the ground at the boot, slows in the air, falls or drifts
    /// on the one wind, and fades out low. Nothing loops and nothing streams: motes exist only after a plant.
    /// </summary>
    public sealed class GroundFX : MonoBehaviour
    {
        public Sprite Dust, Fleck, Blade;
        public int Pool = 48;
        public int SortingOrder = 8;          // behind the near child (10), in front of the street
        public Color StoneDust = new Color(0.86f, 0.70f, 0.48f, 0.42f);       // warm sunlit ochre
        public Color Mortar = new Color(0.93f, 0.89f, 0.80f, 0.85f);          // pale limestone
        public Color Pollen = new Color(0.98f, 0.84f, 0.40f, 0.9f);           // golden

        enum Kind { Puff, Fleck, Blade, Pollen }
        SpriteRenderer[] srs; float[] age, life, size, spin, rot; Vector2[] vel; Color[] tint; Kind[] kind;
        int next;
        uint seed = 2611u;

        float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }      // deterministic
        float R(float a, float b) => a + (b - a) * R();

        void Awake()
        {
            srs = new SpriteRenderer[Pool]; age = new float[Pool]; life = new float[Pool]; size = new float[Pool];
            spin = new float[Pool]; rot = new float[Pool]; vel = new Vector2[Pool]; tint = new Color[Pool]; kind = new Kind[Pool];
            for (int i = 0; i < Pool; i++)
            {
                var go = new GameObject("mote"); go.transform.SetParent(transform, false);
                srs[i] = go.AddComponent<SpriteRenderer>(); srs[i].sortingOrder = SortingOrder; srs[i].enabled = false;
                age[i] = 99f; life[i] = 1f;
            }
        }

        int Take() { int i = next; next = (next + 1) % Pool; return i; }

        void Spawn(Kind k, Vector2 at, Vector2 v, float sz, float lf, Color c)
        {
            var sp = k == Kind.Puff ? Dust : k == Kind.Blade ? Blade : Fleck;
            if (sp == null) return;
            int i = Take();
            kind[i] = k; age[i] = 0f; life[i] = lf; size[i] = sz; vel[i] = v; tint[i] = c;
            rot[i] = k == Kind.Blade ? R(-35f, 35f) : R(0f, 360f); spin[i] = k == Kind.Blade ? R(-220f, 220f) : R(-40f, 40f);
            srs[i].sprite = sp; srs[i].enabled = true;
            srs[i].transform.position = new Vector3(at.x, at.y, 0f);
            Apply(i, 0f);
        }

        /// <summary>strength 0..1 (a strolling step ~0.3, a hard landing 1); wide: a jump's take-off or landing.</summary>
        public void Burst(Vector2 at, float strength, int facing, FootstepSurfaceFX.Surface s, bool wide)
        {
            if (strength < 0.05f) return;
            float spread = wide ? 1.8f : 1f;
            switch (s)
            {
                case FootstepSurfaceFX.Surface.Stone:
                {   // a soft puff rolling low off the heel (behind the walker), a lighter one ahead when it is a landing
                    int n = wide ? 3 : 1;
                    for (int k = 0; k < n; k++)
                    {
                        float dir = k == 1 ? 1f : -1f;
                        if (k == 2) dir = R(-0.3f, 0.3f);
                        var c = StoneDust; c.a *= Mathf.Lerp(0.55f, 1f, strength);
                        Spawn(Kind.Puff, at + new Vector2(dir * facing * 0.05f * spread, 0.01f),
                              new Vector2(dir * facing * R(0.16f, 0.32f) * spread * Mathf.Lerp(0.6f, 1f, strength), R(0.02f, 0.06f)),
                              Mathf.Lerp(0.08f, 0.16f, strength) * (wide ? 1.35f : 1f), R(0.42f, 0.6f), c);
                    }
                    break;
                }
                case FootstepSurfaceFX.Surface.Stairs:
                {   // pale mortar flecks sliding off the tread, and the faintest pale breath
                    int n = wide ? 7 : 4;
                    for (int k = 0; k < n; k++)
                        Spawn(Kind.Fleck, at + new Vector2(R(-0.06f, 0.06f) * spread, 0.008f),
                              new Vector2(R(-0.32f, 0.32f) * spread, R(0.05f, 0.22f) * Mathf.Lerp(0.6f, 1f, strength)),
                              R(0.012f, 0.022f), R(0.35f, 0.55f), Mortar);
                    var pc = Mortar; pc.a = 0.22f * Mathf.Lerp(0.6f, 1f, strength);
                    Spawn(Kind.Puff, at + new Vector2(-facing * 0.03f, 0.01f), new Vector2(-facing * 0.12f * spread, 0.03f), 0.08f * (wide ? 1.4f : 1f), 0.4f, pc);
                    break;
                }
                default:
                {   // grass: two or three cut blades flicked up, a few specks of pollen that drift
                    int nb = wide ? 4 : (strength > 0.25f ? 3 : 2), np = wide ? 6 : 3;
                    for (int k = 0; k < nb; k++)
                        Spawn(Kind.Blade, at + new Vector2(R(-0.05f, 0.05f) * spread, 0.01f),
                              new Vector2(R(-0.25f, 0.25f) * spread, R(0.35f, 0.7f) * Mathf.Lerp(0.7f, 1f, strength)),
                              R(0.035f, 0.055f), R(0.55f, 0.8f), Color.white);
                    for (int k = 0; k < np; k++)
                        Spawn(Kind.Pollen, at + new Vector2(R(-0.08f, 0.08f) * spread, R(0.02f, 0.08f)),
                              new Vector2(R(-0.08f, 0.08f), R(0.06f, 0.16f)), R(0.010f, 0.016f), R(0.9f, 1.4f), Pollen);
                    break;
                }
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var ws = WindService.Instance;
            for (int i = 0; i < Pool; i++)
            {
                if (age[i] >= life[i]) { if (srs[i].enabled) srs[i].enabled = false; continue; }
                age[i] += dt;
                var p = (Vector2)srs[i].transform.position;
                Vector2 wind = Vector2.zero;
                if (ws != null) { var w = ws.Field.Sample(new Ochrebound.Core.Vec2(p.x, p.y), ws.SimTime); wind = new Vector2(w.X, w.Y); }
                switch (kind[i])
                {
                    case Kind.Puff: vel[i] = Vector2.Lerp(vel[i], wind * 0.25f, dt * 2.5f); break;                       // rolls, slows
                    case Kind.Fleck: vel[i] += new Vector2(0f, -3.2f) * dt; vel[i].x *= 1f - dt * 1.5f; break;          // slides and drops
                    case Kind.Blade: vel[i] += new Vector2(wind.x * 0.6f, -2.2f) * dt; vel[i] *= 1f - dt * 2.4f; break;  // flutters down
                    default: vel[i] = Vector2.Lerp(vel[i], wind * 0.35f + new Vector2(0f, 0.03f), dt * 1.2f); break;   // pollen drifts
                }
                var np = p + vel[i] * dt;
                srs[i].transform.position = new Vector3(np.x, np.y, 0f);
                rot[i] += spin[i] * dt * (kind[i] == Kind.Blade ? 1f : 0.3f);
                Apply(i, age[i] / life[i]);
            }
        }

        void Apply(int i, float u)
        {
            var sp = srs[i].sprite;
            float w = Mathf.Max(0.001f, sp.bounds.size.x);
            var t = srs[i].transform;
            var c = tint[i];
            switch (kind[i])
            {
                case Kind.Puff:
                {
                    float s = size[i] * (0.7f + 0.6f * Mathf.Sqrt(u));
                    t.localScale = new Vector3(s, s * 0.38f, 1f) / w;
                    t.rotation = Quaternion.identity;
                    srs[i].color = new Color(c.r, c.g, c.b, c.a * (1f - u) * (1f - u));
                    break;
                }
                case Kind.Blade:
                {
                    float h = Mathf.Max(0.001f, sp.bounds.size.y);
                    t.localScale = new Vector3(size[i] * 0.33f / w, size[i] / h, 1f);
                    t.rotation = Quaternion.Euler(0f, 0f, rot[i]);
                    srs[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - u) * 1.6f));
                    break;
                }
                default:
                {
                    t.localScale = Vector3.one * (size[i] / w);
                    t.rotation = Quaternion.Euler(0f, 0f, rot[i]);
                    float fade = kind[i] == Kind.Pollen ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(u)) : (1f - u);
                    srs[i].color = new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(fade * 1.3f));
                    break;
                }
            }
        }
    }
}
