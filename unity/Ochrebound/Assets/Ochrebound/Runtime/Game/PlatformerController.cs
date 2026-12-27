using Ochrebound.Core;
using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Kinematic platformer body: the engine-free MovementModel decides velocities at a fixed 120 Hz step,
    /// this component sweeps a box through the level's colliders and reports contacts back. The visual
    /// child is interpolated between steps so motion is smooth at any refresh rate.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PlatformerController : MonoBehaviour
    {
        public MovementTuningAsset Tuning;
        public Transform Visual;
        public Vector2 BoxSize = new Vector2(0.42f, 1.36f);
        /// <summary>Risers up to this height are walked up (the Pillar Stair's 0.4 m steps, OB-11); taller lips (the market
        /// terraces, 0.8 m) still need a jump.</summary>
        public float StepUp = 0.42f;
        public int StepsTaken { get; private set; }
        float stepVisual;                       // the drawn body rises onto a step over a short time; physics does not wait
        public LayerMask WorldMask = ~0;
        public PlayerInput2D Input;
        public MovementModel Model { get; private set; }
        public Contacts Contacts { get; private set; }
        public Vector2 Position { get; private set; }
        /// <summary>The body's position interpolated to this rendered frame (what the camera follows).</summary>
        public Vector2 RenderPosition { get; private set; }
        /// <summary>The collision box in use: shorter while tucked down.</summary>
        public Vector2 CurrentBox => BoxSize;
        public int Steps { get; private set; }
        public MoveInput LastInput { get; private set; }
        /// <summary>Optional last word on the stick before the step (the Hero Frame: Kai keeps Ishia from walking into him
        /// when he is pinned against the street's end). Runtime only, never serialised.</summary>
        public System.Func<MoveInput, MoveInput> Filter;
        /// <summary>The stick as read this step, before Filter and HoldMove (directors use it to see the player's intent).</summary>
        public MoveInput RawInput { get; private set; }
        /// <summary>While true the stick's sideways push is held back (a gesture unwinding to the standing drawing before
        /// the first step; at most ~0.2 s). Jumps still go through.</summary>
        public bool HoldMove { get; set; }
        /// <summary>The other child (Companion sets both ways): at the same height no step brings this body nearer it than
        /// KeepClear; where it already is nearer it may only move away. The last word under Companion's rules that keep the
        /// two apart ahead of time (owner, 24 Nov: "Kai must never overlap Ishia").</summary>
        public PlatformerController KeepClearOf;
        public float KeepClear = 0.85f;
        /// <summary>Steps this body was held by KeepClear (diagnostics: ~0 while the rules ahead of it work).</summary>
        public int ClearHolds { get; private set; }
        /// <summary>How far up the walkway's paving the drawn body walks here (m; World.StreetDepthLane: behind the well),
        /// its size there, and how fast the lane bends (d depth / d x). The drawing only: physics stays on the lane.</summary>
        public float DepthY { get; private set; }
        /// <summary>A scripted path places the drawing (DepthClimbPath up the dye-makers' stair, VistaOverlookZone on the High
        /// Parapet): the feet's world x and y and the depth scale. The drawing only: the body, the camera and the colliders
        /// stay on the street. Runtime only, never serialised.</summary>
        [System.NonSerialized] public Vector3? DrawOverride;
        public float DepthScale { get; private set; } = 1f;
        public float DepthSlope { get; private set; }
        /// <summary>Set by the drawings (CharacterAnimationDriver): with the stick released, arrive at a stand in exactly
        /// this many metres, so the stopping step ends on a footfall. Negative: none.</summary>
        public float BrakeTo { get; set; } = -1f;
        /// <summary>The collider that refused the standing box on the last step (null when there was room): the input
        /// trace reports it, so a false "no headroom" can be told from a key-up the game never saw.</summary>
        public string HeadroomBlocker { get; private set; }
        Vector2 prevPos;
        const float Skin = 0.01f;

        // ------------------------------------------------------------------------------------------------ footing
        // Owner, 28 Nov 2026: "Kai and Ishia must free themselves from stuck or awkward positions on their own", with his
        // own list: embedded in floor or prop geometry, wedged against a collider while the stick pushes, perched half off
        // a stair or ledge lip, floating more than 0.05 m with no airborne velocity, stranded by the companion's pathing
        // for more than 0.6 s. Found live 28 Nov: a child set 0.46 m inside the road collider read as grounded and could
        // never jump (every upward sweep began inside the stone). The body is moved to the nearest free footing at once
        // (physics never waits inside stone); its drawing eases there from where it was (RecoverEase), and the drawings
        // play the light landing give at the knees (CharacterAnimationDriver), so nothing pops.
        /// <summary>How many times this body has freed itself, and the last reason (diagnostics, tests, InputTrace).</summary>
        public int Recoveries { get; private set; }
        public string LastRecovery { get; private set; }
        [Tooltip("Seconds for the drawing to ease onto a freed body (e-folding; ~3x this to settle)")] public float RecoverEase = 0.08f;
        [Tooltip("Pushing with no headway this long against something that is not a full wall (a seam lip the step-up refuses): wedged. Short: a stumble, not a stall")] public float WedgeAfter = 0.2f;
        [Tooltip("A body with no ground under it and no vertical speed this far above stone is floating (owner: 0.05 m)")] public float FloatTolerance = 0.05f;
        Vector2 recoverVisual; float recoverEaseNow = -1f;
        float wedgedFor, perchedFor, floatingFor;
        ContactFilter2D solids;
        readonly Collider2D[] overlap = new Collider2D[4];

        void Awake()
        {
            Time.fixedDeltaTime = 1f / 120f;
            // a hitch (a load, a GC) may queue at most 8 physics steps: with Unity's default (0.333 s = 40 steps at 120 Hz)
            // one slow frame could make the next one slower still, the spiral that held the editor at ~290 ms a frame
            Time.maximumDeltaTime = 1f / 15f;
            // only solid world colliders count: never a trigger, whatever the project's "queries hit triggers" says
            solids = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = WorldMask };
            Model = new MovementModel(Tuning != null ? Tuning.Values : new MovementTuning());
            Position = transform.position;
            prevPos = Position;
            RenderPosition = Position;
        }

        public void Teleport(Vector2 p)
        {
            Position = p; prevPos = p; RenderPosition = p; transform.position = p;
            if (Model != null) Model.Velocity = Vec2.Zero;
            BrakeTo = -1f; stepVisual = 0f; recoverVisual = Vector2.zero; recoverEaseNow = -1f;
            wedgedFor = perchedFor = floatingFor = 0f;
        }

        /// <summary>A stitch (World.StitchStep, the thimbles): the body is at p at once, still walking at the pace it
        /// had (the stride runs on where it lands), nothing carried over vertically. The drawing goes with it; StitchInk
        /// draws the way between.</summary>
        public void Blink(Vector2 p)
        {
            float vx = Model != null ? Model.Velocity.X : 0f;
            Teleport(p);
            if (Model != null) Model.Velocity = new Vec2(vx, 0f);
            Blinks++;
        }
        /// <summary>Stitches this body has taken (tests, the trace).</summary>
        public int Blinks { get; private set; }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            prevPos = Position;
            var input = Input != null ? Input.Consume() : default;
            RawInput = input;
            if (DrawOverride == null) Footing(input, dt);                   // (a scripted path holds the body on purpose)
            if (Filter != null) input = Filter(input);
            if (HoldMove) input.X = 0f;
            LastInput = input;
            Contacts = Probe(Position);
            Model.BrakeTo = BrakeTo;
            Vector2 beforeMotion = new Vector2(Model.Velocity.X, Model.Velocity.Y);
            Model.Step(input, Contacts, dt);
            InputTrace.Step(this);
            Vector2 v = new Vector2(Model.Velocity.X, Model.Velocity.Y);
            Vector2 p = Position;
            p = Sweep(p, new Vector2(v.x * dt, 0f), out bool hitX);
            // a riser met this step, or one the body already leans on while the stick still pushes into it (the model
            // stops at a wall before the sweep, so without this a body that met the riser a hair short never steps):
            // tried from where the body stands now, against the riser, so the lift always clears the lip
            float push = Mathf.Abs(input.X) > 0.1f ? Mathf.Sign(input.X) : 0f;
            bool leaning = push != 0f && ((push > 0f && Contacts.WallRight) || (push < 0f && Contacts.WallLeft));
            if ((hitX && Mathf.Sign(push) == Mathf.Sign(v.x) || leaning) && push != 0f && Contacts.Grounded
                && TryStep(p, new Vector2(push * Mathf.Max(Mathf.Abs(v.x * dt) - Mathf.Abs(p.x - Position.x), 0.001f), 0f), out var stepped))
            { stepVisual -= stepped.y - p.y; p = stepped; hitX = false; StepsTaken++; }
            bool wallImpact = hitX || (leaning && Mathf.Abs(v.x) <= 0.01f);
            if (KeepClearOf != null && Mathf.Abs(KeepClearOf.Position.y - p.y) < 1.3f)
            {
                float ox = KeepClearOf.Position.x, before = Position.x - ox, after = p.x - ox;
                if (Mathf.Abs(after) < KeepClear && Mathf.Abs(after) < Mathf.Abs(before) - 1e-5f)
                {
                    float wantX = ox + (before >= 0f ? 1f : -1f) * Mathf.Min(KeepClear, Mathf.Abs(before));
                    p = Sweep(new Vector2(Position.x, p.y), new Vector2(wantX - Position.x, 0f), out _);
                    hitX = true; ClearHolds++;
                }
            }
            p = Sweep(p, new Vector2(0f, v.y * dt), out bool hitY);
            // standing: settle onto the floor (a landing that ends inside the ground probe's reach would otherwise hover
            // there, up to 3 cm above the stone, because the model stops a grounded body's fall)
            if (Contacts.Grounded && Model.Velocity.Y <= 0f) p = Sweep(p, new Vector2(0f, -Skin * 3f), out _);
            float bump = wallImpact ? Mathf.Abs(beforeMotion.x) : hitY && v.y > 0f ? v.y : 0f;
            if (bump > 1.2f) Audio.WorldSoundscape.Wall(this, p + Vector2.up * .45f, Mathf.Clamp01(bump / 7f));
            if (hitX) Model.Velocity = new Vec2(0f, Model.Velocity.Y);
            if (hitY) Model.Velocity = new Vec2(Model.Velocity.X, 0f);
            if (BrakeTo > 0f) BrakeTo = Mathf.Max(0.0005f, BrakeTo - Mathf.Abs(p.x - Position.x));   // the distance still to go
            Position = p;
            transform.position = p;
            Steps++;
        }

        void LateUpdate()
        {
            float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            RenderPosition = Vector2.Lerp(prevPos, Position, a);
            float dtVis = Mathf.Min(Time.deltaTime, 0.05f);
            stepVisual = Mathf.MoveTowards(stepVisual, 0f, dtVis * 3.6f);      // ~0.12 s for a 0.4 m step
            var lane = World.StreetDepthLane.Instance;
            if (lane != null && KeepClearOf != null)                                     // the street's children only
            { var d = lane.Sample(RenderPosition.x); DepthSlope = d.x; DepthY = d.y; DepthScale = d.z; }
            else { DepthSlope = 0f; DepthY = 0f; DepthScale = 1f; }
            if (DrawOverride is Vector3 o)
            {
                DepthSlope = 0f; DepthY = o.y - RenderPosition.y; DepthScale = o.z;
                if (Visual != null) { var sh = World.SeismicEmpowerment.Tremor; Visual.position = new Vector3(o.x + sh.x, o.y + sh.y, Visual.position.z); }
                return;
            }
            // a freed body's drawing eases from where it was (scaled time: Esc holds it mid-ease like everything else)
            if (recoverVisual.sqrMagnitude > 1e-8f) recoverVisual *= Mathf.Exp(-dtVis / Mathf.Max(0.01f, recoverEaseNow > 0f ? recoverEaseNow : RecoverEase));
            else { recoverVisual = Vector2.zero; recoverEaseNow = -1f; }
            if (Visual == null) return;
            // the street's children stand on the street: a Giant's tremor moves their drawing with the paving under them
            // (the drawing only; the body, the camera and the colliders never move)
            var shake = KeepClearOf != null ? World.SeismicEmpowerment.Tremor : Vector2.zero;
            Visual.position = new Vector3(RenderPosition.x + shake.x + recoverVisual.x,
                                          RenderPosition.y + stepVisual + DepthY + shake.y + recoverVisual.y, Visual.position.z);
        }

        Vector2 Centre(Vector2 feet) => feet + new Vector2(0f, CurrentBox.y * 0.5f);

        Contacts Probe(Vector2 feet)
        {
            var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
            var c = Centre(feet);
            bool grounded = Model.Velocity.Y <= 0.01f && Cast(c, size, Vector2.down, Skin * 3f);
            bool wallL = Cast(c, size, Vector2.left, Skin * 3f), wallR = Cast(c, size, Vector2.right, Skin * 3f);
            // a stair's riser the body can step straight up is no wall to walk into (27 Nov 2026): reported as one, the
            // model stopped the body against it and every stair began again from a stand (0.1 m/s at each riser in Play
            // mode), so the climb stuttered and Kai, braking for her and then stalling the same way, fell 3.2 m behind
            if (grounded && wallR && TryStep(feet, new Vector2(0.001f, 0f), out _)) wallR = false;
            if (grounded && wallL && TryStep(feet, new Vector2(-0.001f, 0f), out _)) wallL = false;
            return new Contacts
            {
                Grounded = grounded,
                Ceiling = Cast(c, size, Vector2.up, Skin * 3f),
                WallLeft = wallL,
                WallRight = wallR,
                Headroom = StandingRoom(feet),
            };
        }

        static readonly RaycastHit2D[] castHits = new RaycastHit2D[4];
        bool Cast(Vector2 centre, Vector2 size, Vector2 dir, float dist) => Physics2D.BoxCast(centre, size, 0f, dir, solids, castHits, dist) > 0;

        /// <summary>Is there room to stand up here? Only the space the body grows into when it stands is asked about
        /// (from the top of the tucked box to the top of the standing box), a skin narrower than the body, so the floor
        /// it stands on, a wall it leans on or a step at its heel can never read as a ceiling. Records the blocker.</summary>
        bool StandingRoom(Vector2 feet)
        {
            float lo = BoxSize.y * 0.5f;
            float hi = BoxSize.y;
            var size = new Vector2(BoxSize.x - Skin * 4f, Mathf.Max(0.02f, hi - lo - Skin * 2f));
            var centre = feet + new Vector2(0f, (lo + hi) * 0.5f);
            int n = Physics2D.OverlapBox(centre, size, 0f, solids, overlap);
            HeadroomBlocker = n > 0 && overlap[0] != null ? overlap[0].name : null;
            return n == 0;
        }

        /// <summary>This body's own top walking speed (Companion: Kai's catch-up pace) on a copy of the shared tuning.
        /// Called at rest, before the first step (the model is replaced, its state is fresh).</summary>
        public void SetTopSpeed(float speed)
        {
            if (Model == null || Mathf.Abs(Model.T.RunSpeed - speed) < 1e-4f) return;
            var t = Model.T.Copy(); t.RunSpeed = speed;
            Model = new MovementModel(t);
        }

        /// <summary>Is the wall this body leans on a riser it can step up (dir = +1 right, -1 left)? A script driving the
        /// stick (Companion) uses it to tell a street-end wall from a stair.</summary>
        public bool CanStepUp(float dir) => Contacts.Grounded && TryStep(Position, new Vector2(Mathf.Sign(dir) * 0.001f, 0f), out _);

        /// <summary>How far this body can walk on (dir = +1 right, -1 left) before a wall it cannot step up, up to max (m):
        /// the box is cast lifted by StepUp, so a stair's riser is no wall. Companion reads it off Ishia to know where a
        /// street end will stop her.</summary>
        public float ClearAhead(float dir, float max) => ClearAhead(dir, max, StepUp);

        /// <summary>ClearAhead with the box lifted by lift (m) instead of a step's height: a stitch passes over a lip as
        /// tall as the 0.8 m market terraces, never through a wall.</summary>
        public float ClearAhead(float dir, float max, float lift)
        {
            var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
            var up = Position + new Vector2(0f, lift + Skin);
            int n = Physics2D.BoxCast(Centre(up), size, 0f, new Vector2(Mathf.Sign(dir), 0f), solids, castHits, max + Skin);
            float d = max;
            for (int i = 0; i < n; i++)
                if (castHits[i].distance > 0f) d = Mathf.Min(d, castHits[i].distance - Skin);   // (0: the box began inside it)
            return Mathf.Max(0f, d);
        }

        /// <summary>A riser no taller than StepUp, with room to stand on top: lift, move, settle onto the step.</summary>
        bool TryStep(Vector2 feet, Vector2 delta, out Vector2 result)
        {
            result = feet;
            var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
            float lift = StepUp + Skin;
            if (Physics2D.BoxCast(Centre(feet), size, 0f, Vector2.up, solids, castHits, lift) > 0) return false;   // no headroom to rise
            var up = feet + new Vector2(0f, lift);
            float dist = Mathf.Max(delta.magnitude, 0.06f);                                                         // clear the lip
            if (Physics2D.BoxCast(Centre(up), size, 0f, new Vector2(Mathf.Sign(delta.x), 0f), solids, castHits, dist + Skin) > 0) return false;
            var over = up + new Vector2(Mathf.Sign(delta.x) * dist, 0f);
            int n = Physics2D.BoxCast(Centre(over), size, 0f, Vector2.down, solids, castHits, lift + Skin);
            if (n == 0) return false;                                                                                // nothing to stand on
            float d = castHits[0].distance; for (int i = 1; i < n; i++) d = Mathf.Min(d, castHits[i].distance);
            var top = over + new Vector2(0f, -Mathf.Max(0f, d - Skin));
            if (top.y - feet.y < 0.05f) return false;                                                                // not a step
            result = top;
            // the probe above looks 6 cm over the lip so a rounded arris still reads as a step; the body itself goes on
            // only as far as this step's walk had left (delta: what the sweep did not take), at least far enough to
            // stand on the tread. Placed at the probe it lurched up every riser: 2 Dec 2026, motion capture down the
            // Door steps, 0.10 m on the riser's frame against 0.05 m on every other (0.075 against 0.013 walking slowly)
            float go = Mathf.Max(delta.magnitude, OnTread);
            if (go < dist)
            {
                var near = up + new Vector2(Mathf.Sign(delta.x) * go, 0f);
                n = Physics2D.BoxCast(Centre(near), size, 0f, Vector2.down, solids, castHits, lift + Skin);
                if (n > 0)
                {
                    float dn = castHits[0].distance; for (int i = 1; i < n; i++) dn = Mathf.Min(dn, castHits[i].distance);
                    var stand = near + new Vector2(0f, -Mathf.Max(0f, dn - Skin));
                    if (Mathf.Abs(stand.y - top.y) < 0.01f) result = stand;                                          // the same tread
                }
            }
            return true;
        }

        /// <summary>How far past the riser a step-up must carry the body for its box to stand on the tread: the sweep
        /// stops a skin short of the riser, so one more skin puts a centimetre of the box over the stone.</summary>
        const float OnTread = Skin * 2f;

        /// <summary>The body's box overlaps solid stone by more than a skin (a body only touching stone is not inside it).</summary>
        public bool Embedded(Vector2 feet)
        {
            var size = CurrentBox - new Vector2(Skin * 6f, Skin * 6f);
            return Physics2D.OverlapBox(Centre(feet), size, 0f, solids, overlap) > 0;
        }

        /// <summary>The box at feet keeps clear of stone by the physics' contact margin. Strict: Physics2D's overlap test
        /// inflates both shapes by defaultContactOffset (0.01 each), and a body resting on stone holds its skin-shrunk box
        /// only ~1.5 cm above it (a cast stops 0.005 short, the sweep keeps a skin), so a box level with a resting body on
        /// the same stone reads as NOT clear. FindFreeFooting searches upward from there and then settles down onto the
        /// stone; a move along the stone a body stands on is asked with WayAlong, the way the walk asks it.</summary>
        bool Clear(Vector2 feet) => Physics2D.OverlapBox(Centre(feet), CurrentBox - new Vector2(Skin * 2f, Skin * 2f), 0f, solids, overlap) == 0;

        /// <summary>Can the body slide dx along the stone it stands on, nothing in the way? The walk's own query (Sweep's
        /// box cast), so a step back onto a lip is free exactly when walking there would be.</summary>
        bool WayAlong(Vector2 feet, float dx)
        {
            var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
            return Physics2D.BoxCast(Centre(feet), size, 0f, new Vector2(Mathf.Sign(dx), 0f), solids, castHits, Mathf.Abs(dx) + Skin) == 0;
        }

        /// <summary>The ground's distance below the feet at x offset dx (a thin ray, up to max): where a box only half
        /// rests on a lip, its middle has nothing under it.</summary>
        float GroundBelow(Vector2 feet, float dx, float max)
        {
            int n = Physics2D.Raycast(feet + new Vector2(dx, Skin * 4f), Vector2.down, solids, castHits, max + Skin * 4f);
            float d = float.PositiveInfinity; for (int i = 0; i < n; i++) d = Mathf.Min(d, castHits[i].distance);
            return n > 0 ? Mathf.Max(0f, d - Skin * 4f) : float.PositiveInfinity;
        }

        /// <summary>Would a body standing with its feet at x rest with the middle of its box on stone, not perched half off a
        /// stair's or a ledge's lip (where Footing's rule 3 has to move it back onto the tread)? Measured from above, so a
        /// stop that ends a few treads up or down the stairs is judged on the tread it will stand on. No stone found: true.</summary>
        public bool StandsWhole(float x)
        {
            float top = Position.y + 1.2f, half = CurrentBox.x * 0.5f + 0.02f;     // the box's corners and a hair beyond (contact)
            float rest = Mathf.Max(SurfaceY(x - half, top), SurfaceY(x + half, top));
            if (float.IsNegativeInfinity(rest)) return true;
            return rest - SurfaceY(x, top) <= 0.08f;
        }

        /// <summary>The first stone surface at x below fromY (within 3 m), or negative infinity.</summary>
        public float SurfaceY(float x, float fromY)
        {
            int n = Physics2D.Raycast(new Vector2(x, fromY), Vector2.down, solids, castHits, 3f);
            float d = float.PositiveInfinity; for (int i = 0; i < n; i++) d = Mathf.Min(d, castHits[i].distance);
            return n > 0 ? fromY - d : float.NegativeInfinity;
        }

        /// <summary>The nearest place, within maxUp above and maxSide either way of feet, where the box is clear of stone,
        /// set down on the stone under it (never lower than it started, so a body is never pushed down through a floor).
        /// prefer: +1/-1 favours that side (the way the stick pushes), 0 neither.</summary>
        public bool FindFreeFooting(Vector2 feet, float maxUp, float maxSide, int prefer, out Vector2 to)
        {
            to = feet; float best = float.PositiveInfinity; bool found = false;
            var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
            for (float dy = 0f; dy <= maxUp + 1e-4f && dy < best; dy += 0.02f)
                for (int i = 0; i * 0.02f <= maxSide + 1e-4f; i++)
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        if (i == 0 && sgn > 0) continue;
                        float dx = sgn * i * 0.02f;
                        float cost = dy + Mathf.Abs(dx) * (prefer != 0 && Mathf.Sign(dx) == prefer ? 0.6f : 1.2f);
                        if (cost >= best) continue;
                        var p = feet + new Vector2(dx, dy);
                        if (!Clear(p)) continue;
                        int n = Physics2D.BoxCast(Centre(p), size, 0f, Vector2.down, solids, castHits, dy + 0.3f);
                        if (n == 0) continue;                                              // nothing to stand on near
                        float d = castHits[0].distance; for (int k = 1; k < n; k++) d = Mathf.Min(d, castHits[k].distance);
                        var down = p + new Vector2(0f, -Mathf.Max(0f, d - Skin));
                        if (down.y < feet.y - 0.3f) continue;
                        best = cost; to = down; found = true;
                    }
            return found;
        }

        /// <summary>Move the body to a freed footing now; its drawing eases there from where it is (ease: seconds, e-folding;
        /// default RecoverEase; a longer way, Kai rejoining his place, eases longer so he is never seen to jump across).</summary>
        public void RecoverTo(Vector2 to, string why, float ease = -1f)
        {
            recoverEaseNow = ease > 0f ? ease : -1f;
            recoverVisual = RenderPosition + recoverVisual - to;                // the drawing stays exactly where it was drawn
            Position = to; prevPos = to; RenderPosition = to; transform.position = to;
            Model.Velocity = new Vec2(0f, Mathf.Min(0f, Model.Velocity.Y));
            wedgedFor = perchedFor = floatingFor = 0f;
            Recoveries++; LastRecovery = why;
            Debug.Log($"[Ochrebound] footing: {name} {why}, freed to ({to.x:0.000}, {to.y:0.000})");
        }

        void Footing(MoveInput input, float dt)
        {
            var c = Probe(Position);
            // 1. inside stone: out at once, to the nearest clear footing (up first: a body sunk into a floor)
            if (Embedded(Position))
            {
                if (FindFreeFooting(Position, 1.6f, 0.9f, 0, out var free)) RecoverTo(free, "embedded in stone");
                else Debug.LogWarning($"[Ochrebound] footing: {name} is inside stone at {Position} and no clear footing lies within 1.6 m up / 0.9 m aside");
                return;
            }
            bool grounded = c.Grounded && Model.Velocity.Y <= 0.01f;
            float push = Mathf.Abs(input.X) > 0.3f ? Mathf.Sign(input.X) : 0f;
            // 2. wedged: the stick pushes, nothing moves, and what stops it is no full wall (lifted a step's height the way
            // ahead is clear) but a lip the step-up could not take: over it to the nearest footing that way
            bool blocked = push != 0f && grounded && ((push > 0f && c.WallRight) || (push < 0f && c.WallLeft));
            bool fullWall = blocked && ClearAhead(push, 0.08f) < 0.02f;
            wedgedFor = blocked && !fullWall ? wedgedFor + dt : 0f;
            if (wedgedFor > WedgeAfter)
            {
                if (FindFreeFooting(Position + new Vector2(push * 0.06f, 0f), StepUp + 0.12f, 0.3f, (int)push, out var over) && (over - Position).x * push > 0f)
                    RecoverTo(over, "wedged on a lip");
                else { Debug.LogWarning($"[Ochrebound] footing: {name} wedged at {Position}, no footing over the lip"); wedgedFor = 0f; }
                return;
            }
            // 3. perched: standing still with the middle of the body over nothing (half off a stair's or a ledge's lip):
            // a small step back onto the stone it stands on. The way back is asked like a walk (WayAlong), never with
            // Clear: level with a resting body, Clear always reads the stone underfoot as in the way (its contact margin),
            // so until 28 Nov 2026 this step never fired (LiveStreetTests.PerchedHalfOffALipStepsBackOn)
            float mid = grounded && push == 0f && Mathf.Abs(Model.Velocity.X) < 0.05f ? GroundBelow(Position, 0f, 0.12f) : 0f;
            perchedFor = mid > 0.08f ? perchedFor + dt : 0f;
            if (perchedFor > 0.25f)
            {
                float half = CurrentBox.x * 0.5f; int side = 0;
                for (int i = 1; i <= 24 && side == 0; i++)
                {
                    float dx = i * 0.02f;
                    if (dx > half) break;
                    if (GroundBelow(Position, dx, 0.06f) < 0.05f && WayAlong(Position, dx + 0.02f)) side = 1;
                    else if (GroundBelow(Position, -dx, 0.06f) < 0.05f && WayAlong(Position, -(dx + 0.02f))) side = -1;
                    if (side != 0) { RecoverTo(Position + new Vector2(side * (dx + 0.02f), 0f), "perched half off a lip"); return; }
                }
                perchedFor = 0f;
            }
            // 4. floating: no ground in reach, no vertical speed, stone close below (a body caught on nothing): down onto it
            float below = !c.Grounded && Mathf.Abs(Model.Velocity.Y) < 0.05f ? GroundBelow(Position, 0f, 1.0f) : 0f;
            floatingFor = below > FloatTolerance && below < 1.0f ? floatingFor + dt : 0f;
            if (floatingFor > 0.12f)
            {
                var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
                int n = Physics2D.BoxCast(Centre(Position), size, 0f, Vector2.down, solids, castHits, 1.0f);
                if (n > 0) { float d = castHits[0].distance; for (int k = 1; k < n; k++) d = Mathf.Min(d, castHits[k].distance); RecoverTo(Position + new Vector2(0f, -Mathf.Max(0f, d - Skin)), "floating above the stone"); }
                else floatingFor = 0f;
            }
        }

        Vector2 Sweep(Vector2 feet, Vector2 delta, out bool hit)
        {
            hit = false;
            float dist = delta.magnitude;
            if (dist < 1e-7f) return feet;
            Vector2 dir = delta / dist;
            var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
            int n = Physics2D.BoxCast(Centre(feet), size, 0f, dir, solids, castHits, dist + Skin);
            if (n > 0)
            {
                float d = castHits[0].distance;
                for (int i = 1; i < n; i++) d = Mathf.Min(d, castHits[i].distance);
                hit = true;
                float move = Mathf.Max(0f, d - Skin);
                return feet + dir * move;
            }
            return feet + delta;
        }
    }
}
