using Ochrebound.Core.Settings;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// One sun for the whole frame (owner's Painterly 2D Environment Revamp, "shared scene lighting controller"): the
    /// lighting bible's numbers (art/spec/world/lighting_bible.json, copied in by the scene builder) drive the Global
    /// ambient light (blend style 0), the Global sun light (blend style 2, Multiply with Mask R: the painted world reads
    /// its sun term from its mask, Ishia and Kai have no mask and stand fully in the sun), the heroes' warm rim lights
    /// (both Ishia's and Kai's, tracking the children and the true solar azimuth across the full 64 m street), the
    /// camera-tracked directional key light for normal-mapped stone relief, the hearths' cohesive warmth, and the shader
    /// globals read by WorldLit, LightShaft, OchreShadowSystem, and CinemaPrint.
    /// Supports the five Hours of the Quarter (0 Golden Afternoon [authored default], 1 Early Morning, 2 Amber Dusk,
    /// 3 Silver Overcast, 4 Night), gliding smoothly across all lights, shafts, shadows, distant haze, and film stock.
    /// Night (master narrative, Act I Scene 3) is moonlight and shelter: a cool moon key, the children rimmed in cool light
    /// so they always read, every hearth and lamp carrying the warmth; <see cref="NightWeight"/> eases the rest of the
    /// night (sky, windows, the street going home, sound) in and out with the light.
    /// </summary>
    [ExecuteAlways]
    public sealed class SceneLighting : MonoBehaviour
    {
        public Light2D Ambient, Sun, Rim;
        public Color AmbientColor = new Color(0.50f, 0.52f, 0.76f);
        public Color SunColor = new Color(0.60f, 0.47f, 0.20f);
        public Color RimColor = new Color(1f, 0.80f, 0.52f);
        public Color HazeColor = new Color(0.95f, 0.87f, 0.76f);
        public Vector3 SunDirection = new Vector3(-0.655f, 0.459f, 0.6f);   // toward the sun: x right, y up, z to camera
        [Range(0, 2)] public float SunStrength = 1f, AmbientStrength = 1f;
        [Range(0, 2)] public float RimStrength = 0.55f;

        // Live Hour-of-the-Quarter lighting state read by LightShaft, OchreShadowSystem, and CinemaPrintFeature
        public Color ShaftTint { get; private set; } = new Color(1f, 0.88f, 0.66f);
        public float ShaftStrength { get; private set; } = 1f;
        public float ShaftAngleBias { get; private set; }
        public float ShadowSkew { get; private set; } = 0.62f;
        public float ShadowAlphaScale { get; private set; } = 1f;
        public Color ShadowCool { get; private set; } = new Color(0.22f, 0.20f, 0.30f);
        public Color ShadowHot { get; private set; } = new Color(0.36f, 0.22f, 0.16f);
        public float PrintWarmShift { get; private set; }
        public float PrintAirShift { get; private set; }
        public int CurrentHour => targetHour;
        /// <summary>How far into Night the quarter is (0 day .. 1 night), eased with the light: every night system reads it.</summary>
        public float NightWeight { get; private set; }
        /// <summary>The night weight wherever the scene lighting is (0 if none, as in tests and the editor's stills).</summary>
        public static float Night => Instance != null && Application.isPlaying ? Instance.NightWeight : 0f;
        /// <summary>How strongly the hearths glow in the current (eased) light: 1 by day, 1.55 at dusk, 2.1 at night.</summary>
        public static float Hearth => Instance != null && Application.isPlaying ? Instance.cur.HearthBoost : 1f;
        /// <summary>Distant nocturnal sheet lightning pulse (0..1, set by NightStorm; strictly 0 by day and under Reduced Motion).</summary>
        public static float LightningPulse;

        static readonly int SunId = Shader.PropertyToID("_OchreSunColor");
        static readonly int SunDirId = Shader.PropertyToID("_OchreSunDir");
        static readonly int HazeId = Shader.PropertyToID("_OchreHazeColor");
        static readonly int HazeShiftId = Shader.PropertyToID("_OchreHazeShift");
        static readonly int NightId = Shader.PropertyToID("_OchreNight");   // 0 day .. 1 night: the plane bands' lift and haze follow it
        static readonly int RimId = Shader.PropertyToID("_OchreRimColor");
        static readonly int Hearth0Id = Shader.PropertyToID("_OchreHearth0"), Hearth1Id = Shader.PropertyToID("_OchreHearth1"), Hearth2Id = Shader.PropertyToID("_OchreHearth2");
        static readonly int HearthCol0Id = Shader.PropertyToID("_OchreHearthCol0"), HearthCol1Id = Shader.PropertyToID("_OchreHearthCol1"), HearthCol2Id = Shader.PropertyToID("_OchreHearthCol2");
        static readonly int Heat0Id = Shader.PropertyToID("_OchreHeat0"), Heat1Id = Shader.PropertyToID("_OchreHeat1");
        static readonly int ReliefScaleId = Shader.PropertyToID("_OchreReliefScale"), HeatScaleId = Shader.PropertyToID("_OchreHeatScale");

        public static SceneLighting Instance { get; private set; }

        public static string HourName(int hour) => hour switch
        {
            GameSettings.SunMorning => "Early Morning",
            GameSettings.SunDusk => "Amber Dusk",
            GameSettings.SunOvercast => "Silver Overcast",
            GameSettings.SunNight => "Night",
            _ => "Golden Afternoon",
        };

        struct HourPreset
        {
            public Color Ambient, Sun, Rim, Haze, Shaft, ShadowCool, ShadowHot, KeyColor;
            public Vector3 SunDir;
            public float AmbientStr, SunStr, RimStr, KeyMul;
            public float ShaftStr, ShaftBias, ShadowSkew, ShadowAlpha;
            public float HazeShift, PrintWarm, PrintAir, HearthBoost;
        }

        // Authored Golden Afternoon values captured from the scene so default (SunHour = 0) stays 100% bit-identical
        bool capturedAuthored;
        HourPreset authored;
        HourPreset cur;
        int targetHour;

        // Dynamic scene light references (discovered once on play)
        Light2D keyLight, kaiRim, doorLight, forgeLight, ovenLight;
        LightFollow heroRimFollow;
        Transform kaiTarget;
        float keyBaseY = 12.61f, keyBaseIntensity = 0.16f;
        float kaiRimRatio = 1.09f;
        float doorBaseIntensity = -1f, forgeBaseIntensity = -1f, ovenBaseIntensity = -1f;
        float heroRimBaseOffsetX = -0.95f;
        bool lightsBound;

        void CaptureAuthored()
        {
            if (capturedAuthored) return;
            capturedAuthored = true;
            authored = new HourPreset
            {
                Ambient = AmbientColor, AmbientStr = AmbientStrength,
                Sun = SunColor, SunStr = SunStrength,
                Rim = RimColor, RimStr = RimStrength,
                Haze = HazeColor, HazeShift = 0f,
                SunDir = SunDirection,
                KeyColor = new Color(1f, 0.86f, 0.62f), KeyMul = 1f,
                Shaft = new Color(1f, 0.88f, 0.66f), ShaftStr = 1f, ShaftBias = 0f,
                ShadowSkew = 0.62f, ShadowAlpha = 1f,
                ShadowCool = new Color(0.22f, 0.20f, 0.30f), ShadowHot = new Color(0.36f, 0.22f, 0.16f),
                PrintWarm = 0f, PrintAir = 0f, HearthBoost = 1f,
            };
            cur = authored;
        }

        HourPreset PresetFor(int hour)
        {
            CaptureAuthored();
            switch (hour)
            {
                case GameSettings.SunMorning:
                    return new HourPreset
                    {
                        Ambient = new Color(0.56f, 0.58f, 0.82f), AmbientStr = 1.05f,
                        Sun = new Color(0.62f, 0.53f, 0.36f), SunStr = 0.92f,
                        Rim = new Color(1.00f, 0.90f, 0.76f), RimStr = 0.52f,
                        Haze = new Color(0.93f, 0.90f, 0.88f), HazeShift = 0.58f,
                        SunDir = new Vector3(0.58f, 0.50f, 0.64f),
                        KeyColor = new Color(1.00f, 0.92f, 0.80f), KeyMul = 0.95f,
                        Shaft = new Color(1.00f, 0.93f, 0.82f), ShaftStr = 0.92f, ShaftBias = -16f,
                        ShadowSkew = -0.56f, ShadowAlpha = 0.86f,
                        ShadowCool = new Color(0.20f, 0.23f, 0.36f), ShadowHot = new Color(0.34f, 0.24f, 0.20f),
                        PrintWarm = -0.35f, PrintAir = 0.22f, HearthBoost = 1.05f,
                    };
                case GameSettings.SunDusk:
                    return new HourPreset
                    {
                        Ambient = new Color(0.39f, 0.36f, 0.64f), AmbientStr = 0.94f,
                        Sun = new Color(0.68f, 0.38f, 0.14f), SunStr = 1.12f,
                        Rim = new Color(1.00f, 0.66f, 0.32f), RimStr = 0.78f,
                        Haze = new Color(0.94f, 0.74f, 0.58f), HazeShift = 0.64f,
                        SunDir = new Vector3(-0.84f, 0.25f, 0.48f),
                        KeyColor = new Color(1.00f, 0.66f, 0.34f), KeyMul = 1.25f,
                        Shaft = new Color(1.00f, 0.72f, 0.40f), ShaftStr = 1.26f, ShaftBias = 12f,
                        ShadowSkew = 1.06f, ShadowAlpha = 1.12f,
                        ShadowCool = new Color(0.17f, 0.14f, 0.28f), ShadowHot = new Color(0.42f, 0.20f, 0.12f),
                        PrintWarm = 0.85f, PrintAir = -0.08f, HearthBoost = 1.55f,
                    };
                case GameSettings.SunOvercast:
                    return new HourPreset
                    {
                        Ambient = new Color(0.60f, 0.62f, 0.74f), AmbientStr = 1.12f,
                        Sun = new Color(0.36f, 0.37f, 0.42f), SunStr = 0.58f,
                        Rim = new Color(0.86f, 0.88f, 0.94f), RimStr = 0.30f,
                        Haze = new Color(0.84f, 0.86f, 0.89f), HazeShift = 0.62f,
                        SunDir = new Vector3(-0.28f, 0.78f, 0.56f),
                        KeyColor = new Color(0.84f, 0.87f, 0.92f), KeyMul = 0.48f,
                        Shaft = new Color(0.92f, 0.93f, 0.96f), ShaftStr = 0.24f, ShaftBias = -6f,
                        ShadowSkew = 0.26f, ShadowAlpha = 0.52f,
                        ShadowCool = new Color(0.26f, 0.28f, 0.34f), ShadowHot = new Color(0.34f, 0.24f, 0.18f),
                        PrintWarm = -0.58f, PrintAir = -0.45f, HearthBoost = 1.30f,
                    };
                case GameSettings.SunNight:
                    // Luminous moonlit chiaroscuro (calibrated to Midnight Watch Over the Aqueduct):
                    // deep Prussian-cobalt sky, crisp silver-blue moonlight preserving stonework, roofs & foliage,
                    // glowing periwinkle-indigo valley mist, warm honey-amber street pools, and vivid moonlit children.
                    return new HourPreset
                    {
                        Ambient = new Color(0.28f, 0.43f, 0.94f), AmbientStr = 0.27f,
                        Sun = new Color(0.58f, 0.74f, 1.00f), SunStr = 0.38f,
                        Rim = new Color(0.84f, 0.92f, 1.00f), RimStr = 1.75f,
                        Haze = new Color(0.16f, 0.25f, 0.46f), HazeShift = 1.00f,
                        SunDir = new Vector3(0.58f, 0.72f, 0.38f),
                        KeyColor = new Color(0.58f, 0.74f, 1.00f), KeyMul = 0.52f,
                        Shaft = new Color(0.64f, 0.76f, 1.00f), ShaftStr = 0.0f, ShaftBias = -10f,
                        ShadowSkew = -0.40f, ShadowAlpha = 0.62f,
                        ShadowCool = new Color(0.038f, 0.075f, 0.195f), ShadowHot = new Color(0.08f, 0.07f, 0.15f),
                        PrintWarm = -0.22f, PrintAir = 0.06f, HearthBoost = 2.10f,
                    };
                default:
                    return authored;
            }
        }

        static HourPreset Lerp(in HourPreset a, in HourPreset b, float t) => new HourPreset
        {
            Ambient = Color.Lerp(a.Ambient, b.Ambient, t),
            AmbientStr = Mathf.Lerp(a.AmbientStr, b.AmbientStr, t),
            Sun = Color.Lerp(a.Sun, b.Sun, t),
            SunStr = Mathf.Lerp(a.SunStr, b.SunStr, t),
            Rim = Color.Lerp(a.Rim, b.Rim, t),
            RimStr = Mathf.Lerp(a.RimStr, b.RimStr, t),
            Haze = Color.Lerp(a.Haze, b.Haze, t),
            HazeShift = Mathf.Lerp(a.HazeShift, b.HazeShift, t),
            SunDir = Vector3.Lerp(a.SunDir, b.SunDir, t),
            KeyColor = Color.Lerp(a.KeyColor, b.KeyColor, t),
            KeyMul = Mathf.Lerp(a.KeyMul, b.KeyMul, t),
            Shaft = Color.Lerp(a.Shaft, b.Shaft, t),
            ShaftStr = Mathf.Lerp(a.ShaftStr, b.ShaftStr, t),
            ShaftBias = Mathf.Lerp(a.ShaftBias, b.ShaftBias, t),
            ShadowSkew = Mathf.Lerp(a.ShadowSkew, b.ShadowSkew, t),
            ShadowAlpha = Mathf.Lerp(a.ShadowAlpha, b.ShadowAlpha, t),
            ShadowCool = Color.Lerp(a.ShadowCool, b.ShadowCool, t),
            ShadowHot = Color.Lerp(a.ShadowHot, b.ShadowHot, t),
            PrintWarm = Mathf.Lerp(a.PrintWarm, b.PrintWarm, t),
            PrintAir = Mathf.Lerp(a.PrintAir, b.PrintAir, t),
            HearthBoost = Mathf.Lerp(a.HearthBoost, b.HearthBoost, t),
        };

        void OnEnable()
        {
            Instance = this;
            CaptureAuthored();
            if (Application.isPlaying)
            {
                targetHour = LaunchArgs.Automated ? GameSettings.SunAfternoon : (SettingsService.Current != null ? SettingsService.Current.SunHour : GameSettings.SunAfternoon);
                cur = PresetFor(targetHour);
                NightWeight = targetHour == GameSettings.SunNight ? 1f : 0f;
                Shader.SetGlobalFloat(NightId, NightWeight);
                SettingsService.Changed += OnSettingsDomains;
                BindSceneLights();
                ApplyPreset(cur);
            }
            else
            {
                Shader.SetGlobalFloat(HazeShiftId, 0f);
                Shader.SetGlobalFloat(NightId, 0f);
                Apply();
            }
        }

        void OnValidate() { if (!Application.isPlaying) Apply(); }

        void OnDisable()
        {
            if (Application.isPlaying) SettingsService.Changed -= OnSettingsDomains;
            Shader.SetGlobalFloat(HazeShiftId, 0f);
            Shader.SetGlobalFloat(NightId, 0f);
            Shader.SetGlobalVector(Hearth0Id, Vector4.zero); Shader.SetGlobalVector(Hearth1Id, Vector4.zero); Shader.SetGlobalVector(Hearth2Id, Vector4.zero);
            Shader.SetGlobalVector(Heat0Id, Vector4.zero); Shader.SetGlobalVector(Heat1Id, Vector4.zero);
            if (Instance == this) Instance = null;
        }

        /// <summary>Settings changed: acts only when its own domains did (the hour of the quarter).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.World)) != 0) OnSettingsChanged(); }

        void OnSettingsChanged()
        {
            if (LaunchArgs.Automated) return;
            targetHour = SettingsService.Current != null ? SettingsService.Current.SunHour : GameSettings.SunAfternoon;
        }

        void BindSceneLights()
        {
            if (lightsBound) return;
            lightsBound = true;
            if (Rim != null)
            {
                heroRimFollow = Rim.GetComponent<LightFollow>();
                if (heroRimFollow != null) heroRimBaseOffsetX = Mathf.Abs(heroRimFollow.Offset.x);
            }
            var keyGo = GameObject.Find("Key (afternoon sun, upper left)");
            if (keyGo != null)
            {
                keyLight = keyGo.GetComponent<Light2D>();
                keyBaseY = keyGo.transform.position.y;
                if (keyLight != null) keyBaseIntensity = keyLight.intensity;
            }
            var kaiRimGo = GameObject.Find("Kai rim (sun side)");
            if (kaiRimGo != null)
            {
                kaiRim = kaiRimGo.GetComponent<Light2D>();
                if (kaiRim != null && RimStrength > 1e-3f) kaiRimRatio = kaiRim.intensity / RimStrength;
            }
            foreach (var pc in FindObjectsByType<PlatformerController>(FindObjectsSortMode.None))
            {
                if (pc.GetComponent<Companion>() != null) { kaiTarget = pc.Visual != null ? pc.Visual : pc.transform; break; }
            }
            var dw = GameObject.Find("The Door's warmth");
            if (dw != null) { doorLight = dw.GetComponent<Light2D>(); if (doorLight != null) doorBaseIntensity = doorLight.intensity; }
            var ff = GameObject.Find("Forge fire");
            if (ff != null) { forgeLight = ff.GetComponent<Light2D>(); if (forgeLight != null) forgeBaseIntensity = forgeLight.intensity; }
            var of = GameObject.Find("Oven fire");
            if (of != null) { ovenLight = of.GetComponent<Light2D>(); if (ovenLight != null) ovenBaseIntensity = ovenLight.intensity; }
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (!lightsBound) BindSceneLights();
            var goal = PresetFor(targetHour);
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float blend = 1f - Mathf.Exp(-udt * 3.0f);
            cur = Lerp(cur, goal, blend);
            NightWeight = Mathf.Lerp(NightWeight, targetHour == GameSettings.SunNight ? 1f : 0f, blend);
            if (NightWeight < 1e-4f) NightWeight = 0f; else if (NightWeight > 0.9999f) NightWeight = 1f;
            Shader.SetGlobalFloat(NightId, NightWeight);
            ApplyPreset(cur);
            UpdateDynamicLights();
        }

        /// <summary>The hour's daylight against the authored afternoon's (1 there), for paint that carries its own light, such as the world
        /// round the title page. <paramref name="sun"/>: how far the paint stands in the sun, as the mask of the street's planes has it.
        /// The 2D lights are multiplied as they are written, so the ratio is taken of the written values. Night is not in it; paint
        /// takes the night from _OchreNight.</summary>
        public Color DayTint(float sun)
        {
            Color t = Color.white; if (!capturedAuthored) return t;
            for (int i = 0; i < 3; i++)
            {
                float a = authored.Ambient[i] * authored.AmbientStr + authored.Sun[i] * authored.SunStr * sun, b = cur.Ambient[i] * cur.AmbientStr + cur.Sun[i] * cur.SunStr * sun;
                t[i] = Mathf.Lerp(b / Mathf.Max(a, 1e-3f), 1f, NightWeight);
            }
            return t;
        }

        void UpdateDynamicLights()
        {
            float sunSide = Mathf.Clamp(cur.SunDir.x / 0.655f, -1f, 1f);
            // Track Camera.main with the directional key light so normal-mapped stone relief holds across all 64 m of the street
            var cam = Camera.main;
            if (keyLight != null && cam != null)
            {
                float targetX = cam.transform.position.x + cur.SunDir.x * 16f;
                float targetY = keyBaseY + (cur.SunDir.y - 0.459f) * 5.5f;
                keyLight.transform.position = new Vector3(targetX, targetY, keyLight.transform.position.z);
                keyLight.color = cur.KeyColor;
                keyLight.intensity = keyBaseIntensity * cur.KeyMul;
            }
            // Keep both Ishia's and Kai's sun-side rim lights aligned with the current solar azimuth across the full street
            if (heroRimFollow != null)
                heroRimFollow.Offset = new Vector2(sunSide * heroRimBaseOffsetX, heroRimFollow.Offset.y);
            if (kaiRim != null)
            {
                kaiRim.color = cur.Rim;
                kaiRim.intensity = cur.RimStr * kaiRimRatio;
                if (kaiTarget != null && kaiRim.transform.parent == null)
                {
                    var kp = kaiTarget.position;
                    kaiRim.transform.position = new Vector3(kp.x + sunSide * 0.85f, kp.y + 1.55f, kaiRim.transform.position.z);
                }
            }
            // Gentle hearth warmth: slow organic breath at the Door + StreetInspections E-pulse + Dusk/Overcast hearth boost
            float now = LiveClock.Time;
            bool calm = SettingsService.Current != null && SettingsService.Current.ReducedMotion;
            float breath = calm ? 1f : 1f + 0.065f * Mathf.Sin(now * 1.15f) + 0.03f * Mathf.Sin(now * 2.71f + 0.9f);
            float forgeBreath = calm ? 1f : 1f + 0.05f * Mathf.Sin(now * 3.8f);
            float ovenBreath = calm ? 1f : 1f + 0.04f * Mathf.Sin(now * 2.4f + 1.3f);
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            float doorMul = cur.HearthBoost * breath + StreetInspections.DoorPulseBoost;
            float forgeMul = cur.HearthBoost * forgeBreath;
            float ovenMul = cur.HearthBoost * ovenBreath;
            if (doorLight != null && doorBaseIntensity >= 0f) doorLight.intensity = doorBaseIntensity * doorMul;
            if (forgeLight != null && forgeBaseIntensity >= 0f) forgeLight.intensity = forgeBaseIntensity * forgeMul;
            if (ovenLight != null && ovenBaseIntensity >= 0f) ovenLight.intensity = ovenBaseIntensity * ovenMul;

            // Publish shader-local hearth & localized Forge/Oven heat shimmer bounds (zero URP Normal RT cost; muted on High Parapet)
            float hs = onParapet ? 0f : 1f;
            if (doorLight != null)
            {
                var p = doorLight.transform.position;
                Shader.SetGlobalVector(Hearth0Id, new Vector4(p.x, p.y, Mathf.Max(2.8f, doorLight.pointLightOuterRadius * 1.25f), 0.72f * doorMul * hs));
                Shader.SetGlobalColor(HearthCol0Id, new Color(1f, 0.80f, 0.46f, 1f));
            }
            if (forgeLight != null)
            {
                var p = forgeLight.transform.position;
                Shader.SetGlobalVector(Hearth1Id, new Vector4(p.x, p.y, Mathf.Max(3.4f, forgeLight.pointLightOuterRadius * 1.35f), 0.95f * forgeMul * hs));
                Shader.SetGlobalColor(HearthCol1Id, new Color(1f, 0.56f, 0.22f, 1f));
                Shader.SetGlobalVector(Heat0Id, new Vector4(p.x, p.y + 0.55f, 1.35f * hs, 1.25f * hs));
            }
            if (ovenLight != null)
            {
                var p = ovenLight.transform.position;
                Shader.SetGlobalVector(Hearth2Id, new Vector4(p.x, p.y, Mathf.Max(3.0f, ovenLight.pointLightOuterRadius * 1.3f), 0.85f * ovenMul * hs));
                Shader.SetGlobalColor(HearthCol2Id, new Color(1f, 0.64f, 0.28f, 1f));
                Shader.SetGlobalVector(Heat1Id, new Vector4(p.x, p.y + 0.50f, 1.20f * hs, 1.15f * hs));
            }
        }

        void ApplyPreset(in HourPreset p)
        {
            float lgt = NightWeight * LightningPulse;
            AmbientColor = p.Ambient; AmbientStrength = p.AmbientStr + 0.045f * lgt;
            SunColor = p.Sun; SunStrength = p.SunStr + 0.14f * lgt;
            RimColor = p.Rim; RimStrength = p.RimStr + 0.20f * lgt;
            HazeColor = p.Haze; SunDirection = p.SunDir;
            ShaftTint = p.Shaft; ShaftStrength = p.ShaftStr; ShaftAngleBias = p.ShaftBias;
            ShadowSkew = p.ShadowSkew; ShadowAlphaScale = p.ShadowAlpha;
            ShadowCool = p.ShadowCool; ShadowHot = p.ShadowHot;
            PrintWarmShift = p.PrintWarm; PrintAirShift = p.PrintAir;
            Shader.SetGlobalFloat(HazeShiftId, p.HazeShift);
            Apply();
        }

        /// <summary>Screen-space direction the light travels in (down and to the right): for the sun shafts.</summary>
        public Vector2 ShaftDirection => new Vector2(-SunDirection.x, -SunDirection.y).normalized;

        public void Apply()
        {
            if (Ambient != null) { Ambient.color = AmbientColor; Ambient.intensity = AmbientStrength; }
            if (Sun != null) { Sun.color = SunColor; Sun.intensity = SunStrength; }
            if (Rim != null) { Rim.color = RimColor; Rim.intensity = RimStrength; }
            var d = SunDirection.normalized;
            Shader.SetGlobalVector(SunDirId, new Vector4(d.x, d.y, d.z, 0f));
            Shader.SetGlobalColor(SunId, SunColor * SunStrength);
            Shader.SetGlobalColor(HazeId, HazeColor);
            Shader.SetGlobalColor(RimId, RimColor);
        }
    }
}
