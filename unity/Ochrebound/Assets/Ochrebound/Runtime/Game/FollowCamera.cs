using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>Look-ahead camera: leads in the direction of travel so the player sees where they are
    /// going, damps vertical motion so jumps do not shake the frame, and only re-centres on the ground
    /// height after a landing.</summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        public PlatformerController Target;
        public float LookAhead = 1.6f;
        public float HorizontalSmooth = 0.32f;
        public float VerticalSmooth = 0.42f;
        public float HeightOffset = 1.25f;
        float lead, leadVel, xVel, yVel, groundY;

        void Start()
        {
            if (Target == null) return;
            groundY = Target.Position.y;
            var p = Target.Position;
            transform.position = new Vector3(p.x, p.y + HeightOffset, transform.position.z);
        }

        void LateUpdate()
        {
            if (Target == null) return;
            var m = Target.Model;
            float speed = m.Velocity.X;
            float targetLead = Mathf.Clamp(speed / m.T.RunSpeed, -1f, 1f) * LookAhead;
            lead = Mathf.SmoothDamp(lead, targetLead, ref leadVel, 0.55f);
            Vector2 p = Target.Visual != null ? (Vector2)Target.Visual.position : Target.Position;
            if (m.Phase == Ochrebound.Core.Movement.MovePhase.Grounded) groundY = p.y;
            else if (p.y < groundY - 1.5f) groundY = p.y + 1.5f; // follow long falls
            float tx = p.x + lead;
            float ty = groundY + HeightOffset;
            var cur = transform.position;
            float x = Mathf.SmoothDamp(cur.x, tx, ref xVel, HorizontalSmooth);
            float y = Mathf.SmoothDamp(cur.y, ty, ref yVel, VerticalSmooth);
            transform.position = new Vector3(x, y, cur.z);
        }
    }
}
