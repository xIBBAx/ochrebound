using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The porter's job (owner, 24 Nov: "he is just walking here and there; some action should be done for him"): he
    /// carries flour sacks from the pile by the carpenter's to the bakery's stack, one at a time, for ever. Four painted
    /// flipbooks from Flow clips (tools/art/porter_job.py), all on one pivot: the loaded walk (looped, facing right),
    /// setting the sack down (he wipes his brow, presses his back and turns), the empty-handed walk back (looped,
    /// mirrored) and heaving the next sack up (he turns and sets off). The tool plans the cycle once: both walks at the
    /// pace his planted boot really moves in the drawings (no skating), each action entered on the frame that best
    /// matches where the walk lands, the road closing on the pile; this component only plays that plan. The sacks
    /// lying at both ends are cut from the clips themselves, so nothing pops. Driven by the world clock (LiveClock),
    /// so a still at t shows exactly what play shows t seconds in.
    /// </summary>
    [ExecuteAlways]
    public sealed class PorterRoutine : MonoBehaviour, ILiveStep
    {
        public Sprite[] Walk, Drop, Empty, Lift, Rest;
        public float Fps = 24f, X0, Y, Offset;
        [Header("The plan (tools/art/porter_job.py): positions are metres from X0, where the lift stands")]
        public int WalkIn, WalkFrames, DropIn, DropOut, EmptyIn, EmptyFrames, LiftIn, LiftOut, RestAt = -1;
        public float WalkFrom, WalkTo, DropAt, EmptyFrom, EmptyTo, LiftAt;
        [Header("The sacks lying on the ground (shown only where no clip draws them)")]
        public SpriteRenderer SackDrop, SackLift;
        [Tooltip("Of every 10 trips, about how many have a break at the bakery")] public int RestPerTen = 4;
        // 25 Nov 2026 (the live audit, D-11): a breather was a held drawing (mid-stride, one heel up) for 8-30 s, read as a
        // frozen man; he now goes straight from the empty walk into the lift, as the plan cut them
        [Tooltip("Between trips he stands at the pile a while (s); 0: none")] public Vector2 Breather = Vector2.zero;
        [Tooltip("His size against the clips' own (the plan's distances scale with him)")] public float Scale = 1f;
        public int Seed = 7;
        [Tooltip("Frames over which the last drawing of one clip dissolves into the first of the next where two Flow clips are cut together (their poses differ by 1.2-1.4 frames of motion: tools/qa/book_seams.py)")]
        public int CutFade = 3;
        SpriteRenderer sr; bool have; Vector3 s0;
        // the cut dissolve: the outgoing drawing, held where it was drawn, fading out over the incoming one
        SpriteRenderer ghost; int prevSeg = -1; float prevFt = -1f, ghostStart = -1f; Sprite prevSprite; Vector3 prevPos, prevScale;
        int cTrip; float cStart = -1f;
        MaterialPropertyBlock mpb;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void OnEnable() { sr = GetComponent<SpriteRenderer>(); if (!have) { s0 = transform.localScale; have = true; } mpb ??= new MaterialPropertyBlock(); }
        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }
        public void LiveReset() { if (have) transform.localScale = s0; cStart = -1f; prevSeg = -1; prevFt = -1f; ghostStart = -1f; if (ghost != null) ghost.enabled = false; }

        void EnsureGhost()
        {
            if (ghost != null || sr == null) return;
            var go = new GameObject("Porter (cut dissolve)") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform.parent, false);
            ghost = go.AddComponent<SpriteRenderer>();
            ghost.sharedMaterial = sr.sharedMaterial; ghost.sortingLayerID = sr.sortingLayerID; ghost.sortingOrder = sr.sortingOrder;
            ghost.enabled = false;
        }

        void OnDestroy() { if (ghost != null) { if (Application.isPlaying) Destroy(ghost.gameObject); else DestroyImmediate(ghost.gameObject); } }

        static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x85EBCA6Bu;
                h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        bool Rests(int trip) => Rest != null && Rest.Length > 0 && RestAt >= DropIn && RestAt <= DropOut && trip > 0
                                && Hash01(Seed, trip) * 10f < RestPerTen;

        int Pause(int trip) => trip <= 0 || Breather.y <= 0f ? 0 : Mathf.RoundToInt(Mathf.Lerp(Breather.x, Breather.y, Hash01(Seed + 53, trip)) * Fps);

        int TripFrames(int trip, out int nA, out int nB, out int nR, out int nC, out int nD)
        {
            nA = Mathf.Max(1, WalkFrames); nB = Mathf.Max(1, DropOut - DropIn + 1); nC = Mathf.Max(1, EmptyFrames);
            nD = Mathf.Max(1, LiftOut - LiftIn + 1); nR = Rests(trip) ? Rest.Length : 0;
            return nA + nB + nR + nC + Pause(trip) + nD;
        }

        void SetAlpha(SpriteRenderer r, float a)
        {
            if (r == null) return;
            r.enabled = a > 0.003f;
            r.GetPropertyBlock(mpb); mpb.SetColor(ColorId, new Color(1f, 1f, 1f, Mathf.Clamp01(a))); r.SetPropertyBlock(mpb);
        }

        public void LiveStep(float t, float dt)
        {
            if (!have || sr == null) OnEnable();
            if (Walk == null || Drop == null || Empty == null || Lift == null || Walk.Length == 0 || Empty.Length == 0) return;
            float ft = Mathf.Max(0f, (t + Offset) * Fps);              // frames since the start
            if (cStart < 0f || ft < cStart) { cTrip = 0; cStart = 0f; }
            int nA, nB, nR, nC, nD, len;
            for (int guard = 0; guard < 100000; guard++)
            {
                len = TripFrames(cTrip, out nA, out nB, out nR, out nC, out nD);
                if (ft < cStart + len) break;
                cStart += len; cTrip++;
            }
            int total = TripFrames(cTrip, out nA, out nB, out nR, out nC, out nD);
            int f = Mathf.FloorToInt(ft - cStart);
            float x; Sprite s; bool mirror = false;
            // the sacks on the ground (25 Nov 2026, the live audit D-05: they faded in and out, at 35-50% alpha for
            // seconds): both are always there, fully opaque. The pile by the carpenter's is a supply (another sack lies
            // where he lifted one: the clip's sack and the pile's are the same drawing in the same place) and the
            // bakery's is a stack he sets each sack onto, exactly where the last one lies
            float aDrop = 1f, aLift = 1f;
            int restInDrop = RestAt - DropIn;
            int seg;
            if (f < nA)
            {   // loaded, to the bakery: the body steps with the drawing, so the planted boot stays put on the stones
                x = Mathf.Lerp(WalkFrom, WalkTo, f / (float)nA); s = Walk[(WalkIn + f) % Walk.Length]; seg = 0;
            }
            else if ((f -= nA) < nB + nR)
            {   // at the bakery: sets the sack down (the clip draws it), on some trips takes a break mid-way
                x = DropAt; seg = 1;
                if (nR > 0 && f >= restInDrop && f < restInDrop + nR) s = Rest[f - restInDrop];
                else s = Drop[Mathf.Clamp(DropIn + (nR > 0 && f >= restInDrop + nR ? f - nR : f), 0, Drop.Length - 1)];
            }
            else if ((f -= nB + nR) < nC)
            {   // empty-handed, back to the pile (the right-facing loop, mirrored)
                x = Mathf.Lerp(EmptyFrom, EmptyTo, f / (float)nC); mirror = true; s = Empty[(EmptyIn + f) % Empty.Length]; seg = 2;
            }
            else if ((f -= nC) < Pause(cTrip))
            {   // a breather at the pile before the next sack: he stands as the lift clip begins (the painting's pose)
                x = LiftAt; s = Lift[Mathf.Clamp(LiftIn, 0, Lift.Length - 1)]; seg = 3;
            }
            else
            {   // heaving the next sack up (the clip draws it); the bakery takes the delivered one in meanwhile
                f -= Pause(cTrip); x = LiftAt; s = Lift[Mathf.Clamp(LiftIn + f, 0, Lift.Length - 1)]; seg = 4;
            }
            var pos = new Vector3(X0 + x * Scale, Y, transform.localPosition.z);
            var scl = new Vector3(Mathf.Abs(s0.x) * (mirror ? -1f : 1f), s0.y, s0.z);
            // a cut between two clips (walk -> drop, drop -> empty, empty -> lift, lift -> walk): the drawing he was in
            // dissolves into the new one over CutFade frames, so the two generations' slightly different poses never pop
            bool step = prevFt >= 0f && ft >= prevFt && ft - prevFt < 3f;            // a live step, not a jump of the clock
            if (step && prevSeg >= 0 && seg != prevSeg && prevSprite != null && prevSprite != s && CutFade > 0)
            {
                EnsureGhost();
                if (ghost != null)
                {
                    ghost.sprite = prevSprite; ghost.transform.localPosition = prevPos + new Vector3(0f, 0f, -0.002f); ghost.transform.localScale = prevScale;
                    ghostStart = ft;
                }
            }
            else if (!step) ghostStart = -1f;
            if (ghost != null)
            {
                float k = ghostStart < 0f ? 1f : (ft - ghostStart) / CutFade;
                SetAlpha(ghost, k >= 1f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, k));
            }
            if (Application.isPlaying && step && prevSeg >= 0 && seg != prevSeg && (seg == 2 || seg == 4))
                Audio.WorldSoundscape.Delivery(transform.parent != null ? transform.parent.TransformPoint(pos) : pos, seg == 2);
            prevSeg = seg; prevFt = ft; prevSprite = s; prevPos = pos; prevScale = scl;
            transform.localPosition = pos;
            transform.localScale = scl;
            if (sr.sprite != s) sr.sprite = s;
            SetAlpha(SackDrop, aDrop); SetAlpha(SackLift, aLift);
        }
    }
}
