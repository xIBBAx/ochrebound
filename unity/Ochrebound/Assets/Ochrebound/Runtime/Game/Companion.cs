using Ochrebound.Core.Movement;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Kai walks the street with Ishia (Hero Frame). He has his own body (PlatformerController: the same steps, stairs
    /// and ground) and his own drawings (CharacterAnimationDriver: the foot-locked walk, idle, stops, landings); only
    /// his stick is this script instead of a keyboard. He keeps a step behind her on the side she came from, sets off a
    /// beat after her and matches her pace, leads at her pace when she turns back towards him, and follows her jumps a
    /// moment later.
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
        [Tooltip("She walks off away from him: he sets off this long after her stick (s), a person's beat, not once she is a stride clear")]
        public float FollowDelay = 0.2f;
        [Tooltip("Walking his way, she eases off inside this distance (centre to centre, m)")] public float Personal = 1.15f;
        [Tooltip("...and stops here: their widest standing drawings (Kai 0.44 m behind his feet, Ishia 0.32 m) never meet")]
        public float Contact = 0.85f;
        [Tooltip("His top pace (m/s) when he is behind his place: a little quicker than hers (1.5) so he can win back the step a stair "
               + "or a late start cost him, inside the owner's 1.5-1.85 m/s walk (26 Nov)")]
        public float CatchUpSpeed = 1.75f;
        bool paced;
        bool moving; int seenJumps = -1; float jumpAt = -1f, holdUntil = -1f; int side = -1, awaySince = -1;
        CharacterAnimationDriver drawings;

        void Awake()
        {
            var input = GetComponent<PlayerInput2D>();
            if (input != null) input.Script = this;
            if (Body == null) Body = GetComponent<PlatformerController>();
            if (Leader != null) Leader.Filter = KeepApart;
            drawings = GetComponent<CharacterAnimationDriver>();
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
            // her own braking distance at the speed she has now (v^2 / 2a) comes off first: at the walk's 1.5 m/s she
            // needs ~0.25 m to stop, so easing off only inside Personal..Contact let her settle 3 cm inside Contact
            var lm = Leader.Model;
            float v = lm != null ? Mathf.Abs(lm.Velocity.X) : 0f;
            float brake = lm != null ? v * v / (2f * Mathf.Max(0.1f, lm.T.GroundDecel)) : 0f;
            m.X *= Mathf.Clamp01((dist - Contact - brake) / Mathf.Max(0.01f, Personal - Contact));
            return m;
        }

        float lm0() => Leader != null && Leader.Model != null ? Leader.Model.T.RunSpeed : 0f;

        public MoveInput Sample(int step)
        {
            if (Leader == null || Body == null || Leader.Model == null || Body.Model == null || PlayerInput2D.Blocked) return default;
            if (!paced) { paced = true; Body.SetTopSpeed(Mathf.Max(lm0(), CatchUpSpeed)); }
            var lm = Leader.Model;
            float now = Time.fixedTime, lvx = lm.Velocity.X;
            float hisTop = Mathf.Max(0.1f, Body.Model.T.RunSpeed), herTop = lm.T.RunSpeed;
            if (seenJumps < 0) seenJumps = lm.JumpCount;
            float rel = Body.Position.x - Leader.Position.x;
            // he keeps to the side of her he is already on (owner, 24 Nov: "Kai must never overlap Ishia"): a step behind
            // her while she walks away from him, a step ahead of her, leading at her pace, while she walks back his way,
            // so he never has to pass through her to get to his place
            if (Mathf.Abs(rel) > 0.05f) side = rel > 0f ? 1 : -1;
            // where she will stand: with her stick let go she is arriving at a stand BrakeTo metres on (her stopping step)
            float leaderX = Leader.Position.x;
            if (Mathf.Abs(Leader.LastInput.X) < 0.1f && Leader.BrakeTo > 0f && Mathf.Abs(lvx) > 0.01f) leaderX += Mathf.Sign(lvx) * Leader.BrakeTo;
            float d = leaderX + side * Gap - Body.Position.x;
            float x = 0f;
            bool ahead = false;
            // she is walking his way: he sets off with her at once and leads at her pace. Waiting for the usual start
            // distance let her close to ~0.7 m before he moved, and at her own top speed he could never win it back:
            // she stayed pinned at his shoulder, their drawings overlapping (native playtest, 24 Nov)
            // her stick, not only her speed: he sets off on the same step she does (the stick is read before her body moves)
            float lix = Leader.LastInput.X;
            bool stickToward = Mathf.Abs(lix) > 0.1f && Mathf.Sign(lix) == side;
            bool towardHim = stickToward || (Mathf.Abs(lvx) > 0.3f && Mathf.Sign(lvx) == side);
            // she walks off away from him: he follows a beat after her stick. Waiting until he was StartDistance from his
            // place let her get 1.6 m clear before he moved, and with one walking speed for both (no run since 26 Nov)
            // he could never win it back: he trailed at 2.46 m instead of his 1.15 m (kai_test, 26 Nov)
            bool stickAway = Mathf.Abs(lix) > 0.1f && Mathf.Sign(lix) == -side;
            // (counted in physics steps, not Time.fixedTime, which stands still in the edit-mode walk test)
            if (!stickAway) awaySince = -1; else if (awaySince < 0) awaySince = step;
            bool follow = stickAway && (step - awaySince) * Time.fixedDeltaTime >= FollowDelay;
            if (!ahead)
            {
                if (!moving && (Mathf.Abs(d) > StartDistance || towardHim || (follow && d * side < 0f))) moving = true;
                // he lets go early enough that his own stopping step (to his next footfall, then the step) ends at his
                // place: a stroll does not stop on a sixpence
                // (the drawings' prediction only when the driver is live: in the edit-mode walk test, kai_test, it is not, and
                // its art lookups threw, which froze him after two physics steps)
                float settleIn = StopDistance;
                if (Application.isPlaying && drawings != null && drawings.isActiveAndEnabled && Mathf.Abs(Body.Model.Velocity.X) > 0.05f)
                {
                    try { settleIn = drawings.PredictStopDistance(); } catch (System.Exception) { settleIn = StopDistance; }
                }
                bool herStick = Mathf.Abs(Leader.LastInput.X) > 0.1f;
                if (moving && !towardHim && !herStick && Mathf.Abs(d) <= Mathf.Max(StopDistance, settleIn)) moving = false;
                if (moving && Mathf.Abs(d) < StopDistance && Mathf.Abs(lvx) < 0.3f) moving = false;
                if (moving)
                {
                    float match = stickToward ? lix * herTop / hisTop : lvx / hisTop;   // her pace, plus a pull to his place
                    x = Mathf.Clamp(match + d * 0.9f, -1f, 1f);
                    if (Mathf.Sign(x) != Mathf.Sign(d) && Mathf.Abs(lvx) < 0.3f) x = 0f;
                    // pinned at a street end: no walking on the spot against the wall (a stair riser is a wall too, but
                    // one he steps up: zeroing the stick there left him stalled at the foot of the stair, kai_test 26 Nov)
                    var bc = Body.Contacts;
                    if (((x < 0f && bc.WallLeft) || (x > 0f && bc.WallRight)) && !Body.CanStepUp(x)) x = 0f;
                }
            }
            else moving = false;
            if (lm.JumpCount != seenJumps) { seenJumps = lm.JumpCount; jumpAt = now + JumpDelay; }
            bool press = false;
            if (jumpAt > 0f && now >= jumpAt) { press = true; jumpAt = -1f; holdUntil = now + 0.28f; }
            return new MoveInput { X = x, JumpPressed = press, JumpHeld = press || now < holdUntil };
        }
    }
}
