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

        public void Teleport(Vector2 p) { Position = p; prevPos = p; RenderPosition = p; transform.position = p; }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            prevPos = Position;
            var input = Input != null ? Input.Consume() : default;
            RawInput = input;
            if (Filter != null) input = Filter(input);
            if (HoldMove) input.X = 0f;
            LastInput = input;
            Contacts = Probe(Position);
            Model.BrakeTo = BrakeTo;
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
                && TryStep(p, new Vector2(push * Mathf.Max(Mathf.Abs(v.x * dt), 0.001f), 0f), out var stepped))
            { stepVisual -= stepped.y - p.y; p = stepped; hitX = false; StepsTaken++; }
            if (KeepClearOf != null && Mathf.Abs(KeepClearOf.Position.y - p.y) < 1.3f)
            {
                float ox = KeepClearOf.Position.x, before = Position.x - ox, after = p.x - ox;
                if (Mathf.Abs(after) < KeepClear && Mathf.Abs(after) < Mathf.Abs(before) - 1e-5f)
                {
                    p.x = ox + (before >= 0f ? 1f : -1f) * Mathf.Min(KeepClear, Mathf.Abs(before));
                    hitX = true; ClearHolds++;
                }
            }
            p = Sweep(p, new Vector2(0f, v.y * dt), out bool hitY);
            // standing: settle onto the floor (a landing that ends inside the ground probe's reach would otherwise hover
            // there, up to 3 cm above the stone, because the model stops a grounded body's fall)
            if (Contacts.Grounded && Model.Velocity.Y <= 0f) p = Sweep(p, new Vector2(0f, -Skin * 3f), out _);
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
            stepVisual = Mathf.MoveTowards(stepVisual, 0f, Time.deltaTime * 3.6f);      // ~0.12 s for a 0.4 m step
            var lane = World.StreetDepthLane.Instance;
            if (lane != null && KeepClearOf != null)                                     // the street's children only
            { var d = lane.Sample(RenderPosition.x); DepthSlope = d.x; DepthY = d.y; DepthScale = d.z; }
            else { DepthSlope = 0f; DepthY = 0f; DepthScale = 1f; }
            if (Visual == null) return;
            Visual.position = new Vector3(RenderPosition.x, RenderPosition.y + stepVisual + DepthY, Visual.position.z);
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
        public float ClearAhead(float dir, float max)
        {
            var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
            var up = Position + new Vector2(0f, StepUp + Skin);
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
            return true;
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
