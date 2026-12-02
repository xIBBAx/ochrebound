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
    /// When Ishia stands under the arch a small inked W breathes on its sill. W (Up, d-pad up) takes her home, Kai a beat
    /// behind: each walks to the threshold, turns away from us, steps over the sill and climbs the alley's stair, drawn
    /// smaller with every tread, into the shade under the houses, where they are gone. The arch's stone, the oil jar on
    /// the sill and the sticks against the jamb are drawn over them from the moment their feet cross the sill (their
    /// drawings drop under World's "Occluder home arch"; on the street they are always in front of it). While they are in,
    /// an inked S breathes on the sill; S (Down, d-pad down) brings them back down the stair, out of the shade, into the
    /// street again, Kai stepping aside so the two stand apart. As on the stair, the bodies never leave the street (physics,
    /// camera and colliders stay put); only the drawings go in. Scaled time: Esc freezes them mid-step.
    ///
    /// While they are in, we see them at home (owner, 2 Dec 2026: "users won't know where they went"): HomeFilm brings up
    /// short films of their room over the street, a different one each time, and S plays them gathering their things and
    /// going out of the door before they come down the alley's stair.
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
            public float Side, Lag, Lead, T, Phase; public Vector2 From, End; public int Facing = 1, LastTread = -1;
            public bool Gone, OutFromSet;
        }
        Walker wi, wk;
        float t, glyphWA, glyphSA, insideFor, oldKeepClear;
        HomeFilm film; bool leaving;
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
        }
        void OnDestroy() { PlayerInput2D.Unlock(this); if (Instance == this) Instance = null; }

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
            switch (State)
            {
                case Stage.Street:
                    if (free && InReach() && !PlayerInput2D.Blocked)
                    {   // a W pressed mid-step or mid-hop is kept for a moment and taken as soon as both stand on the ground
                        if (GameControls.Climb != null && GameControls.Climb.WasPressedThisFrame()) pendingUntil = Time.unscaledTime + 0.8f;
                        if (pendingUntil > Time.unscaledTime && BothGrounded()) { pendingUntil = -1f; BeginIn(); }
                    }
                    else pendingUntil = -1f;
                    break;
                case Stage.In:
                    t += dt;
                    if (StepIn(wi) & StepIn(wk)) { State = Stage.Inside; insideFor = 0f; if (film != null) film.Enter(); Debug.Log("[Ochrebound] home: inside"); }
                    break;
                case Stage.Inside:
                    insideFor += dt;
                    // a couple of seconds in the house before the way back is offered (the owner's "vanish a couple of seconds")
                    // S: the room's film shows them gathering their things and going out of the door, and they come down
                    // the alley's stair as it ends (no film showing: they come down at once)
                    if (free && !leaving && insideFor > 1.2f && GameControls.Descend != null && GameControls.Descend.WasPressedThisFrame())
                    {
                        leaving = true;
                        if (film == null || !film.Leave(BeginOut)) BeginOut();
                    }
                    break;
                case Stage.Out:
                    t += dt;
                    if (StepOut(wi) & StepOut(wk)) EndOut();
                    break;
            }
            bool cueW = State == Stage.Street && free && InReach() && !PlayerInput2D.Blocked;
            bool cueS = State == Stage.Inside && free && insideFor > 1.2f && !leaving;
            glyphWA = Mathf.MoveTowards(glyphWA, cueW ? 1f : 0f, dt / (cueW ? 0.6f : 0.35f));
            glyphSA = Mathf.MoveTowards(glyphSA, cueS ? 1f : 0f, dt / (cueS ? 0.8f : 0.3f));
            float breathe = 0.82f + 0.18f * Mathf.Sin(LiveClock.Time * 2f * Mathf.PI / 3.4f);
            Glyph(GlyphW, glyphWA * breathe);
            Glyph(GlyphS, glyphSA * breathe);
            if (film != null) film.SetCue(glyphSA);
        }

        static void Glyph(TextMeshPro g, float a)
        {
            if (g == null) return;
            g.enabled = a > 0.001f;
            var c = g.color; c.a = 0.62f * a; g.color = c;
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
            State = Stage.In; t = 0f; leaving = false;
            PlayerInput2D.Lock(this);
            if (film != null) film.Arm();          // the first film of their room and the way out are readied as they walk in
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
                float doorY = GroundAt(CentreX + w.Side, Ishia.Position.y);
                var door = new Vector2(CentreX + w.Side, doorY);
                w.Lead = Mathf.Max(0.14f, Mathf.Abs(door.x - w.From.x) / StreetSpeed);
                w.Facing = Mathf.Abs(door.x - w.From.x) > 0.02f ? (door.x > w.From.x ? 1 : -1) : (w.Anim != null ? w.Anim.VisualFacing : 1);
                w.T = 0f; w.Phase = 0f; w.LastTread = -1; w.Gone = false;
            }
            FieldLedger.Witness("home");
            Debug.Log("[Ochrebound] home: in through the laundry arch");
        }

        /// <summary>One child going in: along the street to the threshold, a turn away from us, over the sill and up the
        /// alley's stair into the shade. True once the drawing is gone.</summary>
        bool StepIn(Walker w)
        {
            w.T = t - w.Lag;
            if (w.Gone) return true;
            var door = new Vector2(CentreX + w.Side, GroundAt(CentreX + w.Side, Ishia.Position.y));
            if (w.T < 0f) { Place(w, w.From, 1f, 0f, w.Anim != null ? w.Anim.VisualFacing : 1, "idle", 1f, 0f); return false; }
            if (w.T < w.Lead)
            {
                float k = w.T / Mathf.Max(0.01f, w.Lead);
                w.Phase += StreetSpeed * Time.deltaTime;                       // metres walked: one stride cycle a metre
                Place(w, Vector2.Lerp(w.From, door, k), 1f, w.Phase, w.Facing, "walk", 1f, 0f);
                return false;
            }
            float tt = w.T - w.Lead;
            if (tt < TurnSeconds)
            {   // the turn away from us, the way they were walking (the turn_away drawings, side-on -> back)
                Place(w, door, 1f, Smooth(tt / TurnSeconds), w.Facing, "turn_away", 1f, 0f);
                return false;
            }
            float u = Mathf.Clamp01((tt - TurnSeconds) / EnterSeconds);
            Walk(w, door, u, +1);
            if (u >= 1f) { w.Gone = true; Hide(w, true); }
            return w.Gone;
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
                if (Fx != null) Fx.Burst(p, 0.3f * s, dir, FootstepSurfaceFX.Surface.Stairs, false);
            }
        }

        // ------------------------------------------------------------------------------------------------ out
        void BeginOut()
        {
            if (State == Stage.Out) return;
            State = Stage.Out; t = 0f; leaving = true;
            foreach (var w in new[] { wi, wk }) { w.T = 0f; w.LastTread = -1; w.OutFromSet = false; Hide(w, false); }
            Debug.Log("[Ochrebound] home: back out to the street");
        }

        bool StepOut(Walker w)
        {
            // Kai comes out first this time and steps aside for her (he went in last, so he is nearer the door)
            float lag = w == wk ? 0f : KaiLag;
            w.T = t - lag;
            var door = new Vector2(CentreX + w.Side, GroundAt(CentreX + w.Side, Ishia.Position.y));
            if (w.T < 0f) { Place(w, new Vector2(CentreX + w.Side * 0.35f, StairFarY), FarScale, 0f, 1, "climb_down", 0f, 1f); return false; }
            float u = 1f - Mathf.Clamp01(w.T / EnterSeconds);
            if (u > 0f) { Walk(w, door, u, -1); return false; }
            float tt = w.T - EnterSeconds;
            // at the threshold: turn side-on again, toward where each will stand
            if (!w.OutFromSet)
            {
                w.OutFromSet = true;
                float ex = w == wk ? CentreX + KaiStandAside : door.x;
                w.End = new Vector2(ex, GroundAt(ex, door.y));
                w.Facing = w.End.x > door.x + 0.02f ? 1 : w.End.x < door.x - 0.02f ? -1 : (w == wi ? -1 : 1);
            }
            if (tt < TurnSeconds) { Place(w, door, 1f, 1f - Smooth(tt / TurnSeconds), w.Facing, "turn_away", 1f, 0f); return false; }
            float leg = Vector2.Distance(door, w.End) / StreetSpeed, k = leg <= 0.01f ? 1f : Mathf.Clamp01((tt - TurnSeconds) / leg);
            if (k < 1f)
            {
                w.Phase += StreetSpeed * Time.deltaTime;
                Place(w, Vector2.Lerp(door, w.End, k), 1f, w.Phase, w.Facing, "walk", 1f, 0f);
                return false;
            }
            Place(w, w.End, 1f, 0f, w.Facing, "idle", 1f, 0f);
            return true;
        }

        void EndOut()
        {
            foreach (var w in new[] { wi, wk })
            {
                w.Anim.ForceClip = null; w.Anim.ForceFacing = 0; w.Body.DrawOverride = null;
                Tint(w, 1f, 0f); SetInside(w, false);
                w.Body.Teleport(new Vector2(w.End.x, GroundAt(w.End.x, w.End.y)));    // exact street ground under drawing
            }
            Ishia.KeepClearOf = oldKeep; Kai.KeepClearOf = Ishia; Ishia.KeepClear = Kai.KeepClear = oldKeepClear;
            if (Kai.Input != null) Kai.Input.Script = kaiScript;
            if (Occluder != null) Occluder.enabled = false;
            PlayerInput2D.Unlock(this, 0.2f);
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
