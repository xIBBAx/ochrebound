using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A big person of the cruel upper city (owner, 24 Nov: "now and then they notice Ishia and Kai, look at them and
    /// laugh"). Two painted loops from Google Flow, both starting and ending on the same drawing (tools/art/giants.py):
    /// an idle (breathing, a slow look over the valley) and a look-and-laugh (turns to the children, leans to look down
    /// at them, laughs with his shoulders heaving, turns away). The idle plays over and over; at the end of an idle, if the
    /// children are in view (the camera within <see cref="NoticeRange"/> of him) and his cooldown has passed, the next
    /// loop is the laugh. Cooldowns are seeded and long (40-80 s), so it reads as a moment, never a loop. Drawn on the
    /// city's plane (the aqueduct is painted in front of his legs), so he never slides against it.
    /// </summary>
    [ExecuteAlways]
    public sealed class GiantActor : MonoBehaviour, ILiveStep
    {
        public Sprite[] Idle, Laugh;
        public float Fps = 24f;
        public float NoticeRange = 14f;
        public float CooldownMin = 40f, CooldownMax = 80f, FirstDelay = 6f;
        public int Seed = 3;
        SpriteRenderer sr;
        bool laughing; int loopIndex; float loopStart, nextLaughAt = -1f; int laughs;

        void OnEnable() { sr = GetComponent<SpriteRenderer>(); }
        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }

        public void LiveReset() { laughing = false; loopIndex = 0; loopStart = 0f; nextLaughAt = -1f; laughs = 0; Show(0f); }

        static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x27d4eb2du;
                h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        bool ChildrenInView()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            return Mathf.Abs(cam.transform.position.x - transform.position.x) < NoticeRange;
        }

        void Show(float local)
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            var set = laughing && Laugh != null && Laugh.Length > 0 ? Laugh : Idle;
            if (set == null || set.Length == 0 || sr == null) return;
            int f = Mathf.Clamp(Mathf.FloorToInt(local * Fps), 0, set.Length - 1);
            if (sr.sprite != set[f]) sr.sprite = set[f];
        }

        public void LiveStep(float t, float dt)
        {
            if (Idle == null || Idle.Length == 0) return;
            if (t < loopStart) LiveReset();
            if (nextLaughAt < 0f) nextLaughAt = FirstDelay + Hash01(Seed, 0) * 10f;
            for (int guard = 0; guard < 1000; guard++)
            {
                var set = laughing && Laugh != null && Laugh.Length > 0 ? Laugh : Idle;
                float dur = set.Length / Fps;
                if (t < loopStart + dur) break;
                loopStart += dur; loopIndex++;
                // the next loop: a laugh when he has had his quiet and the children are there to be laughed at
                if (laughing) { laughing = false; laughs++; nextLaughAt = loopStart + Mathf.Lerp(CooldownMin, CooldownMax, Hash01(Seed, laughs)); }
                else if (Laugh != null && Laugh.Length > 0 && loopStart >= nextLaughAt && ChildrenInView()) laughing = true;
            }
            Show(t - loopStart);
        }
    }
}
