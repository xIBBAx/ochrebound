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
        [Tooltip("Walking his way, she eases off inside this distance (centre to centre, m)")] public float Personal = 1.15f;
        [Tooltip("...and stops here: their widest standing drawings (Kai 0.44 m behind his feet, Ishia 0.32 m) never meet")]
        public float Contact = 0.85f;
        bool moving; int seenJumps = -1; float jumpAt = -1f, holdUntil = -1f; int side = -1;

        void Awake()
        {
            var input = GetComponent<PlayerInput2D>();
            if (input != null) input.Script = this;
            if (Body == null) Body = GetComponent<PlatformerController>();
            if (Leader != null) Leader.Filter = KeepApart;
        }

        /// <summary>Ishia never walks through Kai (owner, 24 Nov: "Kai must never overlap Ishia"). Walking back his way he
        /// leads at her pace, so this only bites where he cannot lead any further (a street end): she eases to a stop a
        /// child's width from him instead of stepping into his drawing. Off when they are at different heights (a jump
        /// over him, the stairs).</summary>
        MoveInput KeepApart(MoveInput m)
        {
            if (Body == null || Leader == null || Mathf.Abs(m.X) < 0.01f) return m;
            float rel = Body.Position.x - Leader.Position.x, dist = Mathf.Abs(rel);
            if (dist > Personal || Mathf.Sign(m.X) != Mathf.Sign(rel) || Mathf.Abs(Body.Position.y - Leader.Position.y) > 1.3f) return m;
            m.X *= Mathf.Clamp01((dist - Contact) / Mathf.Max(0.01f, Personal - Contact));
            return m;
        }

        public MoveInput Sample(int step)
        {
            if (Leader == null || Body == null || Leader.Model == null || Body.Model == null || PlayerInput2D.Blocked) return default;
            var lm = Leader.Model;
            float now = Time.fixedTime, lvx = lm.Velocity.X;
            if (seenJumps < 0) seenJumps = lm.JumpCount;
            float rel = Body.Position.x - Leader.Position.x;
            // he keeps to the side of her he is already on (owner, 24 Nov: "Kai must never overlap Ishia"): a step behind
            // her while she walks away from him, a step ahead of her, leading at her pace, while she walks back his way,
            // so he never has to pass through her to get to his place
            if (Mathf.Abs(rel) > 0.05f) side = rel > 0f ? 1 : -1;
            float d = Leader.Position.x + side * Gap - Body.Position.x;
            float x = 0f;
            bool ahead = false;
            // she is walking his way: he sets off with her at once and leads at her pace. Waiting for the usual start
            // distance let her close to ~0.7 m before he moved, and at her own top speed he could never win it back:
            // she stayed pinned at his shoulder, their drawings overlapping (native playtest, 24 Nov)
            // her stick, not only her speed: he sets off on the same step she does (the stick is read before her body moves)
            float lix = Leader.LastInput.X;
            bool stickToward = Mathf.Abs(lix) > 0.1f && Mathf.Sign(lix) == side;
            bool towardHim = stickToward || (Mathf.Abs(lvx) > 0.3f && Mathf.Sign(lvx) == side);
            if (!ahead)
            {
                if (!moving && (Mathf.Abs(d) > StartDistance || towardHim)) moving = true;
                if (moving && Mathf.Abs(d) < StopDistance && Mathf.Abs(lvx) < 0.3f) moving = false;
                if (moving)
                {
                    float match = stickToward ? lix : lvx / Mathf.Max(0.1f, Body.Model.T.RunSpeed);   // her pace, plus a pull to his place
                    x = Mathf.Clamp(match + d * 0.9f, -1f, 1f);
                    if (Mathf.Sign(x) != Mathf.Sign(d) && Mathf.Abs(lvx) < 0.3f) x = 0f;
                    // pinned at a street end: no running on the spot against the wall
                    var bc = Body.Contacts;
                    if ((x < 0f && bc.WallLeft) || (x > 0f && bc.WallRight)) x = 0f;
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
