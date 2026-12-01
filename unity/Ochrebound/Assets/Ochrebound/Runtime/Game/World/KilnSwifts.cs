using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Kiln-Swifts (the Master Narrative's small ochre-winged birds that nest in chimney flues). Now and then two or three
    /// leave one of Old Kiln Square's flues, wheel above the rooftops on arcs that are never the same twice (each flight's
    /// radius, height, turn and drift are drawn afresh: owner, 24 Nov 2026, nothing may circle like a GIF), and drop back
    /// into the flue; then the sky is empty again for a while. Wings beat in short bursts between glides, the body tilts
    /// with the turn. Play only: in the editor and at the opening frame there are none.
    /// </summary>
    public sealed class KilnSwifts : MonoBehaviour
    {
        public Sprite[] Frames;                       // wings up, level, down
        public Vector2[] Flues;                       // world positions of the flues' mouths
        public float Wingspan = 0.26f;
        public int SortingOrder = -28;
        public Vector2 FirstSortie = new Vector2(6f, 14f), Between = new Vector2(18f, 46f);
        public int Seed = 41;

        sealed class Bird
        {
            public SpriteRenderer Sr; public bool Live; public float T0, Dur, R, Rise, W, Phase, Drift, Tilt, FlapAt, FlapUntil, Lag;
            public Vector2 From; public float LastX;
        }
        Bird[] birds;
        System.Random rng;
        float nextSortie;

        /// <summary>QA: how many times a flight has lifted from the kiln flues, and whether any swift is airborne.</summary>
        public int Sorties { get; private set; }
        public bool AnyLive { get { if (birds == null) return false; foreach (var b in birds) if (b.Live) return true; return false; } }

        float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        /// <summary>A Giant or Titan acts (Master Narrative 3.3: "the kiln-swifts and the old quarter's pigeons lift before
        /// the sound reaches the town"): launch a quick alarmed wheel out of the flues on Beat 1.</summary>
        public void Startle()
        {
            if (!Application.isPlaying || birds == null || Flues == null || Flues.Length == 0) return;
            if (VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet) return;
            Launch(Time.time, true);
        }

        void Launch(float now, bool startled)
        {
            if (rng == null) rng = new System.Random(Seed);
            var flue = Flues[rng.Next(Flues.Length)];
            int n = startled ? birds.Length : rng.Next(2, 4);
            for (int i = 0; i < n && i < birds.Length; i++)
            {
                var b = birds[i];
                var f0 = startled ? Flues[i % Flues.Length] : flue;
                b.Live = true; b.T0 = now + i * (startled ? U(0.06f, 0.22f) : U(0.25f, 0.6f));
                b.Dur = startled ? U(3.6f, 5.4f) : U(4.2f, 7.0f); b.From = f0;
                b.R = startled ? U(1.1f, 2.2f) : U(0.7f, 1.7f);
                b.Rise = startled ? U(1.5f, 2.8f) : U(1.1f, 2.2f);
                b.W = U(1.3f, 2.1f) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                b.Phase = U(0f, 6.28f); b.Drift = U(-0.5f, 0.5f); b.Lag = U(0f, 10f);
                b.FlapAt = 0f; b.FlapUntil = 0f; b.LastX = f0.x;
            }
            Sorties++;
            nextSortie = now + U(Between.x, Between.y);
        }

        void Start()
        {
            rng = new System.Random(Seed);
            birds = new Bird[4];
            for (int i = 0; i < birds.Length; i++)
            {
                var go = new GameObject("kiln-swift"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sortingOrder = SortingOrder; sr.enabled = false;
                if (Frames != null && Frames.Length > 0) sr.sprite = Frames[1];
                birds[i] = new Bird { Sr = sr };
            }
            nextSortie = Time.time + U(FirstSortie.x, FirstSortie.y);
        }

        void Update()
        {
            if (!Application.isPlaying || birds == null || Flues == null || Flues.Length == 0 || Frames == null || Frames.Length < 3) return;
            if (VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet)
            {
                foreach (var b in birds) if (b.Sr != null) b.Sr.enabled = false;
                return;
            }
            float now = Time.time;
            bool any = false;
            foreach (var b in birds) any |= b.Live;
            if (!any && now >= nextSortie) Launch(now, false);
            foreach (var b in birds) if (b.Live) Fly(b, now);
        }

        void Fly(Bird b, float now)
        {
            float t = now - b.T0;
            if (t < 0f) { b.Sr.enabled = false; return; }
            if (t > b.Dur) { b.Live = false; b.Sr.enabled = false; return; }
            float u = t / b.Dur;
            // out of the flue, up into a wheel, back down into the flue: the wheel's size swells in and out with the flight
            float env = Mathf.Sin(Mathf.PI * u);
            float ang = b.Phase + b.W * t;
            float wob = 0.18f * Mathf.Sin(t * 1.7f + b.Lag) + 0.1f * Mathf.Sin(t * 3.1f + b.Lag * 0.7f);
            var p = b.From + new Vector2((b.R + wob) * Mathf.Sin(ang) * env + b.Drift * env, b.Rise * Mathf.Pow(env, 0.7f) + 0.35f * (b.R + wob) * Mathf.Cos(ang) * env);
            var tr = b.Sr.transform;
            tr.position = new Vector3(p.x, p.y, 0f);
            float vx = p.x - b.LastX; b.LastX = p.x;
            // wings: short bursts of beats between glides
            if (now > b.FlapUntil && now > b.FlapAt) { b.FlapAt = now + U(0.5f, 1.4f); b.FlapUntil = b.FlapAt + U(0.35f, 0.7f); }
            int f = 1;
            if (now >= b.FlapAt && now <= b.FlapUntil) { int k = Mathf.FloorToInt((now - b.FlapAt) * 13f) % 4; f = k == 0 ? 0 : k == 2 ? 2 : 1; }
            b.Sr.sprite = Frames[f];
            b.Sr.flipX = vx < 0f;
            float w = Mathf.Max(0.001f, Frames[1].bounds.size.x);
            float edge = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.08f);            // out of and back into the flue's dark
            tr.localScale = Vector3.one * (Wingspan / w) * Mathf.Lerp(0.55f, 1f, edge);
            tr.rotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(-vx * 180f, -24f, 24f));
            b.Sr.color = new Color(1f, 1f, 1f, edge);
            b.Sr.enabled = true;
        }
    }
}
