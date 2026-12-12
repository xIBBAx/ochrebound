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
    ///
    /// Quick hands (owner, 3 Dec 2026: "smooth rapid key clicks ... with every edge case covered"): each child's way up and
    /// way down is a timeline that runs either way, so S anywhere on the way up brings them straight back down to where they
    /// set off, W anywhere on the way down takes them back up to the parapet, each from exactly where they are and on the
    /// press's own frame. S at the top works at once (the view turns back wherever its crane is). W and S on the same frame
    /// cancel; a W a moment after they are back in the street is kept.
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
            public Vector2 From; public float Lead, T, Wait; public int LastTread = -1; public float Phase; public bool DownFromSet, Moved;
            public float U;                                                  // how far up the stair the drawing is, 0..1
        }
        Walker wi, wk;
        SpriteRenderer keySlip;
        float glyphA, oldKeepClear, pendingUntil = -1f, handBackUntil = -1f;
        int dir = 1;                                                         // Up: +1 up, -1 back to the street; Down: +1 down, -1 back up
        /// <summary>QA: which way the children are going in Up or Down (+1 up / down, -1 turned round by a press).</summary>
        public int Direction => dir;
        /// <summary>0..1: Ishia is within reach of the stair and free to climb (the W cue's own fade; StairFireflies gather on it).</summary>
        public float Invite => glyphA;
        PlayerInput2D.IScript kaiScript; PlatformerController oldKeep;
        System.Func<MoveInput, MoveInput> oldFilter; bool filterSet;
        static readonly HoldStill Hold = new HoldStill();
        sealed class HoldStill : PlayerInput2D.IScript { public MoveInput Sample(int step) => default; }

        void Awake()
        {
            Instance = this; SetOccluders(false);
            keySlip = TypeScale.StreetKey(Glyph);
            SettingsService.Changed += OnSettingsDomains;
            RefreshKeyGlyph();
        }
        void OnDestroy()
        {
            SettingsService.Changed -= OnSettingsDomains;
            PlayerInput2D.Unlock(this);
            if (State != Stage.Street) CameraFocus.XOverride = null;
            if (Instance == this) Instance = null;
        }

        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d)
        {
            if ((d & Ochrebound.Core.Settings.SettingsDomain.Controls) != 0) RefreshKeyGlyph();
        }

        void RefreshKeyGlyph()
        {
            string w = GameControls.KeyShort("climb");
            if (Glyph != null && !string.IsNullOrEmpty(w)) Glyph.text = w;
            TypeScale.FitKey(Glyph, keySlip);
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
            // the press, on its own frame; W and S together cancel
            bool pW = free && GameControls.Climb != null && GameControls.Climb.WasPressedThisFrame();
            bool pS = free && GameControls.Descend != null && GameControls.Descend.WasPressedThisFrame();
            if (pW && pS) pW = pS = false;
            switch (State)
            {
                case Stage.Street:
                    // the 0.2 s after they come down the street's input is still held: a W then is theirs too
                    bool ours = !PlayerInput2D.Blocked || Time.unscaledTime < handBackUntil;
                    if (free && InReach() && ours)
                    {   // a W pressed mid-step or mid-hop is kept for a moment and taken as soon as both stand on the ground
                        if (pW) pendingUntil = Time.unscaledTime + 0.8f;
                        if (pendingUntil > Time.unscaledTime && BothGrounded() && !PlayerInput2D.Locked) { pendingUntil = -1f; BeginUp(); }
                    }
                    else pendingUntil = -1f;
                    break;
                case Stage.Up:
                    if (pS && dir > 0) { Turn(-1); Debug.Log("[Ochrebound] stair: back down at once"); }
                    else if (pW && dir < 0) { Turn(+1); Debug.Log("[Ochrebound] stair: up again at once"); }
                    Advance(wi, dir, dt, UpEnd(wi)); Advance(wk, dir, dt, UpEnd(wk));
                    StepUp(wi, dt); StepUp(wk, dt);
                    GateOccluders();
                    if (dir > 0 && Done(wi, UpEnd(wi)) && Done(wk, UpEnd(wk))) { State = Stage.Top; if (Vista != null) Vista.Enter(this); }
                    else if (dir < 0 && wi.T <= 0f && wk.T <= 0f) EndDown(true);
                    break;
                case Stage.Top:
                    // S works at once, wherever the view's crane is (it turns back from there)
                    if (pS) BeginDown();
                    break;
                case Stage.Down:
                    if (pW && dir > 0) { Turn(-1); Debug.Log("[Ochrebound] stair: back up at once"); }
                    else if (pS && dir < 0) { Turn(+1); Debug.Log("[Ochrebound] stair: down again at once"); }
                    if (dir < 0 && wi.T <= 0f && wk.T <= 0f)
                    {   // back on the landing where they stood: the parapet's view comes up again (its crane turns back)
                        State = Stage.Top; dir = 1;
                        foreach (var w in new[] { wi, wk }) w.DownFromSet = false;
                        if (Vista != null) Vista.Enter(this);
                        break;
                    }
                    if (dir > 0 && Vista != null && Vista.K > 0f) break;              // the street comes back first
                    if (Ishia.DrawOverride is Vector3 dI)
                    {
                        float cx = CameraFocus.XOverride ?? Ishia.RenderPosition.x;
                        CameraFocus.XOverride = Mathf.Lerp(cx, dI.x, 1f - Mathf.Exp(-dt * 3f));
                    }
                    StepDownFrom(wi); StepDownFrom(wk);
                    Advance(wi, dir, dt, DownEnd(wi)); Advance(wk, dir, dt, DownEnd(wk));
                    StepDown(wi, dt); StepDown(wk, dt);
                    GateOccluders();
                    if (dir > 0 && Done(wi, DownEnd(wi)) && Done(wk, DownEnd(wk))) EndDown(false);
                    break;
            }
            // the cue: wherever W works, only while she is free (never over a page)
            bool cue = State == Stage.Street && free && InReach() && !PlayerInput2D.Blocked;
            glyphA = Mathf.MoveTowards(glyphA, cue ? 1f : 0f, dt / (cue ? 0.6f : 0.35f));
            if (Glyph != null)
            {
                float breathe = SettingsService.Current.ReducedMotion ? 1f : .94f + .06f * Mathf.Sin(LiveClock.Time * 2f * Mathf.PI / 3.4f);
                TypeScale.ShowKey(Glyph, keySlip, glyphA * breathe);
            }
        }

        // ------------------------------------------------------------------------------------------------ the climb
        void BeginUp()
        {
            State = Stage.Up; dir = 1;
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
                w.T = 0f; w.Wait = w.Lag; w.LastTread = -1; w.Phase = 0f; w.Moved = false;
            }
            Debug.Log("[Ochrebound] stair: up the dye-makers' steps");
        }

        void BeginDown()
        {
            State = Stage.Down; dir = 1;
            PlayerInput2D.Lock(this);
            if (Vista != null) Vista.Exit();
            // down in the same order they went up: Kai, who stands beside her, waits his beat; both from where they stand now
            foreach (var w in new[] { wi, wk }) { w.T = 0f; w.Wait = w.Lag; w.LastTread = -1; w.DownFromSet = false; w.Moved = false; }
            if (filterSet) { Ishia.Filter = oldFilter; oldFilter = null; filterSet = false; }   // only if the parapet's walk replaced it
            Ishia.HoldMove = false;
            Debug.Log("[Ochrebound] stair: back down to the street");
        }

        float EndX(Walker w) => w == wk ? Bottom.x - 0.9f : Bottom.x;

        /// <summary>Both in the street again: at the foot of the stair (from the top), or where they set off (an S on the way
        /// up turned them back before the top).</summary>
        void EndDown(bool whereTheySetOff)
        {
            foreach (var w in new[] { wi, wk })
            {
                w.Anim.ForceClip = null; w.Anim.ForceFacing = 0; w.Body.DrawOverride = null;
                if (!whereTheySetOff) w.Body.Teleport(new Vector2(EndX(w), w.Body.Position.y));   // the body under its drawing (turned back: it never moved)
            }
            CameraFocus.XOverride = null;
            Ishia.KeepClearOf = oldKeep; Kai.KeepClearOf = Ishia; Ishia.KeepClear = Kai.KeepClear = oldKeepClear;
            if (Kai.Input != null) Kai.Input.Script = kaiScript;
            SetOccluders(false);
            PlayerInput2D.Unlock(this, 0.2f);
            handBackUntil = Time.unscaledTime + 0.25f;
            State = Stage.Street; dir = 1;
            Debug.Log("[Ochrebound] stair: in the street again");
        }

        /// <summary>The parapet's walk: Ishia's body may move along the street only as far as the terrace is wide (her drawing
        /// moves drawScale times as far, so her feet keep their stride at the size she is drawn there).</summary>
        public void OpenParapetWalk(float drawnX0, float drawnX1, float drawScale)
        {
            parapetScale = drawScale;
            PlayerInput2D.Unlock(this, 0.15f);
            if (!filterSet) { oldFilter = Ishia.Filter; filterSet = true; }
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

        /// <summary>A press turns both round where they are, on its own frame (neither waits a beat after a turn).</summary>
        void Turn(int d) { dir = d; foreach (var w in new[] { wi, wk }) { w.Wait = 0f; w.LastTread = -1; } }

        /// <summary>A child's time along the way, after any beat it waits first.</summary>
        void Advance(Walker w, int d, float dt, float end)
        {
            w.Moved = false;
            if (w.Wait > 0f) { w.Wait -= dt; if (w.Wait > 0f) return; dt = -w.Wait; w.Wait = 0f; }
            float before = w.T;
            w.T = Mathf.Clamp(w.T + d * dt, 0f, end);
            w.Moved = w.T != before;
        }
        static bool Done(Walker w, float end) => w.Wait <= 0f && w.T >= end - 1e-4f;
        float UpEnd(Walker w) => w.Lead + Seconds;

        /// <summary>The way up as a timeline: [0, Lead) along the street from where she set off to the foot, then Seconds up
        /// the treads. Run backwards by an S, it brings her back down to where she set off.</summary>
        /// <summary>Where a child's drawing stands at x on the street once it is theirs again (the body's ground, raised by the
        /// street's depth lane as their own walk draws them): the way back down ends exactly there, nothing moves at the hand-back.</summary>
        float LaneAt(Walker w, float x)
        {
            var lane = StreetDepthLane.Instance;
            bool keeps = w == wk || oldKeep != null;
            return lane != null && keeps ? lane.Sample(x).y : 0f;
        }

        void StepUp(Walker w, float dt)
        {
            var foot = new Vector2(Bottom.x + w.Side, Bottom.y);
            if (w.T < w.Lead)
            {
                w.U = 0f;
                var start = new Vector2(w.Body.RenderPosition.x, w.Body.RenderPosition.y + LaneAt(w, w.Body.RenderPosition.x));   // its own body, which never moved
                var p = Vector2.Lerp(start, foot, w.T / Mathf.Max(0.01f, w.Lead));
                if (w.Moved && Mathf.Abs(foot.x - w.From.x) > 0.02f)
                {
                    w.Phase += Mathf.Abs(foot.x - w.From.x) / Mathf.Max(0.01f, w.Lead) * dt;
                    int toFoot = foot.x >= w.From.x ? 1 : -1;
                    Place(w, p, 1f, w.Phase, dir > 0 ? toFoot : -toFoot, false);
                }
                else Place(w, p, 1f, 0f, 1, true);                               // waiting their beat, or back where they set off
                return;
            }
            Climb(w, Mathf.Clamp01((w.T - w.Lead) / Seconds), dir, 0f);
        }

        /// <summary>The way down starts from where each stands on the landing or the parapet.</summary>
        void StepDownFrom(Walker w)
        {
            if (w.DownFromSet) return;
            w.DownFromSet = true; w.From = DrawnFeet(w.Body);
            w.Lead = Mathf.Abs(Top.x + w.Side - w.From.x) / (StreetSpeed * TopScale);
        }
        float DownLeg(Walker w) => Mathf.Max(0.18f, Mathf.Abs(EndX(w) - (Bottom.x + w.Side)) / StreetSpeed);
        float DownEnd(Walker w) => w.Lead + Seconds + DownLeg(w);

        /// <summary>The way down as a timeline: [0, Lead) along the landing to the head of their lane, Seconds down the treads,
        /// then the street from the foot to where each will stand. Run backwards by a W, it takes them back up to the landing.</summary>
        void StepDown(Walker w, float dt)
        {
            float drop = Vista != null ? Vista.PerchOffset : 0f;
            if (w.T <= 0f && !w.Moved)
            {   // waiting their beat on the landing (or back on it)
                w.U = 1f;
                Place(w, w.From, TopScale, 0f, -1, true);
                return;
            }
            if (w.T < w.Lead)
            {   // along the landing to the head of their lane first (on the parapet they may stand anywhere on it)
                w.U = 1f;
                var head = new Vector2(Top.x + w.Side, Top.y - drop);
                w.Phase += Mathf.Abs(head.x - w.From.x) / Mathf.Max(0.01f, w.Lead) / TopScale * dt;
                int toHead = head.x >= w.From.x ? 1 : -1;
                Place(w, Vector2.Lerp(w.From, head, w.T / Mathf.Max(0.01f, w.Lead)), TopScale, w.Phase, dir > 0 ? toHead : -toHead, !w.Moved);
                return;
            }
            float u = 1f - Mathf.Clamp01((w.T - w.Lead) / Seconds);
            if (u > 0f) { Climb(w, u, -dir, drop); return; }
            // at the foot: step smoothly down onto the actual street collider height (no 15 cm pop on EndDown)
            w.U = 0f;
            var foot = new Vector2(Bottom.x + w.Side, Bottom.y);
            var end = new Vector2(EndX(w), w.Body.Position.y + LaneAt(w, EndX(w)));
            float leg = DownLeg(w);
            float k = Mathf.Clamp01((w.T - w.Lead - Seconds) / leg);
            if (w.Moved) w.Phase += Mathf.Abs(end.x - foot.x) / Mathf.Max(0.01f, leg) * dt;
            int toEnd = end.x >= foot.x ? 1 : -1;
            Place(w, Vector2.Lerp(foot, end, k), 1f, w.Phase, dir > 0 ? toEnd : -toEnd, !w.Moved);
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

        /// <summary>The stair's pace: a tread's worth of easing in at the foot and out at the top, a steady climb between. The
        /// three pieces meet (a constant pace of 1 / (1 - e)); before 3 Dec 2026 the top piece did not meet the steady one,
        /// and every climb and descent jumped 1/13 of the stair (0.23 m) at the twelfth tread.</summary>
        static float Ease(float u)
        {
            u = Mathf.Clamp01(u); const float e = 1f / 13f; float v = 1f / (1f - e);
            return u < e ? v * u * u / (2f * e) : u > 1f - e ? 1f - v * (1f - u) * (1f - u) / (2f * e) : v * (u - e / 2f);
        }
        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
