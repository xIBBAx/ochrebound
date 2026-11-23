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
        SpriteRenderer sr; Vector3 p0, s0; bool have; int lastFrame = -1; float flash, flashBase;

        void OnEnable()
        {
            sr = GetComponent<SpriteRenderer>();
            if (!have) { p0 = transform.localPosition; s0 = transform.localScale; have = true; }
            if (Flash != null) flashBase = Flash.intensity;
        }

        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }

        public void LiveReset()
        {
            if (!have) return;
            transform.localPosition = p0; transform.localScale = s0; lastFrame = -1; flash = 0f;
            if (sr != null && Frames != null && Frames.Length > 0) sr.sprite = Frames[0];
        }

        public void LiveStep(float t, float dt)
        {
            if (!have || sr == null) OnEnable();
            if (Frames == null || Frames.Length == 0) return;
            int n = Frames.Length;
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
            else f = Mathf.FloorToInt((t + Offset) * Fps) % n;
            if (f < 0) f += n;
            sr.sprite = Frames[f];
            // the blow: sparks off the iron and the forge's flash on the frames the hammer lands
            if (f != lastFrame && BurstFrames != null)
                foreach (var b in BurstFrames)
                    if (b == f) { if (Burst != null) Burst.Emit(BurstCount); flash = 1f; }
            lastFrame = f;
            if (Flash != null)
            {
                flash = Mathf.MoveTowards(flash, 0f, Mathf.Max(dt, 0.016f) / 0.18f);
                Flash.intensity = Mathf.Max(Flash.intensity, flashBase * (1f + 0.9f * flash));
            }
        }
    }
}
