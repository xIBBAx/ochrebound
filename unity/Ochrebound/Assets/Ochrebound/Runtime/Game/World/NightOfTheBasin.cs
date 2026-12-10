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
        [Range(0f, 1f)] public float WashAlpha = 0.94f;
        public SpriteRenderer StarsSteady, StarsBreath, Moon, Streak;
        [Tooltip("Where the moon hangs in the view (viewport 0..1): high on the right in open starry sky, never cropped.")]
        public Vector2 MoonViewport = new Vector2(0.735f, 0.905f);
        [Tooltip("Where a shooting star may start, in the view (viewport 0..1), and how far it travels in the sky plane (m)")]
        public Rect StreakArea = new Rect(0.24f, 0.78f, 0.48f, 0.15f);
        public float StreakLength = 3.2f, StreakMinGap = 9f, StreakMaxGap = 22f;
        [Tooltip("The moon's face takes tonight's real phase (NightMoon shader); its disk is half the sprite's height")]
        public bool RealMoon = true;
        [Tooltip("The night sky's colour (display) at 0, 0.55, 0.85 and 1 of the wash's height (read from night_wash.png by " +
                 "the builder): far things fade at night into the sky behind them (Shaders/NightAir.hlsl)")]
        public Color[] AirStops;
        [Tooltip("The street plates whose trees and ironwork hold painted daylight sky: each plate's night paint (the sky taken " +
                 "out, tools/art/night_sky_cut.py), swapped in by WorldLit with the night's weight")]
        public PlateNight[] PlateSkies;

        /// <summary>One plate's night paint: an atlas of up to three boxes of the plate (plate uv x0, y0, x1, y1) and where
        /// each sits in the atlas (atlas uv).</summary>
        [System.Serializable]
        public sealed class PlateNight
        {
            public SpriteRenderer Plate;
            public Texture2D Atlas;
            public Vector4[] Cuts, At;
        }

        [Header("The town's warm lights (fade in with the night; candles flicker)")]
        public SpriteRenderer[] Glows;
        public float[] GlowAlpha;
        [Tooltip("Each glow's flicker phase: a pane and its spill share one, so they breathe together")]
        public float[] GlowPhase;
        [Tooltip("Each glow's window (index into the town's lights): someone passes the lamp, a lamp goes out and is lit again")]
        public int[] GlowGroup;
        [Tooltip("Per window: 1 where people live behind it (windows, doors), 0 for banked embers and the like")]
        public float[] GroupLives;
        public Light2D[] Pools;
        public float[] PoolIntensity;
        [Tooltip("Each pool's window (index into the town's lights): the pool dims with its window")]
        public int[] PoolGroup;
        [Tooltip("The street's lanterns (their flames' Light2D, lit by day too): at night they carry further and brighter")]
        public Light2D[] Lanterns;
        public float LanternNightGain = 1.6f, LanternNightReach = 1.55f;
        [Tooltip("Lit windows across the town in the High Parapet vista: shown only while the painted vista is (VistaPainting). Rebuilt from VistaWindows when the scene starts")]
        public SpriteRenderer VistaPainting;
        public SpriteRenderer[] VistaGlows;
        public float[] VistaGlowAlpha;
        int[] vistaBreath;      // each vista light's window (its candle breath), -1 for the warm air over a cluster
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
        [Tooltip("Comma on the press's stack (her drawing and its still): by day only")]
        public SpriteRenderer[] CommaDay;
        [Tooltip("Comma asleep on the warm threshold of the Door of the Kiln: by night only (the Night mandate: 'Comma by the warm kiln')")]
        public SpriteRenderer CommaNight;
        [Tooltip("The day's particles: sunlit motes, petals, sawdust and sparks stop at night (keep 0); chimney smoke thins (keep 0..1)")]
        public ParticleSystem[] Quiet;
        public float[] QuietKeep;

        public static NightOfTheBasin Instance { get; private set; }
        /// <summary>QA: shooting stars shown since play began, and whether one is crossing now.</summary>
        public int StreaksShown { get; private set; }
        public bool StreakActive => streakT >= 0f;
        /// <summary>The moon's age tonight (0 new, 0.5 full, 1 new again) and how much of it is lit (0..1).</summary>
        public float MoonAge { get; private set; }
        public float MoonLit => 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * MoonAge);
        /// <summary>The meteor shower the sky is in tonight ("" none) and how strong it is (1 at its peak).</summary>
        public string Shower { get; private set; } = "";
        public float ShowerActivity { get; private set; }
        /// <summary>QA: shooting stars that belonged to a shower.</summary>
        public int ShowerStreaks { get; private set; }
        /// <summary>QA: shooting stars that answered the children resting under the night sky (8 Dec 2026).</summary>
        public int Wishes { get; private set; }
        bool wishAsked;

        /// <summary>The children have stopped to look up at the night: the sky sends one shooting star a moment later, unless
        /// one is already crossing. Never under Reduced Motion (the sky shows none then), never by day.</summary>
        public void AskForAWish() { wishAsked = true; }

        LightFlicker[] lanternFlick;         // each lantern's flame (it sets the light every frame; the night scales it there)

        // ---- the lamplighter (8 Dec 2026; docs/STORY.md: "Never named, always on time") ---------------------------------
        // when night falls during play, the street's lanterns (and the pools and glows that are theirs) do not all brighten
        // at once: they catch one after another along the street, from the left of the view eastward, at a walking
        // lamplighter's pace, each with a small flare as the wick takes. Windows are the residents' own and are left alone.
        const float RoundSpeed = 7f;         // metres of street a second
        float[] lampX, poolX, glowX, lampR, poolR, glowR;
        bool[] poolLamp, glowLamp;
        float roundStart = -1f, roundFromX, roundToX, firstNightLook = -1f;
        bool nightWasLow;
        /// <summary>QA: lamplighter rounds walked since play began, and whether one is under way.</summary>
        public int LampRounds { get; private set; }
        public bool LampRoundRunning => roundStart >= 0f;
        float[] commaDayA;                   // the press's Comma's authored alphas (the night only ever scales them)
        SpriteRenderer[] retireSr, retireStill;
        float[] retireA, retireStillA;      // their authored alphas: by day exactly these (the night only ever scales them)
        float[] quietRate, quietGlow; ParticleSystemRenderer[] quietR; Color[] quietColor; MaterialPropertyBlock mpb;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int BaseColorId = Shader.PropertyToID("_Color");
        SpriteRenderer[][] dayRenderers;
        float[][] dayAlpha;
        float lastApplied = -1f, nextStreak = -1f, streakT = -1f, streakSpeed = 1f, skyCheckedAt = -1e9f, moonShow = 1f;
        MaterialPropertyBlock moonMpb;
        static readonly int PhaseId = Shader.PropertyToID("_Phase"), MoonWorldId = Shader.PropertyToID("_OchreMoonWorld");
        static readonly int NightTexId = Shader.PropertyToID("_NightTex");
        static readonly int[] NightCutIds = { Shader.PropertyToID("_NightCut0"), Shader.PropertyToID("_NightCut1"), Shader.PropertyToID("_NightCut2") };
        static readonly int[] NightAtIds = { Shader.PropertyToID("_NightAt0"), Shader.PropertyToID("_NightAt1"), Shader.PropertyToID("_NightAt2") };
        static readonly int AirYId = Shader.PropertyToID("_OchreNightAirY"), NightStreetId = Shader.PropertyToID("_OchreNightStreet"), SkyOriginId = Shader.PropertyToID("_OchreSkyOrigin");
        static readonly int[] AirIds = { Shader.PropertyToID("_OchreNightAir0"), Shader.PropertyToID("_OchreNightAir1"), Shader.PropertyToID("_OchreNightAir2"), Shader.PropertyToID("_OchreNightAir3") };
        float[] groupLife;
        Vector3 streakFrom, streakTo;
        uint rng = 2654435761u;

        float Rand() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }

        void OnEnable() { Instance = this; }
        void OnDisable()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalVector(AirYId, Vector4.zero); Shader.SetGlobalVector(MoonWorldId, Vector4.zero);
        }

        /// <summary>The night sky's colour down its height, where the wash hangs in the world now (it travels with the sky
        /// plane): every far thing's night air (Shaders/NightAir.hlsl).</summary>
        void PublishAir()
        {
            if (Wash == null || AirStops == null || AirStops.Length < 4) { Shader.SetGlobalVector(AirYId, Vector4.zero); return; }
            var b = Wash.bounds;
            Shader.SetGlobalFloat(NightStreetId, street);
            if (Wash.transform.parent != null) Shader.SetGlobalVector(SkyOriginId, Wash.transform.parent.position);   // the stars' cloud mask rides with the sky
            for (int i = 0; i < 4; i++) Shader.SetGlobalColor(AirIds[i], AirStops[i]);
            Shader.SetGlobalVector(AirYId, new Vector4(b.max.y, b.min.y, 1f, 0f));
        }

        void Start()
        {
            BuildVistaWindows();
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
            int nl = Lanterns != null ? Lanterns.Length : 0;
            lanternFlick = new LightFlicker[nl];
            for (int i = 0; i < nl; i++) if (Lanterns[i] != null) lanternFlick[i] = Lanterns[i].GetComponent<LightFlicker>();
            lampX = new float[nl]; lampR = new float[nl];
            for (int i = 0; i < nl; i++) { lampX[i] = Lanterns[i] != null ? Lanterns[i].transform.position.x : 0f; lampR[i] = 1f; }
            int nPool = Pools != null ? Pools.Length : 0, nGlow = Glows != null ? Glows.Length : 0;
            poolX = new float[nPool]; poolR = new float[nPool]; poolLamp = new bool[nPool];
            glowX = new float[nGlow]; glowR = new float[nGlow]; glowLamp = new bool[nGlow];
            for (int i = 0; i < nPool; i++) { poolR[i] = 1f; if (Pools[i] == null) continue; poolX[i] = Pools[i].transform.position.x; poolLamp[i] = NearALantern(poolX[i]); }
            for (int i = 0; i < nGlow; i++) { glowR[i] = 1f; if (Glows[i] == null) continue; glowX[i] = Glows[i].bounds.center.x; glowLamp[i] = NearALantern(glowX[i]); }
            int nc = CommaDay != null ? CommaDay.Length : 0;
            commaDayA = new float[nc];
            for (int i = 0; i < nc; i++) commaDayA[i] = CommaDay[i] != null ? CommaDay[i].color.a : 1f;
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
            quietRate = new float[q]; quietGlow = new float[q]; quietR = new ParticleSystemRenderer[q]; quietColor = new Color[q];
            for (int i = 0; i < q; i++)
            {
                if (Quiet[i] == null) continue;
                quietRate[i] = Quiet[i].emission.rateOverTimeMultiplier;
                quietR[i] = Quiet[i].GetComponent<ParticleSystemRenderer>();
                var m = quietR[i] != null ? quietR[i].sharedMaterial : null;
                quietGlow[i] = m != null && m.HasProperty(IntensityId) ? m.GetFloat(IntensityId) : -1f;
                quietColor[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }
            int ng = GroupLives != null ? GroupLives.Length : 0;
            groupLife = new float[ng]; for (int i = 0; i < ng; i++) groupLife[i] = 1f;
            ReadSky();
            BindPlateSkies();
            Apply(SceneLighting.Night, true);
        }

        /// <summary>Each plate's night paint onto its renderer (its own property block, beside the mip bias and the facade
        /// relief, which read theirs first as this does). The atlas is filtered as its plate is (a painted plane: trilinear,
        /// half a mip sharper, ParallaxLayer's own rule; a smaller sprite: its own filter), so the swap never shows a seam.</summary>
        void BindPlateSkies()
        {
            if (PlateSkies == null) return;
            var block = new MaterialPropertyBlock();
            foreach (var p in PlateSkies)
            {
                if (p == null || p.Plate == null || p.Atlas == null) continue;
                var pt = p.Plate.sprite != null ? p.Plate.sprite.texture : null;
                bool plane = pt != null && pt.width >= 2048 && pt.mipmapCount > 1;
                p.Atlas.filterMode = plane ? FilterMode.Trilinear : (pt != null ? pt.filterMode : FilterMode.Bilinear);
                p.Atlas.mipMapBias = plane ? ParallaxLayer.PlateMipBias : (pt != null ? pt.mipMapBias : 0f);
                p.Plate.GetPropertyBlock(block);
                block.SetTexture(NightTexId, p.Atlas);
                for (int k = 0; k < 3; k++)
                {
                    bool has = p.Cuts != null && p.At != null && k < p.Cuts.Length && k < p.At.Length;
                    block.SetVector(NightCutIds[k], has ? p.Cuts[k] : Vector4.zero);
                    block.SetVector(NightAtIds[k], has ? p.At[k] : Vector4.zero);
                }
                p.Plate.SetPropertyBlock(block);
            }
        }

        // ---- tonight's sky: the real moon and the real meteor showers --------------------------------------------------

        /// <summary>The moon's age (0..1 of a synodic month) at a moment: a mean new moon (6 Jan 2000, 18:14 UTC) and the
        /// mean synodic month; within about half a day of the true phase, which the eye cannot tell.</summary>
        public static float MoonAgeAt(System.DateTime utc)
        {
            const double Synodic = 29.530588853;
            double days = (utc - new System.DateTime(2000, 1, 6, 18, 14, 0, System.DateTimeKind.Utc)).TotalDays;
            double a = days / Synodic;
            return (float)(a - System.Math.Floor(a));
        }

        struct MeteorShower { public string Name; public int Month, Day; public float Width, Gain, Speed; public Vector2 Radiant; }
        // the year's strong showers: peak (month, day), how many days either side it runs (a Gaussian width), how much it
        // adds to the sky's own sporadic meteors at its peak, how fast its meteors are (Geminids slow, Leonids very fast),
        // and where its radiant sits relative to the view (viewport, above the top for most: they rain down and outward)
        static readonly MeteorShower[] Showers =
        {
            new MeteorShower { Name = "Quadrantids", Month = 1, Day = 3, Width = 0.7f, Gain = 5f, Speed = 1.05f, Radiant = new Vector2(0.22f, 1.35f) },
            new MeteorShower { Name = "Lyrids", Month = 4, Day = 22, Width = 1.2f, Gain = 1.5f, Speed = 1.1f, Radiant = new Vector2(0.78f, 1.30f) },
            new MeteorShower { Name = "Eta Aquariids", Month = 5, Day = 6, Width = 3.0f, Gain = 2.5f, Speed = 1.3f, Radiant = new Vector2(0.92f, 1.05f) },
            new MeteorShower { Name = "Perseids", Month = 8, Day = 12, Width = 2.5f, Gain = 7f, Speed = 1.3f, Radiant = new Vector2(0.86f, 1.40f) },
            new MeteorShower { Name = "Orionids", Month = 10, Day = 21, Width = 2.5f, Gain = 2.5f, Speed = 1.35f, Radiant = new Vector2(0.12f, 1.15f) },
            new MeteorShower { Name = "Leonids", Month = 11, Day = 17, Width = 1.0f, Gain = 1.5f, Speed = 1.5f, Radiant = new Vector2(0.30f, 1.20f) },
            new MeteorShower { Name = "Geminids", Month = 12, Day = 14, Width = 1.6f, Gain = 8f, Speed = 0.85f, Radiant = new Vector2(0.18f, 1.45f) },
            new MeteorShower { Name = "Ursids", Month = 12, Day = 22, Width = 0.7f, Gain = 1.5f, Speed = 0.8f, Radiant = new Vector2(0.50f, 1.55f) },
        };
        int showerIdx = -1;

        void ReadSky()
        {
            var now = System.DateTime.UtcNow;
            var forced = LaunchArgs.Value("ochre-moon-age");                // QA stills: a fixed phase (0..1)
            MoonAge = forced != null && float.TryParse(forced, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)
                ? Mathf.Repeat(f, 1f) : MoonAgeAt(now);
            // a moon within a day and a half of new is lost in the sun's glare: it is not in the night sky at all
            moonShow = Mathf.Clamp01((MoonLit - 0.015f) / 0.02f);
            if (Moon != null && RealMoon)
            {
                moonMpb ??= new MaterialPropertyBlock();
                Moon.GetPropertyBlock(moonMpb); moonMpb.SetFloat(PhaseId, MoonAge); Moon.SetPropertyBlock(moonMpb);
            }
            // the showers: the strongest one active tonight
            var forcedShower = LaunchArgs.Value("ochre-meteor-shower");     // QA: a shower's name at its peak
            showerIdx = ShowerIndex(now, forcedShower, out float act);
            ShowerActivity = act; Shower = showerIdx >= 0 ? Showers[showerIdx].Name : "";
        }

        /// <summary>The meteor shower active at a moment ("" if none) and how strong it is (1 at its peak).</summary>
        public static string ShowerOn(System.DateTime utc, out float activity)
        {
            int i = ShowerIndex(utc, null, out activity);
            return i >= 0 ? Showers[i].Name : "";
        }

        // today's distance (days) from each shower's peak; the one adding most meteors counts (a trace under 2 % is none)
        static int ShowerIndex(System.DateTime utc, string forced, out float activity)
        {
            int best = -1; activity = 0f; float bestAdd = 0f;
            for (int i = 0; i < Showers.Length; i++)
            {
                var sh = Showers[i];
                float act;
                if (forced != null) act = forced == sh.Name ? 1f : 0f;
                else
                {
                    var peak = new System.DateTime(utc.Year, sh.Month, sh.Day, 0, 0, 0, System.DateTimeKind.Utc);
                    double d = (utc - peak).TotalDays;
                    if (d > 182.6) d -= 365.25; else if (d < -182.6) d += 365.25;      // the nearer peak, this year or the next
                    act = Mathf.Exp(-(float)(d * d) / (sh.Width * sh.Width));
                }
                if (act > 0.02f && act * sh.Gain > bestAdd) { best = i; activity = act; bestAdd = act * sh.Gain; }
            }
            return best;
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
            // the lamps' own weight: the night, or the dusk (lamps are lit when the light goes amber; about half their night
            // glow then, a little under an overcast sky, none in the morning or the golden afternoon)
            float lamp = Mathf.Max(w, Mathf.Clamp01((SceneLighting.Hearth - 1.05f) / 0.5f) * 0.45f);
            bool round = LampRound(lamp, LiveClock.Time, SettingsService.Current != null && SettingsService.Current.ReducedMotion);
            if (round || Mathf.Abs(lamp - lastLamp) > 0.001f || (lamp == 0f && lastLamp != 0f)) ApplyLanterns(lamp);
            Apply(w, streetChanged || round);
            ApplyComma(w);
            if (streetChanged && Glows != null && w <= 0.002f) for (int i = 0; i < Glows.Length; i++) Alpha(Glows[i], 0f);
            float now = LiveClock.Time;
            bool calm = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            if (now - skyCheckedAt > 60f) { skyCheckedAt = now; ReadSky(); lastApplied = -1f; }
            if (w > 0.002f)
            {
                var cam = Camera.main;
                if (Moon != null && cam != null)
                {
                    // High Parapet frames the radiant crescent cleanly in open starry sky between King and Queen (Midnight Watch Over the Aqueduct)
                    var mv = street < 0.5f ? new Vector2(0.495f, 0.885f) : MoonViewport;
                    var mp = cam.ViewportToWorldPoint(new Vector3(mv.x, mv.y, 10f));
                    Moon.transform.position = new Vector3(mp.x, mp.y, Moon.transform.position.z);
                    // the stars behind the moon's disk are hidden (NightGlow, the stars' material): its centre and radius
                    float r = RealMoon && moonShow > 0.5f ? Moon.bounds.extents.y * 0.5f : 0f;
                    Shader.SetGlobalVector(MoonWorldId, new Vector4(mp.x, mp.y, r, 0f));
                }
                PublishAir();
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
                Shader.SetGlobalVector(MoonWorldId, Vector4.zero);
                Shader.SetGlobalVector(AirYId, Vector4.zero);
            }
            // the vista's windows light with the street's lamps: about half their night glow at dusk, all of it at night
            VistaLights(lamp, now, calm);
        }

        /// <summary>Comma goes from the press's stack to the warm step of the Door of the Kiln, a step behind the light (no
        /// moment with two cats): the press's fades out in the first half of the fall, the kiln's comes in the second. Both are
        /// scaled by whether she is in the street at all (CommaCat.Presence: Chapter 1 takes her down the hatch). Every frame,
        /// so her going and coming back are seen at any hour; Alpha writes nothing when nothing changed.</summary>
        void ApplyComma(float w)
        {
            float here = Mathf.Clamp01(CommaCat.Presence);
            if (CommaDay != null)
                for (int i = 0; i < CommaDay.Length; i++) Alpha(CommaDay[i], commaDayA[i] * Mathf.Clamp01(1f - 2f * w) * here);
            Alpha(CommaNight, Mathf.Clamp01(2f * w - 1f) * here);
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
            Alpha(Moon, w * (RealMoon ? moonShow : 1f));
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
                        Pools[i].intensity = PoolIntensity[i] * w * street * Life(PoolGroup, i) * poolR[i];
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
                    if (keep <= 0f)
                    {   // the ones in the air die out naturally, and their light goes with the sun (round 3: sunlit bokeh
                        // discs lingered for seconds as pale circles in the night sky)
                        bool on = w < 0.5f; if (em.enabled != on) em.enabled = on;
                        if (quietGlow[i] >= 0f && quietR[i] != null)
                        {
                            mpb ??= new MaterialPropertyBlock();
                            quietR[i].GetPropertyBlock(mpb); mpb.SetFloat(IntensityId, quietGlow[i] * (1f - w)); quietR[i].SetPropertyBlock(mpb);
                        }
                        continue;
                    }
                    em.rateOverTimeMultiplier = quietRate[i] * Mathf.Lerp(1f, keep, w);
                    if (quietR[i] != null)
                    {   // chimney smoke dims into quiet dark nocturnal slate wisps (never bright white daytime puffs against midnight sky)
                        mpb ??= new MaterialPropertyBlock();
                        quietR[i].GetPropertyBlock(mpb);
                        if (quietGlow[i] >= 0f) mpb.SetFloat(IntensityId, quietGlow[i] * Mathf.Lerp(1f, keep * 0.45f, w));
                        var dc = quietColor[i];
                        var nc = new Color(dc.r * 0.28f, dc.g * 0.34f, dc.b * 0.50f, dc.a * 0.42f);
                        mpb.SetColor(BaseColorId, Color.Lerp(dc, nc, w));
                        quietR[i].SetPropertyBlock(mpb);
                    }
                }
        }

        /// <summary>The town's windows seen from the High Parapet: warm, each with its own slow candle breath, only while
        /// the painted vista is on screen (it is off on the street, where its plane is not in view). The warm air over
        /// each lit cluster breathes slower and less.</summary>
        void VistaLights(float w, float now, bool calm)
        {
            if (VistaGlows == null) return;
            bool shown = VistaPainting != null && VistaPainting.enabled && VistaPainting.gameObject.activeInHierarchy;
            for (int i = 0; i < VistaGlows.Length; i++)
            {
                var g = VistaGlows[i]; if (g == null) continue;
                float a = VistaGlowAlpha != null && i < VistaGlowAlpha.Length ? VistaGlowAlpha[i] : 0.5f;
                int wi = vistaBreath != null && i < vistaBreath.Length ? vistaBreath[i] : i / 3;
                float breath = calm ? 1f
                    : wi < 0 ? 0.94f + 0.06f * Mathf.Sin(now * 0.35f + i * 1.3f)
                    : 0.88f + 0.12f * Mathf.Sin(now * (1.2f + 0.21f * (wi % 5)) + wi * 2.17f);
                Alpha(g, shown ? w * a * breath : 0f);
            }
        }

        static readonly Color VistaSpill = new Color(1.00f, 0.56f, 0.20f, 0f), VistaPane = new Color(1.00f, 0.72f, 0.30f, 0f),
                              VistaCore = new Color(1.00f, 0.90f, 0.62f, 0f), VistaHaze = new Color(1.00f, 0.62f, 0.28f, 0f);

        /// <summary>The vista's lights, built from <see cref="VistaWindows"/> over whatever the scene baked (10 Dec 2026: the
        /// baked list missed its windows; building here puts the right ones in without a rebake). Three shells a window as
        /// before (warm spill on the plaster, amber pane, cream heart), brighter than the first pass, and a faint warm air
        /// over each lit cluster of houses. The look (the glow and pane drawings, the additive material) is taken from the
        /// lights the scene already has; with none to copy, the baked lights stay as they are.</summary>
        void BuildVistaWindows()
        {
            if (!Application.isPlaying || VistaPainting == null || VistaPainting.sprite == null) return;
            SpriteRenderer spillLook = null, paneLook = null;
            FindLooks(VistaGlows, ref spillLook, ref paneLook);
            FindLooks(Glows, ref spillLook, ref paneLook);
            if (spillLook == null || paneLook == null) return;
            if (VistaGlows != null) for (int i = 0; i < VistaGlows.Length; i++) if (VistaGlows[i] != null) Destroy(VistaGlows[i].gameObject);

            var sp = VistaPainting.sprite;
            float ppm = sp.pixelsPerUnit, k = sp.rect.width / VistaWindows.PaintW, top = sp.rect.height;
            Vector2 o = sp.bounds.min;
            var mat = spillLook.sharedMaterial;
            var p = VistaWindows.Panes; var hz = VistaWindows.Haze;
            int nw = VistaWindows.Count, nh = hz.Length / 4, n = nw * 3 + nh, j = 0;
            VistaGlows = new SpriteRenderer[n]; VistaGlowAlpha = new float[n]; vistaBreath = new int[n];
            for (int c = 0; c < nh; c++)
            {
                var at = new Vector3(o.x + hz[c * 4] * k / ppm, o.y + (top - hz[c * 4 + 1] * k) / ppm, 0f);
                var size = new Vector2(hz[c * 4 + 2] * 1.25f, hz[c * 4 + 3] * 1.35f) * (k / ppm);
                Shell(j++, -1, spillLook.sprite, mat, at, size, VistaHaze, 0.12f, "Night (vista warm air)");
            }
            for (int i = 0; i < nw; i++)
            {
                int b = i * 4;
                bool far = p[b + 2] < VistaWindows.FarBelow;
                var at = new Vector3(o.x + p[b] * k / ppm, o.y + (top - p[b + 1] * k) / ppm, 0f);
                var size = new Vector2(Mathf.Max(p[b + 2], VistaWindows.MinW), Mathf.Max(p[b + 3], VistaWindows.MinH)) * (k / ppm);
                Shell(j++, i, spillLook.sprite, mat, at, new Vector2(size.x * 4.6f, size.y * 3.2f), VistaSpill, far ? 0.34f : 0.46f, "Night (vista window spill)");
                Shell(j++, i, paneLook.sprite, mat, at, size * 1.1f, VistaPane, far ? 0.62f : 0.80f, "Night (vista window)");
                Shell(j++, i, paneLook.sprite, mat, at, size * 0.7f, VistaCore, far ? 0.70f : 0.90f, "Night (vista window core)");
            }
        }

        static void FindLooks(SpriteRenderer[] from, ref SpriteRenderer spill, ref SpriteRenderer pane)
        {
            if (from == null) return;
            for (int i = 0; i < from.Length && (spill == null || pane == null); i++)
            {
                var g = from[i]; if (g == null || g.sprite == null || g.sharedMaterial == null) continue;
                if (spill == null && g.sprite.name.StartsWith("glow", System.StringComparison.Ordinal)) spill = g;
                else if (pane == null && g.sprite.name.StartsWith("window", System.StringComparison.Ordinal)) pane = g;
            }
        }

        void Shell(int j, int window, Sprite s, Material mat, Vector3 at, Vector2 size, Color col, float alpha, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(VistaPainting.transform, false);
            go.transform.localPosition = at;
            var b = s.bounds.size;
            go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sharedMaterial = mat;
            sr.sortingLayerID = VistaPainting.sortingLayerID; sr.sortingOrder = VistaPainting.sortingOrder + 1;
            sr.color = col; sr.enabled = false;
            VistaGlows[j] = sr; VistaGlowAlpha[j] = alpha; vistaBreath[j] = window;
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

        float lastLamp = -1f;
        void ApplyLanterns(float lamp)
        {
            lastLamp = lamp;
            if (lanternFlick == null) return;
            for (int i = 0; i < lanternFlick.Length; i++)
                if (lanternFlick[i] != null)
                {   // exactly 1 in the morning and the golden afternoon (lamp 0)
                    float lw = lamp * (lampR != null && i < lampR.Length ? lampR[i] : 1f);
                    lanternFlick[i].NightGain = lw <= 0f ? 1f : 1f + (LanternNightGain - 1f) * lw;
                    lanternFlick[i].NightReach = lw <= 0f ? 1f : 1f + (LanternNightReach - 1f) * Mathf.Min(1f, lw);
                }
        }

        bool NearALantern(float x)
        {
            if (lampX == null) return false;
            for (int k = 0; k < lampX.Length; k++) if (Lanterns[k] != null && Mathf.Abs(lampX[k] - x) < 1.5f) return true;
            return false;
        }

        /// <summary>A lamp's share of the night a moment u (s) after the lamplighter reached it: nothing before, the wick
        /// taking in a third of a second with a flare of a quarter more light, settled by 1.2 s.</summary>
        static float Catch(float u)
        {
            if (u <= 0f) return 0f;
            if (u >= 1.2f) return 1f;
            float t = Mathf.Clamp01(u / 0.35f), taking = t * t * (3f - 2f * t);
            float d = (u - 0.45f) / 0.25f;
            return taking * (1f + 0.25f * Mathf.Exp(-d * d));
        }

        /// <summary>The lamplighter's round: starts when the night begins to fall during play (never on a street that loads
        /// already in the night, never under Reduced Motion), walks the street, and ends with every lamp at its full share.
        /// True while it changes the lights (the night is then applied every frame).</summary>
        bool LampRound(float w, float now, bool calm)
        {
            if (lampR == null) return false;
            if (firstNightLook < 0f) { firstNightLook = now; nightWasLow = w < 0.03f; }
            if (w < 0.03f) { nightWasLow = true; return EndRound(); }
            if (calm) return EndRound();
            if (nightWasLow && roundStart < 0f)
            {
                nightWasLow = false;
                var cam = Camera.main;
                float half = cam != null ? cam.orthographicSize * cam.aspect : 0f;
                roundFromX = cam != null ? cam.transform.position.x - half - 1f : float.MinValue;
                // only the lamps in view are lit one by one; those beyond it are already lit when you get there
                roundToX = cam != null ? cam.transform.position.x + half + 1f : float.MinValue;
                roundStart = now; LampRounds++;
                Debug.Log("[Ochrebound] night: the lamplighter's round, one lamp after another along the street");
            }
            if (roundStart < 0f) return false;
            float front = roundFromX + (now - roundStart) * RoundSpeed;
            bool done = true;
            for (int i = 0; i < lampR.Length; i++) { float u = lampX[i] > roundToX ? 9f : (front - lampX[i]) / RoundSpeed; lampR[i] = Catch(u); done &= u >= 1.2f; }
            for (int i = 0; i < poolR.Length; i++) { if (!poolLamp[i]) continue; float u = poolX[i] > roundToX ? 9f : (front - poolX[i]) / RoundSpeed; poolR[i] = Catch(u); done &= u >= 1.2f; }
            for (int i = 0; i < glowR.Length; i++) { if (!glowLamp[i]) continue; float u = glowX[i] > roundToX ? 9f : (front - glowX[i]) / RoundSpeed; glowR[i] = Catch(u); done &= u >= 1.2f; }
            if (done) EndRound();
            return true;
        }

        bool EndRound()
        {
            if (roundStart < 0f) return false;
            roundStart = -1f;
            for (int i = 0; i < lampR.Length; i++) lampR[i] = 1f;
            for (int i = 0; i < poolR.Length; i++) poolR[i] = 1f;
            for (int i = 0; i < glowR.Length; i++) glowR[i] = 1f;
            return true;
        }

        float Life(int[] groups, int i) => groups != null && i < groups.Length && groupLife != null && groups[i] >= 0 && groups[i] < groupLife.Length ? groupLife[groups[i]] : 1f;

        /// <summary>Life behind the windows (round 2): now and then someone crosses in front of the lamp (the window dims
        /// for a breath and comes back), and now and then a lamp is put out and, after a while, lit again; each window on
        /// its own clock, never all at once. Embers and lanterns keep burning. Under Reduced Motion the windows hold steady.</summary>
        void WindowLife(float now, bool calm)
        {
            if (groupLife == null) return;
            for (int k = 0; k < groupLife.Length; k++)
            {
                if (calm || GroupLives == null || GroupLives[k] < 0.5f) { groupLife[k] = 1f; continue; }
                float period = 17f + 4.3f * (k % 5) + 1.7f * (k % 3);
                float tp = Mathf.Repeat(now + k * 7.31f, period);
                float pass = tp < 1.6f ? Mathf.Sin(tp / 1.6f * Mathf.PI) : 0f;                     // a figure crossing the lamp
                float dip = 1f - 0.5f * pass * pass;
                float p2 = 150f + 29f * (k % 7);
                float t2 = Mathf.Repeat(now + k * 53.9f, p2);
                float dark = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t2 / 1.8f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((34f - t2) / 2.4f));   // out for half a minute
                groupLife[k] = dip * (1f - 0.9f * dark);
            }
        }

        void Flicker(float w, float now, bool calm)
        {
            if (Glows == null) return;
            WindowLife(now, calm);
            for (int i = 0; i < Glows.Length; i++)
            {
                if (Glows[i] == null) continue;
                float ph = GlowPhase != null && i < GlowPhase.Length ? GlowPhase[i] : i * 1.618f;
                int k = Mathf.RoundToInt(ph / 1.618f);
                float f = calm ? 1f : 0.90f + 0.06f * Mathf.Sin(now * (2.1f + 0.37f * (k % 5)) + ph) + 0.04f * Mathf.Sin(now * (5.3f + 0.6f * (k % 3)) + ph * 2.3f);
                Alpha(Glows[i], GlowAlpha[i] * w * f * street * Life(GlowGroup, i) * glowR[i]);
            }
            if (Pools != null && w * street > 0.002f)
                for (int i = 0; i < Pools.Length; i++)
                    if (Pools[i] != null) Pools[i].intensity = PoolIntensity[i] * w * street * Life(PoolGroup, i) * poolR[i];
        }

        void Shooting(float w, float now, bool calm)
        {
            if (Streak == null) return;
            if (calm || w < 0.85f) { wishAsked = false; if (streakT >= 0f) { streakT = -1f; Alpha(Streak, 0f); } return; }
            if (wishAsked)
            {   // a beat after they settle, as if the sky had been waiting for someone to look
                wishAsked = false;
                if (streakT < 0f) { nextStreak = now + Mathf.Lerp(1.4f, 2.2f, Rand()); Wishes++; Ochrebound.Game.Menu.FieldLedger.Witness("wish"); Debug.Log("[Ochrebound] night: a shooting star for the children looking up"); }
            }
            // a shower adds its meteors to the sky's own: at the Geminids' peak about one every five to nine seconds
            float rate = 1f + (showerIdx >= 0 ? Showers[showerIdx].Gain * ShowerActivity : 0f);
            if (nextStreak < 0f) nextStreak = now + Mathf.Lerp(2.5f, 6.5f, Rand()) / Mathf.Sqrt(rate);     // graceful shooting stars arrive soon after night falls
            if (streakT < 0f && now >= nextStreak)
            {
                var cam = Camera.main;
                if (cam == null) return;
                streakT = 0f; StreaksShown++;
                float vx = StreakArea.x + Rand() * StreakArea.width, vy = StreakArea.y + Rand() * StreakArea.height;
                var wp = cam.ViewportToWorldPoint(new Vector3(vx, vy, 10f));
                Vector3 wEnd;
                bool member = showerIdx >= 0 && Rand() < Showers[showerIdx].Gain * ShowerActivity / rate;
                if (member)
                {   // a shower's meteors all fly away from its radiant
                    var rp = cam.ViewportToWorldPoint(new Vector3(Showers[showerIdx].Radiant.x, Showers[showerIdx].Radiant.y, 10f));
                    var d = new Vector2(wp.x - rp.x, wp.y - rp.y).normalized;
                    wEnd = wp + new Vector3(d.x, d.y, 0f) * StreakLength * Mathf.Lerp(0.7f, 1.1f, Rand());
                    streakSpeed = Showers[showerIdx].Speed; ShowerStreaks++;
                }
                else
                {
                    float dir = vx > 0.5f ? -1f : 1f, slope = Mathf.Lerp(0.18f, 0.42f, Rand());   // a sporadic one crosses toward the middle of the view
                    wEnd = wp + new Vector3(dir * StreakLength, -slope * StreakLength, 0f);
                    streakSpeed = 1f;
                }
                var par = Streak.transform.parent;
                var lp = par != null ? par.InverseTransformPoint(wp) : wp; var le = par != null ? par.InverseTransformPoint(wEnd) : wEnd;
                streakFrom = new Vector3(lp.x, lp.y, Streak.transform.localPosition.z);
                streakTo = new Vector3(le.x, le.y, Streak.transform.localPosition.z);
                Streak.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(streakTo.y - streakFrom.y, streakTo.x - streakFrom.x) * Mathf.Rad2Deg);
                nextStreak = now + Mathf.Lerp(StreakMinGap, StreakMaxGap, Rand()) / rate;
            }
            if (streakT >= 0f)
            {
                streakT += Mathf.Min(Time.deltaTime, 0.05f) * streakSpeed / 0.85f;      // 0.85 s across the sky (a shower's own speed)
                if (streakT >= 1f) { streakT = -1f; Alpha(Streak, 0f); return; }
                float e = 1f - (1f - streakT) * (1f - streakT);
                Streak.transform.localPosition = Vector3.Lerp(streakFrom, streakTo, e);
                Alpha(Streak, w * Mathf.Sin(streakT * Mathf.PI) * 0.95f);
            }
        }
    }
}
