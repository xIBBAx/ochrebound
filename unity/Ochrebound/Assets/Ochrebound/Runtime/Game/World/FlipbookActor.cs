using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A background actor played as a painted flipbook (owner, 23 Nov: the stiff rigs only; the frames come from Omni 1.2
    /// Flash loops made from the actor's own crop, stabilised, colour-locked and matted by tools/art/flipbook.py). The
    /// frame follows the world clock at its own rate (12 fps), so stills and play agree. In place (the smith at his
    /// anvil) it simply loops, throwing the anvil's sparks and the forge's flash on the frames where the hammer lands;
    /// walking (the porter) it carries the in-place stride along the street between two points, turning at each end.
    /// With flows (tools/art/flowbook.py) the frames are drawn through GiantLit: each frame is pushed forward along its
    /// optical flow and the next one pulled back, mixed by how far the clock is into the frame, so a 24 fps book moves
    /// continuously at 60 Hz instead of holding each drawing for two or three refreshes.
    /// </summary>
    [ExecuteAlways]
    public sealed class FlipbookActor : MonoBehaviour, ILiveStep
    {
        public Sprite[] Frames;
        public float Fps = 12f, Offset;
        public bool Walk;
        public float XA, XB, Speed = 1f, Pause = 1.6f;
        public int[] BurstFrames;
        public ParticleSystem Burst;
        public Light2D Flash;
        public int BurstCount = 12;
        /// <summary>Night of the Basin: how far this worker has gone home (set by NightOfTheBasin); past half, no sparks and no flash.</summary>
        [System.NonSerialized] public float NightHide;
        [Header("Several loops (v2 books): Frames holds them one after another; all share their first drawing")]
        public int[] LoopStarts, LoopLengths;
        [Tooltip("Seed of the loop order and of each pass's pace, so no two actors (and no two passes) repeat in step")]
        public int Seed = 1;
        [Range(0f, 0.2f)] public float PaceVariation = 0.07f;
        [Header("Optical flow to the next frame (one per frame; the loop's last flows to its first)")]
        public Texture2D[] Flows;
        public Vector2[] LoopFlowScale;     // uv per unit of encoded flow, per loop (its canvas differs)
        MaterialPropertyBlock mpb;
        static readonly int NextId = Shader.PropertyToID("_NextTex"), FlowId = Shader.PropertyToID("_FlowTex"),
            BlendId = Shader.PropertyToID("_Blend"), FlowScaleId = Shader.PropertyToID("_FlowScale");
        SpriteRenderer sr; Vector3 p0, s0; bool have; int lastFrame = -1; float flash, glow, flashBase;
        [Header("Pacing (play only): the passes wait their turn from the AmbientDirector and rest in between")]
        // 25 Nov 2026 (the live audit, D-12): rests of 12-40 s in one drawing read as a frozen worker; the books play their
        // loops back to back (never the same loop three times running, each pass at its own pace)
        [Tooltip("In play, rest in the painting's pose between passes and start one only when the street's director says")]
        public bool Directed = false;
        [Tooltip("Draw optical-flow in-betweens (off: every drawing exactly as the clip made it, at its own 24 fps; owner, 24 Nov 2026: the original video's quality and motion as it is, nothing manipulated)")]
        public bool Interpolate = false;
        int dPass; bool dPlaying; float dStart, dDur, dRestUntil; int dLoop;
        bool DirectedNow => Directed && Application.isPlaying && !Walk && LoopStarts != null && LoopStarts.Length > 0
                            && LoopLengths != null && LoopLengths.Length == LoopStarts.Length;
        /// <summary>Working a pass right now (directed play).</summary>
        public bool Performing => dPlaying;
        /// <summary>When the current rest is over (directed play).</summary>
        public float RestUntil => dRestUntil;
        /// <summary>The director's go: the next pass starts now.</summary>
        public void Perform(float now)
        {
            // the next action: never the one just played (2-3 variants each), at the clip's own pace
            int k = LoopStarts.Length, pick = Mathf.Min(k - 1, Mathf.FloorToInt(Hash01(Seed + 101, dPass) * k));
            if (k > 1 && dPass > 0 && pick == dLoop) pick = (pick + 1 + Mathf.FloorToInt(Hash01(Seed + 7, dPass) * (k - 1))) % k;
            dLoop = pick; dDur = LoopLengths[dLoop] / Mathf.Max(1f, Fps); dPass++;
            dStart = now; dPlaying = true;
        }
        int cSlot; float cStart = -1f;      // the schedule's cache: the pass that starts at cStart is number cSlot

        static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Which loop pass number `slot` plays, and how long it lasts: never the same loop three times running,
        /// the pace of each pass a touch slower or quicker (as a person never repeats a movement exactly).</summary>
        void Pass(int slot, out int loop, out float dur)
        {
            int k = LoopStarts.Length;
            loop = Mathf.Min(k - 1, Mathf.FloorToInt(Hash01(Seed, slot) * k));
            if (slot >= 2 && k > 1)
            {
                Pass2(slot - 1, out int l1); Pass2(slot - 2, out int l2);
                if (l1 == loop && l2 == loop) loop = (loop + 1 + Mathf.FloorToInt(Hash01(Seed + 7, slot) * (k - 1))) % k;
            }
            float rate = 1f + PaceVariation * (2f * Hash01(Seed + 13, slot) - 1f);
            dur = LoopLengths[loop] / (Fps * rate);
        }

        void Pass2(int slot, out int loop)
        {
            int k = LoopStarts.Length;
            loop = Mathf.Min(k - 1, Mathf.FloorToInt(Hash01(Seed, slot) * k));
        }

        int ScheduledFrame(float t, out int next, out float frac, out int loopOut)
        {
            next = 0; frac = 0f; loopOut = 0;
            if (t < 0f) t = 0f;
            if (cStart < 0f || t < cStart) { cSlot = 0; cStart = 0f; }
            for (int guard = 0; guard < 100000; guard++)
            {
                Pass(cSlot, out int loop, out float dur);
                if (t < cStart + dur)
                {
                    float u = (t - cStart) / dur * LoopLengths[loop];
                    int i = Mathf.Min(LoopLengths[loop] - 1, Mathf.FloorToInt(u));
                    frac = Mathf.Clamp01(u - i); loopOut = loop;
                    // the last drawing blends into the loop's first: every loop starts and ends on the same drawing
                    next = LoopStarts[loop] + (i + 1 < LoopLengths[loop] ? i + 1 : 0);
                    return LoopStarts[loop] + i;
                }
                cStart += dur; cSlot++;
            }
            return 0;
        }

        void OnEnable()
        {
            sr = GetComponent<SpriteRenderer>();
            if (!have) { p0 = transform.localPosition; s0 = transform.localScale; have = true; }
            if (Flash != null) flashBase = Flash.intensity;
        }

        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }

        void Start()
        {
            if (!DirectedNow) return;
            AmbientDirector.Register(this);
            dPlaying = false; dRestUntil = LiveClock.Time + (AmbientDirector.Instance != null ? AmbientDirector.Instance.RestFor(this, -1) * 0.5f : 1f);
        }

        void OnDestroy() { AmbientDirector.Unregister(this); }

        public void LiveReset()
        {
            if (!have) return;
            transform.localPosition = p0; transform.localScale = s0; lastFrame = -1; flash = 0f; cStart = -1f;
            if (sr != null && Frames != null && Frames.Length > 0) sr.sprite = Frames[0];
        }

        public void LiveStep(float t, float dt)
        {
            if (!have || sr == null) OnEnable();
            if (Frames == null || Frames.Length == 0) return;
            int n = Frames.Length, next = -1, loop = 0; float frac = 0f;
            float facing = Mathf.Sign(s0.x == 0f ? 1f : s0.x);
            int f;
            if (Walk && Mathf.Abs(XB - XA) > 0.01f)
            {
                float len = Mathf.Abs(XB - XA), leg = len / Mathf.Max(0.05f, Speed), cycle = 2f * (leg + Pause);
                float startU = Mathf.Clamp01((p0.x - XA) / (XB - XA)) * leg;
                float u = Mathf.Repeat(t + startU + Offset, cycle);
                float x; bool moving = true; float dir;
                if (u < leg) { x = Mathf.Lerp(XA, XB, u / leg); dir = 1f; }
                else if (u < leg + Pause) { x = XB; moving = false; dir = 1f; }
                else if (u < 2f * leg + Pause) { x = Mathf.Lerp(XB, XA, (u - leg - Pause) / leg); dir = -1f; }
                else { x = XA; moving = false; dir = -1f; }
                transform.localPosition = new Vector3(x, p0.y, p0.z);
                transform.localScale = new Vector3(Mathf.Abs(s0.x) * dir * facing, s0.y, s0.z);
                f = moving ? Mathf.FloorToInt((t + Offset) * Fps) % n : 0;
            }
            else if (DirectedNow && AmbientDirector.Instance != null)
            {
                if (dPlaying && t >= dStart + dDur)
                {   // the pass is done: back to the painting's own pose, resting until the director calls again
                    dPlaying = false; dRestUntil = t + AmbientDirector.Instance.RestFor(this, dPass);
                }
                if (dPlaying)
                {
                    float u = (t - dStart) / dDur * LoopLengths[dLoop];
                    int i = Mathf.Min(LoopLengths[dLoop] - 1, Mathf.FloorToInt(u));
                    frac = Mathf.Clamp01(u - i); loop = dLoop;
                    next = LoopStarts[dLoop] + (i + 1 < LoopLengths[dLoop] ? i + 1 : 0);
                    f = LoopStarts[dLoop] + i;
                }
                else { f = LoopStarts[dLoop]; next = f; frac = 0f; loop = dLoop; }   // every loop opens on the same drawing
            }
            else if (LoopStarts != null && LoopStarts.Length > 0 && LoopLengths != null && LoopLengths.Length == LoopStarts.Length)
                f = ScheduledFrame(t + Offset, out next, out frac, out loop);
            else
            {
                float u = Mathf.Max(0f, (t + Offset) * Fps);
                f = Mathf.FloorToInt(u) % n; frac = u - Mathf.Floor(u); next = (f + 1) % n;
            }
            if (f < 0) f += n;
            sr.sprite = Frames[f];
            if (Flows != null && Flows.Length == n && next >= 0 && Flows[f] != null)
            {   // the in-between drawing: this frame and the next met halfway along the optical flow
                mpb ??= new MaterialPropertyBlock();
                sr.GetPropertyBlock(mpb);
                mpb.SetTexture(NextId, Frames[next].texture);
                mpb.SetTexture(FlowId, Flows[f]);
                mpb.SetFloat(BlendId, Interpolate ? frac : 0f);
                var fs = LoopFlowScale != null && loop < LoopFlowScale.Length ? LoopFlowScale[loop] : Vector2.zero;
                mpb.SetVector(FlowScaleId, new Vector4(fs.x, fs.y, 0f, 0f));
                sr.SetPropertyBlock(mpb);
            }
            // the blow: sparks off the iron and the forge's flash on the frames the hammer lands
            if (f != lastFrame && NightHide < .5f)
            {
                if (BurstFrames != null)
                    foreach (var b in BurstFrames)
                        if (b == f) { if (Burst != null) Burst.Emit(BurstCount); flash = 1f; }
                if (Application.isPlaying)
                {
                    bool impact = BurstFrames != null && System.Array.IndexOf(BurstFrames, f) >= 0;
                    int first = LoopStarts != null && loop < LoopStarts.Length ? LoopStarts[loop] : 0;
                    if (impact || (f == first && (!DirectedNow || dPlaying)))
                        Audio.WorldSoundscape.Work(this, impact);
                }
            }
            lastFrame = f;
            if (Flash != null)
            {   // the forge answers a blow with a little more glow, swelling and settling (25 Nov 2026, the live audit D-12:
                // a jump to 1.9x in one frame read as a +5 luma flash over the whole shop); the sparks are in the drawing
                flash = Mathf.MoveTowards(flash, 0f, Mathf.Max(dt, 0.016f) / 0.6f);
                glow = Mathf.Lerp(glow, flash, 1f - Mathf.Exp(-Mathf.Max(dt, 0.016f) / 0.08f));
                Flash.intensity = Mathf.Max(Flash.intensity, flashBase * (1f + 0.12f * glow));
            }
        }
    }
}
