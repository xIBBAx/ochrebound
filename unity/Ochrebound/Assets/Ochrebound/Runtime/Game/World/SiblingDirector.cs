using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Ishia and Kai between steps (owner, 26 Nov 2026; docs/lore/OCHREBOUND_Master_Narrative.txt). When the player stops
    /// for a couple of seconds, one small, true-to-them beat at a time, from a shuffle bag, never the same twice running:
    ///  * hers: weight onto the other hip; a look into her ochre-stained satchel; eyes up at the mid-town chimneys; hair
    ///    tucked back;
    ///  * his: a squeeze of the coat pocket where their mother's brass pin is (and a look away); a slow read of the high
    ///    aqueduct; a shoulder roll; a boot toe at a loose cobble;
    ///  * theirs (only when he stands a step behind her, facing her way): she turns back and talks with her hands, pointing
    ///    up at a chimney, while he listens, nods and shrugs; he taps her far shoulder so she looks the wrong way, then
    ///    she turns back with a wry look and an elbow; one points up, the other leans in along the same line; and after a
    ///    long wait, she turns back with a "come on" and he nods.
    /// The moment the stick moves (or a jump), every beat unwinds to the standing drawing and the walk begins.
    /// When the King, the Queen or Orom-Bael laughs at them: standing, after a human beat (Kai 0.25-0.4 s, Ishia
    /// 0.35-0.6 s), each reacts in character (at the royals: she folds her arms and shakes her head; he squares up, hand
    /// out of the pocket, eyes on the aqueduct; at the ridge: she studies it, intrigued; he looks up and his hand closes
    /// on the pin); walking, they keep walking and their heads go up (CharacterAwareness), until the laugh is over.
    /// </summary>
    public sealed class SiblingDirector : MonoBehaviour
    {
        public CharacterAnimationDriver Ishia, Kai;
        public CharacterAwareness IshiaEyes, KaiEyes;
        public int Seed = 26;
        [Tooltip("Standing still this long before the first beat (s)")] public Vector2 Wait = new Vector2(2.0f, 3.5f);
        [Tooltip("Rest between beats (s)")] public Vector2 Rest = new Vector2(1.6f, 4.0f);
        [Tooltip("The \"come on\" beat only after standing this long (s)")] public float LongWait = 14f;

        sealed class Part { public CharacterAnimationDriver D; public string Clip; public float At; public bool Started; }
        sealed class Beat { public string Name; public Part[] Parts; }

        System.Random rng;
        readonly List<string> bag = new List<string>();
        string lastBeat = "", lastSolo = "";
        Beat current;
        float standingSince = -1f, nextAt;
        readonly Dictionary<CharacterAnimationDriver, (string clip, float at)> pendingReact = new Dictionary<CharacterAnimationDriver, (string, float)>();

        static readonly string[] All = { "i_hip", "i_sky", "i_satchel", "i_back", "k_pin", "k_scan", "k_roll", "k_nudge", "k_back", "talk", "tease", "point_i", "point_k", "go" };

        public string CurrentBeat => current?.Name;
        public int BeatsPlayed { get; private set; }
        public static SiblingDirector Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>A stitch carries them off (3 Dec 2026, "every state: rest, beckon, talking, air"): the beat ends on the
        /// press frame, parts not yet begun never begin (Kai would start listening to no one), and the wait starts over.</summary>
        public void Release()
        {
            if (current != null) foreach (var p in current.Parts) if (p.Started) p.D.EndGestureNow();
            current = null;
            if (Ishia != null) Ishia.EndGestureNow();
            if (Kai != null) Kai.EndGestureNow();
            standingSince = -1f;
        }

        /// <summary>Begin the named beat now, if they stand ready for it (tests; the shuffle bag is not touched).</summary>
        public bool Play(string name)
        {
            if (Ishia == null || Kai == null || current != null || Ishia.Gesturing || Kai.Gesturing) return false;
            if (name.IndexOf('_') != 1 && !Paired()) return false;
            current = Make(name); beatStart = Time.time; lastBeat = name;
            if (standingSince < 0f) standingSince = Time.time;
            BeatsPlayed++;
            return true;
        }

        void OnEnable()
        {
            GiantDirector.LaughBegan += OnLaugh; GiantDirector.LaughEnded += OnLaughEnd;
            SeismicEmpowerment.TremorRolled += OnTremor;
        }
        void OnDisable()
        {
            GiantDirector.LaughBegan -= OnLaugh; GiantDirector.LaughEnded -= OnLaughEnd;
            SeismicEmpowerment.TremorRolled -= OnTremor;
        }

        void OnTremor(float originX)
        {
            if (Ishia == null || Kai == null || StreetExpression.Busy) return;
            float now = Time.time;
            // Grounded human horizon beat when a tremor rolls through while standing (only if no laugh reaction already queued)
            if (Standing(Ishia) && !pendingReact.ContainsKey(Ishia) && !Ishia.Gesturing)
                pendingReact[Ishia] = ("i_sky", now + U(0.24f, 0.42f));
            if (Standing(Kai) && !pendingReact.ContainsKey(Kai) && !Kai.Gesturing)
                pendingReact[Kai] = ("k_scan", now + U(0.18f, 0.34f));
        }

        void Start() { rng = new System.Random(Seed); nextAt = 0f; }

        float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static bool Standing(CharacterAnimationDriver d) =>
            d != null && d.Body != null && d.Body.Model != null && d.Body.Model.Phase == Ochrebound.Core.Movement.MovePhase.Grounded
            && Mathf.Abs(d.Body.Model.Velocity.X) < 0.01f && !d.Body.Model.Turning && (d.Mode == "idle" || d.Gesturing);

        static bool Asked(CharacterAnimationDriver d) =>
            d != null && d.Body != null && (Mathf.Abs(d.Body.RawInput.X) > 0.1f || d.Body.RawInput.JumpPressed);

        /// <summary>Kai stands a step behind her, both facing her way, on the same ground: the paired beats can play.</summary>
        bool Paired()
        {
            if (Ishia == null || Kai == null) return false;
            float dx = Kai.Body.Position.x - Ishia.Body.Position.x, dy = Kai.Body.Position.y - Ishia.Body.Position.y;
            int f = Ishia.VisualFacing;
            return Mathf.Abs(dx) >= 0.8f && Mathf.Abs(dx) <= 1.7f && Mathf.Abs(dy) < 0.15f && Mathf.Sign(dx) == -f && Kai.VisualFacing == f;
        }

        Beat Make(string name)
        {
            Part P(CharacterAnimationDriver d, string c, float at) => new Part { D = d, Clip = c, At = at };
            switch (name)
            {
                case "talk": return new Beat { Name = name, Parts = new[] { P(Ishia, "p_talk", 0f), P(Kai, "p_listen", 0.25f) } };
                case "tease": return new Beat { Name = name, Parts = new[] { P(Kai, "p_tap", 0f), P(Ishia, "p_tapped", 0.78f) } };
                case "point_i": return new Beat { Name = name, Parts = new[] { P(Ishia, "p_point", 0f), P(Kai, "p_follow", 0.4f) } };
                case "point_k": return new Beat { Name = name, Parts = new[] { P(Kai, "p_point", 0f), P(Ishia, "p_follow", 0.45f) } };
                case "go": return new Beat { Name = name, Parts = new[] { P(Ishia, "p_go", 0f), P(Kai, "p_nod", 0.5f) } };
                default: return new Beat { Name = name, Parts = new[] { P(name[0] == 'i' ? Ishia : Kai, name, 0f) } };
            }
        }

        string Next(float standing)
        {
            bool paired = Paired();
            for (int tries = 0; tries < 40; tries++)
            {
                if (bag.Count == 0)
                {
                    bag.AddRange(All);
                    for (int i = bag.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (bag[i], bag[j]) = (bag[j], bag[i]); }
                }
                string b = bag[0]; bag.RemoveAt(0);
                bool pair = b.IndexOf('_') != 1;
                if (b == lastBeat) { bag.Add(b); continue; }
                if (pair && !paired) { bag.Add(b); continue; }
                if (b == "go" && standing < LongWait) { bag.Add(b); continue; }
                if (!pair && lastSolo.Length > 0 && b[0] == lastSolo[0] && tries < 8) { bag.Add(b); continue; }   // take turns
                return b;
            }
            return null;
        }

        readonly List<CharacterAnimationDriver> reactDone = new List<CharacterAnimationDriver>();

        void Update()
        {
            if (Ishia == null || Kai == null) return;
            float now = Time.time;
            bool asked = Asked(Ishia) || Asked(Kai);
            bool standing = Standing(Ishia) && Standing(Kai);

            // reactions to a laugh wait for each child's human beat, then play (interrupting anything)
            if (pendingReact.Count > 0)
            {
                var done = reactDone; done.Clear();                          // reused: this runs every frame a reaction waits
                bool fired = false;
                foreach (var kv in pendingReact)
                {
                    if (now < kv.Value.at) continue;
                    fired = true;
                    var d = kv.Key;
                    if (asked || !Standing(d)) { done.Add(d); continue; }
                    if (d.Gesturing) { d.InterruptGesture(); continue; }           // unwinds, then the reaction
                    d.PlayGesture(kv.Value.clip); done.Add(d);
                }
                foreach (var d in done) pendingReact.Remove(d);
                if (fired)
                {
                    if (current != null) { foreach (var p in current.Parts) if (p.Started) p.D.InterruptGesture(); current = null; }
                    nextAt = now + U(Rest.x, Rest.y) + 2.5f;
                    return;
                }
            }

            if (asked || !standing || StreetExpression.Busy)
            {
                if (current != null) { foreach (var p in current.Parts) if (p.Started) p.D.InterruptGesture(); current = null; }
                standingSince = -1f;
                return;
            }
            if (standingSince < 0f) { standingSince = now; nextAt = now + U(Wait.x, Wait.y); }

            if (current != null)
            {
                bool any = false;
                foreach (var p in current.Parts)
                {
                    if (!p.Started && now >= beatStart + p.At) { p.Started = p.D.PlayGesture(p.Clip) || true; }
                    if (!p.Started || p.D.Gesturing) any = true;
                }
                if (!any) { current = null; nextAt = now + U(Rest.x, Rest.y); }
                return;
            }
            if (now < nextAt || Ishia.Gesturing || Kai.Gesturing) return;
            string name = Next(now - standingSince);
            if (name == null) { nextAt = now + 1f; return; }
            current = Make(name); beatStart = now;
            lastBeat = name; if (name.IndexOf('_') == 1) lastSolo = name;
            BeatsPlayed++;
        }

        float beatStart;

        void OnLaugh(GiantActor g, Transform target)
        {
            if (Ishia == null || Kai == null || g == null) return;
            bool atThem = target == null || target == Ishia.Body.transform || target == Kai.Body.transform;
            bool titan = g.Titan;
            float now = Time.time;
            float until = now + 12f;                                   // released early by LaughEnded
            foreach (var (d, eyes, kai) in new[] { (Ishia, IshiaEyes, false), (Kai, KaiEyes, true) })
            {
                float delay = kai ? U(0.25f, 0.4f) : U(0.35f, 0.6f);
                if (Standing(d) && atThem)
                    pendingReact[d] = (titan ? "r_titan" : "r_royal", now + delay);
                else if (eyes != null)
                    eyes.Force(kai || titan ? "look" : "up", now + delay, until);      // walking: heads up, the walk goes on
            }
            laughing = g;
        }

        GiantActor laughing;

        void OnLaughEnd(GiantActor g)
        {
            if (g != laughing) return;
            // the heads come back down a moment after the laugh (each at its own pace)
            if (IshiaEyes != null) IshiaEyes.Force("", 0f, 0f);
            if (KaiEyes != null) KaiEyes.Force("", 0f, 0f);
            laughing = null;
        }
    }
}
