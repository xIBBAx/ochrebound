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
        // stranded (owner, 28 Nov 2026: "stranded by companion pathing for > 0.6 s"): his place far off, no headway
        [Tooltip("No headway towards a place this far off for this long: stranded (owner: 0.6 s)")] public float StrandedAfter = 0.6f;
        float strandedFor, strandX; bool hopped;
        /// <summary>Times Kai found himself stranded (a hop, then a rejoin), for tests and the trace.</summary>
        public int Strandings { get; private set; }
        bool moving; int seenJumps = -1; float jumpAt = -1f, holdUntil = -1f; int side = -1, awaySince = -1;
        float steadyWalk;
        CharacterAnimationDriver drawings;

        void Awake()
        {
            var input = GetComponent<PlayerInput2D>();
            if (input != null) input.Script = this;
            if (Body == null) Body = GetComponent<PlatformerController>();
            if (Leader != null) Leader.Filter = KeepApart;
            if (Leader != null && Body != null)
            {   // the bodies' own last word: neither steps nearer the other than Contact
                Body.KeepClearOf = Leader; Leader.KeepClearOf = Body;
                Body.KeepClear = Leader.KeepClear = Contact;
            }
            drawings = GetComponent<CharacterAnimationDriver>();
        }

        void Start()
        {
            // SetTopSpeed copies the tuning and constructs a new model. Both children have
            // finished Awake here, before the web title can yield to the first physics step.
            if (LaunchArgs.Web && Leader != null && Leader.Model != null && Body != null && Body.Model != null)
                PreparePace();
        }

        void PreparePace()
        {
            Body.SetTopSpeed(Mathf.Max(lm0(), CatchUpSpeed));
            paced = true;
        }

        /// <summary>Ishia never walks through Kai (owner, 24 Nov: "Kai must never overlap Ishia"). Walking back his way he
        /// leads at her pace, so this only bites where he cannot lead any further (a street end): she eases to a stop a
        /// child's width from him instead of stepping into his drawing. Off when they are at different heights (a jump
        /// over him, the stairs).</summary>
        MoveInput KeepApart(MoveInput m)
        {
            if (Body == null || Leader == null || Mathf.Abs(m.X) < 0.01f) return m;
            if (Leader.DrawOverride != null || Body.DrawOverride != null) return m;   // scripted path (High Parapet / HomeArch) owns drawing spacing
            float rel = Body.Position.x - Leader.Position.x, dist = Mathf.Abs(rel);
            if (dist > Personal || Mathf.Sign(m.X) != Mathf.Sign(rel) || Mathf.Abs(Body.Position.y - Leader.Position.y) > 1.3f) return m;
            // her own braking distance at the speed she has now (v^2 / 2a) comes off first: at the walk's 1.5 m/s she
            // needs ~0.25 m to stop, so easing off only inside Personal..Contact let her settle 3 cm inside Contact
            var lm = Leader.Model;
            float v = lm != null ? Mathf.Abs(lm.Velocity.X) : 0f;
            float brake = lm != null ? v * v / (2f * Mathf.Max(0.1f, lm.T.GroundDecel)) : 0f;
            // continuous: full stick at Personal, none at Contact + her braking distance (a cut from 0.27 to 1 at
            // Personal, where Kai walks when he leads, left her stuttering there; the browser playtest, 26 Nov)
            float lo = Mathf.Min(Contact + brake, Personal - 0.05f);
            m.X *= Mathf.Clamp01((dist - lo) / Mathf.Max(0.01f, Personal - lo));
            return m;
        }

        float lm0() => Leader != null && Leader.Model != null ? Leader.Model.T.RunSpeed : 0f;

        /// <summary>How far his body goes from here if his stick is let go now: the stop already under way, else the
        /// drawings' stopping step (to the next footfall, then the step itself: up to ~1.1 m at the walk), else (the
        /// edit-mode walk test, no live drawings) his plain deceleration.</summary>
        float StopNow(float v)
        {
            if (v < 0.05f) return 0f;
            if (Body.BrakeTo > 0f) return Body.BrakeTo;
            if (Application.isPlaying && drawings != null && drawings.isActiveAndEnabled)
            {
                try { return drawings.PredictStopDistance(); } catch (System.Exception e) { Ochrebound.Core.Diag.Fallback("Kai's stop prediction", e); }
            }
            return v * v / (2f * Mathf.Max(0.1f, Body.Model.T.GroundDecel));
        }

        /// <summary>He never closes in on her past his own stop (owner, 24 Nov: "Kai must never overlap Ishia"). KeepApart
        /// stops HER short of him; this stops HIM short of her: walking at her, his stick goes while his stop would still
        /// end no nearer her than Personal, counting how far she goes meanwhile (on and away from him, her own stop when she
        /// has let go, or towards him until KeepApart halts her at Contact). Without it a catch-up at 1.75 m/s, or her
        /// turning back into him, ended with his stopping step inside her drawing (Play mode, 27 Nov).</summary>
        float Closing(float x, float rel, float lvx, bool herStick)
        {
            if (Mathf.Abs(Body.Position.y - Leader.Position.y) > 1.3f) return x;     // a jump over him, the stairs
            float toHer = rel > 0f ? -1f : 1f;
            float vk = Body.Model.Velocity.X;
            if (vk * toHer < 0.05f || x * toHer <= 0f) return x;                     // not walking at her
            float v = Mathf.Abs(vk), stop = StopNow(v);
            float tStop = 2f * stop / Mathf.Max(0.3f, v);
            float dist = Mathf.Abs(rel), vh = lvx * toHer;                          // her pace away from him (+)
            float hers;
            if (vh >= 0f)
            {
                float herStop = Leader.BrakeTo > 0f ? Leader.BrakeTo : vh * vh / (2f * Mathf.Max(0.1f, Leader.Model.T.GroundDecel));
                hers = herStick ? vh * tStop : Mathf.Min(vh * tStop, herStop);
            }
            else hers = -Mathf.Min(-vh * tStop, Mathf.Max(0f, dist - Contact));
            return dist - stop + hers < Personal ? 0f : x;
        }

        /// <summary>Both children were just carried somewhere else at once (a stitch, StitchStep): what he remembered about
        /// where he had been stuck, hopping or holding is of the street they left, so it starts clean where they are.</summary>
        public void AfterWarp()
        {
            jumpAt = -1f; holdUntil = -1f; strandedFor = 0f; hopped = false; awaySince = -1;
            if (Body != null) strandX = Body.Position.x;
            if (Leader != null && Leader.Model != null) seenJumps = Leader.Model.JumpCount;
        }

        public MoveInput Sample(int step)
        {
            if (Leader == null || Body == null || Leader.Model == null || Body.Model == null) return default;
            if (PlayerInput2D.Blocked)
            {
                jumpAt = -1f; holdUntil = -1f; strandedFor = 0f; moving = false; awaySince = -1;
                seenJumps = Leader.Model.JumpCount;
                return default;
            }
            if (!paced) PreparePace();
            var lm = Leader.Model;
            float now = Time.fixedTime, lvx = lm.Velocity.X;
            float hisTop = Mathf.Max(0.1f, Body.Model.T.RunSpeed), herTop = lm.T.RunSpeed;
            if (seenJumps < 0) seenJumps = lm.JumpCount;
            float rel = Body.Position.x - Leader.Position.x;
            // he keeps to the side of her he is already on (owner, 24 Nov: "Kai must never overlap Ishia"): a step behind
            // her while she walks away from him, a step ahead of her, leading at her pace, while she walks back his way,
            // so he never has to pass through her to get to his place
            if (Mathf.Abs(rel) > 0.05f) side = rel > 0f ? 1 : -1;
            // Smooth natural side-by-side pacing during calm level strolls (always strictly >= Contact + 0.12 m so zero overlap ever)
            bool calmStroll = Mathf.Abs(lvx) > 0.45f && Leader.Contacts.Grounded && Body.Contacts.Grounded
                              && Mathf.Abs(Body.Position.y - Leader.Position.y) < 0.12f;
            steadyWalk = Mathf.MoveTowards(steadyWalk, calmStroll ? 1f : 0f, Time.fixedDeltaTime / (calmStroll ? 1.6f : 0.75f));
            float liveGap = Mathf.Lerp(Gap, Mathf.Max(Contact + 0.12f, 0.97f), steadyWalk * 0.85f);
            // where she will stand: with her stick let go she is arriving at a stand BrakeTo metres on (her stopping step)
            float leaderX = Leader.Position.x;
            if (Mathf.Abs(Leader.LastInput.X) < 0.1f && Leader.BrakeTo > 0f && Mathf.Abs(lvx) > 0.01f) leaderX += Mathf.Sign(lvx) * Leader.BrakeTo;
            float d = leaderX + side * liveGap - Body.Position.x;
            // a street end ahead of her walk away from him: she will stop dead against it, so once his place behind where
            // she will stand is within his own stop he lets go, as if she stood there already (from his walking place a
            // step behind her, his stopping step, up to ~1.1 m, ended 0.48 m from her at the east end: Play mode, 27 Nov)
            bool walled = false;
            float stopK = Mathf.Max(StopDistance, StopNow(Mathf.Abs(Body.Model.Velocity.X)));
            float hw = Leader.LastInput.X;
            if (Mathf.Abs(hw) > 0.1f && Mathf.Sign(hw) == -side && Leader.Contacts.Grounded
                && Mathf.Abs(Body.Position.y - Leader.Position.y) < 1.3f)
            {
                float look = Gap + stopK + 0.5f, clear = Leader.ClearAhead(hw, look);
                if (clear < look)
                {
                    float dw = Leader.Position.x + Mathf.Sign(hw) * clear + side * Gap - Body.Position.x;
                    if (dw * -side <= stopK) { walled = true; d = dw; }
                }
            }
            float x = 0f;
            bool ahead = false;
            // she is walking his way: he sets off with her at once and leads at her pace. Waiting for the usual start
            // distance let her close to ~0.7 m before he moved, and at her own top speed he could never win it back:
            // she stayed pinned at his shoulder, their drawings overlapping (native playtest, 24 Nov)
            // her stick, not only her speed: he sets off on the same step she does (the stick is read before her body moves)
            // her stick as the player holds it (RawInput, before KeepApart eases it): leading her at her FILTERED pace
            // fed back on itself (she eased off near him, he slowed to her eased pace, the gap never opened) and the two
            // crawled at ~0.25 m/s back from the street's end (browser playtest, 26 Nov)
            // (scripted drivers that steer her through her Filter leave RawInput empty: then her filtered stick)
            float lix = Mathf.Abs(Leader.RawInput.X) > 0.1f ? Leader.RawInput.X : Leader.LastInput.X;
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
                if (!moving && (Mathf.Abs(d) > StartDistance || towardHim || (follow && !walled && d * side < 0f))) moving = true;
                // he lets go early enough that his own stopping step (to his next footfall, then the step) ends at his
                // place: a stroll does not stop on a sixpence
                // (the drawings' prediction only when the driver is live: in the edit-mode walk test, kai_test, it is not, and
                // its art lookups threw, which froze him after two physics steps)
                float settleIn = StopDistance;
                if (Application.isPlaying && drawings != null && drawings.isActiveAndEnabled && Mathf.Abs(Body.Model.Velocity.X) > 0.05f)
                {
                    try { settleIn = drawings.PredictStopDistance(); } catch (System.Exception e) { Ochrebound.Core.Diag.Fallback("Kai's settle prediction", e); settleIn = StopDistance; }
                }
                // her stick held AND her body free to go: pushed against a street end (a wall she cannot step up) she is
                // standing as far as his place goes. With her stick held there he crept on to his place until his own stick
                // fell under the drawings' 0.1, and then their stopping step carried him up to ~1.1 m on, into her (Play
                // mode, the street's east end, 27 Nov)
                float hs = Leader.LastInput.X;
                bool herPinned = Mathf.Abs(hs) > 0.1f && ((hs > 0f && Leader.Contacts.WallRight) || (hs < 0f && Leader.Contacts.WallLeft))
                                 && !Leader.CanStepUp(hs);
                bool herStick = Mathf.Abs(hs) > 0.1f && !herPinned && !walled;
                if (walled) settleIn = Mathf.Max(settleIn, stopK);
                // she has let go: if his own stopping step from here ends a comfortable distance from where she will stand,
                // that is his place, as a person stops beside someone (2 Dec 2026, Play mode: her stop drew his stroll gap out
                // to the standing one, so he walked on away from her, overshot by 0.6 m, turned and walked back 0.25 m)
                if (!walled && Mathf.Abs(Leader.LastInput.X) < 0.1f && Mathf.Abs(Leader.RawInput.X) < 0.1f && Leader.Contacts.Grounded)
                {
                    float vk = Body.Model.Velocity.X;
                    float standX = Body.Position.x + (Mathf.Abs(vk) > 0.05f ? Mathf.Sign(vk) * settleIn : 0f);
                    float gapThen = (standX - leaderX) * side;
                    if (gapThen >= Contact + 0.1f && gapThen <= Gap + 0.6f) d = standX - Body.Position.x;
                }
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
                    x = Closing(x, rel, lvx, herStick);
                }
            }
            else moving = false;
            if (lm.JumpCount != seenJumps) { seenJumps = lm.JumpCount; jumpAt = now + JumpDelay; }
            bool press = false;
            // stranded: she stands somewhere, his place is over a metre off, and he has made no headway for StrandedAfter
            // (a lip he could not step, a wall his stick gave up on). First a hop, as a person would; if that does not free
            // him, he is set down at his place beside her, his drawing easing there (never a visible jump across)
            // (d: the way to his place, already brought short of a street end she is walking into)
            // the height that counts is between his feet and the ground at his place, not her height: on the stairs he stands
            // at his place 1.3 m behind her and 0.8 m below her, where he should be (2 Dec 2026: Play mode, he hopped
            // straight up there, "stranded"); a ledge she stands on that runs to his place still reads as out of reach
            float placeY = Body.SurfaceY(Body.Position.x + d, Leader.Position.y + 0.6f);
            float far = Mathf.Abs(d) + (float.IsNegativeInfinity(placeY) ? Mathf.Abs(Leader.Position.y - Body.Position.y) : Mathf.Abs(placeY - Body.Position.y));
            bool stuckHere = far > 1.0f && Leader.Contacts.Grounded && Body.Contacts.Grounded && Body.DrawOverride == null
                             && Mathf.Abs(Body.Position.x - strandX) < 0.02f;
            if (!stuckHere) { strandX = Body.Position.x; strandedFor = 0f; if (far < 0.6f) hopped = false; }
            else strandedFor += Time.fixedDeltaTime;
            if (strandedFor > StrandedAfter) RecoverStranding(now, ref press);
            if (jumpAt > 0f && now >= jumpAt) { press = true; jumpAt = -1f; holdUntil = now + 0.28f; }
            return new MoveInput { X = x, JumpPressed = press, JumpHeld = press || now < holdUntil };
        }

        // Keep the recovery path and its diagnostic strings out of Kai's first ordinary
        // physics step. IL2CPP initializes a method's string metadata on first entry.
        void RecoverStranding(float now, ref bool press)
        {
            strandedFor = 0f; Strandings++;
            if (!hopped) { hopped = true; press = true; holdUntil = now + 0.28f; Debug.Log($"[Ochrebound] footing: Kai stranded at {Body.Position}, a hop"); }
            else
            {
                hopped = false;
                var place = new Vector2(Leader.Position.x + side * Gap, Leader.Position.y);
                // Prefer searching away from Ishia (+side) and guarantee the freed spot keeps >= Contact clearance.
                if (Body.FindFreeFooting(place, 0.6f, 0.8f, side, out var to) && Mathf.Abs(to.x - Leader.Position.x) >= Contact - 0.02f)
                    Body.RecoverTo(to, "stranded, rejoins his place", Mathf.Clamp(0.08f + 0.06f * Vector2.Distance(Body.Position, to), 0.08f, 0.3f));
                else if (Body.FindFreeFooting(new Vector2(Leader.Position.x - side * Gap, Leader.Position.y), 0.6f, 0.8f, -side, out var alt) && Mathf.Abs(alt.x - Leader.Position.x) >= Contact - 0.02f)
                    Body.RecoverTo(alt, "stranded, rejoins opposite side", Mathf.Clamp(0.08f + 0.06f * Vector2.Distance(Body.Position, alt), 0.08f, 0.3f));
                else Debug.LogWarning($"[Ochrebound] footing: Kai stranded at {Body.Position} and no clear footing beside Ishia");
            }
        }
    }
}
