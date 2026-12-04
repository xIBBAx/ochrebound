using System;
using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Chooses drawings from what the body is doing (owner overhaul, 26 Nov 2026: the children never run; a calm stroll,
    /// an eased first step, a stopping step that lands on a footfall and settles, an unhurried turn, varied idles).
    /// Physics moves on the first step after input; the drawings follow it, never the other way round, except where a
    /// stop is asked to end on a footfall (PlatformerController.BrakeTo) and while a gesture unwinds (at most ~0.2 s).
    ///
    /// Clips (CharacterArt.AnimClip.Index):
    ///  * "distance" (walk and its gaze banks, walk_start, walk_stop_r/l): the drawing is picked by how far
    ///    the body has travelled, and between drawings the sprite is nudged back by the fraction already travelled, so
    ///    the planted foot stays exactly where it touched down (tools/anim/locomotion.py, tools/anim/acting.py).
    ///  * "air" (jump_stand): by vertical speed.
    ///  * "time" (idle, settle, turn, land, gestures): by the clock at 24 fps.
    /// Gaze: CharacterAwareness / SiblingDirector set Gaze ("up": chin lifts; "look": the head turns into the scene); the
    /// walk swaps to that bank through its half-turned drawings, as a hand-drawn head turn has an in-between.
    /// Runs after the body has interpolated its visual (order -50) and before the camera focus (-30).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class CharacterAnimationDriver : MonoBehaviour
    {
        public PlatformerController Body;
        public FrameAnimator Anim;
        public SpriteRenderer Sprite;
        /// <summary>Seconds a turn in the air takes on screen: the drawing narrows to 30 % and opens the other way (a paper
        /// turn), so reversing mid-jump never pops (owner, 26 Nov 2026: "mid-air turning during a jump ... no flip-pop").</summary>
        public float AirTurnTime = 0.12f;
        [Tooltip("Seconds a head turn between gaze banks takes (through the half-turned drawings)")] public float GazeTurn = 0.22f;
        [Tooltip("An interrupted gesture unwinds to the standing drawing in at most this long")] public float GestureUnwind = 0.2f;
        /// <summary>A drop with no jump onto ground at most this far below the feet is a step down (a stair, a kerb, the
        /// ledge at the top of the Door's stairs): the walk or the stand carries on over it, as a person steps down, instead
        /// of the falling drawing and a landing crouch (2 Dec 2026: Play mode showed both children hopping down every stair,
        /// the falling drawing for 2-4 frames each step, and a landing crouch after the 21 cm ledge).</summary>
        [Tooltip("A no-jump drop onto ground this close below the feet is walked, not fallen (m)")] public float StepDownReach = 0.3f;
        [Tooltip("...for at most this long in the air (s)")] public float StepDownTime = 0.3f;

        public int VisualFacing { get; private set; } = 1;
        public string Mode { get; private set; } = "idle";
        public float CyclePhase => phase;
        public float FootLockOffset => offset;
        /// <summary>"", "up" or "look": where the head should go while walking (set every frame by the awareness).</summary>
        [NonSerialized] public string Gaze = "";
        public string Gesture => gesture;
        public bool Gesturing => gesture != null;
        /// <summary>A scripted path drives the drawing (DepthClimbPath): this clip at this frame, facing this way, instead of
        /// the walk/stand logic (the depth scale and the facing are still applied as always). Null: the normal logic.</summary>
        /// <summary>A stitch's arrival (World.StitchInk): the whole drawing scaled about her feet, x along the street and y
        /// up, (1,1) at rest. Set before this LateUpdate; the drawing is never cut or reshaped, only scaled.</summary>
        [System.NonSerialized] public Vector2 StitchStretch = Vector2.one;
        [System.NonSerialized] public string ForceClip;
        [System.NonSerialized] public float ForceFrame;
        [System.NonSerialized] public int ForceFacing;
        /// <summary>The clip's length in 24 fps frames (0 when it is not in the art).</summary>
        public float ClipLength(string clip) { var c = Anim != null && Anim.Art != null ? Anim.Art.Get(clip) : null; return c != null ? c.Length : 0f; }
        /// <summary>Standing still on the ground in the idle loop: a gesture may begin.</summary>
        public bool CanGesture => gesture == null && Mode == "idle" && Body != null && Body.Model != null
                                  && Body.Model.Phase == MovePhase.Grounded && Mathf.Abs(Body.Model.Velocity.X) < 0.01f;
        public event Action<string> GestureEnded;

        float phase, offset, moveSign = 1f;
        float lastX; bool hasLast;
        float startTravel = -1f;                                  // >= 0 while the first step plays
        float stopAt = -1f, stopTravel; string stopClip;          // stopping: distance to the footfall, travel since it
        bool settling, landing;
        float exitClock;
        int seenJumps, seenLands, seenRecoveries;
        string gazeKind = ""; float gazeLevel;
        string gesture; float gestureT; bool unwinding; float unwindRate;
        float airFor; bool steppingDown;
        readonly WallContactModel wall = new WallContactModel();
        WallState lastWall;

        void Start()
        {
            seenJumps = Body.Model.JumpCount; seenLands = Body.Model.LandCount;
            if (Has("idle")) Anim.Play("idle", true);
        }

        bool Has(string clip) => Anim.Art != null && Anim.Art.Get(clip) != null;

        // ------------------------------------------------------------------------------------------------ gestures
        /// <summary>Play a standing gesture (it starts and ends on the idle drawing). False when not standing idle.</summary>
        public bool PlayGesture(string clip)
        {
            if (!CanGesture || !Has(clip)) return false;
            gesture = clip; gestureT = 0f; unwinding = false;
            Anim.Play(clip, true);
            Mode = clip;
            return true;
        }

        /// <summary>Unwind the gesture back to the standing drawing quickly (the stick or a laugh interrupts it).</summary>
        public void InterruptGesture() { if (gesture != null) BeginUnwind(); }

        /// <summary>End the gesture on this very frame, back on the standing drawing (a stitch carries them off: the stitch's
        /// cells cover the change of pose, so there is nothing to unwind on screen).</summary>
        public void EndGestureNow()
        {
            if (gesture == null) return;
            var g = gesture; gesture = null; unwinding = false; gestureT = 0f;
            if (Body != null) Body.HoldMove = false;
            Anim.Play("idle", true); Mode = "idle";
            GestureEnded?.Invoke(g);
        }

        /// <summary>The rewind's pace is fixed when it begins, so the drawing is home in GestureUnwind from wherever the gesture
        /// was (2 Dec 2026: the old pace slowed as it neared home, an exponential that took ~0.65 s from deep in a long
        /// beat while the body was held: in Play mode Ishia ignored the stick for 0.67 s and Kai set off without her).</summary>
        void BeginUnwind()
        {
            if (unwinding) return;
            unwinding = true;
            unwindRate = Mathf.Max(24f, gestureT / Mathf.Max(0.02f, GestureUnwind));
        }

        void StepGesture(float dt)
        {
            var c = Anim.Art.Get(gesture);
            float len = c != null ? c.Length : 0f;
            if (unwinding) gestureT -= dt * unwindRate;
            else gestureT += dt * 24f;
            if (c == null || gestureT >= len - 0.001f || gestureT <= 0f)
            {
                var g = gesture; gesture = null; unwinding = false; Body.HoldMove = false;
                Anim.Play("idle", true); Mode = "idle";
                GestureEnded?.Invoke(g);
                return;
            }
            Anim.Play(gesture, true, gestureT);
            Mode = gesture;
        }

        // ------------------------------------------------------------------------------------------------ frame
        void LateUpdate()
        {
            var m = Body.Model;
            float dt = Time.deltaTime;
            Vector2 rp = Body.RenderPosition;
            float dx = hasLast ? rp.x - lastX : 0f;
            lastX = rp.x; hasLast = true;
            if (Mathf.Abs(dx) > 0.5f) dx = 0f;                                        // teleport: never feed jump delta into walk phase
            if (Mathf.Abs(dx) > 1e-5f) moveSign = Mathf.Sign(dx);
            float vx = m.Velocity.X, vy = m.Velocity.Y, speed = Mathf.Abs(vx);
            bool grounded = m.Phase == MovePhase.Grounded;
            bool jumped = m.JumpCount != seenJumps, landed = m.LandCount != seenLands;
            seenJumps = m.JumpCount; seenLands = m.LandCount;
            bool locomotion = false;
            bool stick = Mathf.Abs(Body.RawInput.X) > 0.1f;
            // a step down: off the ground without a jump, ground within StepDownReach below the feet, not for long
            airFor = grounded ? 0f : airFor + dt;
            bool stepDown = !grounded && !jumped && !jumpedFromGround && airFor <= StepDownTime && vy <= 0.05f
                            && Physics2D.BoxCast(Body.Position + new Vector2(0f, 0.05f), new Vector2(Body.BoxSize.x * 0.9f, 0.04f), 0f, Vector2.down,
                                                 StepDownReach + 0.05f, Body.WorldMask).collider != null;   // the whole footprint: on 0.2 m treads the box rides a step's corner
            if (landed && steppingDown) landed = false;       // the foot found the lower step: no landing, the stride runs on
            steppingDown = stepDown;
            StepGaze(dt);
            if (ForceClip != null && Has(ForceClip))
            {   // a scripted path (the stair / arch / rest): clear ground stop/settle state so nothing pops on exit
                ResetGroundStates();
                if (gesture != null) { gesture = null; unwinding = false; Body.HoldMove = false; }
                Anim.Play(ForceClip, true, ForceFrame);
                Mode = ForceClip;
                if (ForceFacing != 0) VisualFacing = ForceFacing;
                offset = 0f;
                Finish(true, dt);
                return;
            }

            // a gesture holds the standing body; the stick or a jump unwinds it first (the body waits at most ~0.2 s)
            if (gesture != null)
            {
                if (stick || jumped || !grounded) { BeginUnwind(); Body.HoldMove = stick; }
                if (!jumped && grounded)
                {
                    StepGesture(dt);
                    if (gesture != null) { Finish(false, dt); return; }
                }
                else { gesture = null; unwinding = false; Body.HoldMove = false; }
            }

            if (!grounded && !stepDown)
            {
                ResetGroundStates();
                wall.Step(false, false, 0f, speed, dt);
                // falling: the last drawing (feet reaching for the ground) at the speed a full jump lands with, from the tuning (a
                // ~1 m human jump lands at ~6.9 m/s; the old fixed 12 m/s was the 2.35 m jump's)
                float fallRef = Mathf.Max(1f, Mathf.Sqrt(2f * m.T.Gravity * m.T.FallGravity * m.T.JumpHeight));
                float s = vy > 0f ? 6f * (1f - Mathf.Clamp01(vy / m.T.JumpSpeed)) : 6f + 6f * Mathf.Clamp01(-vy / fallRef);
                if (!jumpedFromGround && !jumped) s = Mathf.Max(s, 7.2f);   // stepped off a ledge: no push-off or tuck
                if (jumped) jumpedFromGround = true;
                ShowNearest("jump_stand", s);
                Mode = "air";
                if (Mathf.Abs(Body.LastInput.X) > 0.1f) VisualFacing = Body.LastInput.X > 0 ? 1 : -1;
                else if (speed > 0.3f) VisualFacing = vx > 0 ? 1 : -1;
            }
            else
            {
                jumpedFromGround = false;
                // a body that has just freed itself from stone or a lip settles like a small landing (PlatformerController.Footing)
                if (Body.Recoveries != seenRecoveries) { seenRecoveries = Body.Recoveries; if (speed < 0.3f && Has("land")) landed = true; }
                if (landed)
                {
                    if (speed > 0.3f) { phase = 0f; startTravel = -1f; }      // land straight into the stride
                    else { landing = true; Anim.Play("land", true); }
                }
                int wallSide = Body.Contacts.WallRight ? 1 : Body.Contacts.WallLeft ? -1 : 0;
                bool chestHigh = wallSide != 0 && Physics2D.Raycast(Body.Position + new Vector2(0f, 1.0f), new Vector2(wallSide, 0f),
                                                                     Body.BoxSize.x * 0.5f + 0.08f, Body.WorldMask).collider != null;
                var ws = wall.Step(true, chestHigh, Body.LastInput.X * wallSide, speed, dt);
                if (arrived && stick && (speed <= 0.01f || Mathf.Sign(Body.RawInput.X) == Mathf.Sign(vx))) { arrived = false; Body.BrakeTo = -1f; }
                if (m.Turning)
                {
                    ResetGroundStates();
                    Turn(m);
                }
                else if (ws != WallState.None)
                {
                    ResetGroundStates();
                    WallPose(ws, wallSide, dt);
                }
                else if ((speed > 0.01f && !arrived) || stopAt >= 0f && stopClip != null)
                {
                    landing = settling = false;
                    Travel(m, speed, dx, stick, ref locomotion);
                }
                else
                {
                    // standing: the stopping step's settle, a landing, then the idle loop (an arrived body still drifting
                    // the last centimetres of its stop is held at a stand by the model: BrakeTo at its 0.0005 floor)
                    startTravel = -1f; stopAt = -1f; stopClip = null;
                    if (arrived && speed > 0.01f) Body.BrakeTo = 0.0005f; else { arrived = false; Body.BrakeTo = -1f; }
                    if (settling && (Anim.Current != "settle" || Anim.Finished)) settling = false;
                    if (landing && (Anim.Current != "land" || Anim.Finished)) landing = false;
                    if (settling) Mode = "settle";
                    else if (landing) Mode = "land";
                    else { Mode = "idle"; Anim.Play("idle"); }
                    Anim.Rate = 1f;
                    Anim.Tick(dt);
                    VisualFacing = m.Facing;
                }
            }
            if (wall.State == WallState.None) lastWall = WallState.None;
            Finish(locomotion, dt);
        }

        bool jumpedFromGround;

        void ResetGroundStates()
        {
            startTravel = -1f; stopAt = -1f; stopClip = null; settling = landing = arrived = false;
            if (Body != null) Body.BrakeTo = -1f;
        }

        void Finish(bool locomotion, float dt)
        {
            // foot lock: exact while a travelling clip plays, eased out afterwards so nothing pops
            if (!locomotion) offset = Mathf.MoveTowards(offset, 0f, 2.5f * dt);
            var v = Anim.transform.position;
            Anim.transform.position = new Vector3(v.x + offset, v.y, v.z);
            // a turn in the air: narrow, flip at the middle, open (on the ground the turn drawings do it)
            if (baseScaleX == 0f) { baseScaleX = Sprite.transform.localScale.x; baseScaleY = Sprite.transform.localScale.y; }
            bool air = Body.Model.Phase != MovePhase.Grounded;
            if (shownFacing == 0) shownFacing = VisualFacing;
            if (VisualFacing != shownFacing && air && AirTurnTime > 0f)
            {
                if (airTurn < 0f) airTurn = 0f;
                else if (airTurn >= 0.5f) airTurn = 1f - airTurn;   // reversed mid-air again: narrow smoothly back through 30 %
            }
            float squeeze = 1f;
            if (airTurn >= 0f)
            {
                airTurn += dt / AirTurnTime;
                if (airTurn >= 0.5f) shownFacing = VisualFacing;
                squeeze = airTurn < 0.5f ? Mathf.Lerp(1f, 0.3f, airTurn / 0.5f) : Mathf.Lerp(0.3f, 1f, (airTurn - 0.5f) / 0.5f);
                if (airTurn >= 1f || !air) { airTurn = -1f; squeeze = 1f; shownFacing = VisualFacing; }
            }
            else shownFacing = VisualFacing;
            var ls = Sprite.transform.localScale;
            // walking up the paving and back (World.StreetDepthLane, round the well): a touch smaller further back; while the
            // lane bends the body turns a little toward where it is going (its silhouette narrows, at most 3.5 %) and leans
            // into the bend (at most 1.5 deg about the feet). All rigid: the drawing itself never stretches or tears
            float ds = Body != null ? Body.DepthScale : 1f;
            float steer = Body != null && Body.Model != null ? Body.DepthSlope * Body.Model.Velocity.X : 0f;   // m/s up or down the paving
            float k = 1f - Mathf.Exp(-dt * 9f);
            turnNow += (Mathf.Clamp01(Mathf.Abs(steer) / 0.6f) * 0.035f - turnNow) * k;
            leanNow += (-Mathf.Sign(Body != null && Body.Model != null ? Body.Model.Velocity.X : 0f) * Mathf.Clamp01(Mathf.Abs(steer) / 0.6f) * 1.5f - leanNow) * k;
            Sprite.transform.localScale = new Vector3(baseScaleX * squeeze * ds * (1f - turnNow) * StitchStretch.x, (baseScaleY == 0f ? ls.y : baseScaleY) * ds * StitchStretch.y, ls.z);
            Sprite.transform.localRotation = Quaternion.Euler(0f, 0f, leanNow);
            Sprite.flipX = shownFacing < 0;
        }
        float baseScaleX, baseScaleY, airTurn = -1f, turnNow, leanNow; int shownFacing;

        // ------------------------------------------------------------------------------------------------ walking
        void Travel(MovementModel m, float speed, float dx, bool stick, ref bool locomotion)
        {
            var walk = Anim.Art.Get("walk");
            float stride = walk != null && walk.StrideM > 0f ? walk.StrideM : 1f;
            VisualFacing = Mathf.Abs(m.Velocity.X) > 0.01f ? (m.Velocity.X > 0 ? 1 : -1) : m.Facing;
            float ad = Mathf.Abs(dx);

            // the first step from standing (its last drawing is the walk at the left heel strike, phase 0.5)
            bool fromStand = Mode == "idle" || Mode == "settle" || Mode == "land" || Mode == "turn"
                             || (Mode.Length > 1 && Mode[1] == '_' && (Mode[0] == 'i' || Mode[0] == 'k' || Mode[0] == 'p' || Mode[0] == 'r'));
            if (fromStand && startTravel < 0f && stopAt < 0f && Has("walk_start")) startTravel = 0f;

            // the stick let go (or pushed the other way: the turn comes after a stand): arrive at a stand exactly at the end
            // of a stopping step that begins on the next footfall
            float sx = Body.RawInput.X;
            bool reverse = stick && Mathf.Abs(m.Velocity.X) > 0.01f && Mathf.Sign(sx) != Mathf.Sign(m.Velocity.X);
            // turning back from a shuffle (slower than TurnStepMinSpeed) the body just stops (the model's skid: a few cm)
            // and turns: a whole stopping step from there took seconds, the body speeding up the wrong way to finish it
            bool slowTurn = reverse && speed < TurnStepMinSpeed;
            if ((!stick || reverse) && stopAt < 0f && !arrived && !slowTurn) BeginStop(m, speed, stride);
            if (stick && !reverse && stopAt >= 0f)
            {   // changed its mind: walk on (from inside the stopping step, the stride resumes from its footfall)
                if (stopClip != null && stopTravel > 0f) phase = Mathf.Repeat(StopContactPhase() + stopTravel / stride, 1f);
                stopAt = -1f; stopClip = null; Body.BrakeTo = -1f;
            }

            if (startTravel >= 0f)
            {
                var st = Anim.Art.Get("walk_start");
                startTravel += ad;
                if (st != null && startTravel < st.StrideM)
                {
                    DistanceDrawing("walk_start", st, startTravel / st.StrideM);
                    if (stopAt >= 0f) stopAt -= ad;
                    locomotion = true;
                    return;
                }
                float over = st != null ? startTravel - st.StrideM : 0f;
                startTravel = -1f;
                phase = Mathf.Repeat(0.5f + over / stride, 1f);
                if (stopAt >= 0f)
                {   // let go during the first step: its stopping step begins exactly where the first step ends
                    stopAt = 0f; stopClip = pendingStop; stopTravel = 0f; phase = 0.5f; ad = over;
                }
                else ad = 0f;
            }

            if (stopAt >= 0f)
            {
                if (stopClip == null)
                {
                    float step = Mathf.Min(ad, stopAt);
                    stopAt -= step; ad -= step;
                    phase = Mathf.Repeat(phase + step / stride, 1f);
                    if (stopAt <= 1e-4f) { stopClip = pendingStop; stopTravel = 0f; }
                }
                if (stopClip != null)
                {
                    var sc = Anim.Art.Get(stopClip);
                    stopTravel += ad;
                    float u = sc != null && sc.StrideM > 0f ? stopTravel / (sc.StrideM * stopScale) : 1f;
                    if (u >= 0.999f || speed <= 0.01f && (Body.BrakeTo <= 0.002f || Mathf.Abs(dx) < 1e-4f))
                    {   // the trailing foot is down beside the other: the weight settles, and the body stands HERE. With the
                        // last centimetres of its stop not yet run out (u reaches 1 a hair before BrakeTo does) the next frame
                        // used to begin a fresh stop, a whole step more, speeding the body up again: held on the opposite
                        // stick a child shuffled on the old way for seconds (Play mode, 27 Nov)
                        stopAt = -1f; stopClip = null;
                        arrived = speed > 0.01f; Body.BrakeTo = arrived ? 0.0005f : -1f;
                        settling = Has("settle"); if (settling) Anim.Play("settle", true);
                        Mode = settling ? "settle" : "idle";
                        if (!settling) Anim.Play("idle", true);
                        return;
                    }
                    DistanceDrawing(stopClip, sc, u, stopScale);
                    locomotion = true;
                    return;
                }
            }
            phase = Mathf.Repeat(phase + ad / stride, 1f);
            var bank = Bank();
            var c = Anim.Art.Get(bank) ?? walk;
            if (c == null) return;
            int n = c.Drawings.Count;
            float p = phase * n;
            int idx = Mathf.RoundToInt(p);
            float frac = p - idx;
            Anim.Show(c.Name, idx % n);
            offset = -frac * (c.StrideM / n) * moveSign;
            Mode = "walk";
            locomotion = true;
        }

        string pendingStop;
        float stopScale = 1f;   // the stopping step's length against its drawing's stride (0.75..1.25: onto a whole tread)
        bool arrived;   // a stopping step has ended: the body stands there (no fresh stop) until it is at rest or walks on
        /// <summary>Turning back slower than this (m/s), the body skips the stopping step: the model's skid stops it in a
        /// few cm and it turns at once.</summary>
        public const float TurnStepMinSpeed = 0.9f;

        float StopContactPhase() => pendingStop == "walk_stop_l" ? 0.5f : 0f;

        /// <summary>The distance a stop asked for now would take: to the next footfall, plus its stopping step.</summary>
        public float PredictStopDistance()
        {
            var walk = Anim != null && Anim.Art != null ? Anim.Art.Get("walk") : null;
            if (walk == null || walk.StrideM <= 0f) return 0.3f;
            Pick(phase, walk.StrideM, out float d, out string clip);
            var sc = Anim.Art.Get(clip);
            return d + (sc != null ? sc.StrideM : 0f) + (startTravel >= 0f && Anim.Art.Get("walk_start") is AnimClip st ? Mathf.Max(0f, st.StrideM - startTravel) : 0f);
        }

        void Pick(float ph, float stride, out float d, out string clip)
        {
            // the nearer heel strike at least 3 cm ahead: right at phase 0 (stop_r), left at 0.5 (stop_l)
            float dr = Mathf.Repeat(0f - ph, 1f) * stride, dl = Mathf.Repeat(0.5f - ph, 1f) * stride;
            if (dr < 0.03f) dr += stride;
            if (dl < 0.03f) dl += stride;
            if (dr <= dl) { d = dr; clip = "walk_stop_r"; } else { d = dl; clip = "walk_stop_l"; }
            if (!Has(clip)) { clip = null; }
        }

        void BeginStop(MovementModel m, float speed, float stride)
        {
            if (!Has("walk_stop_r") || !Has("walk_stop_l")) return;
            float d; string clip;
            stopScale = 1f;
            if (startTravel >= 0f)
            {   // inside the first step: it ends on the left heel strike, where the left stopping step begins
                var st = Anim.Art.Get("walk_start");
                d = Mathf.Max(0f, (st != null ? st.StrideM : 0f) - startTravel); clip = "walk_stop_l";
            }
            else
            {
                Pick(phase, stride, out d, out clip);
                // a stop that would end half off a stair's lip (Footing then shoves the standing body back onto a tread: in Play
                // mode, 2 Dec 2026, a 0.2 m slide and a landing crouch, with Kai walking back to keep his place) lands on a
                // whole tread instead, as a person shortens or lengthens the last step: the stopping step's length within
                // 0.75..1.25 of its drawing's, or one footfall later; the nearest to the plain stop wins; none: the plain stop
                if (clip != null)
                {
                    int dir = Mathf.Abs(m.Velocity.X) > 0.01f ? (m.Velocity.X > 0f ? 1 : -1) : VisualFacing;
                    float best = float.MaxValue, bd = d, bk = 1f; string bc = clip;
                    for (int k = 0; k < 2; k++)                      // at most one footfall more (two carried Kai off the stairs)
                    {
                        string ck = k % 2 == 0 ? clip : (clip == "walk_stop_r" ? "walk_stop_l" : "walk_stop_r");
                        var cc = Anim.Art.Get(ck); float sm = cc != null ? cc.StrideM : 0f, dk = d + k * stride * 0.5f;
                        for (int j = 0; j <= 10; j++)
                        {
                            float scale = 1f + (j % 2 == 1 ? -1f : 1f) * Mathf.Ceil(j / 2f) * 0.05f;
                            float cost = k * 0.5f + Mathf.Abs(scale - 1f) * 2f;
                            if (cost >= best) continue;
                            float ex = Body.Position.x + dir * (dk + sm * scale);
                            // whole 3 cm either side too: a stop arrives within ~1-2 cm of its plan, and a tread's whole
                            // window is only ~0.1 m wide (0.35 m treads, a 0.42 m body)
                            if (Body.StandsWhole(ex) && Body.StandsWhole(ex - 0.03f) && Body.StandsWhole(ex + 0.03f)) { best = cost; bd = dk; bc = ck; bk = scale; }
                        }
                    }
                    if (best < float.MaxValue) { d = bd; clip = bc; stopScale = bk; }
                }
            }
            if (clip == null) return;
            var sc = Anim.Art.Get(clip);
            stopAt = d; pendingStop = clip; stopClip = null; stopTravel = 0f;
            Body.BrakeTo = d + (sc != null ? sc.StrideM * stopScale : 0f);
        }

        void DistanceDrawing(string clip, AnimClip c, float u, float strideScale = 1f)
        {
            int n = c.Drawings.Count;
            float p = Mathf.Clamp(u, 0f, 0.9999f) * n;
            int idx = Mathf.Min(n - 1, Mathf.FloorToInt(p + 0.5f));
            float frac = p - idx;
            Anim.Show(clip, idx);
            offset = -frac * (c.StrideM * strideScale / n) * moveSign;
            Mode = clip;
        }

        // ------------------------------------------------------------------------------------------------ gaze
        void StepGaze(float dt)
        {
            string want = Gaze ?? "";
            float rate = dt / Mathf.Max(0.05f, GazeTurn);
            if (want != gazeKind && gazeKind != "")
            {   // turning from one bank to another goes back through ahead
                gazeLevel = Mathf.MoveTowards(gazeLevel, 0f, rate);
                if (gazeLevel <= 0f) gazeKind = want;
            }
            else
            {
                if (gazeKind == "") gazeKind = want;
                gazeLevel = Mathf.MoveTowards(gazeLevel, want == "" ? 0f : 1f, rate);
                if (gazeLevel <= 0f && want == "") gazeKind = "";
            }
        }

        string Bank()
        {
            if (gazeKind == "" || gazeLevel < 0.2f) return "walk";
            if (gazeKind != bankKind) { bankKind = gazeKind; bankName = "walk_" + gazeKind; bankNameHalf = bankName + "_h"; }
            if (gazeLevel < 0.75f && Has(bankNameHalf)) return bankNameHalf;
            return Has(bankName) ? bankName : "walk";
        }
        string bankKind, bankName, bankNameHalf;   // built once per gaze kind (concatenating them each frame was garbage)

        public string GazeShown => Bank();

        // ------------------------------------------------------------------------------------------------ turning round
        void Turn(MovementModel m)
        {
            var c = Anim.Art.Get("turn");
            VisualFacing = m.Facing;                       // the model flips facing at the middle of the turn
            if (c == null) { Mode = "turn"; Anim.Play("idle"); return; }
            int n = c.Drawings.Count;
            float p = m.TurnProgress;
            float k = p < 0.5f ? p * 2f : (1f - p) * 2f;     // out to facing the camera, then back out the other way
            Anim.Show("turn", Mathf.Clamp(Mathf.RoundToInt(k * (n - 1)), 0, n - 1));
            Mode = "turn";
        }

        /// <summary>Against a wall: bump (contact, absorb, brace), a sustained push, the release. Feet stay planted.</summary>
        void WallPose(WallState ws, int side, float dt)
        {
            string clip = ws == WallState.Bump ? "wall_bump" : ws == WallState.Push ? "wall_push" : "wall_release";
            if (!Has(clip)) clip = "idle";
            if (ws != lastWall || Anim.Current != clip) Anim.Play(clip, ws != lastWall);
            lastWall = ws;
            Anim.Rate = 1f; Anim.Tick(dt);
            if (side != 0) VisualFacing = side;
            Mode = clip;
        }

        /// <summary>Distance-indexed loop with the planted foot held to the ground.</summary>
        void Cycle(string clip, float dx)
        {
            var c = Anim.Art.Get(clip);
            if (c == null || c.StrideM <= 0f) { Anim.Play(clip); Anim.Tick(Time.deltaTime); Mode = clip; return; }
            phase = Mathf.Repeat(phase + Mathf.Abs(dx) / c.StrideM, 1f);
            int n = c.Drawings.Count;
            float p = phase * n;
            int idx = Mathf.RoundToInt(p);
            float frac = p - idx;
            Anim.Show(clip, idx % n);
            offset = -frac * (c.StrideM / n) * moveSign;
            Mode = clip;
        }

        void ShowNearest(string clip, float s)
        {
            var c = Anim.Art.Get(clip);
            if (c == null) return;
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < c.Drawings.Count; i++)
            {
                float d = Mathf.Abs(c.Drawings[i].T - s);
                if (d < bd) { bd = d; best = i; }
            }
            Anim.Show(clip, best);
        }

        public Vector2 ScarfAnchorWorld()
        {
            var d = Anim.CurrentDrawing;
            if (d == null) return Sprite.transform.position;
            // the knot is measured on the drawing at full size: a drawing shown smaller (the street's depth lane, the
            // dye-makers' stair, the High Parapet) carries its knot at the same place on her, not above her head
            // (28 Nov 2026: at 0.62 the scarf rooted 0.45 m over her hair and stood up like a red rod)
            var a = d.ScarfKnot * (Body != null ? Body.DepthScale : 1f);
            if (Sprite.flipX) a.x = -a.x;
            return (Vector2)Sprite.transform.position + a;
        }

        /// <summary>World x of each foot's ground contact in the drawing shown (left heel, right heel), and which are planted.</summary>
        public void FeetWorld(out float leftX, out float rightX, out int planted)
        {
            var d = Anim.CurrentDrawing;
            float x = Sprite.transform.position.x, f = Sprite.flipX ? -1f : 1f;
            if (d == null) { leftX = rightX = x; planted = 0; return; }
            float ds = Body != null ? Body.DepthScale : 1f;
            leftX = x + f * ds * 0.5f * (d.Feet.x + d.Feet.y);
            rightX = x + f * ds * 0.5f * (d.Feet.z + d.Feet.w);
            planted = d.Planted;
        }
    }
}
