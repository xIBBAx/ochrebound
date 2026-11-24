using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Kai walks the street with Ishia (Hero Frame). He has his own body (PlatformerController: the same steps, stairs
    /// and ground) and his own drawings (CharacterAnimationDriver: foot-locked walk and run cycles, idle, stops,
    /// landings); only his stick is this script instead of a keyboard. He keeps a step behind her on the side she came
    /// from, matches her pace, waits for her to pass when she turns back towards him, follows her jumps a moment later
    /// and tucks down with her when he is close.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class Companion : MonoBehaviour, PlayerInput2D.IScript
    {
        public PlatformerController Leader;
        public PlatformerController Body;
        [Tooltip("How far behind her he walks (m)")] public float Gap = 1.15f;
        [Tooltip("He sets off once he is this far from his place (m)")] public float StartDistance = 0.45f;
        [Tooltip("He stops within this of his place, once she has stopped (m)")] public float StopDistance = 0.1f;
        public float JumpDelay = 0.2f;
        bool moving; int seenJumps = -1; float jumpAt = -1f, holdUntil = -1f; int side = -1;

        void Awake()
        {
            var input = GetComponent<PlayerInput2D>();
            if (input != null) input.Script = this;
            if (Body == null) Body = GetComponent<PlatformerController>();
        }

        public MoveInput Sample(int step)
        {
            if (Leader == null || Body == null || Leader.Model == null || Body.Model == null || PlayerInput2D.Blocked) return default;
            var lm = Leader.Model;
            float now = Time.fixedTime, lvx = lm.Velocity.X;
            if (seenJumps < 0) seenJumps = lm.JumpCount;
            if (Mathf.Abs(lvx) > 0.3f) side = lvx > 0f ? -1 : 1;              // behind her: the side she is leaving
            float rel = Body.Position.x - Leader.Position.x;
            float d = Leader.Position.x + side * Gap - Body.Position.x;
            float x = 0f;
            bool ahead = rel * side < 0f && Mathf.Abs(rel) > 0.3f && Mathf.Abs(lvx) > 0.3f;   // she is coming back his way
            if (!ahead)
            {
                if (!moving && Mathf.Abs(d) > StartDistance) moving = true;
                if (moving && Mathf.Abs(d) < StopDistance && Mathf.Abs(lvx) < 0.3f) moving = false;
                if (moving)
                {
                    float match = lvx / Mathf.Max(0.1f, Body.Model.T.RunSpeed);      // her pace, plus a gentle pull to his place
                    x = Mathf.Clamp(match + d * 0.9f, -1f, 1f);
                    if (Mathf.Sign(x) != Mathf.Sign(d) && Mathf.Abs(lvx) < 0.3f) x = 0f;
                }
            }
            else moving = false;
            if (lm.JumpCount != seenJumps) { seenJumps = lm.JumpCount; jumpAt = now + JumpDelay; }
            bool press = false;
            if (jumpAt > 0f && now >= jumpAt) { press = true; jumpAt = -1f; holdUntil = now + 0.28f; }
            return new MoveInput { X = x, JumpPressed = press, JumpHeld = press || now < holdUntil, Crouch = lm.Crouching && Mathf.Abs(rel) < 2.5f };
        }
    }
}
