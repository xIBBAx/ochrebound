using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Paces the King, the Queen and the Titan (owner, 24 Nov 2026). By default each one helps its own city: it plays
    /// its helping loops from a shuffle bag, never the same one twice in a row. Now and then ONE of them (never two at
    /// once, the Titan more rarely) notices someone small: Ishia and Kai wherever they are, or sometimes one of the old
    /// quarter's workers. After a short, uneasy lag (0.4-1 s, "did it just look at me?") its upper body turns toward
    /// that target's live position and keeps tracking it; when its current loop comes round to the shared drawing it
    /// laughs (one of its laughs, never the one it used last), then settles back and goes on helping with a different
    /// action. The Titan sits veiled in the far air until it laughs: then the air clears all at once.
    /// Deterministic for a given seed and the same movements of the targets, so stills can be shot at any time.
    /// Night of the Basin (5 Dec 2026): at Night the curfew holds. Each giant plays only its night loops (the King's
    /// vigil over the roofs, the Queen's cold watch, the Titans breathing under the stars), nobody notices anyone and
    /// nobody laughs; a laugh already under way plays out. A giant with no night loop keeps its day helping. The switch
    /// happens at the shared drawing that ends the current loop, so nothing cuts.
    /// </summary>
    [ExecuteAlways]
    public sealed class GiantDirector : MonoBehaviour, ILiveStep
    {
        public GiantActor[] Giants;
        public Transform[] Kids;
        public Transform[] Workers;
        [Tooltip("The Titan's laugh felt at its size (birds off the ridge, dust): stepped right after the giants")] public TitanEcho[] Echoes;
        public int Seed = 11;
        [Tooltip("Quiet seconds between one giant's laugh and the next notice")] public Vector2 Gap = new Vector2(14f, 30f);
        [Tooltip("Chance the noticed target is a worker rather than the children")] public float WorkerChance = 0.3f;
        [Tooltip("Relative chance the Titan is the one who notices")] public float TitanWeight = 0.35f;
        [Tooltip("For stills: the first notice comes this soon")] public float FirstGap = 6f;
        // 25 Nov 2026 (the live audit, D-10/D-01): a rest in the shared pose was a still drawing on screen for 8-45 s,
        // which reads as a frozen giant; the loops now follow one another at that pose with no hold
        [Tooltip("Play: a rest in the shared pose between two helping actions (s): King and Queen (0: none)")] public Vector2 HelpRest = Vector2.zero;
        [Tooltip("Play: the same for the Titan (0: none)")] public Vector2 TitanRest = Vector2.zero;
        [Tooltip("Play: when each giant first moves (s): all within the first two seconds, never together")] public Vector2 StartStagger = new Vector2(0.2f, 1.6f);

        /// <summary>Play only: a giant's laugh begins (the giant, whom it laughs at). Ishia and Kai react
        /// (SiblingDirector); nothing about the giants depends on who listens.</summary>
        public static event System.Action<GiantActor, Transform> LaughBegan;
        /// <summary>Play only: that laugh is over (the giant settles back to helping).</summary>
        public static event System.Action<GiantActor> LaughEnded;

        System.Random rng;
        float nextNotice, lastT = -1f;
        readonly List<GiantActor> noticeCands = new List<GiantActor>(4);
        readonly List<float> noticeWeights = new List<float>(4);
        readonly Dictionary<GiantActor, List<int>> bags = new Dictionary<GiantActor, List<int>>();
        readonly Dictionary<GiantActor, List<int>> nightBags = new Dictionary<GiantActor, List<int>>();
        // reused, never built per call (13 Dec 2026: at night the bags and these lists were new on every pick, about 55 B a
        // frame on the heap in the editor's profile); the rng is drawn in the same order, so every choice is as before
        readonly List<int> laughPool = new List<int>(8);
        readonly List<Transform> targetPool = new List<Transform>(8);

        /// <summary>The town is under curfew: the hour has turned to Night (past half of SceneLighting's eased weight).</summary>
        public static bool Curfew => SceneLighting.Night > 0.5f;

        void Update() { if (Application.isPlaying) LiveStep(LiveClock.Time, Time.deltaTime); }

        public void LiveReset()
        {
            if (Application.isPlaying && Ochrebound.Game.LaunchArgs.Has("ochre-giants-qa"))
            {   // QA (-ochre-giants-qa, ?ochre-giants-qa on the web): the giants notice and laugh every few seconds, so a
                // capture sees many rest -> video -> rest switches (brightness parity, decode stalls)
                FirstGap = 3f; Gap = new Vector2(3f, 5f); HelpRest = Vector2.zero; TitanRest = Vector2.zero;
                StartStagger = new Vector2(0.2f, 1.6f); WorkerChance = 0f; TitanWeight = 1f;
            }
            rng = new System.Random(Seed);
            nextNotice = FirstGap; lastT = -1f; bags.Clear(); nightBags.Clear();
            if (Giants == null) return;
            int order = 0;
            foreach (var g in Giants) if (g != null)
            {
                g.ResetState(); g.Current = NextHelp(g); g.LastHelp = g.Current; g.QueuedLaugh = PickLaugh(g, -1);
                // play: the three never start moving together (staggered first actions; at t = 0 all rest, so the
                // opening frame is the stills' frame)
                if (Application.isPlaying)
                {
                    g.LoopStart = g.Titan ? U(StartStagger.y * 0.6f, StartStagger.y) : U(StartStagger.x, StartStagger.y * 0.5f) + 0.35f * order++;
                    if (g.Titan) g.ShiftAt = g.LoopStart;
                }
            }
        }

        float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        int NextHelp(GiantActor g)
        {   // a shuffle bag of the helping loops: every one plays before any repeats, never twice in a row. At Night the
            // bag holds the night loops alone (if the giant has any); by day the night loops never play
            bool night = Curfew && g.HasNight;
            var store = night ? nightBags : bags;
            if (!store.TryGetValue(g, out var bag) || bag.Count == 0)
            {
                if (bag == null) bag = new List<int>(8); else bag.Clear();
                for (int i = 0; i < g.Loops.Length; i++) if (!g.Loops[i].Laugh && g.IsNight(i) == night) bag.Add(i);
                for (int i = bag.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (bag[i], bag[j]) = (bag[j], bag[i]); }
                if (bag.Count > 1 && bag[0] == g.LastHelp) (bag[0], bag[bag.Count - 1]) = (bag[bag.Count - 1], bag[0]);
                store[g] = bag;
            }
            int k = bag[0]; bag.RemoveAt(0);
            return k;
        }

        int PickLaugh(GiantActor g, int not)
        {
            var ls = laughPool; ls.Clear();
            for (int i = 0; i < g.Loops.Length; i++) if (g.Loops[i].Laugh && i != not) ls.Add(i);
            if (ls.Count == 0) for (int i = 0; i < g.Loops.Length; i++) if (g.Loops[i].Laugh) ls.Add(i);
            return ls.Count == 0 ? -1 : ls[rng.Next(ls.Count)];
        }

        int NextLaugh(GiantActor g)
        {   // the laugh was chosen ahead (its clip is already prepared); the one after is chosen now, never the same twice running
            int k = g.QueuedLaugh >= 0 && g.IsLaugh(g.QueuedLaugh) ? g.QueuedLaugh : PickLaugh(g, g.LastLaugh);
            if (k < 0) return NextHelp(g);
            g.QueuedLaugh = PickLaugh(g, k);
            // the helping loop he goes back to: the one he was resting before (if any), else chosen now, so its clip is
            // prepared while he laughs
            if (g.PendingHelp < 0) g.PendingHelp = NextHelp(g);
            return k;
        }

        Transform PickTarget(Camera cam)
        {
            var on = targetPool; on.Clear();
            if (Workers != null && rng.NextDouble() < WorkerChance)
                foreach (var w in Workers)
                    if (w != null && w.gameObject.activeInHierarchy && cam != null && Mathf.Abs(w.position.x - cam.transform.position.x) < cam.orthographicSize * cam.aspect)
                        on.Add(w);
            if (on.Count > 0) return on[rng.Next(on.Count)];
            // the children at home behind the laundry arch are nobody's to laugh at (HomeArch: their bodies wait on the street)
            if (Kids != null && !HomeArch.KidsAway) foreach (var k in Kids) if (k != null && k.gameObject.activeInHierarchy) on.Add(k);
            return on.Count > 0 ? on[rng.Next(on.Count)] : null;
        }

        public void LiveStep(float t, float dt)
        {
            if (Giants == null || Giants.Length == 0) return;
            if (rng == null || t < lastT) LiveReset();
            lastT = t;
            if (GiantActor.ParityQA)
            {   // QA only: every giant at rest on loop 0, its rest drawing and that video's first frame taking turns
                foreach (var g in Giants) if (g != null && g.Loops != null && g.Loops.Length > 0)
                { g.State = GiantActor.Phase.Help; g.Target = null; g.Current = 0; g.StepLook(t, dt); g.Show(t); }
                return;
            }
            var cam = Camera.main;
            bool anyEngaged = false;
            foreach (var g in Giants) if (g != null && g.State != GiantActor.Phase.Help) anyEngaged = true;
            if (Curfew)
            {   // night: nobody notices anyone, and a notice still waiting for its laugh is let go (a laugh under way plays out)
                if (t >= nextNotice) nextNotice = t + U(Gap.x, Gap.y);
                foreach (var g in Giants) if (g != null && g.State == GiantActor.Phase.Notice) { g.State = GiantActor.Phase.Help; g.Target = null; }
            }
            if (!anyEngaged && t >= nextNotice)
            {   // one of those on screen notices someone small
                var cands = noticeCands; var wts = noticeWeights; cands.Clear(); wts.Clear(); float sum = 0f;   // reused lists
                foreach (var g in Giants)
                    if (g != null && g.OnScreen(cam)) { cands.Add(g); float w = g.Titan ? TitanWeight : 1f; wts.Add(w); sum += w; }
                if (cands.Count > 0)
                {
                    float r = U(0f, sum); int pick = 0;
                    for (; pick < cands.Count - 1; pick++) { r -= wts[pick]; if (r <= 0f) break; }
                    var g = cands[pick]; var target = PickTarget(cam);
                    if (target != null)
                    {
                        g.State = GiantActor.Phase.Notice; g.Target = target; g.NoticeAt = t + U(0.4f, 1.0f);
                        if (Application.isPlaying) Audio.WorldSoundscape.Notice(g);
                    }
                }
                if (cands.Count == 0) nextNotice = t + 2f;      // look again soon
            }
            foreach (var g in Giants)
            {
                if (g == null || g.Loops == null || g.Loops.Length == 0) continue;
                // resting in the shared pose and noticed: the laugh comes now, not after the rest
                if (Application.isPlaying && g.State == GiantActor.Phase.Notice && t < g.LoopStart && t >= g.NoticeAt)
                {
                    if (!g.IsLaugh(g.Current)) g.PendingHelp = g.Current;      // the helping loop he was about to begin
                    g.Current = NextLaugh(g); g.LastLaugh = g.Current; g.State = GiantActor.Phase.Laugh; g.LaughAt = t; g.LoopStart = t;
                    if (Application.isPlaying) LaughBegan?.Invoke(g, g.Target);
                }
                for (int guard = 0; guard < 64; guard++)
                {
                    float dur = g.Duration(g.Current);
                    if (!g.LoopDone(t)) break;
                    // a video loop ends when its clip has played out (now); a key loop on its own clock
                    g.LoopStart = g.UsesVideo ? Mathf.Max(t, g.LoopStart) : g.LoopStart + dur;
                    // at the shared drawing: what next
                    if (g.State == GiantActor.Phase.Notice && g.LoopStart >= g.NoticeAt)
                    {
                        g.Current = NextLaugh(g); g.LastLaugh = g.Current; g.State = GiantActor.Phase.Laugh; g.LaughAt = g.LoopStart;
                        if (Application.isPlaying) LaughBegan?.Invoke(g, g.Target);
                    }
                    else if (g.State == GiantActor.Phase.Laugh)
                    {
                        g.State = GiantActor.Phase.Settle; g.Target = null;
                        if (Application.isPlaying) LaughEnded?.Invoke(g);
                        bool stalePending = g.PendingHelp >= 0 && g.HasNight && g.IsNight(g.PendingHelp) != Curfew;
                        g.Current = g.PendingHelp >= 0 && !stalePending ? g.PendingHelp : NextHelp(g); g.PendingHelp = -1; g.LastHelp = g.Current;
                        nextNotice = g.LoopStart + U(Gap.x, Gap.y);
                    }
                    else
                    {
                        if (g.State == GiantActor.Phase.Settle) g.State = GiantActor.Phase.Help;
                        g.Current = NextHelp(g); g.LastHelp = g.Current;
                        // play: a while in the shared pose before the next helping action (no back-to-back loops)
                        if (Application.isPlaying && g.State == GiantActor.Phase.Help)
                        { var r = g.Titan ? TitanRest : HelpRest; g.LoopStart += U(r.x, r.y); if (g.Titan) g.ShiftAt = g.LoopStart; }
                    }
                }
                g.StepLook(t, dt);
                g.Show(t);
            }
            if (Echoes != null) foreach (var e in Echoes) if (e != null) e.Step(t);
        }
    }
}
