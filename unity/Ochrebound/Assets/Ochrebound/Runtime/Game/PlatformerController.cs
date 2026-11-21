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
        public LayerMask WorldMask = ~0;
        public PlayerInput2D Input;
        public MovementModel Model { get; private set; }
        public Contacts Contacts { get; private set; }
        public Vector2 Position { get; private set; }
        /// <summary>The body's position interpolated to this rendered frame (what the camera follows).</summary>
        public Vector2 RenderPosition { get; private set; }
        /// <summary>The collision box in use: shorter while tucked down.</summary>
        public Vector2 CurrentBox => Model != null && Model.Crouching ? new Vector2(BoxSize.x, Model.T.CrouchHeight) : BoxSize;
        public int Steps { get; private set; }
        public MoveInput LastInput { get; private set; }
        Vector2 prevPos;
        const float Skin = 0.01f;

        void Awake()
        {
            Time.fixedDeltaTime = 1f / 120f;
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
            LastInput = input;
            Contacts = Probe(Position);
            Model.Step(input, Contacts, dt);
            Vector2 v = new Vector2(Model.Velocity.X, Model.Velocity.Y);
            Vector2 p = Position;
            p = Sweep(p, new Vector2(v.x * dt, 0f), out bool hitX);
            p = Sweep(p, new Vector2(0f, v.y * dt), out bool hitY);
            if (hitX) Model.Velocity = new Vec2(0f, Model.Velocity.Y);
            if (hitY) Model.Velocity = new Vec2(Model.Velocity.X, 0f);
            Position = p;
            transform.position = p;
            Steps++;
        }

        void LateUpdate()
        {
            float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            RenderPosition = Vector2.Lerp(prevPos, Position, a);
            if (Visual == null) return;
            Visual.position = new Vector3(RenderPosition.x, RenderPosition.y, Visual.position.z);
        }

        Vector2 Centre(Vector2 feet) => feet + new Vector2(0f, CurrentBox.y * 0.5f);

        Contacts Probe(Vector2 feet)
        {
            var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
            var c = Centre(feet);
            var stand = BoxSize - new Vector2(Skin * 2f, Skin * 2f);
            return new Contacts
            {
                Grounded = Model.Velocity.Y <= 0.01f && Physics2D.BoxCast(c, size, 0f, Vector2.down, Skin * 3f, WorldMask),
                Ceiling = Physics2D.BoxCast(c, size, 0f, Vector2.up, Skin * 3f, WorldMask),
                WallLeft = Physics2D.BoxCast(c, size, 0f, Vector2.left, Skin * 3f, WorldMask),
                WallRight = Physics2D.BoxCast(c, size, 0f, Vector2.right, Skin * 3f, WorldMask),
                Headroom = Physics2D.OverlapBox(feet + new Vector2(0f, BoxSize.y * 0.5f + Skin), stand, 0f, WorldMask) == null,
            };
        }

        Vector2 Sweep(Vector2 feet, Vector2 delta, out bool hit)
        {
            hit = false;
            float dist = delta.magnitude;
            if (dist < 1e-7f) return feet;
            Vector2 dir = delta / dist;
            var size = CurrentBox - new Vector2(Skin * 2f, Skin * 2f);
            var h = Physics2D.BoxCast(Centre(feet), size, 0f, dir, dist + Skin, WorldMask);
            if (h.collider != null)
            {
                hit = true;
                float move = Mathf.Max(0f, h.distance - Skin);
                return feet + dir * move;
            }
            return feet + delta;
        }
    }
}
