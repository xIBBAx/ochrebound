using System.Collections.Generic;
using Ochrebound.Core.Movement;
using Ochrebound.Game.Rendering;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// THE HIGH PARAPET (owner, 28 Nov 2026): at the top of the dye-makers' stair the camera cranes up through the fig's crown
    /// and the whole basin opens below. Owner, the same day, on the first versions: no "cheap cardboard plane sliding down",
    /// "a physically coherent depth crane", "realistic, nothing should repeat ... every object filled".
    ///
    /// One camera move, nothing else: the camera rises Rise metres and tilts down a little (T), so every painted plane moves
    /// by its own parallax, (1 - fy) R - T, the street the most, the sky the least; no plane is ever slid on its own. The
    /// street's planes were painted for the street's view only (a rise shows their cut tops), so the rise goes up through
    /// the fig's crown: its nearest leaves (a plane right at the lens, FoliageFy) come down past the camera faster than
    /// anything, cover the frame, and while they do the street's set gives way to the parapet's own painting (the terrace,
    /// the roofs of the old quarter falling away, the chapel, the trees, the town below: tools/art/vista_parapet.py, matted
    /// so the live aqueduct, the King, the Queen, both Titans and the sky stay the animated ones). The leaves clear and the
    /// camera settles on the basin. The far planes are the same objects throughout and never jump.
    ///
    /// The painting was made over the far view at a rise of RefRise; the crane ends so the aqueduct's plane (AnchorFy) stands
    /// exactly where it stood in that view, raised by Lift. On the terrace the children are drawn at the landing's own scale
    /// (no jump in size across the swap); A/D walks Ishia along it, the frame following gently; after JoinAfter s still Kai
    /// comes to stand beside her (never nearer than Apart); the air is stronger; the place names itself. S goes back down: the
    /// same crane in reverse, through the same leaves. Everything runs on scaled time: Esc freezes it mid-move.
    /// On the terrace the children stand with their backs to us, looking out over the basin (owner, 28 Nov 2026: "when they
    /// are at top they should be facing on the front side and then when I walk them left and right then only their side
    /// turn around movement should be there"; then: "Ishia and Kai on terrace should face backwards"): at rest each stands
    /// in the back_idle drawings; a step left or right first turns the body side-on through the turn_away drawings played
    /// back (the body held still meanwhile), then walks; still again for FaceAfter s, it turns away to the view again.
    /// </summary>
    [DefaultExecutionOrder(-35)]
    public sealed class VistaOverlookZone : MonoBehaviour
    {
        public static VistaOverlookZone Instance { get; private set; }
        [Header("The crane")]
        public float CraneSeconds = 3.4f;
        [Tooltip("The camera's rise (m)")] public float Rise = 4f;
        [Tooltip("The rise of the far view the parapet's painting was made over (um/s11/far_ref.cs)")] public float RefRise = 1.6f;
        [Tooltip("The plane the painting is registered to (the aqueduct's, L2)")] public float AnchorFy = 0.76f;
        [Tooltip("The finished view sits this much higher than that far view (room under the children's feet)")] public float Lift = 0.15f;
        [Tooltip("The far view's camera x (the painting's centre)")] public float RefCameraX = 43.44f;
        [Header("The parapet's painting")]
        public ParallaxLayer Parapet;
        [Tooltip("Its depth: between the near roofs and the town it paints")] public float ParapetFy = 0.35f;
        [Header("The fig's nearest leaves")]
        public ParallaxLayer Foliage;
        [Tooltip("Rise (fraction of Rise) at which the leaves' lower tips reach the top of the frame")] public float LeavesIn = 0.1f;
        [Tooltip("...and at which their upper tips have left the bottom of the frame")] public float LeavesOut = 0.93f;
        [Tooltip("The fully covering middle of the leaves sprite, as fractions of its height from the bottom")] public Vector2 LeavesCover = new Vector2(0.18f, 0.80f);   // measured by tools/art/vista_leaves.py: 0.172-0.806
        [Header("On the terrace")]
        [Tooltip("The children's feet on the terrace, metres from the far view's camera centre (in front of the coping)")] public float FeetY = -3.62f;
        public float KidScale = 0.62f, WalkHalf = 2.6f, GlideGain = 0.25f;
        public float Breeze = 1.6f, JoinAfter = 3f, Apart = 0.75f;
        [Tooltip("s for the body to turn between side-on and its back to the camera (the turn_away drawings)")] public float TurnSeconds = 0.4f;
        [Tooltip("s standing still before a child turns away to look out over the basin")] public float FaceAfter = 0.35f;
        public string[] StreetEffects =
        {
            "Forge glow", "Oven glow", "The Door's breath of light", "Potter's wheel glint", "Sparks off the anvil", "Forge chimney smoke",
            "Kiln chimney smoke (left)", "Kiln chimney smoke (right)", "Sawdust at the carpenter's bench", "Sunlit motes at the Door",
            "Sunlit dust over the bridge", "Jasmine petals", "Forge fire", "Oven fire", "Sunlit motes up the dye-makers' steps",
        };

        /// <summary>0..1 along the crane.</summary>
        public float K => k;
        /// <summary>True once the leaves have covered the frame and the parapet's set is the one drawn.</summary>
        public bool OnParapet => swapped;
        public bool Settled => k >= 1f || k <= 0f;
        public bool Open => target > 0f;
        /// <summary>The current rise and tilt (m): every plane drops (1 - fy) R - T.</summary>
        public float R => Rise * E(k);
        public float T => TEnd * E(k);
        float TEnd => (1f - AnchorFy) * (Rise - RefRise) + Lift;
        /// <summary>Compatibility for DepthClimbPath: how far the landing (and the children on it) has dropped.</summary>
        public float PerchOffset => swapped ? 0f : R - T;

        enum Stance { Side, ToBack, Back, ToSide }
        struct Facer { public Stance S; public float P, Still; public int Facing; }   // P: 0 side-on .. 1 back to the camera
        Facer ishF, kaiF;

        /// <summary>One child's stance on the terrace; true while its drawing is the turn away or the back idle (the body holds).</summary>
        bool Face(ref Facer f, CharacterAnimationDriver anim, bool wantsMove, int wantFacing, float dt)
        {
            switch (f.S)
            {
                case Stance.Side:
                    if (wantsMove) f.Still = 0f;
                    else if ((f.Still += dt) >= FaceAfter) { f.S = Stance.ToBack; f.Facing = anim.VisualFacing; }
                    break;
                case Stance.ToBack:
                    if (wantsMove) f.S = Stance.ToSide;
                    else if ((f.P += dt / TurnSeconds) >= 1f) { f.P = 1f; f.S = Stance.Back; }
                    break;
                case Stance.Back:
                    if (wantsMove) { f.S = Stance.ToSide; if (wantFacing != 0) f.Facing = wantFacing; }   // out the way it goes
                    break;
                case Stance.ToSide:
                    if ((f.P -= dt / TurnSeconds) <= 0f) { f.P = 0f; f.S = Stance.Side; f.Still = 0f; }
                    break;
            }
            if (f.S == Stance.Side) return false;
            if (f.S == Stance.Back)
            {
                anim.ForceClip = "back_idle";
                anim.ForceFrame = Mathf.Repeat(LiveClock.Time * 24f, Mathf.Max(1f, anim.ClipLength("back_idle")));
            }
            else
            {
                anim.ForceClip = "turn_away";
                anim.ForceFrame = Mathf.Clamp01(f.P) * Mathf.Max(0f, anim.ClipLength("turn_away") - 1f);
            }
            anim.ForceFacing = f.Facing != 0 ? f.Facing : anim.VisualFacing;
            return true;
        }

        void FaceTheView()
        {   // the swap happens under the leaves' cover: they arrive already turned away, looking out over the basin
            ishF = new Facer { S = Stance.Back, P = 1f, Facing = path.IshiaAnim.VisualFacing };
            kaiF = new Facer { S = Stance.Back, P = 1f, Facing = path.KaiAnim.VisualFacing };
        }

        DepthClimbPath path;
        readonly List<ParallaxLayer> planes = new List<ParallaxLayer>();
        readonly List<ParallaxLayer> streetPlanes = new List<ParallaxLayer>();
        // the street's planes and its effects' roots; their renderers are gathered at each swap, so whatever the street made
        // after it started (the night's added windows, its fog) goes with it too
        readonly List<Transform> streetRoots = new List<Transform>(); readonly List<Behaviour> streetLights = new List<Behaviour>();
        // what the view holds off the screen while its painting stands in (Rendering.RenderHolds, 12 Dec 2026). It used to
        // switch them off (enabled), and every owner that animates a street renderer switched some back on under the view: an
        // hour changed on the parapet brought the night's stalls over the terrace, then the day's stall and its bookbinder,
        // cut off at the street's lowered height. A hold outlasts all of that, and letting go draws each renderer as its owner
        // left it (no renderer is ever switched on here: 1 Dec 2026, a blind restore had turned on HomeArch's occluder)
        readonly List<Renderer> heldR = new List<Renderer>(256), gathered = new List<Renderer>(256);
        readonly List<Behaviour> hiddenLights = new List<Behaviour>();
        static readonly string[] StreetNatureEffects = { "Leaves off the fig", "Leaves by the dye-makers' stair", "Forge embers", "Chalk dust toward the Scar" };
        Renderer[] parapetR, foliageR;
        float k, target, stillFor, standX, ix0, kaiX, kaiPhase, foliageFy, camY, halfH;
        bool walkOpened, named, swapped;

        /// <summary>The crane's rise (m) for shaders that draw a view deeper than the plane they sit on (Ochrebound/ArchView:
        /// the valley behind the far arcade): a plane at factor f drops (1 - f) R - T, so such a view must shift by its own
        /// depth's share of R against its host plane. 0 in the street.</summary>
        static readonly int VistaRiseId = Shader.PropertyToID("_OchreVistaRise");
        void Awake() { Instance = this; Shader.SetGlobalFloat(VistaRiseId, 0f); }
        void OnDestroy() { ReleaseStreet(); if (Instance == this) Instance = null; GlobalWindField.Altitude = 1f; Shader.SetGlobalFloat(VistaRiseId, 0f); }

        void Start()
        {
            var cam = Camera.main; camY = cam != null ? cam.transform.position.y : 3.81f; halfH = cam != null ? cam.orthographicSize : 3.81f;
            foreach (var pl in FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None))
            {
                if (pl == Parapet || pl == Foliage) continue;
                planes.Add(pl);
                if (pl.name == "Plane L3" || pl.name == "Plane L4" || pl.name == "Plane L5") streetPlanes.Add(pl);
            }
            foreach (var pl in streetPlanes) streetRoots.Add(pl.transform);
            foreach (var n in StreetEffects)
                foreach (var go in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (go.parent == null && go.name == n)
                    {
                        foreach (var b in go.GetComponents<Behaviour>()) if (b is UnityEngine.Rendering.Universal.Light2D) streetLights.Add(b);
                        streetRoots.Add(go);
                    }
            int streetRenderers = GatherStreet();
            parapetR = Parapet != null ? Parapet.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            foliageR = Foliage != null ? Foliage.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            foreach (var r in parapetR) r.enabled = false;
            foreach (var r in foliageR) r.enabled = false;
            if (Parapet != null)
            {   // at the crane's end the painting stands exactly where it was registered (its drop then is (1 - fy) Rise - TEnd)
                Parapet.Factor = Parapet.VerticalFactor = ParapetFy;
                Parapet.Offset = new Vector2(RefCameraX * (1f - ParapetFy), camY + Lift - camY * ParapetFy + (1f - ParapetFy) * Rise - TEnd);
            }
            if (Foliage != null) PlaceLeaves();
            Debug.Log($"[Ochrebound] vista: {planes.Count} planes ({streetPlanes.Count} street), {streetRenderers} street renderers, parapet {(Parapet != null)}, leaves {(Foliage != null)} (fy {foliageFy:0.00})");
            heldR.Clear();
        }

        /// <summary>The street's renderers as they are now, into heldR: under its planes and its effects' roots, and the
        /// street-level effects made at run time outside them (NatureFX's fig leaves, embers and chalk; the chalk-moths).
        /// Inactive ones too: an object switched on under the view would otherwise draw.</summary>
        int GatherStreet()
        {
            heldR.Clear();
            foreach (var root in streetRoots) if (root != null) { root.GetComponentsInChildren(true, gathered); heldR.AddRange(gathered); }
            if (NatureFX.Instance != null)
                foreach (Transform ch in NatureFX.Instance.transform)
                    if (System.Array.IndexOf(StreetNatureEffects, ch.name) >= 0) { ch.GetComponentsInChildren(true, gathered); heldR.AddRange(gathered); }
            foreach (var cm in FindObjectsByType<ChalkMoths>()) { cm.GetComponentsInChildren(true, gathered); heldR.AddRange(gathered); }
            gathered.Clear();
            return heldR.Count;
        }

        /// <summary>Let go of every street renderer the view holds: each is drawn again by its own switch.</summary>
        void ReleaseStreet()
        {
            foreach (var r in heldR) RenderHolds.Set(this, r, false);
            heldR.Clear();
        }

        /// <summary>QA: the renderers the view holds now (empty in the street).</summary>
        public IReadOnlyList<Renderer> Held => heldR;

        /// <summary>The leaves ride with the camera across and pass it vertically: their speed is set so their lower tips
        /// enter the top of the frame at LeavesIn of the rise and their upper tips leave the bottom at LeavesOut.</summary>
        void PlaceLeaves()
        {
            var b = LeavesBounds(); float h = b.y, bottomLocal = b.x;
            float ra = Rise * LeavesIn, rb = Rise * LeavesOut, ta = TEnd * LeavesIn, tb = TEnd * LeavesOut;
            float travel = h + 2f * halfH + 0.2f;                         // tips in at the top, out at the bottom, 0.1 m clear each end
            float s = (travel + (tb - ta)) / Mathf.Max(0.01f, rb - ra);    // (1 - fy) from travel = (1-fy)(rb-ra) - (tb-ta)
            foliageFy = 1f - s;
            // the same factor across and up (ParallaxLayer reads a negative VerticalFactor as "the same as Factor": a near
            // plane's factor is negative both ways), centred on the painting's camera x
            Foliage.Factor = Foliage.VerticalFactor = foliageFy;
            // screen y of its lower edge = camY (fy - 1) + Off.y + bottomLocal - drop; at ra it is halfH + 0.1
            float dropA = (1f - foliageFy) * ra - ta;
            Foliage.Offset = new Vector2(RefCameraX * (1f - foliageFy), halfH + 0.1f - bottomLocal + camY * (1f - foliageFy) + dropA);
        }

        Vector2 LeavesBounds()
        {
            var (lo, hi) = LeavesWorldY();
            float baseY = Foliage.transform.position.y;
            return lo < hi ? new Vector2(lo - baseY, hi - lo) : new Vector2(0f, 1f);
        }

        /// <summary>The leaves' world bottom and top, from the sprites themselves (a renderer that is switched off, as the
        /// leaves are until the crane, reports empty bounds: measured that way they were placed nowhere and never covered).</summary>
        (float lo, float hi) LeavesWorldY()
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var r in foliageR)
                if (r is SpriteRenderer sr && sr.sprite != null)
                {
                    var b = sr.sprite.bounds; var t = sr.transform;
                    float y0 = t.TransformPoint(new Vector3(0f, b.min.y, 0f)).y, y1 = t.TransformPoint(new Vector3(0f, b.max.y, 0f)).y;
                    lo = Mathf.Min(lo, Mathf.Min(y0, y1)); hi = Mathf.Max(hi, Mathf.Max(y0, y1));
                }
            return (lo, hi);
        }

        /// <summary>Does the leaves' covering middle span the whole frame (with a margin) this frame?</summary>
        bool Covered()
        {
            if (Foliage == null || foliageR.Length == 0) return true;
            var (lo, hi) = LeavesWorldY();
            if (lo >= hi) return false;
            float h = hi - lo, c0 = lo + h * LeavesCover.x, c1 = lo + h * LeavesCover.y;
            var cam = Camera.main; float cy = cam != null ? cam.transform.position.y : camY;
            return c0 <= cy - halfH - 0.05f && c1 >= cy + halfH + 0.05f;
        }

        public void Enter(DepthClimbPath from)
        {
            path = from; target = 1f; walkOpened = false; named = false; stillFor = 0f;
            standX = from.Ishia.DrawOverride is Vector3 o ? o.x : from.Top.x;
            ix0 = standX;
            kaiX = from.Kai.DrawOverride is Vector3 ok ? ok.x : from.Top.x + from.KaiSide;
            foreach (var r in foliageR) r.enabled = true;
        }

        public void Exit() { target = 0f; foreach (var r in foliageR) r.enabled = true; }

        void Swap(bool toParapet)
        {
            swapped = toParapet;
            if (toParapet)
            {
                // the street's renderers, held off the screen whatever their owners switch meanwhile (the parapet's leaves and
                // the valley's fog are not the street's and stay alive)
                ReleaseStreet();
                GatherStreet();
                foreach (var r in heldR) RenderHolds.Set(this, r, true);
                hiddenLights.Clear();
                foreach (var b in streetLights) if (b != null && b.enabled) { b.enabled = false; hiddenLights.Add(b); }
            }
            else
            {
                ReleaseStreet();
                foreach (var b in hiddenLights) if (b != null) b.enabled = true;
                hiddenLights.Clear();
            }
            foreach (var r in parapetR) if (r != null) r.enabled = toParapet;
            GlobalWindField.Altitude = toParapet ? Breeze : 1f;
            if (path != null)
            {
                if (toParapet) { FaceTheView(); Ochrebound.Game.Menu.FieldLedger.Witness("parapet"); }
                else { path.Ishia.HoldMove = false; path.IshiaAnim.ForceFacing = path.KaiAnim.ForceFacing = 0; }
            }
            Debug.Log(toParapet ? "[Ochrebound] vista: through the leaves, the parapet" : "[Ochrebound] vista: through the leaves, the street");
        }

        void Update()
        {
            if (target <= 0f && k <= 0f) return;
            float dt = Time.deltaTime;
            k = Mathf.MoveTowards(k, target, dt / CraneSeconds);
            float r = R, t = T;
            foreach (var pl in planes) if (pl != null) { float fy = pl.VerticalFactor < 0f ? pl.Factor : pl.VerticalFactor; pl.VistaDrop = (1f - fy) * r - t; }
            Shader.SetGlobalFloat(VistaRiseId, r);          // the valley behind the far arcade drops by its own depth too (Ochrebound/ArchView)
            if (Parapet != null) Parapet.VistaDrop = (1f - ParapetFy) * r - t;
            if (Foliage != null) Foliage.VistaDrop = (1f - foliageFy) * r - t;
            // the swap, only while the leaves cover the whole frame (going up, and back down)
            if (!swapped && target > 0f && Covered()) Swap(true);
            else if (!swapped && target > 0f && k >= 1f)
            {   // never expected: the leaves never covered the frame (their size or speed is wrong for this view)
                Debug.LogError("[Ochrebound] vista: the crane ended without the leaves covering the frame; swapping in the open");
                Swap(true);
            }
            else if (swapped && target <= 0f && Covered()) Swap(false);
            bool leavesSeen = k > 0f && k < 1f;
            foreach (var lr in foliageR) if (lr != null) lr.enabled = leavesSeen;
            if (path == null) return;
            var ishia = path.Ishia; var kai = path.Kai;
            float e = E(k);
            if (swapped)
            {
                // on the terrace: its walking line rides with the painting until the crane settles
                float y = camY + Lift + FeetY - ((1f - ParapetFy) * r - t - ((1f - ParapetFy) * Rise - TEnd));
                if (k >= 1f && target > 0f && !walkOpened) { walkOpened = true; path.OpenParapetWalk(standX - WalkHalf, standX + WalkHalf, KidScale); }
                if (!named && k > 0.85f && target > 0f) { named = true; PlaceLedger.Arrive("parapet"); }
                float ix = walkOpened ? path.ParapetX(ishia.Position.x) : ix0;
                ishia.DrawOverride = new Vector3(ix, y, KidScale);
                bool moving = Mathf.Abs(ishia.Model != null ? ishia.Model.Velocity.X : 0f) > 0.05f;
                float intent = ishia.RawInput.X;
                bool wants = walkOpened && target > 0f && (Mathf.Abs(intent) > 0.1f || moving);
                bool facing = Face(ref ishF, path.IshiaAnim, wants, intent > 0.1f ? 1 : intent < -0.1f ? -1 : 0, dt);
                ishia.HoldMove = facing && walkOpened;                         // turning, or looking out at the view: she stays put
                if (!facing) { path.IshiaAnim.ForceClip = null; path.IshiaAnim.ForceFacing = 0; }   // her own walk and stand
                stillFor = moving ? 0f : stillFor + dt;
                // Kai: where he stopped, unless she has been still a while (then beside her) or comes too close (a step aside)
                float want = kaiX;
                if (target > 0f && stillFor > JoinAfter) want = ix + (ix + Apart <= standX + WalkHalf ? Apart : -Apart);
                if (Mathf.Abs(kaiX - ix) < Apart) want = ix + (kaiX >= ix ? Apart : -Apart);
                want = Mathf.Clamp(want, standX - WalkHalf, standX + WalkHalf);
                bool kaiWants = Mathf.Abs(want - kaiX) > 0.02f;
                bool kaiFacing = Face(ref kaiF, path.KaiAnim, kaiWants, kaiWants ? (want > kaiX ? 1 : -1) : 0, dt);
                float step = kaiFacing ? 0f : Mathf.MoveTowards(kaiX, want, 0.9f * KidScale * dt) - kaiX;   // no step mid-turn
                kaiX += step; kaiPhase += Mathf.Abs(step) / KidScale;
                kai.DrawOverride = new Vector3(kaiX, y, KidScale);
                bool kaiWalks = Mathf.Abs(step) > 1e-4f;
                if (!kaiFacing)
                {
                    path.KaiAnim.ForceClip = kaiWalks ? "walk" : "idle";
                    path.KaiAnim.ForceFrame = kaiWalks ? Mathf.Repeat(kaiPhase, 1f) * Mathf.Max(1f, path.KaiAnim.ClipLength("walk"))
                                                       : Mathf.Repeat(LiveClock.Time * 24f, Mathf.Max(1f, path.KaiAnim.ClipLength("idle")));
                    if (kaiWalks) path.KaiAnim.ForceFacing = step > 0f ? 1 : -1;
                }
                // the frame follows her gently along the terrace (a fixed viewpoint that turns a little, not a dolly)
                CameraFocus.XOverride = RefCameraX + (ix - ix0) * GlideGain * e;
            }
            else
            {   // in the street: on the landing, which drops with the street as the camera rises
                float dropStreet = r - t;
                if (ishia.DrawOverride is Vector3 di) ishia.DrawOverride = new Vector3(di.x, path.Top.y - dropStreet, di.z);
                if (kai.DrawOverride is Vector3 kd) kai.DrawOverride = new Vector3(kd.x, path.Top.y - dropStreet, kd.z);
                path.IshiaAnim.ForceClip = "idle"; path.KaiAnim.ForceClip = "idle";
                path.IshiaAnim.ForceFrame = path.KaiAnim.ForceFrame = Mathf.Repeat(LiveClock.Time * 24f, Mathf.Max(1f, path.IshiaAnim.ClipLength("idle")));
                if (target <= 0f && ishia.DrawOverride is Vector3 dI) { kaiX = kai.DrawOverride is Vector3 kk ? kk.x : kaiX; CameraFocus.XOverride = Mathf.Lerp(dI.x, RefCameraX, e); }
                else CameraFocus.XOverride = RefCameraX;
                if (target <= 0f && swappedBackOnce == false) { swappedBackOnce = true; ResetLanding(); }
            }
            if (k <= 0f && target <= 0f)
            {   // fully back: every plane exactly as it was
                foreach (var pl in planes) if (pl != null) { pl.VistaScale = 1f; pl.VistaDrop = 0f; }
                Shader.SetGlobalFloat(VistaRiseId, 0f);
                if (Parapet != null) Parapet.VistaDrop = 0f;
                GlobalWindField.Altitude = 1f;
                foreach (var lr in foliageR) if (lr != null) lr.enabled = false;
                swappedBackOnce = false;
            }
        }
        bool swappedBackOnce;

        /// <summary>Back through the leaves: the children are on the landing again, where they went up.</summary>
        void ResetLanding()
        {
            if (path == null) return;
            path.Ishia.DrawOverride = new Vector3(path.Top.x, path.Top.y - (R - T), path.TopScale);
            path.Kai.DrawOverride = new Vector3(path.Top.x + path.KaiSide, path.Top.y - (R - T), path.TopScale);
        }

        static float E(float u) { u = Mathf.Clamp01(u); return u * u * u * (u * (u * 6f - 15f) + 10f); }
    }
}
