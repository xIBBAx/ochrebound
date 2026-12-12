using Ochrebound.Core.Movement;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Expressive, zero-HUD player freedoms on the living street (Dec 2026):
    ///   * H — Hour of the Quarter: cycles sunlight & atmosphere smoothly between Golden Afternoon, Early Morning,
    ///     Amber Dusk, and Silver Overcast, persisting in SettingsService and whispering quietly in the lower-left margin.
    ///   * R — Contemplative Rest & Gaze: when grounded and still, Ishia turns smoothly away (turn_away -> back_idle) to
    ///     look out over the quarter and Kai joins her a human beat later; the camera breathes gently inward (CameraBreath)
    ///     and nearby Chalk-Moths drift sooner to their boots. Any walk, jump, interact, or menu unwinds smoothly without popping.
    ///   * C — Beckon / Call to Street Life: Ishia lifts her hand or gaze (i_sky / p_point) and Kai follows (k_scan / p_follow);
    ///     nearby Comma wakes on the press stack, pigeons & perched birds lift naturally, kiln-swifts wheel out over Old Kiln Square,
    ///     and Chalk-Moths swirl softly in the air.
    /// Purely opt-in, zero HUD clutter, zero audio edits, strictly faithful to Ochrebound's tone.
    /// </summary>
    [DefaultExecutionOrder(-36)]
    public sealed class StreetExpression : MonoBehaviour
    {
        public static StreetExpression Instance { get; private set; }
        /// <summary>True while Ishia and Kai are resting and gazing out over the quarter (R).</summary>
        public static bool Resting => Instance != null && Instance.restState != RestPhase.None;
        /// <summary>True while Rest or Beckon is driving the siblings (SiblingDirector yields cleanly).</summary>
        public static bool Busy => Instance != null && (Instance.restState != RestPhase.None || Instance.beckonTimer > 0f);
        /// <summary>0..1 gentle camera push-in while resting (read by CameraBreath; 0 under Reduced Motion).</summary>
        public static float RestBreath => Instance != null ? Instance.restBreath : 0f;

        enum RestPhase { None, TurningAway, Holding, Returning }
        RestPhase restState = RestPhase.None;
        float ishTurnP, kaiTurnP, kaiDelay, restBreath;
        int ishRestFacing, kaiRestFacing;
        bool kaiJoinedRest;
        const float TurnSeconds = 0.36f, KaiJoinDelay = 0.38f;

        float beckonTimer, beckonCooldown, kaiBeckonAt = -1f;
        int beckonCycle;
        string kaiBeckonClip;

        PlatformerController ishia, kai;
        CharacterAnimationDriver ishiaAnim, kaiAnim;
        CommaCat comma;
        PigeonFlock[] flocks;
        PerchedBird[] perchedBirds;
        ChalkMoths[] mothSwarms;
        KilnSwifts swifts;
        bool refsBound;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            var go = new GameObject("Street expression");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<StreetExpression>();
        }

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            ReleaseRestImmediate();
            if (Instance == this) Instance = null;
        }

        void BindRefs()
        {
            if (refsBound) return;
            refsBound = true;
            foreach (var pc in FindObjectsByType<PlatformerController>())
            {
                var anim = pc.GetComponentInChildren<CharacterAnimationDriver>(true);
                if (pc.GetComponent<Companion>() == null) { ishia = pc; ishiaAnim = anim; }
                else { kai = pc; kaiAnim = anim; }
            }
            comma = CommaCat.Day;
            flocks = FindObjectsByType<PigeonFlock>();
            perchedBirds = FindObjectsByType<PerchedBird>();
            mothSwarms = FindObjectsByType<ChalkMoths>();
            swifts = FindAnyObjectByType<KilnSwifts>();
        }

        /// <summary>The street's creatures, looked up again if they were not there yet when the street first ran (on the web
        /// the engine starts behind the opening film, before every part of the street is awake).</summary>
        void RebindCreatures()
        {
            if (comma == null) comma = CommaCat.Day;
            if (swifts == null) swifts = FindAnyObjectByType<KilnSwifts>();
            if (flocks == null || flocks.Length == 0) flocks = FindObjectsByType<PigeonFlock>();
            if (perchedBirds == null || perchedBirds.Length == 0) perchedBirds = FindObjectsByType<PerchedBird>();
            if (mothSwarms == null || mothSwarms.Length == 0) mothSwarms = FindObjectsByType<ChalkMoths>();
        }

        bool CanActOnStreet()
        {
            if (ishia == null || ishia.Model == null || ishiaAnim == null) return false;
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            return !onParapet && !MenuRoot.Blocking && !ViewfinderMode.Active && Time.timeScale > 0f
                   && !PlayerInput2D.Blocked && !DepthClimbPath.Busy && !HomeArch.KidsAway
                   && ishia.DrawOverride == null && ishia.Model.Phase == MovePhase.Grounded;
        }

        /// <summary>Cycle Hour of the Quarter (Golden Afternoon, Early Morning, Amber Dusk, Silver Overcast, Night) smoothly and persist via SettingsService.</summary>
        public static void CycleSunHour()
        {
            int cur = SettingsService.Current != null ? SettingsService.Current.SunHour : GameSettings.SunAfternoon;
            int next = (cur + 1) % GameSettings.SunHours.Length;
            SettingsService.Set(s => { s.SunHour = next; s.HourFromClock = false; });   // a chosen hour hands the light back
            Postcard.Whisper("Hour of the Quarter  \u00B7  " + SceneLighting.HourName(next));
            Debug.Log($"[Ochrebound] hour of the quarter: {SceneLighting.HourName(next)}");
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int OchreLocalMinutes();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int OchreLocalDay();
#endif
        /// <summary>The day of the year on the player's own clock (1..366).</summary>
        public static int LocalDay()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return OchreLocalDay(); } catch (System.Exception e) { Ochrebound.Core.Diag.Fallback("local date", e); }
#endif
            return System.DateTime.Now.DayOfYear;
        }

        /// <summary>The quarter's hour that matches the player's clock and date right now.</summary>
        public static int OutsideHour() => HourClock.HourAt(LocalMinutes(), LocalDay());
        /// <summary>Minutes after midnight on the player's own clock (the browser's, on the web: the engine's DateTime.Now is
        /// UTC there).</summary>
        public static int LocalMinutes()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return OchreLocalMinutes(); } catch (System.Exception e) { Ochrebound.Core.Diag.Fallback("local clock", e); }
#endif
            var now = System.DateTime.Now; return now.Hour * 60 + now.Minute;
        }

        float clockCheck = 1f;
        float nextWish;

        /// <summary>"As outside": once a second, the hour the player's clock says; the light eases there like an H press.</summary>
        void FollowTheClock()
        {
            var s = SettingsService.Current;
            if (s == null || !s.HourFromClock || LaunchArgs.Automated) { clockCheck = 1f; return; }
            clockCheck += Time.unscaledDeltaTime;
            if (clockCheck < 1f) return;
            clockCheck = 0f;
            int want = OutsideHour();
            if (want == s.SunHour) return;
            FollowTo(want);
        }

        // apart from FollowTheClock: a lambda there capturing `want` made C# build its closure on entry, every frame, even when
        // the clock was not followed (20 B a frame on the heap, measured 13 Dec 2026); here it is built only when the hour turns
        static void FollowTo(int want)
        {
            SettingsService.Set(x => x.SunHour = want);
            Debug.Log($"[Ochrebound] hour of the quarter follows the clock: {SceneLighting.HourName(want)}");
        }

        int seenHour = -1, hourReactTo;
        /// <summary>QA: how many times dusk has sent the kiln swifts up.</summary>
        public static int DuskFlights { get; private set; }
        float hourReactAt = -1f;

        /// <summary>The town notices the light turning (8 Dec 2026): when Amber Dusk comes the kiln swifts go up to feed in
        /// the evening air, as swifts do; at first light the pigeons near the children lift off the roofs. A beat after the
        /// change, once the new light has mostly eased in.</summary>
        void NoticeTheHour()
        {
            var s = SettingsService.Current;
            if (s == null) return;
            if (seenHour < 0) { seenHour = s.SunHour; return; }
            if (s.SunHour != seenHour) { seenHour = s.SunHour; hourReactTo = seenHour; hourReactAt = Time.unscaledTime + 1.8f; }
            if (hourReactAt < 0f || Time.unscaledTime < hourReactAt || Time.timeScale <= 0f || MenuRoot.Blocking || !refsBound) return;
            RebindCreatures();
            if (hourReactTo == GameSettings.SunDusk && swifts != null && swifts.AnyLive)
            {   // a few swifts are out on one of their own sorties: the whole flock goes up once they are back in the flues
                if (Time.unscaledTime > hourReactAt + 10f) { hourReactAt = -1f; Debug.Log("[Ochrebound] the hour turns: the kiln swifts were still out, so they stay out"); }
                return;
            }
            if (hourReactTo == GameSettings.SunDusk && swifts == null) Debug.Log("[Ochrebound] the hour turns: no kiln swifts in this street");
            hourReactAt = -1f;
            if (hourReactTo == GameSettings.SunDusk && swifts != null)
            {
                swifts.Startle(); DuskFlights++;
                if (ishia != null && ishia.RenderPosition.x >= 18f && ishia.RenderPosition.x <= 50f) FieldLedger.Witness("swifts");   // seen from Old Kiln Square
                Debug.Log("[Ochrebound] the hour turns: the kiln swifts go up into the dusk");
            }
            else if (hourReactTo == GameSettings.SunMorning && flocks != null && ishia != null)
            {
                float ix = ishia.RenderPosition.x; int lifted = 0;
                for (int i = 0; i < flocks.Length; i++)
                {
                    var fl = flocks[i];
                    if (fl != null && fl.Body != null && fl.Perched && Mathf.Abs(fl.Body.bounds.center.x - ix) < 16f) { fl.Startle(); lifted++; }
                }
                if (lifted > 0) Debug.Log($"[Ochrebound] the hour turns: first light, {lifted} flock(s) lift off the roofs");
            }
        }

        void Update()
        {
            FollowTheClock();
            if (!refsBound) BindRefs();
            NoticeTheHour();
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (beckonCooldown > 0f) beckonCooldown = Mathf.Max(0f, beckonCooldown - dt);
            if (beckonTimer > 0f) beckonTimer = Mathf.Max(0f, beckonTimer - dt);

            if (!MenuRoot.Blocking && !ViewfinderMode.Active && Time.timeScale > 0f)
            {
                if (GameControls.Hour != null && GameControls.Hour.WasPressedThisFrame()) CycleSunHour();

                bool free = CanActOnStreet();
                if (free && GameControls.Rest != null && GameControls.Rest.WasPressedThisFrame())
                {
                    if (restState == RestPhase.None && Mathf.Abs(ishia.Model.Velocity.X) < 0.7f) BeginRest();
                    else if (restState == RestPhase.TurningAway || restState == RestPhase.Holding) BeginUnwindRest();
                }
                else if (free && GameControls.Beckon != null && GameControls.Beckon.WasPressedThisFrame() && beckonCooldown <= 0f && Mathf.Abs(ishia.Model.Velocity.X) < 0.7f)
                {
                    if (restState != RestPhase.None) ReleaseRestImmediate();
                    TriggerBeckon();
                }
            }

            TickBeckon();
            TickRest(dt);
        }

        void BeginRest()
        {
            if (ishiaAnim == null || ishia == null) return;
            ishia.BrakeTo = float.NaN;
            if (ishia.Model != null) ishia.Model.Velocity = new Ochrebound.Core.Vec2(0f, ishia.Model.Velocity.Y);
            if (ishiaAnim.Gesturing) ishiaAnim.InterruptGesture();
            if (kaiAnim != null && kaiAnim.Gesturing) kaiAnim.InterruptGesture();
            restState = RestPhase.TurningAway;
            ishTurnP = 0f; kaiTurnP = 0f; kaiDelay = 0f;
            // under the night sky, resting is looking up: the sky answers with a shooting star, at most once in 40 s
            if (SceneLighting.Night > 0.9f && NightOfTheBasin.Instance != null && Time.unscaledTime >= nextWish)
            { nextWish = Time.unscaledTime + 40f; NightOfTheBasin.Instance.AskForAWish(); }
            ishRestFacing = ishiaAnim.VisualFacing != 0 ? ishiaAnim.VisualFacing : 1;
            kaiJoinedRest = kai != null && kaiAnim != null && kai.DrawOverride == null
                            && kai.Model != null && kai.Model.Phase == MovePhase.Grounded
                            && Mathf.Abs(kai.Position.x - ishia.Position.x) < 4.5f;
            kaiRestFacing = kaiAnim != null && kaiAnim.VisualFacing != 0 ? kaiAnim.VisualFacing : ishRestFacing;
            Debug.Log("[Ochrebound] rest: Ishia and Kai turn to gaze over the quarter");
        }

        /// <summary>Something asks them to go. A rest unwinds to side-on the way a walk unwinds it (never a pop), or, with
        /// immediate (a stitch press, StitchStep: its cells cover the change of pose), is let go in this frame; a beckon ends
        /// now (both gestures unwind in GestureUnwind, Kai's pending answer is dropped). Nothing happens if they are neither
        /// resting nor beckoning.</summary>
        public static void Leave(bool immediate = false)
        {
            var s = Instance;
            if (s == null) return;
            if (immediate) s.ReleaseRestImmediate(); else s.BeginUnwindRest();
            if (s.beckonTimer > 0f)
            {
                s.beckonTimer = 0f;
                s.kaiBeckonAt = -1f;
                if (s.ishiaAnim != null) s.ishiaAnim.InterruptGesture();
                if (s.kaiAnim != null) s.kaiAnim.InterruptGesture();
            }
        }

        void BeginUnwindRest()
        {
            if (restState == RestPhase.None || restState == RestPhase.Returning) return;
            restState = RestPhase.Returning;
        }

        void ReleaseRestImmediate()
        {
            if (restState == RestPhase.None) return;
            restState = RestPhase.None;
            ishTurnP = kaiTurnP = 0f;
            if (ishia != null) ishia.HoldMove = false;
            if (ishiaAnim != null && (ishiaAnim.ForceClip == "turn_away" || ishiaAnim.ForceClip == "back_idle"))
            { ishiaAnim.ForceClip = null; ishiaAnim.ForceFacing = 0; }
            if (kaiAnim != null && (kaiAnim.ForceClip == "turn_away" || kaiAnim.ForceClip == "back_idle"))
            { kaiAnim.ForceClip = null; kaiAnim.ForceFacing = 0; }
        }

        void TickRest(float dt)
        {
            bool wantBreath = restState == RestPhase.Holding && !SettingsService.Current.ReducedMotion && !ViewfinderMode.Active;
            restBreath = Mathf.MoveTowards(restBreath, wantBreath ? 1f : 0f, dt / (wantBreath ? 2.2f : 0.65f));
            if (restState == RestPhase.None) return;

            // Cancel immediately if entering a menu, climb, home arch, or parapet
            bool onParapet = VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            if (ishia == null || ishiaAnim == null || onParapet || DepthClimbPath.Busy || HomeArch.KidsAway || ishia.DrawOverride != null)
            {
                ReleaseRestImmediate();
                return;
            }
            if (MenuRoot.Blocking || ViewfinderMode.Active) return;   // hold exact pose while paused or framing in Viewfinder

            // Any movement, jump, or inspect input smoothly unwinds their turn back to side-on before stepping
            bool wantsLeave = Mathf.Abs(ishia.RawInput.X) > 0.1f || ishia.RawInput.JumpPressed
                              || (GameControls.Interact != null && GameControls.Interact.WasPressedThisFrame())
                              || (ishia.Model != null && ishia.Model.Phase != MovePhase.Grounded);
            if (wantsLeave && restState != RestPhase.Returning)
            {
                if (Mathf.Abs(ishia.RawInput.X) > 0.1f) ishRestFacing = ishia.RawInput.X > 0f ? 1 : -1;
                restState = RestPhase.Returning;
            }

            if (dt <= 0f) return;

            if (restState == RestPhase.TurningAway)
            {
                ishTurnP = Mathf.Min(1f, ishTurnP + dt / TurnSeconds);
                if (kaiJoinedRest)
                {
                    kaiDelay += dt;
                    if (kaiDelay >= KaiJoinDelay) kaiTurnP = Mathf.Min(1f, kaiTurnP + dt / TurnSeconds);
                }
                if (ishTurnP >= 1f && (!kaiJoinedRest || kaiTurnP >= 1f)) restState = RestPhase.Holding;
            }
            else if (restState == RestPhase.Returning)
            {
                ishTurnP = Mathf.Max(0f, ishTurnP - dt / (TurnSeconds * 0.72f));
                if (kaiJoinedRest) kaiTurnP = Mathf.Max(0f, kaiTurnP - dt / (TurnSeconds * 0.72f));
                if (ishTurnP <= 0f && (!kaiJoinedRest || kaiTurnP <= 0f))
                {
                    ReleaseRestImmediate();
                    return;
                }
            }

            // Apply hand-drawn frames to Ishia (and Kai if he joined cleanly)
            ishia.HoldMove = true;
            ApplyBackPose(ishiaAnim, ishTurnP, ishRestFacing);
            if (kaiJoinedRest && kaiAnim != null && kai != null && kai.DrawOverride == null)
            {
                if (kaiTurnP > 0.001f) ApplyBackPose(kaiAnim, kaiTurnP, kaiRestFacing);
                else if (kaiAnim.ForceClip == "turn_away" || kaiAnim.ForceClip == "back_idle") { kaiAnim.ForceClip = null; kaiAnim.ForceFacing = 0; }
            }
        }

        static void ApplyBackPose(CharacterAnimationDriver anim, float p, int facing)
        {
            if (p >= 0.999f)
            {
                anim.ForceClip = "back_idle";
                anim.ForceFrame = Mathf.Repeat(LiveClock.Time * 24f, Mathf.Max(1f, anim.ClipLength("back_idle")));
            }
            else
            {
                anim.ForceClip = "turn_away";
                anim.ForceFrame = Mathf.Clamp01(p) * Mathf.Max(0f, anim.ClipLength("turn_away") - 1f);
            }
            anim.ForceFacing = facing;
        }

        void TriggerBeckon()
        {
            if (ishia == null || ishiaAnim == null) return;
            beckonCooldown = 2.4f;
            beckonTimer = 2.0f;
            beckonCycle++;
            ishia.BrakeTo = float.NaN;
            if (ishia.Model != null) ishia.Model.Velocity = new Ochrebound.Core.Vec2(0f, ishia.Model.Velocity.Y);

            // Alternate between Ishia's verified expressive clips so consecutive beckons feel alive, never robotic
            string ishClip = (beckonCycle % 2 == 1) ? "i_sky" : "p_point";
            if (!ishiaAnim.PlayGesture(ishClip) && ishClip != "i_sky") ishiaAnim.PlayGesture("i_sky");

            if (kaiAnim != null && kai != null && kai.DrawOverride == null && kai.Model != null && kai.Model.Phase == MovePhase.Grounded)
            {
                kaiBeckonClip = (beckonCycle % 2 == 1) ? "k_scan" : "p_follow";
                kaiBeckonAt = LiveClock.Time + 0.34f;
            }

            float ix = ishia.RenderPosition.x;
            int answered = 0;
            RebindCreatures();

            var cat = SceneLighting.Night > 0.5f ? CommaCat.Current : comma;   // the Comma the street shows now
            if (cat != null && Mathf.Abs(cat.CentreX - ix) < 10f) { cat.NudgeFromChild(); answered++; }
            if (flocks != null)
            {
                for (int i = 0; i < flocks.Length; i++)
                {
                    var fl = flocks[i];
                    if (fl != null && fl.Body != null && fl.Perched && Mathf.Abs(fl.Body.bounds.center.x - ix) < 14f)
                    { fl.Startle(); answered++; }
                }
            }
            if (perchedBirds != null)
            {
                for (int i = 0; i < perchedBirds.Length; i++)
                {
                    var pb = perchedBirds[i];
                    if (pb != null && pb.Perched && Mathf.Abs(pb.transform.position.x - ix) < 12f)
                    { pb.Startle(); answered++; }
                }
            }
            if (mothSwarms != null)
            {
                for (int i = 0; i < mothSwarms.Length; i++)
                {
                    var cm = mothSwarms[i];
                    if (cm != null && Mathf.Abs(cm.Centre.x - ix) < 8f) { cm.Stir(); answered++; }
                }
            }
            if (swifts != null && ix >= 22f && ix <= 46f && !swifts.AnyLive) { swifts.Startle(); answered++; }

            Debug.Log($"[Ochrebound] beckon at x {ix:0.0} m: {answered} street life responder(s) answered");
        }

        void TickBeckon()
        {
            if (kaiBeckonAt < 0f || LiveClock.Time < kaiBeckonAt) return;
            kaiBeckonAt = -1f;
            if (kaiAnim != null && kai != null && kai.DrawOverride == null && kai.Model != null && kai.Model.Phase == MovePhase.Grounded)
            {
                if (!kaiAnim.PlayGesture(kaiBeckonClip) && kaiBeckonClip != "k_scan") kaiAnim.PlayGesture("k_scan");
            }
        }
    }
}
