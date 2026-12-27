using Ochrebound.Core.Movement;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Kai and Ishia's home, up the alley behind the laundry arch next to the Door (owner, 29 Nov 2026: "make that entry
    /// just like the terrace climb but something different: they can go inside as their home is located inside of here, then
    /// vanish a couple of seconds, then S and they come back"). Measured on Panel 2's street plate (tools/art/home_arch.py,
    /// Art/HeroFrame/Panel2/home_arch.json).
    ///
    /// When Ishia stands under the arch a small inked W appears on its sill. W (Up, d-pad up) takes her home, Kai a beat
    /// behind: each walks to the threshold, turns away from us, steps over the sill and climbs the alley's stair, drawn
    /// smaller with every tread, into the shade under the houses, where they are gone. The arch's stone, the oil jar on
    /// the sill and the sticks against the jamb are drawn over them from the moment their feet cross the sill (their
    /// drawings drop under World's "Occluder home arch"; on the street they are always in front of it). While they are in,
    /// an inked S appears on the sill; S (Down, d-pad down) brings them back down the stair, out of the shade, into the
    /// street again, Kai stepping aside so the two stand apart. As on the stair, the bodies never leave the street (physics,
    /// camera and colliders stay put); only the drawings go in. Scaled time: Esc freezes them mid-step.
    ///
    /// While they are in, we see them at home (owner, 2 Dec 2026: "users won't know where they went"): HomeFilm brings up
    /// short films of their room over the street, a different one each time, and S plays them gathering their things and
    /// going out of the door before they come down the alley's stair.
    ///
    /// Quick hands (owner, 3 Dec 2026: "when clicking on W they immediately enter ... when I immediately do S to come back
    /// then it should react properly and instantly come back ... smooth rapid key clicks ... with every edge case covered"):
    /// each child's way is one timeline (the street to the threshold, the turn, the stair) that runs forwards going in and
    /// backwards coming out, so a press turns them round from exactly where they are, on its own frame: S anywhere on the
    /// way in, W anywhere on the way out. S while their room is still coming up brings them out at once (it fades away);
    /// from the room fully up S plays the way out, a second S skips it, W during it and they stay in. W and S on the
    /// same frame cancel. The W that follows their coming out by a moment is kept (the street's input is handed back 0.2 s
    /// later).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class HomeArch : MonoBehaviour
    {
        public enum Stage { Street, In, Inside, Out }
        public static HomeArch Instance { get; private set; }
        public Stage State { get; private set; }
        /// <summary>The children are under the arch or at home: nobody should see them on the street meanwhile.</summary>
        public static bool KidsAway => Instance != null && Instance.State != Stage.Street;

        [Header("Measured on Panel 2's street plate, 29 Nov 2026 (world m)")]
        public float CentreX = 16.82f, ZoneHalf = 0.5f;
        [Tooltip("W works anywhere this near the arch, walking or standing (owner, 2 Dec 2026, of the stair: it stuck until she " +
                 "stood exactly right); the way in walks both children to the threshold first")]
        public float ReachHalf = 0.9f;
        public float SillY = 2.17f, StairFootY = 2.31f, StairFarY = 2.71f;
        public float FarScale = 0.55f;
        public int Treads = 9;
        [Header("Pace")]
        public float EnterSeconds = 2.6f, TurnSeconds = 0.38f, KaiLag = 0.8f, StreetSpeed = 1.5f;
        public float IshiaSide = -0.1f, KaiSide = 0.16f, KaiStandAside = 0.95f;
        [Tooltip("The shade under the houses the drawings walk into (colour multiplied in as they go)")]
        public Color Shade = new Color(0.74f, 0.7f, 0.68f, 1f);
        public PlatformerController Ishia, Kai;
        public CharacterAnimationDriver IshiaAnim, KaiAnim;
        public SpriteRenderer Occluder;
        public GroundFX Fx;
        public TextMeshPro GlyphW, GlyphS;
        [Tooltip("The drawings' sorting order once they are under the arch (the occluder is drawn at 8)")]
        public int InsideOrder = 6;

        sealed class Walker
        {
            public PlatformerController Body; public CharacterAnimationDriver Anim; public SpriteRenderer Sr; public GroundShadow Shadow;
            public MeshRenderer Scarf; public int Order, ScarfOrder, ShadowOrder; public SpriteRenderer ShadowSr;
            public float Side, Lag, Lead, T, Phase, Wait; public Vector2 From, StreetPt; public int IdleFacing = 1, LastTread = -1;
            public bool Gone, Moved, OnBody;                                       // OnBody: the street end is where its own body stands
        }
        Walker wi, wk;
        SpriteRenderer entrySlip, exitSlip;
        float glyphWA, glyphSA, insideFor, oldKeepClear, handBackUntil = -1f;
        HomeFilm film; bool leaving, rearm; float leaveAt = -1f;
        PlayerInput2D.IScript kaiScript; PlatformerController oldKeep;
        MaterialPropertyBlock scarfMpb;
        static readonly HoldStill Hold = new HoldStill();
        sealed class HoldStill : PlayerInput2D.IScript { public MoveInput Sample(int step) => default; }
        static readonly int ColorId = Shader.PropertyToID("_Color");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            Instance = this; if (Occluder != null) Occluder.enabled = false;
            // their room, while they are in it (HomeFilm: the films of the two at home, and the way out)
            film = GetComponent<HomeFilm>();
            if (film == null) film = gameObject.AddComponent<HomeFilm>();
            entrySlip = TypeScale.StreetKey(GlyphW);
            exitSlip = TypeScale.StreetKey(GlyphS);
            SettingsService.Changed += OnSettingsDomains;
            InputGlyphs.Changed += RefreshKeyGlyphs;
            RefreshKeyGlyphs();
        }
        void OnDestroy()
        {
            SettingsService.Changed -= OnSettingsDomains;
            InputGlyphs.Changed -= RefreshKeyGlyphs;
            PlayerInput2D.Unlock(this);
            if (Instance == this) Instance = null;
        }

        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d)
        {
            if ((d & Ochrebound.Core.Settings.SettingsDomain.Controls) != 0) RefreshKeyGlyphs();
        }

        void RefreshKeyGlyphs()
        {
            string w = TypeScale.KeyName("climb"), s = TypeScale.KeyName("descend");
            if (GlyphW != null && !string.IsNullOrEmpty(w)) GlyphW.text = w;
            if (GlyphS != null && !string.IsNullOrEmpty(s)) GlyphS.text = s;
            TypeScale.FitKey(GlyphW, entrySlip);
            TypeScale.FitKey(GlyphS, exitSlip);
            if (film != null) film.RefreshKeyGlyph();
        }

        float pendingUntil = -1f;
        /// <summary>Within reach of the arch: anywhere within ReachHalf of its middle, walking or standing.</summary>
        bool InReach() => Ishia != null && Kai != null && Ishia.Model != null && Kai.Model != null
                          && Mathf.Abs(Ishia.RenderPosition.x - CentreX) < ReachHalf && !DepthClimbPath.Busy && Ishia.DrawOverride == null;
        /// <summary>Both on the ground, so neither drawing glides out of the air to the threshold.</summary>
        bool BothGrounded() => Ishia.Model.Phase == MovePhase.Grounded && Kai.Model.Phase == MovePhase.Grounded;

        void Update()
        {
            if (Ishia == null || Kai == null) return;
            float dt = Time.deltaTime;
            bool free = !MenuRoot.Blocking && Time.timeScale > 0f;
            // the press, on its own frame; W and S together cancel
            bool pW = free && GameControls.Climb != null && GameControls.Climb.WasPressedThisFrame();
            bool pS = free && GameControls.Descend != null && GameControls.Descend.WasPressedThisFrame();
            if (pW && pS) pW = pS = false;
            switch (State)
            {
                case Stage.Street:
                    // the 0.2 s after they come out the street's input is still held: a W then is theirs too
                    bool ours = !PlayerInput2D.Blocked || Time.unscaledTime < handBackUntil;
                    if (free && InReach() && ours)
                    {   // a W pressed mid-step or mid-hop is kept for a moment and taken as soon as both stand on the ground
                        if (pW) pendingUntil = Time.unscaledTime + 0.8f;
                        if (pendingUntil > Time.unscaledTime && BothGrounded() && !PlayerInput2D.Locked) { pendingUntil = -1f; BeginIn(); }
                    }
                    else pendingUntil = -1f;
                    break;
                case Stage.In:
                    if (pS) { TurnBack(); goto case Stage.Out; }
                    Advance(wi, +1, dt); Advance(wk, +1, dt);
                    Pose(wi, +1, dt); Pose(wk, +1, dt);
                    if (AtTop(wi) && AtTop(wk))
                    {
                        State = Stage.Inside; insideFor = 0f; leaving = false;
                        if (film != null)
                        {
                            if (film.Armed) film.Enter();
                            else if (rearm && film.Off) { rearm = false; film.Arm(); film.Enter(); }
                        }
                        Debug.Log("[Ochrebound] home: inside");
                    }
                    break;
                case Stage.Inside:
                    insideFor += dt;
                    // a room whose film was still fading from a moment ago comes up again once it has gone
                    if (rearm && film != null && film.Off) { rearm = false; film.Arm(); film.Enter(); }
                    if (pS)
                    {
                        if (leaving)
                        {   // a second S: no more waiting on the film of their leaving (a double tap within 0.2 s is one S)
                            if (Time.unscaledTime - leaveAt >= 0.2f)
                            {
                                if (film != null) film.Dismiss();
                                BeginOut();
                            }
                        }
                        else if (film != null && film.FullyUp)
                        {   // the room is up: the film of them gathering their things and going out of the door, then the stair
                            leaving = true; leaveAt = Time.unscaledTime;
                            if (!film.Leave(BeginOut)) BeginOut();
                        }
                        else
                        {   // the room is not up yet (or never comes): out at once, whatever of it shows fades away
                            if (film != null) film.Dismiss();
                            BeginOut();
                        }
                    }
                    else if (pW && leaving && film != null && film.StayIn())
                    {   // W while the way out plays: they stay in
                        leaving = false;
                        Debug.Log("[Ochrebound] home: they stay in");
                    }
                    break;
                case Stage.Out:
                    if (State == Stage.Out && pW) { TurnIn(); goto case Stage.In; }
                    Advance(wi, -1, dt); Advance(wk, -1, dt);
                    Pose(wi, -1, dt); Pose(wk, -1, dt);
                    if (wi.T <= 0f && wk.T <= 0f && wi.Wait <= 0f && wk.Wait <= 0f) EndOut();
                    break;
            }
            bool cueW = State == Stage.Street && free && InReach() && !PlayerInput2D.Blocked;
            bool cueS = State == Stage.Inside && free && insideFor > 1.2f;      // while they leave too: a second S skips it
            glyphWA = TypeScale.KeyFade(glyphWA, cueW, dt);
            glyphSA = TypeScale.KeyFade(glyphSA, cueS, dt);

            TypeScale.ShowKey(GlyphW, entrySlip, glyphWA);
            TypeScale.ShowKey(GlyphS, exitSlip, glyphSA);
            if (film != null) film.SetCue(glyphSA);
        }

        Walker Make(PlatformerController b, CharacterAnimationDriver a, float side, float lag)
        {
            var w = new Walker { Body = b, Anim = a, Sr = a != null ? a.Sprite : null, Side = side, Lag = lag };
            w.Order = w.Sr != null ? w.Sr.sortingOrder : 0;
            w.Shadow = b.GetComponentInChildren<GroundShadow>(true);
            w.ShadowSr = w.Shadow != null ? w.Shadow.GetComponent<SpriteRenderer>() : null;
            w.ShadowOrder = w.ShadowSr != null ? w.ShadowSr.sortingOrder : 0;
            foreach (var s in FindObjectsByType<ScarfRibbon>(FindObjectsInactive.Exclude))
                if (s != null && s.Body == b) { w.Scarf = s.GetComponent<MeshRenderer>(); w.ScarfOrder = w.Scarf != null ? w.Scarf.sortingOrder : 0; }
            return w;
        }

        float GroundAt(float x, float fallbackY)
        {
            var mask = Ishia != null ? Ishia.WorldMask : (LayerMask)~0;
            var hit = Physics2D.Raycast(new Vector2(x, fallbackY + 1.2f), Vector2.down, 3.0f, mask);
            return hit.collider != null ? hit.point.y : fallbackY;
        }

        // ------------------------------------------------------------------------------------------------ in
        void BeginIn()
        {
            Audio.WorldSoundscape.Portal(new Vector2(CentreX, SillY));
            State = Stage.In; leaving = false;
            PlayerInput2D.Lock(this);
            // the first film of their room and the way out are readied as they walk in (one still fading from a moment ago
            // is let go first, then readied: never cut off over the street)
            rearm = false;
            if (film != null) { if (film.Armed) film.Rearm(); else if (film.Off) film.Arm(); else rearm = true; }
            if (Occluder != null) Occluder.enabled = true;
            kaiScript = Kai.Input != null ? Kai.Input.Script : null;
            if (Kai.Input != null) Kai.Input.Script = Hold;
            oldKeep = Ishia.KeepClearOf; oldKeepClear = Ishia.KeepClear; Ishia.KeepClearOf = null; Kai.KeepClearOf = null;
            wi = Make(Ishia, IshiaAnim, IshiaSide, 0f);
            wk = Make(Kai, KaiAnim, KaiSide, KaiLag);
            foreach (var w in new[] { wi, wk })
            {
                if (w.Body.Model != null) w.Body.Model.Velocity = Ochrebound.Core.Vec2.Zero;
                w.Body.BrakeTo = -1f;
                w.From = Feet(w.Body);
                w.IdleFacing = w.Anim != null ? w.Anim.VisualFacing : 1;
                SetStreet(w, w.From); w.OnBody = true;
                w.T = 0f; w.Wait = w.Lag; w.Phase = 0f; w.LastTread = -1; w.Gone = false; w.Moved = false;
            }
            FieldLedger.Witness("home");
            Debug.Log("[Ochrebound] home: in through the laundry arch");
        }

        // One child's way as a single timeline T (seconds), the same forwards and backwards: [0, Lead) along the street
        // between StreetPt and the threshold, [Lead, Lead + TurnSeconds) the turn away from us, then EnterSeconds up the
        // alley's stair into the shade; at Tend the drawing is gone.
        Vector2 DoorOf(Walker w) => new Vector2(CentreX + w.Side, GroundAt(CentreX + w.Side, Ishia.Position.y));
        float Tend(Walker w) => w.Lead + TurnSeconds + EnterSeconds;
        bool AtTop(Walker w) => w.Wait <= 0f && w.T >= Tend(w) - 1e-4f;
        /// <summary>Where a child's drawing stands at x once it is theirs again: on the street's ground, raised by the street's
        /// depth lane as their own walk draws them (Kai keeps clear of her; Ishia only if she kept clear of him). The way out
        /// ends exactly there, so nothing moves when the drawing is handed back (it popped 0.21 m: the lane's lift).</summary>
        float LaneAt(Walker w, float x)
        {
            var lane = StreetDepthLane.Instance;
            bool keeps = w == wk || oldKeep != null;
            return lane != null && keeps ? lane.Sample(x).y : 0f;
        }
        Vector2 StreetFeet(Walker w)
        {
            if (w.OnBody)                                                      // where its own body stands (it never moved)
                return new Vector2(w.Body.RenderPosition.x, w.Body.RenderPosition.y + LaneAt(w, w.Body.RenderPosition.x));
            return new Vector2(w.StreetPt.x, GroundAt(w.StreetPt.x, w.StreetPt.y) + LaneAt(w, w.StreetPt.x));
        }
        void SetStreet(Walker w, Vector2 pt) { w.StreetPt = pt; w.Lead = Mathf.Max(0.14f, Mathf.Abs(CentreX + w.Side - pt.x) / StreetSpeed); }
        /// <summary>Side-on facing going in (toward the threshold) and coming out (toward where they will stand).</summary>
        int InFacing(Walker w, Vector2 door) => Mathf.Abs(door.x - w.StreetPt.x) > 0.02f ? (door.x > w.StreetPt.x ? 1 : -1) : w.IdleFacing;
        int OutFacing(Walker w, Vector2 door) => Mathf.Abs(w.StreetPt.x - door.x) > 0.02f ? (w.StreetPt.x > door.x ? 1 : -1) : (w == wi ? -1 : 1);

        /// <summary>A child's time along the way (dir +1 in, -1 out), after any beat it waits first.</summary>
        void Advance(Walker w, int dir, float dt)
        {
            w.Moved = false;
            if (w.Wait > 0f) { w.Wait -= dt; if (w.Wait > 0f) return; dt = -w.Wait; w.Wait = 0f; }
            float before = w.T;
            w.T = Mathf.Clamp(w.T + dir * dt, 0f, Tend(w));
            w.Moved = w.T != before;
        }

        /// <summary>The drawing where its time puts it: on the street walking or standing, turning, or on the alley's stair
        /// (climb_up going in, climb_down coming out), gone at the top.</summary>
        void Pose(Walker w, int dir, float dt)
        {
            if (AtTop(w) || (w.Wait > 0f && w.T >= Tend(w) - 1e-4f))
            {   // in the house (or waiting there for its beat to come out)
                if (!w.Gone) { w.Gone = true; Hide(w, true); }
                return;
            }
            if (w.Gone) { w.Gone = false; Hide(w, false); }
            var door = DoorOf(w);
            if (w.T < w.Lead)
            {
                SetInside(w, false);
                var p = Vector2.Lerp(StreetFeet(w), door, w.T / Mathf.Max(0.01f, w.Lead));
                if (w.Moved && Mathf.Abs(door.x - w.StreetPt.x) > 0.02f)
                {
                    w.Phase += StreetSpeed * dt;                                   // metres walked: one stride cycle a metre
                    Place(w, p, 1f, w.Phase, dir > 0 ? InFacing(w, door) : OutFacing(w, door), "walk", 1f, 0f);
                }
                else Place(w, p, 1f, 0f, dir > 0 ? (w.T <= 0f ? w.IdleFacing : InFacing(w, door)) : OutFacing(w, door), "idle", 1f, 0f);
                return;
            }
            float tt = w.T - w.Lead;
            if (tt < TurnSeconds)
            {   // the turn away from us (going in) or back to side-on (coming out): the turn_away drawings, side-on -> back
                SetInside(w, false);
                Place(w, door, 1f, Smooth(tt / TurnSeconds), dir > 0 ? InFacing(w, door) : OutFacing(w, door), "turn_away", 1f, 0f);
                return;
            }
            Walk(w, door, Mathf.Clamp01((tt - TurnSeconds) / EnterSeconds), dir);
        }

        /// <summary>S on the way in: both turn round where they are, at once, and come back to where they set off from.</summary>
        void TurnBack()
        {
            State = Stage.Out; leaving = false;
            foreach (var w in new[] { wi, wk }) { w.Wait = 0f; w.LastTread = -1; }
            Debug.Log("[Ochrebound] home: back out at once");
        }

        /// <summary>W on the way out: both turn round where they are, at once, and go in again.</summary>
        void TurnIn()
        {
            State = Stage.In; leaving = false;
            if (Occluder != null) Occluder.enabled = true;
            // their room: still armed (never shown), or let the one fading from a moment ago go and ready it again
            if (film != null) { if (film.Armed) film.Rearm(); else if (film.Off) film.Arm(); else rearm = true; }
            foreach (var w in new[] { wi, wk }) { w.Wait = 0f; w.LastTread = -1; }
            Debug.Log("[Ochrebound] home: in again at once");
        }

        /// <summary>The way in, u 0 (the threshold, on the street) -> 1 (high on the alley's stair, in the shade). The way
        /// out plays it backwards.</summary>
        void Walk(Walker w, Vector2 door, float u, int dir)
        {
            var sill = new Vector2(CentreX + w.Side * 0.8f, SillY);
            var foot = new Vector2(CentreX + w.Side * 0.6f, StairFootY);
            var far = new Vector2(CentreX + w.Side * 0.35f, StairFarY);
            Vector2 p; float s;
            if (u < 0.16f) { float k = Smooth(u / 0.16f); p = Vector2.Lerp(door, sill, k); s = Mathf.Lerp(1f, 0.93f, k); }
            else if (u < 0.3f) { float k = (u - 0.16f) / 0.14f; p = Vector2.Lerp(sill, foot, k); s = Mathf.Lerp(0.93f, 0.85f, k); }
            else { float k = (u - 0.3f) / 0.7f; p = Vector2.Lerp(foot, far, k); s = Mathf.Lerp(0.85f, FarScale, k); }
            // gone from view: the last half of the way the shade takes them (never a pop)
            float vis = 1f - Smooth(Mathf.InverseLerp(0.5f, 1f, u));
            float shade = Smooth(Mathf.InverseLerp(0.25f, 1f, u));
            // the steps: one tread a step, always forwards (climb_up going in, climb_down coming out)
            float treadK = u * Treads;
            w.Phase = (dir > 0 ? treadK : Treads - treadK) * 0.5f;
            Place(w, p, s, w.Phase, 1, dir > 0 ? "climb_up" : "climb_down", vis, shade);
            // under the arch from the moment the feet cross the sill
            SetInside(w, u > 0.06f);
            int tread = Mathf.FloorToInt(treadK);
            if (tread != w.LastTread && tread > 0 && tread < Treads && vis > 0.4f)
            {   // a foot planted: a breath of pale mortar off the step
                w.LastTread = tread;
                Audio.WorldSoundscape.Tread(w.Body, p, s);
                if (Fx != null) Fx.Burst(p, 0.3f * s, dir, FootstepSurfaceFX.Surface.Stairs, false);
            }
        }

        // ------------------------------------------------------------------------------------------------ out
        /// <summary>From the house: down the alley's stair, Kai first this time (he went in last, so he is nearer the door),
        /// each to where they will stand in the street, Kai a step aside from her.</summary>
        void BeginOut()
        {
            if (State == Stage.Out) return;
            Audio.WorldSoundscape.Portal(new Vector2(CentreX, SillY));
            State = Stage.Out; leaving = true; rearm = false;
            foreach (var w in new[] { wi, wk })
            {
                float ex = w == wk ? CentreX + KaiStandAside : CentreX + w.Side;
                SetStreet(w, new Vector2(ex, GroundAt(ex, Ishia.Position.y))); w.OnBody = false;
                w.T = Tend(w); w.Wait = w == wk ? 0f : KaiLag; w.LastTread = -1;
            }
            Debug.Log("[Ochrebound] home: back out to the street");
        }

        void EndOut()
        {
            foreach (var w in new[] { wi, wk })
            {
                w.Anim.ForceClip = null; w.Anim.ForceFacing = 0; w.Body.DrawOverride = null;
                Hide(w, false); Tint(w, 1f, 0f); SetInside(w, false);
                // the body under its drawing: where it stood (a visit that turned back: it never moved), or the street's ground
                if (!w.OnBody) w.Body.Teleport(new Vector2(w.StreetPt.x, GroundAt(w.StreetPt.x, w.StreetPt.y)));
            }
            Ishia.KeepClearOf = oldKeep; Kai.KeepClearOf = Ishia; Ishia.KeepClear = Kai.KeepClear = oldKeepClear;
            if (Kai.Input != null) Kai.Input.Script = kaiScript;
            if (Occluder != null) Occluder.enabled = false;
            if (film != null && film.Armed) film.Park();                    // readied for a visit that turned back: kept a moment
            rearm = false; leaving = false;
            PlayerInput2D.Unlock(this, 0.2f);
            handBackUntil = Time.unscaledTime + 0.25f;
            State = Stage.Street;
            Debug.Log("[Ochrebound] home: in the street again");
        }

        // ------------------------------------------------------------------------------------------------ drawing
        static Vector2 Feet(PlatformerController b)
            => b.DrawOverride is Vector3 o ? new Vector2(o.x, o.y) : new Vector2(b.RenderPosition.x, b.RenderPosition.y + b.DepthY);

        void Place(Walker w, Vector2 feet, float scale, float phase, int facing, string clip, float visible, float shade)
        {
            w.Body.DrawOverride = new Vector3(feet.x, feet.y, scale);
            if (w.Anim.ClipLength(clip) <= 0f) { Debug.LogWarning($"[Ochrebound] home: no '{clip}' drawings for {w.Body.name}, walking instead"); clip = "walk"; }
            w.Anim.ForceClip = clip;
            float len = Mathf.Max(1f, w.Anim.ClipLength(clip));
            if (clip == "idle") w.Anim.ForceFrame = Mathf.Repeat(LiveClock.Time * 24f, len);
            else if (clip == "turn_away") w.Anim.ForceFrame = Mathf.Clamp01(phase) * Mathf.Max(0f, len - 1f);
            else w.Anim.ForceFrame = Mathf.Repeat(phase, 1f) * len;              // walk: a cycle a metre; the stair: two treads
            // the stair's own drawings are turned already (away going in, toward the street coming out): never mirrored
            w.Anim.ForceFacing = clip == "walk" || clip == "turn_away" || clip == "idle" ? facing : 1;
            Tint(w, visible, shade);
        }

        void Tint(Walker w, float visible, float shade)
        {
            var c = Color.Lerp(Color.white, Shade, shade); c.a = Mathf.Clamp01(visible);
            if (w.Sr != null) w.Sr.color = c;
            if (w.Shadow != null) w.Shadow.Fade = Mathf.Clamp01(visible) * (1f - 0.5f * shade);
            if (w.Scarf != null)
            {
                scarfMpb ??= new MaterialPropertyBlock();
                w.Scarf.GetPropertyBlock(scarfMpb); scarfMpb.SetColor(ColorId, c); w.Scarf.SetPropertyBlock(scarfMpb);
            }
        }

        void SetInside(Walker w, bool inside)
        {
            if (w.Sr != null) w.Sr.sortingOrder = inside ? InsideOrder - (w == wk ? 1 : 0) : w.Order;
            if (w.Scarf != null) w.Scarf.sortingOrder = inside ? InsideOrder - 1 : w.ScarfOrder;
            if (w.ShadowSr != null) w.ShadowSr.sortingOrder = inside ? InsideOrder - 2 : w.ShadowOrder;
        }

        void Hide(Walker w, bool hide)
        {
            if (w.Sr != null) w.Sr.enabled = !hide;
            if (w.Scarf != null) w.Scarf.enabled = !hide;
            if (w.Shadow != null && hide) w.Shadow.Fade = 0f;
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
