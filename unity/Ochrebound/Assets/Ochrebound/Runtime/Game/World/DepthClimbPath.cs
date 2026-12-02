using Ochrebound.Core.Movement;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The dye-makers' stair, the street's one secret (owner, 28 Nov 2026; ArtDirection/refs/steer/stair_ref.webp). The stair
    /// is painted on Panel 4 rising straight back into the depth from the street (feet x 43.0, y 2.0) to the landing under
    /// the aqueduct (x 43.3, y 4.95), where the treads are 0.62 of their width at the foot. Nothing marks it, except that
    /// when Ishia comes within reach of its foot a small inked W breathes near the bottom step and the stair's fireflies gather. W (Up, d-pad up; Space is only
    /// ever a jump) takes her up, Kai a couple of steps behind and to her right: their drawings walk the treads one step
    /// per tread, shrinking into the depth, behind the stonework (the balustrade with its sphere finial, the pot of jasmine
    /// and the ivy on the bakery wall are drawn over them while they climb), fine mortar dust off each tread they plant on.
    /// The bodies stay on the street (physics, camera and colliders never leave it); only the drawings climb. At the top the
    /// High Parapet opens (VistaOverlookZone). S (Down, d-pad down) brings them back down and gives the street back.
    /// Everything runs on scaled time: Esc freezes them mid-step.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class DepthClimbPath : MonoBehaviour
    {
        public enum Stage { Street, Up, Top, Down }
        public static DepthClimbPath Instance { get; private set; }
        public Stage State { get; private set; }
        public static bool Busy => Instance != null && Instance.State != Stage.Street;

        [Header("Measured on Panel 4's street plate, 28 Nov 2026 (world m)")]
        public float FootX = 43.1f, ZoneHalf = 0.55f;
        [Tooltip("W works anywhere this near the foot, walking or standing (owner, 2 Dec 2026: it stuck until she stood exactly " +
                 "right); the climb walks both children to the foot first. The same ground the fireflies gather over.")]
        public float ReachHalf = 1.25f;
        public Vector2 Bottom = new Vector2(43.02f, 2.0f), Top = new Vector2(43.30f, 4.95f);
        public float TopScale = 0.62f;
        public int Treads = 13;
        [Header("Pace")]
        public float Seconds = 3.6f, KaiLag = 0.85f, KaiSide = 0.56f, StreetSpeed = 1.5f;
        public PlatformerController Ishia, Kai;
        public CharacterAnimationDriver IshiaAnim, KaiAnim;
        public SpriteRenderer[] Occluders;
        [Tooltip("How far up the stair (0 its foot on the street .. 1 the landing) each occluder stands; drawn over a child " +
                 "only once that child is further up than it. Measured on Panel 4's plate (occluders.json 'depth').")]
        public float[] OccluderDepth;
        public VistaOverlookZone Vista;
        public GroundFX Fx;
        public TextMeshPro Glyph;

        // a child's drawing on the climb: where it set off from on the street, how far up it is
        sealed class Walker
        {
            public PlatformerController Body; public CharacterAnimationDriver Anim; public float Side, Lag;
            public Vector2 From; public float Lead, T; public int LastTread = -1; public float Phase; public bool DownFromSet;
            public float U;                                                  // how far up the stair the drawing is, 0..1
        }
        Walker wi, wk;
        float t, glyphA, oldKeepClear, pendingUntil = -1f;
        /// <summary>0..1: Ishia is within reach of the stair and free to climb (the W cue's own fade; StairFireflies gather on it).</summary>
        public float Invite => glyphA;
        PlayerInput2D.IScript kaiScript; PlatformerController oldKeep;
        System.Func<MoveInput, MoveInput> oldFilter;
        static readonly HoldStill Hold = new HoldStill();
        sealed class HoldStill : PlayerInput2D.IScript { public MoveInput Sample(int step) => default; }

        void Awake() { Instance = this; SetOccluders(false); }
        void OnDestroy()
        {
            PlayerInput2D.Unlock(this);
            if (State != Stage.Street) CameraFocus.XOverride = null;
            if (Instance == this) Instance = null;
        }

        void SetOccluders(bool on) { if (Occluders != null) foreach (var o in Occluders) if (o != null) o.enabled = on; }

        /// <summary>
        /// The stonework is drawn over a child only where it stands nearer to us than the child does. The balustrade's top
        /// newel (the pillar with the stone ball) stands where the upper flight begins, 70 % of the way up; the whole
        /// balustrade was drawn over the children from the first step, so while Ishia climbed the lower flight, nearer
        /// to us than the newel, its inner face cut a straight vertical line through her hair and her back (owner, 2 Dec
        /// 2026: "wall cut is happening on her head"; climb capture: feet 3.0 to 3.7 m). An occluder that overlaps a child
        /// still below it is not drawn; once every child it overlaps is further up, it is. Never on the parapet, whose
        /// own view hides and restores the street (VistaOverlookZone.Swap).
        /// </summary>
        void GateOccluders()
        {
            if (Occluders == null || (Vista != null && Vista.OnParapet)) return;
            for (int i = 0; i < Occluders.Length; i++)
            {
                var o = Occluders[i];
                if (o == null || o.sprite == null) continue;
                float depth = OccluderDepth != null && i < OccluderDepth.Length ? OccluderDepth[i] : 0f;
                bool on = true;
                if (depth > 0f)
                {
                    var ob = WorldBounds(o);
                    foreach (var w in new[] { wi, wk })
                    {
                        if (w == null || w.Anim == null || w.Anim.Sprite == null) continue;
                        var kb = w.Anim.Sprite.bounds;
                        if (w.U < depth && kb.max.x > ob.min.x && kb.min.x < ob.max.x && kb.max.y > ob.min.y && kb.min.y < ob.max.y) { on = false; break; }
                    }
                }
                if (o.enabled != on) o.enabled = on;
            }
        }

        static Bounds WorldBounds(SpriteRenderer r)
        {
            var b = r.sprite.bounds; var m = r.transform.localToWorldMatrix;
            var a = m.MultiplyPoint3x4(b.min); var c = m.MultiplyPoint3x4(b.max);
            var wb = new Bounds(a, Vector3.zero); wb.Encapsulate(c);
            return wb;
        }

        /// <summary>Within reach of the stair: anywhere within ReachHalf of the foot, walking or standing.</summary>
        bool InReach() => Ishia != null && Kai != null && Ishia.Model != null && Kai.Model != null && Ishia.DrawOverride == null
                          && Mathf.Abs(Ishia.RenderPosition.x - FootX) < ReachHalf && !HomeArch.KidsAway;
        /// <summary>Both on the ground, so neither drawing glides out of the air to the foot.</summary>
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
                        if (pendingUntil > Time.unscaledTime && BothGrounded()) { pendingUntil = -1f; BeginUp(); }
                    }
                    else pendingUntil = -1f;
                    break;
                case Stage.Up:
                    t += dt;
                    bool arrived = Step(wi, +1) & Step(wk, +1);
                    GateOccluders();
                    if (arrived) { State = Stage.Top; if (Vista != null) Vista.Enter(this); }
                    break;
                case Stage.Top:
                    if (free && GameControls.Descend != null && GameControls.Descend.WasPressedThisFrame() && (Vista == null || Vista.Settled)) BeginDown();
                    break;
                case Stage.Down:
                    if (Vista != null && Vista.K > 0f) break;                       // the street comes back first
                    t += dt;
                    if (Ishia.DrawOverride is Vector3 dI)
                    {
                        float cx = CameraFocus.XOverride ?? Ishia.RenderPosition.x;
                        CameraFocus.XOverride = Mathf.Lerp(cx, dI.x, 1f - Mathf.Exp(-dt * 3f));
                    }
                    bool down = Step(wi, -1) & Step(wk, -1);
                    GateOccluders();
                    if (down) EndDown();
                    break;
            }
            // the cue: wherever W works, only while she is free (never over a page)
            bool cue = State == Stage.Street && free && InReach() && !PlayerInput2D.Blocked;
            glyphA = Mathf.MoveTowards(glyphA, cue ? 1f : 0f, dt / (cue ? 0.6f : 0.35f));
            if (Glyph != null)
            {
                Glyph.enabled = glyphA > 0.001f;
                float breathe = 0.82f + 0.18f * Mathf.Sin(LiveClock.Time * 2f * Mathf.PI / 3.4f);
                var c = Glyph.color; c.a = 0.62f * glyphA * breathe; Glyph.color = c;
            }
        }

        // ------------------------------------------------------------------------------------------------ the climb
        void BeginUp()
        {
            State = Stage.Up; t = 0f;
            PlayerInput2D.Lock(this);
            SetOccluders(true);
            kaiScript = Kai.Input != null ? Kai.Input.Script : null;
            if (Kai.Input != null) Kai.Input.Script = Hold;
            oldKeep = Ishia.KeepClearOf; oldKeepClear = Ishia.KeepClear; Ishia.KeepClearOf = null; Kai.KeepClearOf = null;
            wi = new Walker { Body = Ishia, Anim = IshiaAnim, Side = 0f, Lag = 0f, From = DrawnFeet(Ishia) };
            wk = new Walker { Body = Kai, Anim = KaiAnim, Side = KaiSide, Lag = KaiLag, From = DrawnFeet(Kai) };
            foreach (var w in new[] { wi, wk })
            {
                if (w.Body.Model != null) w.Body.Model.Velocity = Ochrebound.Core.Vec2.Zero;
                w.Body.BrakeTo = -1f;
                var start = new Vector2(Bottom.x + w.Side, Bottom.y);
                // Minimum 0.16 s lead eases any vertical difference between street collider y (1.85) and Bottom.y (2.00) smoothly.
                w.Lead = Mathf.Max(0.16f, Mathf.Abs(start.x - w.From.x) / StreetSpeed);
                w.T = 0f; w.LastTread = -1; w.Phase = 0f;
            }
            Debug.Log("[Ochrebound] stair: up the dye-makers' steps");
        }

        void BeginDown()
        {
            State = Stage.Down; t = 0f;
            PlayerInput2D.Lock(this);
            if (Vista != null) Vista.Exit();
            // down in the same order they went up: Kai, who stands beside her, waits his beat; both from where they stand now
            wi.T = wk.T = 0f; wi.LastTread = wk.LastTread = -1; wi.DownFromSet = wk.DownFromSet = false;
            Ishia.Filter = oldFilter; oldFilter = null;
            Debug.Log("[Ochrebound] stair: back down to the street");
        }

        float EndX(Walker w) => w == wk ? Bottom.x - 0.9f : Bottom.x;

        void EndDown()
        {
            foreach (var w in new[] { wi, wk })
            {
                w.Anim.ForceClip = null; w.Body.DrawOverride = null;
                w.Body.Teleport(new Vector2(EndX(w), w.Body.Position.y));       // the body under its drawing
            }
            CameraFocus.XOverride = null;
            Ishia.KeepClearOf = oldKeep; Kai.KeepClearOf = Ishia; Ishia.KeepClear = Kai.KeepClear = oldKeepClear;
            if (Kai.Input != null) Kai.Input.Script = kaiScript;
            SetOccluders(false);
            PlayerInput2D.Unlock(this, 0.2f);
            State = Stage.Street;
            Debug.Log("[Ochrebound] stair: in the street again");
        }

        /// <summary>The parapet's walk: Ishia's body may move along the street only as far as the terrace is wide (her drawing
        /// moves drawScale times as far, so her feet keep their stride at the size she is drawn there).</summary>
        public void OpenParapetWalk(float drawnX0, float drawnX1, float drawScale)
        {
            parapetScale = drawScale;
            PlayerInput2D.Unlock(this, 0.15f);
            oldFilter = Ishia.Filter;
            float baseX = Ishia.Position.x, fromDrawn = wi.Body.DrawOverride is Vector3 o ? o.x : Top.x;
            float minX = baseX + (drawnX0 - fromDrawn) / drawScale, maxX = baseX + (drawnX1 - fromDrawn) / drawScale;
            // Do NOT invoke oldFilter (Companion.KeepApart) against Kai's parked street body while walking the High Parapet.
            Ishia.Filter = m =>
            {
                if ((m.X < 0f && Ishia.Position.x <= minX) || (m.X > 0f && Ishia.Position.x >= maxX)) m.X = 0f;
                m.JumpPressed = false; m.JumpHeld = false;                    // no jumping off the parapet
                return m;
            };
            parapetBase = baseX; parapetDrawn = fromDrawn;
        }
        float parapetBase, parapetDrawn, parapetScale = 0.62f;
        /// <summary>Ishia's drawn x on the parapet for her body's x.</summary>
        public float ParapetX(float bodyX) => parapetDrawn + (bodyX - parapetBase) * parapetScale;

        static Vector2 DrawnFeet(PlatformerController b)
            => b.DrawOverride is Vector3 o ? new Vector2(o.x, o.y) : new Vector2(b.RenderPosition.x, b.RenderPosition.y + b.DepthY);

        /// <summary>Advance one child's drawing along the stair (dir +1 up, -1 down). True once it has arrived.</summary>
        bool Step(Walker w, int dir)
        {
            w.T = t - w.Lag;
            float drop = Vista != null ? Vista.PerchOffset : 0f;
            if (w.T < 0f)
            {   // waiting their beat: on the street (going up) or on the landing (coming down)
                w.U = dir > 0 ? 0f : 1f;
                if (dir > 0) Place(w, w.From, 1f, 0f, 1, true);
                else Place(w, new Vector2(Top.x + w.Side, Top.y - drop), TopScale, 0f, -1, true);
                return false;
            }
            if (dir > 0)
            {
                var foot = new Vector2(Bottom.x + w.Side, Bottom.y);
                if (w.T < w.Lead)
                {   // along the street to the foot of the stair
                    w.U = 0f;
                    float k = w.T / Mathf.Max(0.01f, w.Lead);
                    var p = Vector2.Lerp(w.From, foot, k);
                    w.Phase += Mathf.Abs(foot.x - w.From.x) / Mathf.Max(0.01f, w.Lead) * Time.deltaTime;
                    Place(w, p, 1f, w.Phase, foot.x >= w.From.x ? 1 : -1, false);
                    return false;
                }
                float u = Mathf.Clamp01((w.T - w.Lead) / Seconds);
                Climb(w, u, +1, 0f);
                return u >= 1f;
            }
            else
            {
                // along the landing to the head of their lane first (on the parapet they may stand anywhere on it)
                if (!w.DownFromSet) { w.DownFromSet = true; w.From = DrawnFeet(w.Body); w.Lead = Mathf.Abs(Top.x + w.Side - w.From.x) / (StreetSpeed * TopScale); }
                if (w.T < w.Lead)
                {
                    w.U = 1f;
                    var head = new Vector2(Top.x + w.Side, Top.y - drop);
                    float kk = w.T / Mathf.Max(0.01f, w.Lead);
                    w.Phase += Mathf.Abs(head.x - w.From.x) / Mathf.Max(0.01f, w.Lead) / TopScale * Time.deltaTime;
                    Place(w, Vector2.Lerp(w.From, head, kk), TopScale, w.Phase, head.x >= w.From.x ? 1 : -1, false);
                    return false;
                }
                float u = 1f - Mathf.Clamp01((w.T - w.Lead) / Seconds);
                if (u > 0f) { Climb(w, u, -1, drop); return false; }
                // at the foot: step smoothly down onto the actual street collider height (no 15 cm pop on EndDown)
                w.U = 0f;
                var foot = new Vector2(Bottom.x + w.Side, Bottom.y);
                var end = new Vector2(EndX(w), w.Body.Position.y);
                float leg = Mathf.Max(0.18f, Mathf.Abs(end.x - foot.x) / StreetSpeed);
                float k = Mathf.Clamp01((w.T - w.Lead - Seconds) / leg);
                w.Phase += Mathf.Abs(end.x - foot.x) / Mathf.Max(0.01f, leg) * Time.deltaTime * (k < 1f ? 1f : 0f);
                Place(w, Vector2.Lerp(foot, end, k), 1f, w.Phase, end.x >= foot.x ? 1 : -1, k >= 1f);
                return k >= 1f;
            }
        }

        void Climb(Walker w, float u, int dir, float drop)
        {
            float ue = Ease(u);
            w.U = ue;
            float k = ue * Treads; int tread = Mathf.Min(Treads, Mathf.FloorToInt(k)); float f = k - tread;
            // the body rises steadily (one tread per step) and the drawings do the stepping: climb_up, three-quarters away,
            // each foot planting a riser up and staying on its tread while the body rises over it; climb_down, facing the
            // street, each foot reaching down (tools/anim/acting.py ClimbGait)
            var a = new Vector2(Bottom.x + w.Side, Bottom.y); var b = new Vector2(Top.x + w.Side, Top.y);
            var p = new Vector2(Mathf.Lerp(a.x, b.x, ue), Mathf.Lerp(a.y, b.y, ue) - drop);
            float s = Mathf.Lerp(1f, TopScale, ue);
            w.Phase = (dir > 0 ? k : Treads - k) * 0.5f;                         // two treads per cycle, always forwards
            Place(w, p, s, w.Phase, dir, false, dir > 0 ? "climb_up" : "climb_down");
            if (tread != w.LastTread && f > 0.5f && tread < Treads)
            {   // a foot planted on a tread: fine pale mortar off the stone
                w.LastTread = tread;
                if (Fx != null) Fx.Burst(p + new Vector2(0.06f * dir * s, 0f), 0.35f * s, dir, FootstepSurfaceFX.Surface.Stairs, false);
            }
        }

        void Place(Walker w, Vector2 feet, float scale, float phase, int facing, bool stand, string clip = "walk")
        {
            w.Body.DrawOverride = new Vector3(feet.x, feet.y, scale);
            if (stand) { w.Anim.ForceClip = "idle"; w.Anim.ForceFrame = Mathf.Repeat(LiveClock.Time * 24f, Mathf.Max(1f, w.Anim.ClipLength("idle"))); }
            else
            {
                if (w.Anim.ClipLength(clip) <= 0f) { Debug.LogWarning($"[Ochrebound] stair: no '{clip}' drawings for {w.Body.name}, walking instead"); clip = "walk"; }
                w.Anim.ForceClip = clip; w.Anim.ForceFrame = Mathf.Repeat(phase, 1f) * Mathf.Max(1f, w.Anim.ClipLength(clip));
            }
            // the stair's own drawings are turned already (away going up, toward the street coming down): never mirrored
            w.Anim.ForceFacing = clip == "walk" ? facing : 1;
        }

        /// <summary>At the top, standing: the drawings are the vista's (VistaOverlookZone drives them on the parapet).</summary>
        public void HandOver(out PlatformerController ishia, out PlatformerController kai, out CharacterAnimationDriver ia, out CharacterAnimationDriver ka)
        { ishia = Ishia; kai = Kai; ia = IshiaAnim; ka = KaiAnim; }

        static float Ease(float u) { u = Mathf.Clamp01(u); float e = 1f / 13f; return u < e ? u * u / (2f * e) : u > 1f - e ? 1f - (1f - u) * (1f - u) / (2f * e) : u - e / 2f; }
        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
