using Ochrebound.Core;
using Ochrebound.Core.Wind;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The one air of the living painting (Hero Frame world, Panels 1-3). It does not invent a second wind: it reads the
    /// scene's Core <see cref="WindField"/> (through <see cref="WindService"/>), whose gusts are bands spawned upwind that
    /// travel left to right at GustSpeed, and publishes it for the GPU every frame:
    ///  - _OchreWindTex: the field sampled along the whole street (R = along-wind speed / base, G = lift), so a gust is
    ///    seen arriving at each banner, vine, sheet and leaf in turn as it travels down the street;
    ///  - _OchreWindTime, _OchreWindGust (strength at the camera), _OchreWindDir (unit direction, xy);
    ///  - _OchrePlayerPos / _OchrePlayerVel: where Ishia and Kai are and their wake (a damped spring on their velocity:
    ///    leaves and cloth part as a child passes, then settle back with a little overshoot);
    ///  - _OchreCloud: the slow sky whose shadows drift over the stone (scale, drift, clock).
    /// The same wakes are fed to the WindField, so the Verlet lanterns, ropes and cloth feel the children too.
    /// Everything reads <see cref="LiveClock"/>, so an editor still or a rendered sequence shows exactly what play shows.
    /// </summary>
    [ExecuteAlways, DefaultExecutionOrder(-90)]
    public sealed class GlobalWindField : MonoBehaviour
    {
        public static GlobalWindField Instance { get; private set; }

        public float WorldX0 = -2f, WorldWidth = 48f;   // the street the texture covers (metres)
        public Transform Ishia, Kai;
        public Texture2D CloudNoise;
        public float CloudScale = 0.045f;               // noise tiles per metre
        public Vector2 CloudDrift = new Vector2(0.022f, -0.009f);   // tiles per second: the clouds' shadows cross diagonally
        [Range(0f, 1f)] public float Calm = 1f;         // accessibility: scales every background motion that reads the wind
        /// <summary>The air's strength at the children's height above the town (VistaOverlookZone: the High Parapet's stronger
        /// breeze, 1 in the street). Multiplies with Calm, so Reduced Motion still quiets it.</summary>
        public static float Altitude = 1f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Altitude = 1f; shockT0 = -999f; shockStrength = 0f; shockNow = 0f; }

        internal const int Samples = 256;
        Texture2D tex;
        readonly Color[] row = new Color[Samples];
        Vector2 wakeI, wakeIv, wakeK, wakeKv, lastI, lastK;
        bool haveLast, dirtyWind = true;
        float lastT = -1f, moodScale = 1f, lastCalmSent = -1f;

        static readonly int TexId = Shader.PropertyToID("_OchreWindTex"), WorldId = Shader.PropertyToID("_OchreWindWorld"),
            TimeId = Shader.PropertyToID("_OchreWindTime"), GustId = Shader.PropertyToID("_OchreWindGust"),
            DirId = Shader.PropertyToID("_OchreWindDir"), PosId = Shader.PropertyToID("_OchrePlayerPos"),
            VelId = Shader.PropertyToID("_OchrePlayerVel"), CloudId = Shader.PropertyToID("_OchreCloud"),
            CloudTexId = Shader.PropertyToID("_OchreCloudTex"), WindId = Shader.PropertyToID("_OchreWind");

        public static string MoodName(int m) => m switch
        {
            0 => "Still",
            2 => "Brisk",
            3 => "Mountain Gusts",
            _ => "Gentle",
        };

        static float TargetMoodScale()
        {
            if (!Application.isPlaying) return 1f;
            var s = SettingsService.Current;
            if (s == null) return 1f;
            if (s.ReducedMotion) return 0f;
            return s.WindMood switch { 0 => 0f, 2 => 1.45f, 3 => 1.85f, _ => 1f };
        }

        public float EffectiveCalm => Calm * moodScale * Altitude;

        void OnEnable()
        {
            Instance = this;
            moodScale = TargetMoodScale();
            dirtyWind = true;
            Ensure();
            if (Application.isPlaying) SettingsService.Changed += OnSettingsDomains;
        }
        void OnDisable()
        {
            if (Application.isPlaying) SettingsService.Changed -= OnSettingsDomains;
            if (Instance == this) Instance = null;
            Shader.SetGlobalVector(WorldId, Vector4.zero);
        }
        void OnDestroy()
        {
            if (tex != null) { Destroy(tex); tex = null; }
        }
        /// <summary>Settings changed: acts only when its own domains did (the basin wind; Reduced Motion stills it).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d) { if ((d & (Ochrebound.Core.Settings.SettingsDomain.World | Ochrebound.Core.Settings.SettingsDomain.Accessibility)) != 0) OnSettingsChanged(); }

        void OnSettingsChanged() { dirtyWind = true; }

        void Ensure()
        {
            if (tex != null) return;
            tex = new Texture2D(Samples, 1, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        }

        void Update()
        {
            if (Application.isPlaying || LiveClock.Override < 0f) LiveStep(LiveClock.Time, Mathf.Min(Time.deltaTime, 0.05f));
        }

        /// <summary>Restart the wakes (a rendered sequence calls this before its first frame).</summary>
        public void ResetWakes() { wakeI = wakeIv = wakeK = wakeKv = Vector2.zero; haveLast = false; lastT = -1f; dirtyWind = true; }

        /// <summary>Advance to time t (dt since the last step) and publish everything. Deterministic for a given sequence.</summary>
        public void LiveStep(float t, float dt)
        {
            Ensure();
            float targetMood = TargetMoodScale();
            if (Application.isPlaying)
            {
                float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (Mathf.Abs(moodScale - targetMood) > 1e-4f)
                {
                    moodScale = Mathf.Lerp(moodScale, targetMood, 1f - Mathf.Exp(-udt * 3.5f));
                    if (Mathf.Abs(moodScale - targetMood) <= 1e-3f) moodScale = targetMood;
                    dirtyWind = true;
                }
            }
            else moodScale = targetMood;

            float eff = EffectiveCalm;
            if (Mathf.Abs(eff - lastCalmSent) > 1e-4f) dirtyWind = true;
            // While paused (dt <= 0) and wind mood has settled, avoid re-sampling 256 points & uploading texture every frame
            if (Application.isPlaying && dt <= 0f && haveLast && !dirtyWind)
            {
                WorldPauseClock.Push(t);
                return;
            }
            dirtyWind = false;
            lastCalmSent = eff;

            var ws = WindService.Instance != null ? WindService.Instance : FindFirstObjectByType<WindService>();
            var field = ws != null ? ws.Field : null;
            double simT = ws != null ? ws.SimTime : t;
            if (field == null) { field = fallback ??= new WindField(new WindSettings()); simT = t; }

            // the children's wake: a damped spring that follows their velocity, overshoots a little, and settles
            Vector2 pI = Ishia != null ? (Vector2)Ishia.position : new Vector2(-100f, -100f);
            Vector2 pK = Kai != null ? (Vector2)Kai.position : new Vector2(-100f, -100f);
            if (dt > 0f && haveLast && t > lastT)
            {
                Spring(ref wakeI, ref wakeIv, (pI - lastI) / dt, dt);
                Spring(ref wakeK, ref wakeKv, (pK - lastK) / dt, dt);
            }
            lastI = pI; lastK = pK; haveLast = true; lastT = t;
            field.ClearWakes();
            if (Ishia != null) field.AddWake(new WakeEmitter { Position = new Vec2(pI.x, pI.y + 0.8f), Velocity = new Vec2(wakeI.x, wakeI.y), Radius = 0.9f });
            if (Kai != null) field.AddWake(new WakeEmitter { Position = new Vec2(pK.x, pK.y + 0.85f), Velocity = new Vec2(wakeK.x, wakeK.y), Radius = 0.9f });

            // the street's wind: gust bands travelling left to right, sampled along the walkway's height (no wakes:
            // the shaders add the children's push themselves, locally)
            float baseS = Mathf.Max(0.1f, field.S.BaseStrength), y = 4f;
            float wakeCalm = Calm * (Application.isPlaying && SettingsService.Current != null && SettingsService.Current.ReducedMotion ? 0f : 1f);
            var keep = field.StrengthScale; field.StrengthScale = keep * eff;
            for (int i = 0; i < Samples; i++)
            {
                float x = WorldX0 + WorldWidth * i / (Samples - 1f);
                Vec2 v = SampleNoWake(field, new Vec2(x, y), simT);
                var air = new Vector2(v.X, v.Y) + Shock(x, t) * (baseS * wakeCalm);   // a Giant's pressure front rolling outward
                row[i] = new Color(Vector2.Dot(air, Dir(field)) / baseS, air.y / baseS, 0f, 1f);
            }
            // The street fog shares this upload. Red and green remain the wind field.
            var fog = NightFog.Instance;
            bool footprints = fog != null && fog.WriteWakes(row, dt, WorldX0, WorldWidth);
            shockNow = t;
            field.StrengthScale = keep;
            tex.SetPixels(row); tex.Apply(false, false);

            var cam = Camera.main;
            float cx = cam != null ? cam.transform.position.x : WorldX0 + WorldWidth * 0.5f;
            float gustHere = row[Mathf.Clamp(Mathf.RoundToInt((cx - WorldX0) / WorldWidth * (Samples - 1)), 0, Samples - 1)].r;
            Shader.SetGlobalTexture(TexId, tex);
            Shader.SetGlobalVector(WorldId, new Vector4(WorldX0, 1f / WorldWidth, 1f, footprints ? 0.5f / Samples : 0f));
            Shader.SetGlobalFloat(TimeId, t);
            WorldPauseClock.Push(t);                                  // the world's shader clock: stops with the pause
            Shader.SetGlobalFloat(GustId, gustHere);
            var d = Dir(field);
            Shader.SetGlobalVector(DirId, new Vector4(d.x, d.y, 0f, 0f));
            Shader.SetGlobalVector(PosId, new Vector4(pI.x, pI.y, pK.x, pK.y));
            Shader.SetGlobalVector(VelId, new Vector4(wakeI.x, wakeI.y, wakeK.x, wakeK.y) * wakeCalm);
            Shader.SetGlobalVector(CloudId, new Vector4(CloudScale, CloudDrift.x, CloudDrift.y, t));
            if (CloudNoise != null) Shader.SetGlobalTexture(CloudTexId, CloudNoise);
            // the older single vector (WindService's), kept coherent for every shader that still reads it (0 when Still / ReducedMotion)
            float legacyStrength = eff <= 1e-4f ? 0f : Mathf.Clamp(gustHere, 0.2f, 2.8f);
            Shader.SetGlobalVector(WindId, new Vector4(legacyStrength, d.x >= 0f ? 1f : -1f, t, 0f));
        }

        WindField fallback;

        static Vector2 Dir(WindField f) { var v = f.Direction; return new Vector2(v.X, v.Y); }

        static Vec2 SampleNoWake(WindField f, Vec2 p, double t)
        {
            // WindField.Sample adds its wakes; the street texture wants the open air only
            return f.SampleAir(p, t);
        }

        // ---- a Giant's pressure front (SeismicEmpowerment): one wave at a time, rolling out from where the Giant acts ----
        static float shockX, shockT0 = -999f, shockStrength, shockNow;
        public const float ShockSpeed = 22f, ShockWidth = 2.6f, ShockLife = 1.6f;
        /// <summary>Send a pressure front outward from world x, starting at world time t0 (seconds of LiveClock).</summary>
        public static void Shockwave(float originX, float t0, float strength) { shockX = originX; shockT0 = t0; shockStrength = strength; }
        /// <summary>The front's push at x and world time t (multiples of the base breeze; outward from the origin).</summary>
        public static Vector2 Shock(float x, float t)
        {
            float age = t - shockT0;
            if (age < 0f || age > ShockLife || shockStrength <= 0f) return Vector2.zero;
            float d = x - shockX, front = ShockSpeed * age;
            float k = Mathf.Exp(-Mathf.Pow((Mathf.Abs(d) - front) / ShockWidth, 2f)) * Mathf.Exp(-age * 2.2f);
            return new Vector2(Mathf.Sign(d) * k * shockStrength * 2.4f, k * shockStrength * 0.35f);
        }

        /// <summary>The calm breeze the painting was made in (base strength along the wind's direction).</summary>
        public static Vector2 BaseAir
        {
            get
            {
                var ws = WindService.Instance;
                if (ws == null || ws.Field == null) return new Vector2(1f, 0f);
                var d = Dir(ws.Field); return d * ws.Field.S.BaseStrength * ws.Field.StrengthScale;
            }
        }

        /// <summary>The air (with any wakes) at a point, for CPU things: lanterns, ropes, cloth, smoke.</summary>
        public static Vector2 AirAt(Vector2 p)
        {
            var ws = WindService.Instance;
            if (ws == null || ws.Field == null) return new Vector2(1f, 0f);
            var v = ws.Field.Sample(new Vec2(p.x, p.y), ws.SimTime);
            float calm = Instance != null ? Instance.EffectiveCalm : Altitude;
            return (new Vector2(v.X, v.Y) + Shock(p.x, shockNow) * ws.Field.S.BaseStrength) * calm;
        }

        static void Spring(ref Vector2 x, ref Vector2 v, Vector2 target, float dt)
        {
            // critically under-damped follow (zeta 0.55, 2.2 Hz): a rustle that rings once and settles
            const float w = 2f * Mathf.PI * 2.2f, z = 0.55f;
            int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.01f)); float h = dt / n;
            for (int i = 0; i < n; i++) { v += (w * w * (target - x) - 2f * z * w * v) * h; x += v * h; }
        }
    }
}
