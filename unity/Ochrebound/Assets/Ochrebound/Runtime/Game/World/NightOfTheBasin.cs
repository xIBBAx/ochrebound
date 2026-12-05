using Ochrebound.Core.Settings;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The Night of the Basin (Hour of the Quarter 4). The master narrative's first night: the town shelters behind lit
    /// shutters while the giants keep watch from the high city; Orom-Bael lies moonlit on the ridge. Everything here follows
    /// <see cref="SceneLighting.Night"/>, the light's own eased night weight, so the sky, the stars, the windows and the
    /// street going home arrive and leave with the moonlight and never pop:
    /// the night wash over the painted sky, two star fields (the second breathes against the first: the twinkle), the
    /// crescent moon, a rare shooting star, the town's warm lights (window and lantern glows, Light2D pools on the
    /// paving), the daytime people retiring (each boxed worker fades to its stall's empty night drawing, sparks and the
    /// forge's flash stop), and the day's birds and walkers going home. Reduced Motion keeps the night still: no twinkle,
    /// no shooting stars, no candle flicker. Built into the scene by the editor's NightBuilder; nothing here allocates
    /// per frame.
    /// </summary>
    public sealed class NightOfTheBasin : MonoBehaviour
    {
        [Header("Sky (on Plane L0, so it travels with the painted sky)")]
        public SpriteRenderer Wash;
        [Range(0f, 1f)] public float WashAlpha = 0.9f;
        public SpriteRenderer StarsSteady, StarsBreath, Moon, Streak;
        [Tooltip("Where the moon hangs in the view (viewport 0..1): it is as far as anything can be, so it never parallaxes")]
        public Vector2 MoonViewport = new Vector2(0.82f, 0.905f);
        [Tooltip("Where a shooting star may start, in the view (viewport 0..1), and how far it travels in the sky plane (m)")]
        public Rect StreakArea = new Rect(0.12f, 0.66f, 0.76f, 0.24f);
        public float StreakLength = 3f, StreakMinGap = 26f, StreakMaxGap = 70f;

        [Header("The town's warm lights (fade in with the night; candles flicker)")]
        public SpriteRenderer[] Glows;
        public float[] GlowAlpha;
        [Tooltip("Each glow's flicker phase: a pane and its spill share one, so they breathe together")]
        public float[] GlowPhase;
        public Light2D[] Pools;
        public float[] PoolIntensity;
        [Tooltip("Lit windows across the town in the High Parapet vista: shown only while the painted vista is (VistaPainting)")]
        public SpriteRenderer VistaPainting;
        public SpriteRenderer[] VistaGlows;
        public float[] VistaGlowAlpha;
        [Tooltip("Moths at the street lanterns (the canon's chalk-moths): tiny warm specks circling each flame, local positions in MothCentre")]
        public SpriteRenderer[] Moths;
        public Vector3[] MothCentre;
        [Tooltip("Night shades (the bridge face falling into the dark): fade in with the night, never flicker")]
        public SpriteRenderer[] Shades;
        public float[] ShadeAlpha;

        [Header("The street goes home")]
        public FlipbookActor[] Retire;
        [Tooltip("Each retiring actor's empty night drawing (null: the actor stays at work)")]
        public SpriteRenderer[] RetireNight;
        public GameObject[] DayOnly;
        [Tooltip("The day's particles: sunlit motes, petals, sawdust and sparks stop at night (keep 0); chimney smoke thins (keep 0..1)")]
        public ParticleSystem[] Quiet;
        public float[] QuietKeep;

        public static NightOfTheBasin Instance { get; private set; }
        /// <summary>QA: shooting stars shown since play began, and whether one is crossing now.</summary>
        public int StreaksShown { get; private set; }
        public bool StreakActive => streakT >= 0f;

        SpriteRenderer[] retireSr, retireStill;
        float[] retireA, retireStillA;      // their authored alphas: by day exactly these (the night only ever scales them)
        float[] quietRate, quietGlow; ParticleSystemRenderer[] quietR; MaterialPropertyBlock mpb;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        SpriteRenderer[][] dayRenderers;
        float[][] dayAlpha;
        float lastApplied = -1f, nextStreak = -1f, streakT = -1f;
        Vector3 streakFrom, streakTo;
        uint rng = 2654435761u;

        float Rand() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        void Start()
        {
            int n = Retire != null ? Retire.Length : 0;
            retireSr = new SpriteRenderer[n]; retireStill = new SpriteRenderer[n]; retireA = new float[n]; retireStillA = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (Retire[i] == null) continue;
                retireSr[i] = Retire[i].GetComponent<SpriteRenderer>();
                var still = Retire[i].transform.Find("Still");
                if (still != null) retireStill[i] = still.GetComponent<SpriteRenderer>();
                retireA[i] = retireSr[i] != null ? retireSr[i].color.a : 1f;
                retireStillA[i] = retireStill[i] != null ? retireStill[i].color.a : 1f;
            }
            int d = DayOnly != null ? DayOnly.Length : 0;
            dayRenderers = new SpriteRenderer[d][]; dayAlpha = new float[d][];
            for (int i = 0; i < d; i++)
            {
                if (DayOnly[i] == null) { dayRenderers[i] = new SpriteRenderer[0]; dayAlpha[i] = new float[0]; continue; }
                dayRenderers[i] = DayOnly[i].GetComponentsInChildren<SpriteRenderer>(true);
                dayAlpha[i] = new float[dayRenderers[i].Length];
                for (int k = 0; k < dayRenderers[i].Length; k++) dayAlpha[i][k] = dayRenderers[i][k].color.a;
            }
            int q = Quiet != null ? Quiet.Length : 0;
            quietRate = new float[q]; quietGlow = new float[q]; quietR = new ParticleSystemRenderer[q];
            for (int i = 0; i < q; i++)
            {
                if (Quiet[i] == null) continue;
                quietRate[i] = Quiet[i].emission.rateOverTimeMultiplier;
                quietR[i] = Quiet[i].GetComponent<ParticleSystemRenderer>();
                var m = quietR[i] != null ? quietR[i].sharedMaterial : null;
                quietGlow[i] = m != null && m.HasProperty(IntensityId) ? m.GetFloat(IntensityId) : -1f;
            }
            Apply(SceneLighting.Night, true);
        }

        static void Alpha(SpriteRenderer sr, float a)
        {
            if (sr == null) return;
            var c = sr.color; if (Mathf.Abs(c.a - a) < 0.002f) return; c.a = a; sr.color = c;
            bool on = a > 0.002f; if (sr.enabled != on) sr.enabled = on;
        }

        // the street's own lights (window glows, lantern pools, moths) are the street's: while the High Parapet's painted
        // vista has taken its place they go (5 Dec 2026, the live climb: two street window glows drew over the vista)
        float street = 1f;

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            float w = SceneLighting.Night;
            float st = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet ? 0f : 1f;
            bool streetChanged = st != street; street = st;
            Apply(w, streetChanged);
            if (streetChanged && Glows != null && w <= 0.002f) for (int i = 0; i < Glows.Length; i++) Alpha(Glows[i], 0f);
            float now = LiveClock.Time;
            bool calm = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            if (w > 0.002f)
            {
                var cam = Camera.main;
                if (Moon != null && cam != null)
                {
                    var mp = cam.ViewportToWorldPoint(new Vector3(MoonViewport.x, MoonViewport.y, 10f));
                    Moon.transform.position = new Vector3(mp.x, mp.y, Moon.transform.position.z);
                }
                // the second star field breathes (two slow waves that never line up); the steady field holds
                if (StarsBreath != null) Alpha(StarsBreath, w * (calm ? 0.75f : 0.55f + 0.45f * (0.6f * Mathf.Sin(now * 0.9f) + 0.4f * Mathf.Sin(now * 2.3f + 1.1f))));
                Flicker(w, now, calm);
                Shooting(w, now, calm);
                Flutter(w, now, calm);
            }
            else
            {
                if (streakT >= 0f) { streakT = -1f; Alpha(Streak, 0f); }
                if (Moths != null) for (int i = 0; i < Moths.Length; i++) Alpha(Moths[i], 0f);
            }
            VistaLights(w, now, calm);
        }

        void Apply(float w, bool force)
        {
            // small steps are skipped, but the ends never are: the day is applied at exactly 0 (the live test caught the
            // last 0.0007 of a fade left on the street by day) and the full night at exactly 1
            bool end = (w == 0f || w == 1f) && w != lastApplied;
            if (!force && !end && Mathf.Abs(w - lastApplied) < 0.001f) return;
            lastApplied = w;
            Alpha(Wash, w * WashAlpha);
            Alpha(StarsSteady, w);
            Alpha(Moon, w);
            if (w <= 0.002f) Alpha(StarsBreath, 0f);
            float day = 1f - w;
            if (Retire != null)
                for (int i = 0; i < Retire.Length; i++)
                {
                    if (Retire[i] == null) continue;
                    var night = RetireNight != null && i < RetireNight.Length ? RetireNight[i] : null;
                    if (night == null) { Retire[i].NightHide = 0f; continue; }   // no empty drawing yet: at work all night
                    Retire[i].NightHide = w;
                    Alpha(retireSr[i], retireA[i] * day);
                    Alpha(night, w);
                    // the worker at rest is IN the base drawing ("Still"): it goes under the empty stall, a step behind it
                    // (1 - w^2), so mid-fade the two together never thin to the plate; where the night drawing is clear
                    // (a worker who stood free of the stall) the street behind shows once the night is in
                    if (retireStill[i] != null) Alpha(retireStill[i], retireStillA[i] * (1f - w * w));
                }
            if (DayOnly != null)
                for (int i = 0; i < DayOnly.Length; i++)
                {
                    if (DayOnly[i] == null) continue;
                    var rs = dayRenderers[i];
                    for (int k = 0; k < rs.Length; k++) Alpha(rs[k], dayAlpha[i][k] * day);
                    bool active = day > 0.002f;
                    if (DayOnly[i].activeSelf != active) DayOnly[i].SetActive(active);
                }
            if (Pools != null)
                for (int i = 0; i < Pools.Length; i++)
                    if (Pools[i] != null)
                    {
                        Pools[i].intensity = PoolIntensity[i] * w * street;
                        bool on = w * street > 0.002f; if (Pools[i].enabled != on) Pools[i].enabled = on;
                    }
            if (w <= 0.002f && Glows != null) for (int i = 0; i < Glows.Length; i++) Alpha(Glows[i], 0f);
            if (Shades != null) for (int i = 0; i < Shades.Length; i++) Alpha(Shades[i], ShadeAlpha[i] * w);
            if (Quiet != null)
                for (int i = 0; i < Quiet.Length; i++)
                {
                    var ps = Quiet[i]; if (ps == null) continue;
                    float keep = QuietKeep != null && i < QuietKeep.Length ? QuietKeep[i] : 0f;
                    var em = ps.emission;
                    if (keep <= 0f) { bool on = w < 0.5f; if (em.enabled != on) em.enabled = on; continue; }   // the ones in the air die out naturally
                    em.rateOverTimeMultiplier = quietRate[i] * Mathf.Lerp(1f, keep, w);
                    if (quietGlow[i] >= 0f && quietR[i] != null)
                    {   // additive smoke would glow like a lamp in the dark: it dims with the moonlight
                        mpb ??= new MaterialPropertyBlock();
                        quietR[i].GetPropertyBlock(mpb); mpb.SetFloat(IntensityId, quietGlow[i] * Mathf.Lerp(1f, keep * 0.5f, w)); quietR[i].SetPropertyBlock(mpb);
                    }
                }
        }

        /// <summary>The town's windows seen from the High Parapet: warm, each with its own slow candle breath, only while
        /// the painted vista is on screen (it is off on the street, where its plane is not in view).</summary>
        void VistaLights(float w, float now, bool calm)
        {
            if (VistaGlows == null) return;
            bool shown = VistaPainting != null && VistaPainting.enabled && VistaPainting.gameObject.activeInHierarchy;
            for (int i = 0; i < VistaGlows.Length; i++)
            {
                var g = VistaGlows[i]; if (g == null) continue;
                float a = VistaGlowAlpha != null && i < VistaGlowAlpha.Length ? VistaGlowAlpha[i] : 0.5f;
                float breath = calm ? 1f : 0.86f + 0.14f * Mathf.Sin(now * (1.3f + 0.21f * (i % 5)) + i * 2.17f);
                Alpha(g, shown ? w * a * breath : 0f);
            }
        }

        /// <summary>The moths: each its own figure-of-eight round the flame (a speed, a reach and a phase of its own, a
        /// quick wing flicker in its brightness), fading in with the night; under Reduced Motion none fly.</summary>
        void Flutter(float w, float now, bool calm)
        {
            if (Moths == null || MothCentre == null) return;
            for (int i = 0; i < Moths.Length && i < MothCentre.Length; i++)
            {
                var m = Moths[i]; if (m == null) continue;
                if (calm || w < 0.5f || street < 0.5f) { Alpha(m, 0f); continue; }
                float k = i * 2.399f, sp = 1.3f + 0.17f * (i % 5), rx = 0.16f + 0.05f * (i % 3), ry = 0.10f + 0.03f * ((i + 1) % 3);
                float a = now * sp + k;
                m.transform.localPosition = MothCentre[i] + new Vector3(Mathf.Cos(a) * rx, Mathf.Sin(2f * a) * ry + 0.04f * Mathf.Sin(now * 7.1f + k), 0f);
                Alpha(m, (w - 0.5f) * 2f * (0.55f + 0.35f * Mathf.Abs(Mathf.Sin(now * 23f + k))));
            }
        }

        void Flicker(float w, float now, bool calm)
        {
            if (Glows == null) return;
            for (int i = 0; i < Glows.Length; i++)
            {
                if (Glows[i] == null) continue;
                float ph = GlowPhase != null && i < GlowPhase.Length ? GlowPhase[i] : i * 1.618f;
                int k = Mathf.RoundToInt(ph / 1.618f);
                float f = calm ? 1f : 0.90f + 0.06f * Mathf.Sin(now * (2.1f + 0.37f * (k % 5)) + ph) + 0.04f * Mathf.Sin(now * (5.3f + 0.6f * (k % 3)) + ph * 2.3f);
                Alpha(Glows[i], GlowAlpha[i] * w * f * street);
            }
        }

        void Shooting(float w, float now, bool calm)
        {
            if (Streak == null) return;
            if (calm || w < 0.85f) { if (streakT >= 0f) { streakT = -1f; Alpha(Streak, 0f); } return; }
            if (nextStreak < 0f) nextStreak = now + Mathf.Lerp(8f, 20f, Rand());      // the first one comes soon after night falls
            if (streakT < 0f && now >= nextStreak)
            {
                var cam = Camera.main;
                if (cam == null) return;
                streakT = 0f; StreaksShown++;
                float vx = StreakArea.x + Rand() * StreakArea.width, vy = StreakArea.y + Rand() * StreakArea.height;
                float dir = vx > 0.5f ? -1f : 1f, slope = Mathf.Lerp(0.18f, 0.42f, Rand());   // it crosses toward the middle of the view
                var wp = cam.ViewportToWorldPoint(new Vector3(vx, vy, 10f));
                var lp = Streak.transform.parent != null ? Streak.transform.parent.InverseTransformPoint(wp) : wp;
                streakFrom = new Vector3(lp.x, lp.y, Streak.transform.localPosition.z);
                streakTo = streakFrom + new Vector3(dir * StreakLength, -slope * StreakLength, 0f);
                Streak.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(streakTo.y - streakFrom.y, streakTo.x - streakFrom.x) * Mathf.Rad2Deg);
                nextStreak = now + Mathf.Lerp(StreakMinGap, StreakMaxGap, Rand());
            }
            if (streakT >= 0f)
            {
                streakT += Mathf.Min(Time.deltaTime, 0.05f) / 0.85f;                    // 0.85 s across the sky
                if (streakT >= 1f) { streakT = -1f; Alpha(Streak, 0f); return; }
                float e = 1f - (1f - streakT) * (1f - streakT);
                Streak.transform.localPosition = Vector3.Lerp(streakFrom, streakTo, e);
                Alpha(Streak, w * Mathf.Sin(streakT * Mathf.PI) * 0.95f);
            }
        }
    }
}
