using Ochrebound.Core;
using Ochrebound.Core.Cloth;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A painted thing hanging on a cord or chain (a workshop lantern, the well's bucket): a real Verlet pendulum (the
    /// Core <see cref="VerletRope"/>: fixed 120 Hz steps, distance and bend constraints, quadratic air drag) whose root is
    /// the hook (this sprite's pivot) and whose last link sets the sprite's angle. The air is the street's one
    /// WindField, wakes included, so a gust swings it as the gust passes and a child walking by sets it rocking; it
    /// settles on its own damping. Simulated in the parent's space, so a parallax plane sliding never fakes a swing.
    /// </summary>
    [ExecuteAlways]
    public sealed class VerletChain2D : MonoBehaviour, ILiveStep
    {
        public float Length = 0.5f;            // m from the hook to the weight
        public int Segments = 3;
        public float Mass = 0.3f, Drag = 0.02f, Damping = 0.988f;
        public float WindGain = 1f, MaxAngle = 22f;

        VerletRope rope;
        Quaternion rest;
        Vector3 restLocal;
        bool haveRest;
        float acc;
        const float Step = 1f / 120f;
        System.Func<Vec2, Vec2> airAt; Transform airSpace;    // made once: a lambda per step allocated a closure + delegate (GC)

        void OnEnable() { if (!haveRest) { rest = transform.localRotation; restLocal = transform.localPosition; haveRest = true; } rope = null; }

        void Build()
        {
            var m = new ClothMaterial
            {
                Name = "chain", Segments = Mathf.Max(1, Segments), Length = Length, MassPerPoint = Mass, DragCoefficient = Drag,
                Damping = Damping, BendStiffness = 0.95f, Iterations = 6, Flutter = 0f
            };
            rope = new VerletRope(m, Root(), new Vec2(0f, -1f));
        }

        Vec2 Root() => new Vec2(restLocal.x, restLocal.y);

        /// <summary>The street's air at a rope point (the parent's space), at this chain's gain; lifted air is damped.</summary>
        Vec2 AirAt(Vec2 p)
        {
            Vector3 w = airSpace != null ? airSpace.TransformPoint(new Vector3(p.X, p.Y, 0f)) : new Vector3(p.X, p.Y, 0f);
            var air = GlobalWindField.AirAt(w) * WindGain;
            return new Vec2(air.x, air.y * 0.3f);
        }

        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }

        public void LiveReset()
        {
            if (haveRest) { transform.localRotation = rest; transform.localPosition = restLocal; }
            rope = null; acc = 0f;
        }

        public void LiveStep(float t, float dt)
        {
            if (!haveRest) OnEnable();
            if (rope == null) Build();
            acc += Mathf.Clamp(dt, 0f, 0.25f);
            airSpace = transform.parent;
            if (airAt == null) airAt = AirAt;
            while (acc >= Step)
            {
                acc -= Step;
                rope.Step(Root(), Step, airAt, null, 0);
            }
            var d = rope.P[rope.P.Length - 1] - rope.P[0];
            float ang = Mathf.Clamp(Mathf.Atan2(d.X, -d.Y) * Mathf.Rad2Deg, -MaxAngle, MaxAngle);
            transform.localRotation = rest * Quaternion.Euler(0f, 0f, ang);
        }
    }
}
