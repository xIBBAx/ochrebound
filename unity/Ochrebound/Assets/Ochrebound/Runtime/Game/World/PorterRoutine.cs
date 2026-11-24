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
        public Sprite[] Walk, Drop, Empty, Lift;
        public float Fps = 12f, X0, Y, Offset;
        [Header("The plan (tools/art/porter_job.py): positions are metres from X0, where the lift stands")]
        public int WalkIn, WalkFrames, DropIn, DropOut, EmptyIn, EmptyFrames, LiftIn, LiftOut;
        public float WalkFrom, WalkTo, DropAt, EmptyFrom, EmptyTo, LiftAt;
        SpriteRenderer sr; bool have; Vector3 s0;

        void OnEnable() { sr = GetComponent<SpriteRenderer>(); if (!have) { s0 = transform.localScale; have = true; } }
        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }
        public void LiveReset() { if (have) transform.localScale = s0; }

        public void LiveStep(float t, float dt)
        {
            if (!have || sr == null) OnEnable();
            if (Walk == null || Drop == null || Empty == null || Lift == null || Walk.Length == 0 || Empty.Length == 0) return;
            int nA = Mathf.Max(1, WalkFrames), nB = Mathf.Max(1, DropOut - DropIn + 1), nC = Mathf.Max(1, EmptyFrames), nD = Mathf.Max(1, LiftOut - LiftIn + 1);
            int cycle = nA + nB + nC + nD;
            float ft = Mathf.Repeat((t + Offset) * Fps, cycle);     // frames into the cycle
            int f = Mathf.FloorToInt(ft);
            float x; Sprite s; bool mirror = false;
            if (f < nA)
            {   // loaded, to the bakery: the body steps with the drawing (12 fps), so the boot planted in the drawing,
                // which slides back by exactly one step per drawing, stays put on the stones
                x = Mathf.Lerp(WalkFrom, WalkTo, f / (float)nA); s = Walk[(WalkIn + f) % Walk.Length];
            }
            else if ((f -= nA) < nB) { x = DropAt; s = Drop[Mathf.Clamp(DropIn + f, 0, Drop.Length - 1)]; }
            else if ((f -= nB) < nC)
            {   // empty-handed, back to the pile (the right-facing loop, mirrored)
                x = Mathf.Lerp(EmptyFrom, EmptyTo, f / (float)nC); mirror = true; s = Empty[(EmptyIn + f) % Empty.Length];
            }
            else { f -= nC; x = LiftAt; s = Lift[Mathf.Clamp(LiftIn + f, 0, Lift.Length - 1)]; }
            transform.localPosition = new Vector3(X0 + x, Y, transform.localPosition.z);
            transform.localScale = new Vector3(Mathf.Abs(s0.x) * (mirror ? -1f : 1f), s0.y, s0.z);
            if (sr.sprite != s) sr.sprite = s;
        }
    }
}
