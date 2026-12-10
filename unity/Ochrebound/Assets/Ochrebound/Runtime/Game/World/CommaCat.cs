using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Comma, the cat (docs/STORY.md: "Belongs to nobody. Always sleeps on the most important page in the room. The town
    /// swears she can tell a smooth page from a true one. (She can't. She just likes warm paper.)"), asleep on the press's
    /// stack of fresh sheets beside the woman reading them, in the opening view (1 Dec 2026). Her drawings are a painted
    /// in-place book (tools/art/comma.py + two Google Flow loops + tools/art/flipbook.py v2): loop 0 she sleeps (breath,
    /// the tail slipping off the stack and curling back), loop 1 she opens her eyes, lifts her head toward the street,
    /// yawns and settles. Both start and end on the same drawing, so a loop may follow any other on its boundary.
    /// She sleeps; when a child stops beside her for a moment she finishes the breath she is in, wakes and looks at them,
    /// then settles again and will not wake for that again for a while; now and then she wakes on her own, so nothing on
    /// the street is ever frozen. Never a sound (the street's only sound is its music).
    /// Played on the street's clock (LiveClock): the pause holds her, an editor still shows what play shows.
    /// </summary>
    [ExecuteAlways]
    public sealed class CommaCat : MonoBehaviour, ILiveStep
    {
        public Sprite[] Frames;
        public int[] LoopStarts, LoopLengths;
        public float Fps = 24f;
        [Tooltip("The loop she sleeps in, and the loop she wakes and looks in")]
        public int SleepLoop = 0, WakeLoop = 1;
        [Tooltip("A child this close (m, along the street, from her middle) who has all but stopped is noticed")]
        public float NoticeRadius = 1.4f;
        [Tooltip("Her middle along the street, from this object's origin (the book's frame box starts at its left edge), m")]
        public float CentreOffset;
        [Tooltip("How long a child must linger before she wakes (s)")]
        public float NoticeAfter = 0.9f;
        [Tooltip("After waking for the children she sleeps at least this long before they can wake her again (s)")]
        public float Cooldown = 24f;
        [Tooltip("She wakes on her own once in this many seconds (range), children or not")]
        public Vector2 OwnWake = new Vector2(70f, 120f);
        public int Seed = 5;
        [Tooltip("Drawings of the sleep loop (0-based, within it) that are her resting pose exactly (the book stores no change for "
                 + "them): the wake loop may begin at any of these, not only at the loop's end")]
        public int[] SleepRestFrames;
        [Tooltip("The night's Comma (asleep by the Door of the Kiln, shown by NightOfTheBasin): the street's own lookups of the " +
                 "press's cat never take her")]
        public bool NightCopy;

        /// <summary>The press's Comma (by day she sleeps on its stack); and the one the street shows now (at night the copy
        /// by the Door of the Kiln, round 5).</summary>
        public static CommaCat Day => Find(false);
        public static CommaCat Current => (SceneLighting.Night > 0.5f ? Find(true) : null) ?? Find(false);
        static CommaCat Find(bool night)
        {
            foreach (var c in FindObjectsByType<CommaCat>(FindObjectsSortMode.None)) if (c.NightCopy == night) return c;
            return null;
        }

        SpriteRenderer sr;
        PlatformerController[] kids; float[] kidLast; float linger;
        int loop; float passStart; float passDur; int pass; float calmUntil; float ownWakeAt = -1f; bool wantWake;
        bool wantTremor; float tremorWakeAt = -1f;
        int lastFrame = -1;

        /// <summary>Whether Comma is in the street at all (10 Dec 2026, Chapter 1): 0 while she is down the hatch under the
        /// press, on the Listening Desk's warm roll, from the moment the page in Noor's hand is read until the chapter is done.
        /// The night's lighting scales both of her drawings by it (NightOfTheBasin), and she is never woken while away.</summary>
        public static float Presence = 1f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPresence() { Presence = 1f; }

        /// <summary>Where she lies along the street (world x of her middle).</summary>
        public float CentreX => transform.position.x + CentreOffset;
        /// <summary>QA: the loop she is in (0 asleep, 1 awake and looking), how many times children have woken her, and how many times a Giant's laugh has.</summary>
        public int Loop => loop;
        public int WokenByChildren { get; private set; }
        public int WokenByTremor { get; private set; }

        bool Ready => Frames != null && Frames.Length > 0 && LoopStarts != null && LoopLengths != null
                      && LoopStarts.Length > Mathf.Max(SleepLoop, WakeLoop) && LoopLengths.Length == LoopStarts.Length;

        static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        void OnEnable() { sr = GetComponent<SpriteRenderer>(); }

        /// <summary>A Giant or Titan laughs (SeismicEmpowerment's first beat): cats hear the pressure wave a beat before the
        /// paving shudders, so she lifts her head at her next resting drawing (never a jump in pose, never counted as woken
        /// by the children).</summary>
        public void Startle()
        {
            if (!Application.isPlaying || loop != SleepLoop) return;
            wantTremor = true;
            tremorWakeAt = LiveClock.Time + 0.25f;
        }

        /// <summary>Quiet inspection beside the press's stack (StreetInspections, E): she wakes at her next resting drawing
        /// if she is asleep and rested.</summary>
        public void NudgeFromChild()
        {
            if (Application.isPlaying && loop == SleepLoop) wantWake = true;
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            kids = FindObjectsByType<PlatformerController>(FindObjectsSortMode.None);
            kidLast = new float[kids.Length];
            for (int i = 0; i < kids.Length; i++) kidLast[i] = kids[i].Position.x;
            if (kids.Length == 0) Debug.LogWarning("[Ochrebound] comma: no children found on the street; she will only wake on her own");
        }

        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }

        public void LiveReset()
        {
            loop = SleepLoop; passStart = 0f; pass = 0; passDur = 0f; calmUntil = 0f; ownWakeAt = -1f; wantWake = false; wantTremor = false; tremorWakeAt = -1f; linger = 0f; lastFrame = -1;
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            if (sr != null && Ready) sr.sprite = Frames[LoopStarts[SleepLoop]];
        }

        float Dur(int l, int n)
        {   // a breath is never exactly the last one: each pass a touch slower or quicker
            float rate = 1f + 0.06f * (2f * Hash01(Seed + 13, n) - 1f);
            return LoopLengths[l] / (Mathf.Max(1f, Fps) * rate);
        }

        bool AtRest(float t)
        {
            if (SleepRestFrames == null || SleepRestFrames.Length == 0) return false;
            int i = Mathf.Min(LoopLengths[SleepLoop] - 1, Mathf.FloorToInt(Mathf.Clamp01((t - passStart) / passDur) * LoopLengths[SleepLoop]));
            return System.Array.IndexOf(SleepRestFrames, i) >= 0;
        }

        void Wake(float t, bool onHerOwn, bool fromTremor = false)
        {
            if (fromTremor)
            {
                WokenByTremor++;
                Debug.Log($"[Ochrebound] comma: she hears the mountain laugh and lifts her head (x {CentreX:0.0})");
            }
            else if (!onHerOwn)
            {
                WokenByChildren++;
                Ochrebound.Game.Menu.FieldLedger.Witness("comma");
                Debug.Log($"[Ochrebound] comma: a child stopped beside her; she wakes and looks (x {CentreX:0.0})");
            }
            loop = WakeLoop; wantWake = false; wantTremor = false; tremorWakeAt = -1f; linger = 0f; pass++;
            if (!fromTremor) calmUntil = t + Dur(WakeLoop, pass) + Cooldown;
            ownWakeAt = t + Mathf.Lerp(OwnWake.x, OwnWake.y, Hash01(Seed, pass + 7));
        }

        public void LiveStep(float t, float dt)
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            if (sr == null || !Ready) return;
            if (ownWakeAt < 0f) ownWakeAt = t + Mathf.Lerp(OwnWake.x, OwnWake.y, Hash01(Seed, 1));
            if (passDur <= 0f || t < passStart) { loop = SleepLoop; passStart = t; passDur = Dur(loop, pass); }

            // the children: one who has all but stopped near her, for a moment, is noticed
            if (Application.isPlaying && kids != null && dt > 0f)
            {
                bool near = false;
                for (int i = 0; i < kids.Length; i++)
                {
                    if (kids[i] == null) continue;
                    float x = kids[i].Position.x;
                    float speed = Mathf.Abs(x - kidLast[i]) / dt; kidLast[i] = x;
                    if (Mathf.Abs(x - CentreX) < NoticeRadius && speed < 0.6f) near = true;
                }
                linger = near ? linger + dt : 0f;
                if (linger >= NoticeAfter && t >= calmUntil && loop == SleepLoop && Presence > 0.5f) wantWake = true;
            }

            // she changes what she is doing only on her resting drawing: the end of a loop (every loop starts and ends on
            // it), or, to wake, any drawing of the sleep loop that is that pose exactly (so a child who stops is noticed
            // within a breath or two, not at the end of an eight-second loop)
            bool own = t >= ownWakeAt;
            bool tremor = wantTremor && t >= tremorWakeAt;
            if (loop == SleepLoop && (wantWake || tremor || own) && t < passStart + passDur && AtRest(t))
            {
                Wake(t, own && !wantWake && !tremor, tremor && !wantWake);
                passStart = t; passDur = Dur(loop, pass);
            }
            else if (t >= passStart + passDur)
            {
                passStart += passDur; pass++;
                if (t - passStart > passDur * 2f) passStart = t;          // after a long hold (a hitch, the pause): start afresh
                if (loop == SleepLoop && (wantWake || tremor || own)) Wake(t, own && !wantWake && !tremor, tremor && !wantWake);
                else loop = SleepLoop;
                passDur = Dur(loop, pass);
            }

            float u = Mathf.Clamp01((t - passStart) / passDur) * LoopLengths[loop];
            int f = LoopStarts[loop] + Mathf.Min(LoopLengths[loop] - 1, Mathf.FloorToInt(u));
            if (f != lastFrame) { sr.sprite = Frames[f]; lastFrame = f; }
        }
    }
}
