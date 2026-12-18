using System;
using System.Collections.Generic;
using Ochrebound.Core.Movement;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Menu;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.Audio
{
    /// <summary>Spots the living street's authored contacts, actions, painted cast and places.</summary>
    [DefaultExecutionOrder(135)]
    public sealed class WorldSoundscape : MonoBehaviour
    {
        public static WorldSoundscape Instance { get; private set; }

        sealed class Child
        {
            public readonly PlatformerController Body;
            public readonly FootstepSurfaceFX Feet;
            public readonly bool Kai;
            public bool Braking, Crouch, Quiet = true;
            public float NextCloth, NextBreath, NextLeaves, FlightGain;
            public int Flight = -1;
            public Child(PlatformerController body, bool kai)
            {
                Body = body; Kai = kai;
                Feet = body != null ? body.GetComponent<FootstepSurfaceFX>() : null;
            }
            public Cue Cloth => Kai ? Cue.Jacket : Cue.Scarf;
            public float Pitch => Kai ? .938f : 1.029f;
            public float Pan => Kai ? -.115f : .105f;
        }

        sealed class Place
        {
            public readonly Cue Cue;
            public readonly Vector3 At;
            public readonly float Reach, Level;
            public readonly int Season;
            public int Voice = -1;
            public float Current;
            public Place(Cue cue, float x, float y, float depth, float reach, float level, int season = 0)
            { Cue = cue; At = new Vector3(x, y, depth); Reach = reach; Level = level; Season = season; }
        }

        static readonly Cue[] beds = { Cue.Day, Cue.Morning, Cue.Dusk, Cue.Overcast, Cue.Night };
        static readonly Cue[] feet = { Cue.FootStone, Cue.FootStair, Cue.FootGrass, Cue.FootWood, Cue.FootDirt, Cue.FootChalk, Cue.FootMud, Cue.FootWater };
        readonly int[] bedVoice = { -1, -1, -1, -1, -1 };
        readonly float[] bedWeight = new float[beds.Length];
        readonly Dictionary<FlipbookActor, Cue> work = new Dictionary<FlipbookActor, Cue>();
        readonly Dictionary<FlipbookActor, float> workerAt = new Dictionary<FlipbookActor, float>();
        readonly System.Random rng = new System.Random(59057);
        readonly Place[] places =
        {
            new Place(Cue.Fire, 13.54f, 4.07f, 1.6f, 7f, .19f),
            new Place(Cue.Fire, 20.26f, 3.03f, 1.6f, 7.5f, .22f),
            new Place(Cue.Fire, 29.09f, 3.17f, 1.5f, 7.5f, .20f),
            new Place(Cue.Well, 33.92f, 1.97f, 1.4f, 10f, .25f),
            new Place(Cue.Aqueduct, 45.30f, 5.5f, 12f, 29f, .33f),
            new Place(Cue.Crowd, 33.92f, 2.93f, 3f, 12f, .28f, 1),
            new Place(Cue.ArchAir, 59.95f, 3.35f, 1f, 8f, .19f),
            new Place(Cue.HomeAir, 16.82f, 2.5f, 1f, 7f, .32f, 2),
            new Place(Cue.Parapet, 43.30f, 4.95f, 3f, 16f, .34f, 3),
        };

        SoundscapeMix mix;
        Camera cam;
        Child ishia, kai;
        GiantActor[] giants = Array.Empty<GiantActor>();
        float[] lastGiantLoop = Array.Empty<float>();
        float nextSpatial, nextBody, nextBird, nextTown, nextArch, nextTimber, nextUi;
        float blockUntil, open, lastPush, royalQuiet, titanQuiet, nextStitch, nextContact, lastArch = -10f;
        float kaiWhen, settleIshiaWhen, settleKaiWhen;
        Vector3 kaiSeam, ishiaArrival, kaiArrival;
        bool ready, playing, wasPlaying, paused, warmNext;
        int warming, warmHour = -1;
        float Now => Time.unscaledTime;
        public float NightBedVolume => bedWeight[4] * open * AudioBus.Gain(Bus.Ambience);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene;
            Join(SceneManager.GetActiveScene());
        }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            var go = new GameObject("World soundscape");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<WorldSoundscape>();
        }

        void Awake() { Instance = this; }
        void OnEnable()
        {
            FootstepSurfaceFX.PlantedDetailed += OnPlant;
            GiantDirector.LaughBegan += OnLaugh;
        }
        void OnDisable()
        {
            FootstepSurfaceFX.PlantedDetailed -= OnPlant;
            GiantDirector.LaughBegan -= OnLaugh;
        }
        void OnDestroy()
        {
            mix?.Dispose();
            if (Instance == this) Instance = null;
        }

        void Bind()
        {
            if (ready) return;
            ready = true;
            cam = Camera.main;
            var duo = FindAnyObjectByType<Companion>();
            ishia = new Child(duo != null ? duo.Leader : Session.Lead(), false);
            kai = new Child(duo != null ? duo.Body : null, true);
            var cast = FindAnyObjectByType<GiantDirector>();
            if (cast != null && cast.Giants != null) giants = cast.Giants;
            lastGiantLoop = new float[giants.Length];
            Array.Fill(lastGiantLoop, -1f);
            foreach (var actor in FindObjectsByType<FlipbookActor>(FindObjectsSortMode.None))
            {
                Cue? cue = actor.name switch
                {
                    "Plate press (flipbook)" => Cue.Press,
                    "Plate smith (flipbook)" => Cue.Smith,
                    "Plate carpenter (flipbook)" => Cue.Carpenter,
                    "Plate baker (flipbook)" => Cue.Baker,
                    "Plate potter (flipbook)" => Cue.Clay,
                    "Plate market (flipbook)" => Cue.Talk,
                    "Plate balcony (flipbook)" => Cue.Sweep,
                    "Plate scribe (flipbook)" or "Plate binder (flipbook)" or "Plate reader (flipbook)" => Cue.Paper,
                    _ => null
                };
                if (cue.HasValue) work[actor] = cue.Value;
            }
            mix = new SoundscapeMix(this);
            nextBird = Now + 2f; nextTown = Now + 5f; nextArch = Now + 8f;
        }

        bool CanPlay => ready && playing && !SettingsService.Current.EffectsOff && AudioBus.Effects > .001f
                        && Time.unscaledDeltaTime < .13f && !MenuRoot.Blocking && !WebSync.PageHidden && !AudioListener.pause;

        void Update()
        {
            bool hidden = WebSync.PageHidden || !Application.isFocused;
            bool stall = Time.unscaledDeltaTime >= .13f;
            if (hidden || stall) blockUntil = Now + .19f;
            paused = hidden || MenuRoot.Blocking || AudioListener.pause || Time.timeScale <= 0f || AudioBus.FilmDuck <= .001f;
            playing = !paused && Now >= blockUntil;
            if (playing && !ready && !SettingsService.Current.EffectsOff) Bind();
            if (!ready) return;
            if (wasPlaying && (!playing || SettingsService.Current.EffectsOff))
            {
                mix.DropOneShots();
                kaiWhen = settleIshiaWhen = settleKaiWhen = 0f;
            }
            wasPlaying = playing && !SettingsService.Current.EffectsOff;
        }

        void LateUpdate()
        {
            if (!ready || cam == null) return;
            if (Now < nextSpatial) return;
            float dt = Mathf.Clamp(Now - lastPush, 0f, .075f);
            lastPush = Now; nextSpatial = Now + .048f;
            open = Mathf.MoveTowards(open, playing ? 1f : 0f, dt / (playing ? .32f : .18f));

            Vector3 at = cam.transform.position;
            if (ishia.Body != null)
            {
                Vector2 p = ishia.Body.RenderPosition;
                at.x = Mathf.Lerp(at.x, p.x, .14f);
                at.y = Mathf.Lerp(at.y, p.y + 1.15f, .38f);
            }
            at.z = 0f;
            var home = HomeArch.Instance;
            bool inside = home != null && home.State == HomeArch.Stage.Inside;
            bool parapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            float enclosure = inside ? 1f : Mathf.Clamp01(1f - Mathf.Abs(at.x - 16.82f) / 2.2f) * .72f;
            mix.Listen(at, cam.transform, enclosure);
            if (CanPlay)
            {
                int hour = Mathf.Clamp(SettingsService.Current.SunHour, 0, beds.Length - 1);
                WarmStreet(hour);
                BedMix(hour, dt, inside, parapet);
                Places(at, dt, inside, parapet);
                if (Now >= nextBody)
                {
                    nextBody = Now + .06f;
                    Motion(ishia, dt); Motion(kai, dt);
                    Atmosphere(at, hour, parapet, inside);
                    GiantPresence();
                }
                if (kaiWhen > 0f && Now >= kaiWhen)
                {
                    kaiWhen = 0f;
                    Play(Cue.StitchKai, SfxBus.Powers, kaiSeam, .46f, 15f, 1f, kai.Pan);
                }
                if (settleIshiaWhen > 0f && Now >= settleIshiaWhen)
                {
                    settleIshiaWhen = 0f;
                    Play(Cue.StitchSettle, SfxBus.Powers, ishiaArrival, .25f, 12f, 1.04f, ishia.Pan);
                }
                if (settleKaiWhen > 0f && Now >= settleKaiWhen)
                {
                    settleKaiWhen = 0f;
                    Play(Cue.StitchSettle, SfxBus.Powers, kaiArrival, .22f, 12f, .92f, kai.Pan);
                }
            }
            // Climate weights continue easing during Pause/Options even though new sounds are held.
            else if (bedWeight[4] > 0f && SceneLighting.Night < .001f)
                bedWeight[4] = Mathf.MoveTowards(bedWeight[4], 0f, dt / 1.2f);
            mix.Tick(open);
        }

        void WarmStreet(int hour)
        {
            if (hour != warmHour)
            {
                warmHour = hour;
                mix.Warm(beds[hour], true);
            }
            // Spread the contact bank over subsequent frames. The title and spinner never request it.
            if (warming < feet.Length)
            {
                mix.Warm(feet[warming++]);
                if (!warmNext)
                {
                    warmNext = true;
                    mix.Warm(Cue.Scarf); mix.Warm(Cue.Jacket); mix.Warm(Cue.Landing); mix.Warm(Cue.Effort);
                    mix.Warm(Cue.FlightIshia); mix.Warm(Cue.FlightKai); mix.Warm(Cue.Collision); mix.Warm(Cue.Leaves);
                    mix.Warm(Cue.StitchIshia); mix.Warm(Cue.StitchKai); mix.Warm(Cue.StitchSettle);
                    mix.Warm(Cue.StitchBlocked); mix.Warm(Cue.PageTurn);
                }
            }
        }

        void BedMix(int hour, float dt, bool inside, bool parapet)
        {
            float wind = GlobalWindField.Instance != null ? GlobalWindField.Instance.EffectiveCalm : 1f;
            float intimate = StreetExpression.Resting || ViewfinderMode.Frozen ? .78f : 1f;
            float scale = Mathf.Lerp(.79f, 1.13f, Mathf.Clamp01(wind * .62f)) * intimate * (inside ? .30f : parapet ? .81f : 1f);
            if (bedVoice[hour] < 0) bedVoice[hour] = mix.Play(beds[hour], SfxBus.Ambience, Vector3.zero, .025f);
            if (bedVoice[hour] < 0) return; // keep the current place audible while the new hour decodes
            for (int i = 0; i < beds.Length; i++)
            {
                float target = i == hour ? 1f : 0f;
                bedWeight[i] = Mathf.MoveTowards(bedWeight[i], bedVoice[i] >= 0 ? target : 0f, dt / 2.1f);
                if (target == 0f && bedWeight[i] <= 0f && bedVoice[i] >= 0)
                {
                    mix.Release(bedVoice[i]); bedVoice[i] = -1;
                }
                if (bedVoice[i] >= 0)
                    mix.Change(bedVoice[i], Vector3.zero, .45f * Mathf.Sin(bedWeight[i] * Mathf.PI * .5f) * scale, 0f);
            }
        }

        void Places(Vector3 at, float dt, bool inside, bool parapet)
        {
            float day = 1f - SceneLighting.Night;
            foreach (var p in places)
            {
                float distance = (p.At - at).magnitude;
                float season = p.Season switch { 1 => day, 2 => inside ? 1f : 0f, 3 => parapet ? 1f : 0f, _ => 1f };
                if (p.Cue == Cue.Fire) season *= Mathf.Lerp(.57f, 1f, day);
                if (inside && p.Season == 0) season *= .25f;
                float want = distance < p.Reach - .25f ? p.Level * season : 0f;
                if (distance < p.Reach + 4f && season > .05f) mix.Warm(p.Cue);
                p.Current = Mathf.MoveTowards(p.Current, want, dt * p.Level / .7f);
                if (p.Current > .001f && !mix.Change(p.Voice, p.At, p.Current, p.Reach))
                    p.Voice = mix.Play(p.Cue, SfxBus.Ambience, p.At, p.Current, p.Reach);
                else if (p.Current <= .001f && p.Voice >= 0)
                {
                    mix.Release(p.Voice); p.Voice = -1;
                }
            }
        }

        Child Who(PlatformerController b) => b == ishia?.Body ? ishia : b == kai?.Body ? kai : null;
        static Vector3 Drawn(PlatformerController body)
        {
            Vector2 p = body.RenderPosition;
            return new Vector3(p.x, p.y + body.DepthY, 0f);
        }

        static Cue Material(FootstepSurfaceFX.Surface s, FootstepSurfaceFX.Extra extra, float x)
        {
            if ((extra & FootstepSurfaceFX.Extra.Damp) != 0) return Mathf.Abs(x - 33.92f) < .82f ? Cue.FootWater : Cue.FootMud;
            if (s == FootstepSurfaceFX.Surface.Stairs) return Cue.FootStair;
            if (s == FootstepSurfaceFX.Surface.Grass) return Cue.FootGrass;
            if ((extra & FootstepSurfaceFX.Extra.Wood) != 0) return Cue.FootWood;
            if ((extra & FootstepSurfaceFX.Extra.Chalk) != 0) return x > 53.4f ? Cue.FootChalk : Cue.FootDirt;
            return Cue.FootStone;
        }

        int Play(Cue cue, SfxBus bus, Vector3 at, float volume, float reach, float pitch = 1f, float pan = 0f)
            => CanPlay ? mix.Play(cue, bus, at, volume, reach, pitch, pan) : -1;

        void OnPlant(PlatformerController b, Vector2 at, FootstepSurfaceFX.Surface surface, FootstepSurfaceFX.Extra extra, float strength,
                     FootstepSurfaceFX.Contact contact)
        {
            if (!CanPlay || Who(b) is not Child c) return;
            Cue ground = Material(surface, extra, at.x);
            float speed = Mathf.Abs(b.Model.Velocity.X) / Mathf.Max(.1f, b.Model.T.RunSpeed);
            float stride = c.Feet != null && c.Feet.Driver != null && c.Feet.Driver.Mode == "crouch_walk" ? .57f : 1f;
            float pitch = c.Pitch, pan = c.Pan;
            float weight = c.Kai ? .79f : 1f;

            switch (contact)
            {
                case FootstepSurfaceFX.Contact.Jump:
                    Play(ground, SfxBus.Foley, at, .24f * weight, 12f, pitch * 1.04f, pan);
                    Play(c.Cloth, SfxBus.Motion, at, c.Kai ? .19f : .25f, 12f, pitch, pan);
                    Play(Cue.Effort, SfxBus.Motion, at, .12f, 11f, pitch, pan);
                    break;
                case FootstepSurfaceFX.Contact.Land:
                    Play(ground, SfxBus.Foley, at, weight * Mathf.Lerp(.21f, .43f, strength), 12f, pitch, pan);
                    if (strength > .36f) Play(Cue.Landing, SfxBus.Foley, at, strength * weight * .34f, 12f, pitch, pan);
                    Play(c.Cloth, SfxBus.Motion, at, .11f + .11f * strength, 12f, pitch * .94f, pan);
                    if (strength > .47f) Play(Cue.Effort, SfxBus.Motion, at, strength * .16f, 11f, pitch * .94f, pan);
                    break;
                default:
                    Play(ground, SfxBus.Foley, at, weight * stride * Mathf.Lerp(.18f, .48f, speed), 12f, pitch, pan);
                    break;
            }

            if ((extra & FootstepSurfaceFX.Extra.Leaves) != 0 && Now >= c.NextLeaves)
            {
                if (Play(Cue.Leaves, SfxBus.Wildlife, at, .15f, 10f, pitch, pan) >= 0) c.NextLeaves = Now + .82f;
            }
        }

        void Motion(Child c, float dt)
        {
            if (c.Body == null || c.Body.Model == null) return;
            var b = c.Body; var m = b.Model; Vector3 at = Drawn(b);
            float speed = Mathf.Abs(m.Velocity.X) / Mathf.Max(.1f, m.T.RunSpeed);
            bool grounded = m.Phase == MovePhase.Grounded;
            bool crouch = c.Feet != null && c.Feet.Driver != null && c.Feet.Driver.Mode == "crouch_walk";
            bool brake = grounded && ((m.Skidding || b.BrakeTo > 0f) && speed > .19f || m.Turning);
            bool quiet = grounded && speed < .10f;
            if (brake && !c.Braking)
            {
                Cue surface = Cue.Scuff;
                if (c.Feet != null && c.Feet.SurfaceAt(at.x, out var s, out _))
                    surface = Material(s, c.Feet.ExtrasAt(at.x), at.x);
                Play(surface, SfxBus.Foley, at, .22f, 11f, c.Pitch * .9f, c.Pan);
            }
            if (Now >= c.NextCloth && (crouch != c.Crouch || quiet != c.Quiet || (speed > .51f && grounded)))
            {
                if (Play(c.Cloth, SfxBus.Motion, at, speed > .51f ? .11f : .115f, 9f, c.Pitch, c.Pan) >= 0)
                    c.NextCloth = Now + 1.45f + .7f * (float)rng.NextDouble();
            }
            if (Now >= c.NextBreath && speed > .73f && grounded)
                if (Play(Cue.Effort, SfxBus.Motion, at, .084f, 8f, c.Pitch, c.Pan) >= 0) c.NextBreath = Now + 4.6f;
            c.Crouch = crouch; c.Quiet = quiet; c.Braking = brake;

            var wanted = grounded || b.DrawOverride.HasValue ? 0f : Mathf.Clamp01((-m.Velocity.Y - 1.5f) / 7f) * .18f;
            c.FlightGain = Mathf.MoveTowards(c.FlightGain, wanted, dt * .9f);
            if (c.FlightGain > .005f && !mix.Change(c.Flight, at, c.FlightGain, 11f))
                c.Flight = mix.Play(c.Kai ? Cue.FlightKai : Cue.FlightIshia, SfxBus.Motion, at, c.FlightGain, 11f, c.Pitch, c.Pan);
            else if (c.FlightGain <= .005f && c.Flight >= 0)
            {
                mix.Release(c.Flight); c.Flight = -1;
            }
            if (!grounded) mix.Warm(c.Kai ? Cue.FlightKai : Cue.FlightIshia, true);
        }

        void Atmosphere(Vector3 listener, int hour, bool parapet, bool inside)
        {
            float t = Now;
            float x = listener.x;
            foreach (var pair in work)
                if (pair.Key != null && Mathf.Abs(pair.Key.transform.position.x - x) < 13f) mix.Warm(pair.Value);
            if (x > 25f && x < 43f) { mix.Warm(Cue.TownLaugh); mix.Warm(Cue.Wings); mix.Warm(Cue.Crate); }
            if (x > 52f) mix.Warm(Cue.ArchPulse);
            if (x > 10f && x < 19f) mix.Warm(Cue.Latch);
            bool night = hour == GameSettings.SunNight;
            if (!inside && t >= nextBird)
            {
                Vector3 perch = x < 26f ? new Vector3(14.4f, 5.7f, 7f) : x < 40f
                    ? new Vector3(32.42f, 4.7f, 7f) : new Vector3(49.04f, 6.07f, 9f);
                Cue bird = night ? Cue.Owl : (x > 27f && x < 40f ? Cue.Coo : Cue.Bird);
                Play(bird, SfxBus.Wildlife, perch, night ? .17f : hour == GameSettings.SunMorning ? .29f : .22f, 26f);
                nextBird = t + (night ? 22f : hour == GameSettings.SunMorning ? 5f : 9f) + (float)rng.NextDouble() * (night ? 24f : 8f);
            }

            if (x > 27f && x < 42f && !night && !inside && !parapet && t >= nextTown)
            {
                Play(rng.Next(4) == 0 ? Cue.TownLaugh : Cue.Talk, SfxBus.Objects, new Vector3(33.9f, 3f, 4f), .28f, 11f);
                nextTown = t + 8f + (float)rng.NextDouble() * 8f;
            }
            if (x > 56f && t >= nextArch && !parapet)
            {
                    if (Play(Cue.ArchPulse, SfxBus.Objects, new Vector3(59.95f, 3.35f, 2f), night ? .22f : .12f, 9f) >= 0) lastArch = t;
                nextArch = t + 15f + (float)rng.NextDouble() * 8f;
            }
            if (!inside && t >= nextTimber)
            {
                if (x > 1.8f && x < 6.7f) Play(Cue.Timber, SfxBus.Objects, new Vector3(4.4f, 1.2f, .7f), .17f, 6.4f);
                else if (x > 19.4f && x < 26f) Play(Cue.Timber, SfxBus.Objects, new Vector3(22.4f, 2.1f, 1.2f), .19f, 7.4f);
                else if (x > 12.6f && x < 17f) Play(Cue.Paper, SfxBus.Objects, new Vector3(16.78f, 4.33f, 1.7f), .13f, 6.8f);
                nextTimber = t + 5f + (float)rng.NextDouble() * 7f;
            }
        }

        static bool Ashkar(GiantActor g) => g.DisplayName == "Ashkar-Dun";
        static bool Queen(GiantActor g) => g.DisplayName == "the Queen";
        static Vector3 Neck(GiantActor g)
        {
            var p = g.NeckWorld();
            p.z = g.Titan ? (Ashkar(g) ? 49f : 53f) : 38f;
            return p;
        }
        bool ProjectVoice(Cue cue, GiantActor actor, float strength, float radius)
        {
            int voice = Play(cue, SfxBus.Colossi, Neck(actor), strength, radius);
            if (voice < 0) return false;
            mix.Follow(voice, actor);
            return true;
        }
        void GiantPresence()
        {
            if (HomeArch.KidsAway) return;
            for (int i = 0; i < giants.Length; i++)
            {
                var g = giants[i];
                if (g == null || g.Loops == null || g.Loops.Length == 0 || !g.OnScreen(cam)) continue;
                bool night = g.IsNight(g.Current);
                var key = g.Loops[g.Current].Key;
                Cue presence;
                if (g.Titan)
                {
                    bool ash = Ashkar(g);
                    presence = ash ? (night ? Cue.AshkarBreath : Cue.AshkarHum) : (night ? Cue.OromBreath : Cue.OromHum);
                    mix.Warm(ash ? Cue.AshkarCall : Cue.OromCall);
                    mix.Warm(ash ? Cue.AshkarChuckle : Cue.OromChuckle);
                }
                else
                {
                    bool q = Queen(g);
                    presence = night ? (q ? Cue.QueenBreath : Cue.KingBreath) : key == "idle" || key == "fan" ? Cue.Robe
                        : q ? Cue.QueenMurmur : Cue.KingMurmur;
                    mix.Warm(q ? Cue.QueenLaugh : Cue.KingLaugh);
                    mix.Warm(q ? Cue.QueenSmirk : Cue.KingSmirk);
                }
                mix.Warm(presence);
                if (lastGiantLoop[i] == g.LoopStart || g.LoopStart > LiveClock.Time) continue;
                lastGiantLoop[i] = g.LoopStart;
                if (g.Titan)
                {
                    if (g.State != GiantActor.Phase.Help || Now < titanQuiet) continue;
                    if (ProjectVoice(presence, g, night ? .21f : .29f, 112f)) titanQuiet = Now + 10f;
                }
                else
                {
                    if (g.State != GiantActor.Phase.Help || Now < royalQuiet) continue;
                    if (ProjectVoice(presence, g, .27f, 94f)) royalQuiet = Now + 6.8f;
                }
            }
        }

        void OnLaugh(GiantActor g, Transform target)
        {
            if (!CanPlay || g == null || HomeArch.KidsAway) return;
            if (g.Titan)
            {
                bool ash = Ashkar(g);
                bool call = g.Loops[g.Current].Key == "laugh_roar";
                var cue = ash ? (call ? Cue.AshkarCall : Cue.AshkarChuckle)
                    : (call ? Cue.OromCall : Cue.OromChuckle);
                if (ProjectVoice(cue, g, call ? .77f : .55f, 112f))
                {
                    AudioBus.DuckMusic(call ? 2.5f : 1.45f);
                    titanQuiet = Now + 9f;
                }
            }
            else
            {
                Cue cue = Queen(g) ? Cue.QueenLaugh : Cue.KingLaugh;
                if (ProjectVoice(cue, g, .53f, 94f)) royalQuiet = Now + 7.0f;
            }
        }

        internal static void Notice(GiantActor g)
        {
            var s = Instance;
            if (s == null || g == null || g.Titan || s.Now < s.royalQuiet) return;
            if (s.ProjectVoice(Queen(g) ? Cue.QueenSmirk : Cue.KingSmirk, g, .34f, 94f))
                s.royalQuiet = s.Now + 3.2f;
        }

        internal static void Stitch(Vector2 from, Vector2 to, bool both, Vector2 fromKai, Vector2 toKai, float delay)
        {
            var s = Instance;
            if (s == null || !s.CanPlay || s.Now < s.nextStitch) return;
            s.nextStitch = s.Now + .17f;
            if (s.Play(Cue.StitchIshia, SfxBus.Powers, from, .67f, 16f, 1f, s.ishia.Pan) >= 0)
                AudioBus.DuckMusic(.34f);
            s.ishiaArrival = to; s.settleIshiaWhen = s.Now + .13f;
            if (!both) return;
            s.kaiSeam = fromKai; s.kaiWhen = s.Now + Mathf.Max(.035f, delay);
            s.kaiArrival = toKai; s.settleKaiWhen = s.kaiWhen + .15f;
        }

        internal static void Refusal(PlatformerController b)
        {
            var s = Instance;
            if (s == null || b == null || s.Now < s.nextStitch) return;
            s.nextStitch = s.Now + .22f;
            s.Play(Cue.StitchBlocked, SfxBus.Powers, Drawn(b), .25f, 10f);
        }

        internal static void Wall(PlatformerController b, Vector2 at, float impact)
        {
            var s = Instance;
            if (s == null || !s.CanPlay || s.Who(b) is not Child c || s.Now < s.nextContact) return;
            if (s.Play(Cue.Collision, SfxBus.Foley, at, Mathf.Lerp(.12f, .36f, impact), 11f, c.Pitch, c.Pan) >= 0)
                s.nextContact = s.Now + .19f;
        }

        internal static void Tread(PlatformerController b, Vector2 at, float weight)
        {
            var s = Instance;
            if (s == null || !s.CanPlay || s.Who(b) is not Child c) return;
            s.Play(Cue.FootStair, SfxBus.Foley, at, .34f * weight, 11f, c.Pitch, c.Pan);
            if (s.Now >= c.NextBreath && s.Play(Cue.Effort, SfxBus.Motion, at, .11f * weight, 8f, c.Pitch, c.Pan) >= 0)
                c.NextBreath = s.Now + 2.6f;
        }

        internal static void Work(FlipbookActor actor, bool impact)
        {
            var s = Instance;
            if (s == null || !s.CanPlay || !s.work.TryGetValue(actor, out var cue) || (cue == Cue.Smith) != impact) return;
            if (SceneLighting.Night > .63f || (s.workerAt.TryGetValue(actor, out float again) && s.Now < again)) return;
            var at = actor.transform.position; at.y += .8f; at.z += 1.2f;
            if (s.Play(cue, SfxBus.Objects, at, cue == Cue.Smith ? .34f : .29f, cue == Cue.Smith ? 10f : 8.6f) >= 0)
                s.workerAt[actor] = s.Now + (impact ? .55f : 1.8f);
        }

        internal static void Delivery(Vector3 at, bool carried)
        {
            var s = Instance;
            if (s != null) s.Play(Cue.Crate, SfxBus.Objects, at, carried ? .30f : .24f, 8.4f);
        }
        internal static void Wings(Vector3 at)
        {
            var s = Instance;
            if (s != null && SceneLighting.Night < .5f) s.Play(Cue.Wings, SfxBus.Wildlife, at, .31f, 15f);
        }
        internal static void Inspect(Vector2 at, string id)
        {
            var s = Instance;
            if (s == null) return;
            s.Play(id == "door" ? Cue.Latch : Cue.PageTurn, SfxBus.Objects, at, .37f, 9f);
            if (id == "arch" && s.Now - s.lastArch > 3.8f)
            {
                if (s.Play(Cue.ArchPulse, SfxBus.Powers, at, .42f, 13f) >= 0) { s.lastArch = s.Now; s.nextArch = s.Now + 15f; }
            }
        }
        internal static void Portal(Vector2 at)
        {
            var s = Instance;
            if (s != null) s.Play(Cue.Latch, SfxBus.Objects, at, .18f, 8f, .92f);
        }
        internal static void Quake(float strength, Vector3 at)
        {
            var s = Instance;
            if (s != null) s.Play(Cue.Tremor, SfxBus.Objects, at, .36f * strength, 72f);
        }
        internal static void Ui()
        {
            var s = Instance;
            if (s == null || !s.ready || s.Now < s.nextUi || SettingsService.Current.EffectsOff || WebSync.PageHidden) return;
            s.mix.Play(Cue.PageTurn, SfxBus.Interface, Vector3.zero, .19f);
            s.nextUi = s.Now + .1f;
        }
    }
}
