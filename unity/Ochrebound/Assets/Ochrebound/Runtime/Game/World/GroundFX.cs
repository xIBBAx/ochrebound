using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// One small pool of painted ground motes for the children's footsteps (FootstepSurfaceFX): ochre dust puffs (the
    /// painted dust blot), mortar flecks and pollen specks (a gouache dab, tinted) and cut grass blades (a painted blade).
    /// Each mote is a sprite with a short, simple life: it leaves the ground at the boot, slows in the air, falls or drifts
    /// on the one wind, and fades out low. Nothing loops and nothing streams: motes exist only after a plant.
    /// 28 Nov 2026: damp flecks round the well (Damp), a dry fig leaf stirring off a boot under the fig (Leaves); every
    /// burst is scaled by the quality tier's ground-FX density (PerformanceGovernor: Eco keeps about half, never none);
    /// the pool is made once at load (no allocation per step).
    /// </summary>
    public sealed class GroundFX : MonoBehaviour
    {
        public Sprite Dust, Fleck, Blade, Leaf;
        public int Pool = 48;
        public int SortingOrder = 8;          // behind the near child (10), in front of the street
        public Color StoneDust = new Color(0.86f, 0.70f, 0.48f, 0.42f);       // warm sunlit ochre
        public Color Mortar = new Color(0.93f, 0.89f, 0.80f, 0.85f);          // pale limestone
        public Color Pollen = new Color(0.98f, 0.84f, 0.40f, 0.9f);           // golden
        public Color Droplet = new Color(0.86f, 0.90f, 0.92f, 0.85f);         // a water bead catching the sky
        public Color DampDark = new Color(0.36f, 0.30f, 0.24f, 0.22f);        // a darker damp fleck
        public Color DryLeaf = new Color(1f, 1f, 1f, 0.95f);                  // the leaf sprite's own colour

        enum Kind { Puff, Fleck, Blade, Pollen, Drop, Leaf }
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

        int Take()
        {
            // Prefer an expired slot before stealing a live mote (prevents seismic bursts from popping mid-air leaves/puffs).
            for (int k = 0; k < Pool; k++)
            {
                int idx = (next + k) % Pool;
                if (age[idx] >= life[idx]) { next = (idx + 1) % Pool; return idx; }
            }
            int i = next; next = (next + 1) % Pool; return i;
        }

        void Spawn(Kind k, Vector2 at, Vector2 v, float sz, float lf, Color c)
        {
            var sp = k == Kind.Puff ? Dust : k == Kind.Blade ? Blade : k == Kind.Leaf ? (Leaf != null ? Leaf : Blade) : Fleck;
            if (sp == null) return;
            int i = Take();
            kind[i] = k; age[i] = 0f; life[i] = lf; size[i] = sz; vel[i] = v; tint[i] = c;
            rot[i] = k == Kind.Blade ? R(-35f, 35f) : R(0f, 360f); spin[i] = k == Kind.Blade ? R(-220f, 220f) : k == Kind.Leaf ? R(-90f, 90f) : R(-40f, 40f);
            srs[i].sprite = sp; srs[i].enabled = true;
            srs[i].transform.position = new Vector3(at.x, at.y, 0f);
            Apply(i, 0f);
        }

        /// <summary>How many of n motes this tier keeps (never fewer than one when n > 0).</summary>
        static int N(int n) => n <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(n * Mathf.Clamp01(Ochrebound.Game.Performance.PerformanceGovernor.GroundFxDensity)));

        /// <summary>strength 0..1 (a strolling step ~0.3, a hard landing 1); wide: a jump's take-off or landing.</summary>
        public void Burst(Vector2 at, float strength, int facing, FootstepSurfaceFX.Surface s, bool wide, FootstepSurfaceFX.Extra extra = FootstepSurfaceFX.Extra.None)
        {
            if (strength < 0.05f) return;
            float spread = wide ? 1.8f : 1f;
            switch (s)
            {
                case FootstepSurfaceFX.Surface.Stone:
                {   // a soft puff rolling low off the heel; subtly tinted & sized for hollow wood, damp cobbles, or quarry chalk
                    int n = N(wide ? 3 : 1);
                    Color baseCol = (extra & FootstepSurfaceFX.Extra.Chalk) != 0 ? new Color(0.94f, 0.90f, 0.82f, 0.48f)
                                  : (extra & FootstepSurfaceFX.Extra.Wood) != 0 ? new Color(0.76f, 0.56f, 0.34f, 0.34f)
                                  : (extra & FootstepSurfaceFX.Extra.Damp) != 0 ? new Color(0.58f, 0.50f, 0.42f, 0.24f)
                                  : StoneDust;
                    float sizeMul = (extra & FootstepSurfaceFX.Extra.Chalk) != 0 ? 1.15f
                                  : (extra & FootstepSurfaceFX.Extra.Wood) != 0 ? 0.85f
                                  : (extra & FootstepSurfaceFX.Extra.Damp) != 0 ? 0.72f : 1f;
                    for (int k = 0; k < n; k++)
                    {
                        float dir = k == 1 ? 1f : -1f;
                        if (k == 2) dir = R(-0.3f, 0.3f);
                        var c = baseCol; c.a *= Mathf.Lerp(0.55f, 1f, strength);
                        Spawn(Kind.Puff, at + new Vector2(dir * facing * 0.05f * spread, 0.01f),
                              new Vector2(dir * facing * R(0.16f, 0.32f) * spread * Mathf.Lerp(0.6f, 1f, strength), R(0.02f, 0.06f)),
                              Mathf.Lerp(0.08f, 0.16f, strength) * sizeMul * (wide ? 1.35f : 1f), R(0.42f, 0.6f), c);
                    }
                    break;
                }
                case FootstepSurfaceFX.Surface.Stairs:
                {   // pale mortar flecks sliding off the tread, and the faintest pale breath
                    int n = N(wide ? 7 : 4);
                    for (int k = 0; k < n; k++)
                        Spawn(Kind.Fleck, at + new Vector2(R(-0.06f, 0.06f) * spread, 0.008f),
                              new Vector2(R(-0.32f, 0.32f) * spread, R(0.05f, 0.22f) * Mathf.Lerp(0.6f, 1f, strength)),
                              R(0.012f, 0.022f), R(0.35f, 0.55f), Mortar);
                    var pc = Mortar; pc.a = 0.22f * Mathf.Lerp(0.6f, 1f, strength);
                    Spawn(Kind.Puff, at + new Vector2(-facing * 0.03f, 0.01f), new Vector2(-facing * 0.12f * spread, 0.03f), 0.08f * (wide ? 1.4f : 1f), 0.4f, pc);
                    break;
                }
                default:
                {   // grass: the tufts themselves part (GrassField); a cut blade or two and 2-3 sunlit pollen specks drift up
                    int nb = N(wide ? 2 : 1), np = N(wide ? 4 : (strength > 0.25f ? 3 : 2));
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

        /// <summary>Round the well: a few water beads kicked low off the cobbles and one darker damp fleck.</summary>
        public void Damp(Vector2 at, float strength, int facing, bool wide)
        {
            int n = N(wide ? 5 : 3);
            for (int k = 0; k < n; k++)
                Spawn(Kind.Drop, at + new Vector2(R(-0.05f, 0.05f), 0.006f),
                      new Vector2(R(-0.28f, 0.28f), R(0.12f, 0.32f) * Mathf.Lerp(0.6f, 1f, strength)), R(0.008f, 0.013f), R(0.28f, 0.42f), Droplet);
            var c = DampDark; c.a *= Mathf.Lerp(0.6f, 1f, strength);
            Spawn(Kind.Puff, at + new Vector2(-facing * 0.02f, 0.004f), new Vector2(-facing * 0.05f, 0.005f), 0.06f * (wide ? 1.4f : 1f), 0.5f, c);
        }

        static bool OnParapet => VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;

        /// <summary>A Giant's pressure front (SeismicEmpowerment): ochre dust and pale mortar grains sift down off an eave or
        /// a parapet at <paramref name="at"/>, the dust hanging in the light long after the grains have fallen.</summary>
        public void Sift(Vector2 at, float strength)
        {
            if (OnParapet) return;
            int n = N(Mathf.RoundToInt(Mathf.Lerp(2f, 5f, strength)));
            for (int k = 0; k < n; k++)
                Spawn(Kind.Fleck, at + new Vector2(R(-0.25f, 0.25f), R(-0.04f, 0.04f)), new Vector2(R(-0.06f, 0.06f), -R(0.05f, 0.25f)),
                      R(0.007f, 0.012f), R(0.9f, 1.4f), Mortar);
            var c = Dust; var col = new Color(0.86f, 0.74f, 0.55f, 0.32f * Mathf.Lerp(0.6f, 1f, strength));
            if (c != null)
                Spawn(Kind.Puff, at + new Vector2(R(-0.2f, 0.2f), 0f), new Vector2(R(-0.04f, 0.04f), -R(0.02f, 0.06f)), R(0.10f, 0.16f), R(2.2f, 3.4f), col);
        }

        /// <summary>A Giant's first breath (SeismicEmpowerment): water beads slop over the lip of the well's swinging bucket
        /// and drop back towards the well (short-lived: they are gone by the time they reach its rim).</summary>
        public void Spill(Vector2 lip, float halfWidth, float strength, int push)
        {
            if (OnParapet) return;
            int n = N(Mathf.RoundToInt(Mathf.Lerp(3f, 6f, strength)));
            for (int k = 0; k < n; k++)
                Spawn(Kind.Drop, lip + new Vector2(push * halfWidth * R(1f, 1.06f), R(-0.02f, 0.01f)),
                      new Vector2(push * R(0.04f, 0.14f), R(0.02f, 0.10f)), R(0.010f, 0.016f), R(0.18f, 0.26f), Droplet);
        }

        /// <summary>A Giant's pressure front: a dry leaf shaken loose from a canopy, fluttering down to the cobbles.</summary>
        public void LeafFall(Vector2 at, float strength, int push)
        {
            if (OnParapet || N(1) == 0 || Leaf == null) return;
            Spawn(Kind.Leaf, at, new Vector2(push * R(0.10f, 0.32f) * Mathf.Lerp(0.6f, 1f, strength), -R(0.02f, 0.10f)), R(0.045f, 0.06f), R(2.6f, 3.8f), DryLeaf);
        }

        int leafStep;
        /// <summary>Under the fig: now and then (one boot in three, every landing) a dry leaf stirs up off the ground and
        /// flutters back down on the wind.</summary>
        public void Leaves(Vector2 at, float strength, int facing, bool wide)
        {
            if (!wide && (leafStep++ % 3) != 0) return;
            if (N(1) == 0) return;
            Spawn(Kind.Leaf, at + new Vector2(facing * R(0.02f, 0.08f), 0.01f),
                  new Vector2(facing * R(0.08f, 0.22f), R(0.22f, 0.42f) * Mathf.Lerp(0.7f, 1f, strength)), R(0.045f, 0.06f), R(1.1f, 1.6f), DryLeaf);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            var gwf = GlobalWindField.Instance;
            var ws = gwf == null ? WindService.Instance : null;
            float dragFleck = Mathf.Exp(-1.5f * dt), dragBlade = Mathf.Exp(-2.4f * dt), dragLeaf = Mathf.Exp(-1.6f * dt);
            float lerpPuff = 1f - Mathf.Exp(-2.5f * dt), lerpPollen = 1f - Mathf.Exp(-1.2f * dt);
            for (int i = 0; i < Pool; i++)
            {
                if (age[i] >= life[i]) { if (srs[i].enabled) srs[i].enabled = false; continue; }
                age[i] += dt;
                if (age[i] >= life[i]) { srs[i].enabled = false; continue; }
                var p = (Vector2)srs[i].transform.position;
                Vector2 wind = gwf != null ? GlobalWindField.AirAt(p)
                    : ws != null ? ToV2(ws.Field.Sample(new Ochrebound.Core.Vec2(p.x, p.y), ws.SimTime)) : Vector2.zero;
                switch (kind[i])
                {
                    case Kind.Puff: vel[i] = Vector2.Lerp(vel[i], wind * 0.25f, lerpPuff); break;                       // rolls, slows
                    case Kind.Fleck: vel[i] += new Vector2(0f, -3.2f) * dt; vel[i].x *= dragFleck; break;               // slides and drops
                    case Kind.Blade: vel[i] += new Vector2(wind.x * 0.6f, -2.2f) * dt; vel[i] *= dragBlade; break;      // flutters down
                    case Kind.Drop: vel[i] += new Vector2(0f, -4.5f) * dt; break;                                       // a bead arcs and drops
                    case Kind.Leaf: vel[i] += new Vector2(wind.x * 0.5f + Mathf.Sin(age[i] * 7f) * 0.25f, -0.9f) * dt; vel[i] *= dragLeaf; break;   // see-saws down
                    default: vel[i] = Vector2.Lerp(vel[i], wind * 0.35f + new Vector2(0f, 0.03f), lerpPollen); break;   // pollen drifts
                }
                var np = p + vel[i] * dt;
                srs[i].transform.position = new Vector3(np.x, np.y, 0f);
                rot[i] += spin[i] * dt * (kind[i] == Kind.Blade || kind[i] == Kind.Leaf ? 1f : 0.3f);
                Apply(i, age[i] / life[i]);
            }
        }

        static Vector2 ToV2(Ochrebound.Core.Vec2 v) => new Vector2(v.X, v.Y);

        void Apply(int i, float u)
        {
            u = Mathf.Clamp01(u);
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
                case Kind.Leaf:
                {
                    t.localScale = Vector3.one * (size[i] / w);
                    t.rotation = Quaternion.Euler(0f, 0f, rot[i]);
                    srs[i].color = new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01((1f - u) * 2.2f));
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
