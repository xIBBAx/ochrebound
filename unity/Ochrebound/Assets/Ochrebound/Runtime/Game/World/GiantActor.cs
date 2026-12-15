using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A big person of the cruel upper city: the King, the Queen, or the ugly Titan behind the mountains (owner, 24 Nov
    /// 2026: "their default action is helping their own city's people, then they look at us and laugh, then back to
    /// their place, shaped differently, helping again; the same thing must not happen again and again"). Every loop is
    /// a painted Google Flow clip that starts and ends on the same drawing, so any loop can follow any other with no pop.
    /// Since 25 Nov 2026 (owner: "the original video's quality and motion as it is, nothing manipulated"; "crisp 1080p")
    /// a loop is the clip's OWN 24 fps frames (tools/art/giants.py video): matted, occluded by the aqueduct it stands
    /// behind, packed as colour over coverage in a small H.264 file in StreamingAssets/giants, played by a VideoPlayer
    /// into a render texture that GiantLit draws over the rest drawing (the loops' shared first frame). One player per loop, each
    /// prepared while the giant rests: the next helping loop, and the next laugh (chosen ahead), so nothing waits on a
    /// decode when he notices someone. In the editor's stills the rest drawing stands in. <see cref="GiantDirector"/> chooses what comes
    /// next and whom to look at; this component plays it, turns the upper body toward the live target (the parapet and
    /// what the stone hides never move) and, for the Titan, lifts the veil of far air when it laughs.
    /// </summary>
    [ExecuteAlways]
    public sealed class GiantActor : MonoBehaviour
    {
        [Serializable]
        public sealed class Loop
        {
            public string Key;
            public bool Laugh;
            public Sprite[] Keys;
            public Texture2D[] Flows;
            public Vector2 FlowScale;      // uv per unit of encoded flow (the book's ±max px over the texture size)
            public Vector3 LocalPos;       // where this loop's box sits on the plane
            public Vector2 NeckUV;         // the upper body turns about this point...
            public float DeckV;            // ...above this line (the parapet: below it the stone hides him)
            public float Aspect;           // texture width / height
            public Texture2D Relief;       // the Titan: Depth Anything V2 relief at the key's size (near = 1)
            public string File;            // the loop's packed video, relative to StreamingAssets (giants/G1_laugh.mp4)
            public int Frames;             // its frame count at 24 fps
        }

        public enum Phase { Help, Notice, Laugh, Settle }

        public string DisplayName = "Giant";
        public bool Titan;
        public Loop[] Loops;
        public float KeyFps = 12f;
        [Tooltip("The loops' shared first drawing at the video's box (the giant at rest, and the stills' stand-in)")] public Sprite Rest;
        [Tooltip("Packed video texture size: width, 2 x height (colour over coverage)")] public Vector2Int VideoSize;
        [Tooltip("Seconds to fade between the rest drawing and a playing clip (the clip begins and ends on that drawing)")] public float VideoFade = 0.35f;
        [Header("Titan: always there (owner, 25 Nov 2026: \"the titan should always be shown ... keep it visible all the time\")")]
        // it never disappears into the mist any more: at rest only the far air's light haze lies over it, and that
        // clears further while it laughs. Its waist still dissolves into the valley mist (soft, never a straight edge)
        public float VeilRest = 0.10f;
        [Tooltip("The Titan's waist of mist, in its texture's uv height (from, to); (0, 0): none (Orom-Bael's bank is in his clips' alpha)")] public Vector2 MistWaist = new Vector2(0.0f, 0.17f);
        [Tooltip("The Titan: how far round his neck the look turns the drawing (uv, aspect-corrected)")] public float LookRadius = 0.45f;
        [Tooltip("The Titan: share of the look angle (Orom-Bael rests his head on his forearms: a small turn)")] public float LookScale = 1f;   // below the chin: the laughing mouth stays clear
        [Tooltip("Strict viewport culling (the revived Titan of the east, 28 Nov 2026): no video player exists until he first comes within half a view of the screen, and while he is entirely out of view no clip starts and a playing clip waits on its frame (nothing decodes), resuming where it stood when he is back")]
        public bool StrictCull;

        [NonSerialized] public Phase State = Phase.Help;
        [NonSerialized] public int Current, LastHelp = -1, LastLaugh = -1;
        [NonSerialized] public float LoopStart, NoticeAt, LaughAt = -999f;   // LaughAt: when the current (or last) laugh began
        [NonSerialized] public float ShiftAt = -999f;                         // the Titan: when its latest helping move began (a landslide of a movement)
        [NonSerialized] public Transform Target;
        [NonSerialized] public int QueuedLaugh = -1, PendingHelp = -1;   // chosen ahead by the director: prepared before they are needed
        [NonSerialized] public float Look, LookVel, Lean, LeanVel, Visible;

        SpriteRenderer sr;
        MaterialPropertyBlock mpb;

        // play (25 Nov 2026, the live audit's D-10): one VideoPlayer per loop, prepared once and never stopped or
        // re-pointed (re-pointing a pooled player made the browser abort its fetch and reset the element: 117 aborted
        // requests and multi-second holds). On the web each player reads the page's own in-memory copy of its clip (a
        // blob URL the page fetched during the opening film), so a giant's video never touches the network in play.
        // Loops chain video to video at the shared pose (every clip starts and ends on it); the still rest drawing is only
        // ever on screen before his first loop starts.
        sealed class Player
        {
            public VideoPlayer Vp; public RenderTexture Rt; public bool WorldPaused;
            public bool Prepared, Playing, Finished, Failed, CulledPaused;
            public float StartedAt;
            // SeekFrame: the frame a rewind was last asked for. Windows Media Foundation refuses a seek while one is still
            // pending (WindowsVideoMedia 0xc00d36e5 "the operation on the current offset is not permitted", seen 28 Nov on
            // the High Parapet crane, where a clip coming back into view was resumed, paused and rewound twice in one frame).
            public int SeekFrame = -1;
        }

        /// <summary>Back to frame 0, at most once per frame. Every Play() of a new run is preceded by this in the same frame,
        /// even when the clip was already rewound as it was cut away: on the web the engine's video clock is reset only by a
        /// seek made with the play (a clip rewound while paused, then played seconds later, kept its clock at the end of the
        /// last run, and the engine fast-forwarded the HTML video at 4x to catch up: up to 154 skipped frames a clip, found by
        /// pace_proof 28 Nov 2026, session ecc6de66). The live build of 28 Nov sought with every play and skipped none.</summary>
        static void Rewind(Player P)
        {
            if (P.Vp == null || P.SeekFrame == Time.frameCount) return;
            P.Vp.frame = 0; P.SeekFrame = Time.frameCount;
        }
        bool culledNow;

        /// <summary>Strict culling: is any of him within the camera's view, widened by this share of the view's width.</summary>
        bool InView(float widen)
        {
            if (cullCam == null) cullCam = Camera.main;
            if (cullCam == null || sr == null) return true;
            var b = sr.bounds; float h = cullCam.orthographicSize, w = h * cullCam.aspect; var c = cullCam.transform.position;
            float m = 2f * w * widen;
            return b.max.x > c.x - w - m && b.min.x < c.x + w + m && b.max.y > c.y - h - m && b.min.y < c.y + h + m;
        }

        /// <summary>Strict culling: true while he is out of view and nothing of his decodes (QA reads it).</summary>
        public bool Culled => StrictCull && (players == null || culledNow);
        Player[] players;
        int shown = -1, runLoop = -1; float runStart = float.NaN, mix, lastShowT = -1f;
        static readonly int VideoTexId = Shader.PropertyToID("_VideoTex"), VideoMixId = Shader.PropertyToID("_VideoMix"), VideoTexelId = Shader.PropertyToID("_VideoTexel");

        /// <summary>QA only (-ochre-parity-qa, ?ochre-parity-qa on the web; never in normal play): each giant stays at
        /// rest on loop 0 and switches every 2 s, with no fade, between its rest drawing and that loop's video held on
        /// its first frame (the same pose), logging each switch with its screen rectangle, so a screencast measures the
        /// rest-PNG vs MP4 brightness parity in the real player (25 Nov 2026).</summary>
        public static bool ParityQA => Application.isPlaying && Ochrebound.Game.LaunchArgs.Has("ochre-parity-qa");
        bool parityHeld; int parityPhase = -1;

        void StepParity(float t)
        {
            EnsurePlayers();
            var P = players[0];
            if (P.Prepared && !P.Playing && !P.Failed) { P.Vp.Play(); P.Playing = true; P.StartedAt = t; }
            if (P.Playing && !parityHeld && P.Vp.frame >= 0)
            { P.Vp.Pause(); parityHeld = true; Debug.Log($"[parity] {DisplayName} holds {Loops[0].Key} on video frame {P.Vp.frame}"); }
            int phase = parityHeld ? Mathf.FloorToInt(t / 2f) % 2 : 0;
            shown = 0; mix = phase;
            if (phase != parityPhase && parityHeld)
            {
                parityPhase = phase;
                var cam = Camera.main; var b = sr.bounds;
                var lo = cam.WorldToScreenPoint(b.min); var hi = cam.WorldToScreenPoint(b.max);
                Debug.Log($"[parity] {DisplayName} video={phase} t={t:0.000} rect={lo.x:0},{Screen.height - hi.y:0},{hi.x:0},{Screen.height - lo.y:0} screen={Screen.width}x{Screen.height}");
            }
        }

        /// <summary>True when this giant plays its loops from video (play mode, a v4 build).</summary>
        public bool UsesVideo => Application.isPlaying && Rest != null && VideoSize.x > 0 && Loops != null && Loops.Length > 0 && !string.IsNullOrEmpty(Loops[0].File);

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string OchreGiantUrl(string file);
#endif
        static string UrlFor(string file)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { var blob = OchreGiantUrl(file); if (!string.IsNullOrEmpty(blob)) return blob; } catch (Exception e) { Ochrebound.Core.Diag.Fallback("the page's copy of " + file, e); }
#endif
            string root = Application.streamingAssetsPath;
            return root.Contains("://") ? root + "/" + file : Path.Combine(root, file);
        }

        bool nightBuilt;

        void EnsurePlayers()
        {
            if (players != null) return;
            players = new Player[Loops.Length];
            // Night of the Basin (5 Dec 2026): a night loop gets no decoder, no render texture and no download until the
            // night first falls (EnsureNight), so a visit that never sees Night costs nothing; until then it waits unbuilt
            // (not prepared, not failed: were it ever chosen early he would hold his rest drawing, as for any late clip)
            for (int i = 0; i < Loops.Length; i++)
                if (IsNight(i)) players[i] = new Player(); else Build(i);
        }

        /// <summary>The night loops' players, built once the night begins (SceneLighting's eased weight leaves 0), well
        /// before the curfew (weight past half) lets the director choose them.</summary>
        void EnsureNight()
        {
            if (nightBuilt || players == null || SceneLighting.Night <= 0.01f) return;
            nightBuilt = true;
            for (int i = 0; i < Loops.Length; i++) if (IsNight(i)) Build(i);
        }

        void Build(int i)
        {
            var P = new Player();
            players[i] = P;
            if (string.IsNullOrEmpty(Loops[i].File)) { P.Failed = true; return; }
            var go = new GameObject($"{DisplayName} video {Loops[i].Key}") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            P.Rt = new RenderTexture(VideoSize.x, VideoSize.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { name = $"{DisplayName} {Loops[i].Key}", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, useMipMap = false };
            P.Rt.Create();
            var vp = go.AddComponent<VideoPlayer>();
            vp.playOnAwake = false; vp.source = VideoSource.Url; vp.renderMode = VideoRenderMode.RenderTexture; vp.targetTexture = P.Rt;
            vp.audioOutputMode = VideoAudioOutputMode.None; vp.isLooping = false; vp.skipOnDrop = true; vp.waitForFirstFrame = true;
            vp.prepareCompleted += _ => P.Prepared = true;
            vp.loopPointReached += _ => P.Finished = true;
            vp.errorReceived += (_, msg) => { P.Failed = true; Debug.LogWarning($"[giant] {DisplayName} {go.name}: {msg}"); };
            vp.url = UrlFor(Loops[i].File);
            vp.Prepare();
            P.Vp = vp;
        }

        /// <summary>Has the current loop played out (the director moves on only then; a clip that starts late is never cut).</summary>
        public bool LoopDone(float t)
        {
            float dur = Duration(Current);
            if (!UsesVideo || players == null) return t >= LoopStart + dur;
            if (t < LoopStart) return false;
            var P = players[Mathf.Clamp(Current, 0, players.Length - 1)];
            if (runLoop == Current && P.Playing && (P.Finished || P.Failed)) return true;
            if (P.Failed) return true;
            if (runLoop == Current && P.Playing) return t >= P.StartedAt + dur + 3f;     // a stalled decode never holds him for ever
            return t >= LoopStart + dur + 4f;                                          // never prepared: the next one
        }

        bool worldHeld;

        /// <summary>The pause (WorldPauseClock): every clip that is playing waits on its frame; on Resume exactly those clips
        /// play on from there. Nothing is stopped, rewound or requested again.</summary>
        bool HoldForPause()
        {
            bool paused = WorldPauseClock.Paused;
            if (players == null) { worldHeld = paused; return paused; }
            if (paused)
            {
                worldHeld = true;
                // Scan on every paused frame so any VideoPlayer whose async Play() finishes preparing mid-pause is held too.
                foreach (var P in players)
                    if (P.Vp != null && P.Vp.isPlaying) { P.Vp.Pause(); P.WorldPaused = true; }
                return true;
            }
            if (worldHeld)
            {
                worldHeld = false;
                foreach (var P in players)
                    if (P.Vp != null && P.WorldPaused) { P.WorldPaused = false; P.Vp.Play(); }
            }
            return false;
        }

        /// <summary>QA: the playing clip's frame now (-1 when none), for the pause continuity test.</summary>
        public long ClipFrame { get { if (players == null) return -1; foreach (var P in players) if (P.Vp != null && (P.Vp.isPlaying || P.WorldPaused)) return P.Vp.frame; return -1; } }

        void StepVideo(float t)
        {
            // Prepare the same nearby players the first live step will need under the
            // opening paper. Prepare never advances their clocks. Keep ordinary pause,
            // night-only media, and the distant Titan's half-view culling intact.
            if (Menu.TitleWindow.Active && !Menu.TitleWindow.Entering &&
                (players != null || !StrictCull || InView(0.5f)))
            {
                EnsurePlayers();
                EnsureNight();
            }
            if (HoldForPause()) return;                          // frozen in amber: nothing moves while the world is paused
            if (ParityQA) { StepParity(t); return; }
            float dt = lastShowT < 0f ? 0f : Mathf.Clamp(t - lastShowT, 0f, 0.1f); lastShowT = t;
            if (StrictCull)
            {
                bool inView = InView(0.02f);
                if (players == null && !InView(0.5f)) { mix = 0f; return; }     // never near yet: only the rest drawing, no decoder at all
                EnsurePlayers();
                EnsureNight();
                if (!inView)
                {   // out of view: the playing clip waits on its frame and its clock waits with it (so it is never judged stalled)
                    for (int i = 0; i < players.Length; i++)
                    {
                        var Q = players[i];
                        if (Q.Playing && !Q.Finished && Q.Vp != null && Q.Vp.isPlaying) { Q.Vp.Pause(); Q.CulledPaused = true; }
                        if (Q.CulledPaused) Q.StartedAt += dt;
                    }
                }
                else
                {
                    for (int i = 0; i < players.Length; i++)
                    {
                        var Q = players[i];
                        bool restart = i == Mathf.Clamp(Current, 0, players.Length - 1) && (runLoop != Current || runStart != LoopStart);
                        if (Q.CulledPaused) { Q.CulledPaused = false; if (Q.Playing && !Q.Finished && Q.Vp != null && !restart) Q.Vp.Play(); }
                    }
                }
                if (!inView) { culledNow = true; return; }
                culledNow = false;
            }
            EnsurePlayers();
            EnsureNight();
            int cur = Mathf.Clamp(Current, 0, players.Length - 1);
            var P = players[cur];
            if (runLoop != Current || runStart != LoopStart)
            {   // a new run of a loop: rewound to its first frame (it played before, or is still holding its last one)
                runLoop = Current; runStart = LoopStart;
                if (P.Playing && shown != cur) { P.Vp.Pause(); Rewind(P); }
                P.Playing = false; P.Finished = false; P.CulledPaused = false;
            }
            bool held = FarOffScreen();     // off-screen culling (quality tier): no new clip starts; he holds the rest pose every loop ends on
            if (t >= LoopStart && P.Prepared && !P.Playing && !P.Failed && shown != cur && !held)
            { Rewind(P); P.Vp.Play(); P.Playing = true; P.StartedAt = t; }
            else if (t >= LoopStart && P.Prepared && !P.Playing && !P.Failed && shown == cur && !held)
            {   // the same loop again right after itself (a one-loop giant): rewind in place
                Rewind(P); P.Vp.Play(); P.Playing = true; P.StartedAt = t;
            }
            bool live = P.Playing && !P.Failed && P.Vp.frame >= 1;
            if (live && shown != cur)
            {   // a hard cut at the shared pose from the clip that just ended (holding its last frame) to this one
                if (shown >= 0 && players[shown].Vp != null) { players[shown].Vp.Pause(); Rewind(players[shown]); players[shown].Playing = false; players[shown].Finished = false; }
                shown = cur;
            }
            // the rest drawing shows only before his first loop is live (or if a clip ever fails); never between loops
            float want = shown >= 0 && !players[shown].Failed ? 1f : 0f;
            mix = Mathf.MoveTowards(mix, want, VideoFade > 0f ? dt / VideoFade : 1f);
        }
        static readonly int NextId = Shader.PropertyToID("_NextTex"), FlowId = Shader.PropertyToID("_FlowTex"),
            BlendId = Shader.PropertyToID("_Blend"), FlowScaleId = Shader.PropertyToID("_FlowScale"),
            PivotId = Shader.PropertyToID("_LookPivot"), AngleId = Shader.PropertyToID("_LookAngle"),
            ShiftId = Shader.PropertyToID("_LookShift"), DeckId = Shader.PropertyToID("_LookDeck"),
            AspectId = Shader.PropertyToID("_LookAspect"), VeilId = Shader.PropertyToID("_Veil"), ColorId = Shader.PropertyToID("_Color"),
            ReliefTexId = Shader.PropertyToID("_ReliefTex"), ReliefId = Shader.PropertyToID("_Relief"), ReliefShiftId = Shader.PropertyToID("_ReliefShift"),
            ReliefTexelId = Shader.PropertyToID("_ReliefTexel"), RimId = Shader.PropertyToID("_Rim"), BreathId = Shader.PropertyToID("_Breath"),
            SolidId = Shader.PropertyToID("_Solid"), RevealId = Shader.PropertyToID("_Reveal"), MistEdgeId = Shader.PropertyToID("_MistEdge"),
            LookRadiusId = Shader.PropertyToID("_LookRadius");

        void OnEnable() { sr = GetComponent<SpriteRenderer>(); mpb ??= new MaterialPropertyBlock(); }

        void OnDestroy()
        {
            if (players == null) return;
            foreach (var P in players) { if (P.Vp != null) P.Vp.Stop(); if (P.Rt != null) { P.Rt.Release(); Destroy(P.Rt); } }
            players = null;
        }

        public float Duration(int i) => Loops == null || i < 0 || i >= Loops.Length ? 1f
            : Loops[i].Frames > 0 ? Loops[i].Frames / 24f : Loops[i].Keys != null && Loops[i].Keys.Length > 0 ? Loops[i].Keys.Length / KeyFps : 1f;
        public bool IsLaugh(int i) => Loops != null && i >= 0 && i < Loops.Length && Loops[i].Laugh;
        /// <summary>Night of the Basin (5 Dec 2026): a loop whose key begins "night" is acted for the night only (the King's
        /// vigil, the Queen's watch, the Titans breathing under the stars); every other loop is the day's.</summary>
        public bool IsNight(int i) => Loops != null && i >= 0 && i < Loops.Length && Loops[i].Key != null && Loops[i].Key.StartsWith("night", StringComparison.Ordinal);
        public bool HasNight { get { if (Loops != null) for (int i = 0; i < Loops.Length; i++) if (IsNight(i)) return true; return false; } }

        /// <summary>The point the giant looks from (its neck), in world space, for aiming at a target.</summary>
        public Vector3 NeckWorld()
        {
            if (sr == null) OnEnable();
            if (sr == null || sr.sprite == null) return transform.position;
            var b = sr.sprite.bounds; var l = Loops[Mathf.Clamp(Current, 0, Loops.Length - 1)];
            return transform.TransformPoint(new Vector3(b.min.x + l.NeckUV.x * b.size.x, b.min.y + l.NeckUV.y * b.size.y, 0f));
        }

        /// <summary>Set by PerformanceGovernor (Eco, Laptop Cool, Balanced, Cool Laptop mode): a giant more than a whole view
        /// width beyond the screen's edge starts no new clip, so his decoder rests; a clip already playing plays out (loops
        /// begin and end on the same rest drawing, so nothing jumps when he comes back and the next one starts).</summary>
        public static bool CullOffscreen;
        static Camera cullCam;

        bool FarOffScreen()
        {
            if (!CullOffscreen) return false;
            if (cullCam == null) cullCam = Camera.main;
            if (cullCam == null || sr == null) return false;
            var b = sr.bounds; float h = cullCam.orthographicSize, w = h * cullCam.aspect; var c = cullCam.transform.position;
            return b.max.x < c.x - 3f * w || b.min.x > c.x + 3f * w;    // beyond one more view width past either edge
        }

        public bool OnScreen(Camera cam)
        {
            if (sr == null) OnEnable();
            if (cam == null || sr == null || sr.sprite == null) return false;
            var b = sr.bounds; float h = cam.orthographicSize, w = h * cam.aspect; var c = cam.transform.position;
            return b.max.x > c.x - w * 0.85f && b.min.x < c.x + w * 0.85f && b.max.y > c.y - h && b.min.y < c.y + h;
        }

        public void ResetState()
        {
            State = Phase.Help; Current = 0; LastHelp = 0; LastLaugh = -1; LoopStart = 0f; NoticeAt = 0f; LaughAt = -999f; ShiftAt = -999f; Target = null;
            Look = LookVel = Lean = LeanVel = 0f; Visible = 0f;
            QueuedLaugh = PendingHelp = -1;
            if (players != null) foreach (var P in players) { if (P.Vp != null && P.Playing) { P.Vp.Pause(); Rewind(P); } P.Playing = P.Finished = false; P.CulledPaused = false; }
            mix = 0f; shown = -1; runLoop = -1; runStart = float.NaN; lastShowT = -1f;
            Show(0f);
        }

        static float Spring(float x, ref float v, float to, float dt, float omega)
        {   // critically damped: no overshoot, no snap, whatever the frame time
            float f = 1f + 2f * dt * omega, oo = omega * omega, hoo = dt * oo, hhoo = dt * hoo;
            float det = 1f / (f + hhoo);
            float x2 = (f * x + dt * v + hhoo * to) * det;
            v = (v + hoo * (to - x)) * det;
            return x2;
        }

        /// <summary>Advance the look (and the Titan's veil) toward where the state wants them.</summary>
        public void StepLook(float t, float dt)
        {
            float wantLook = 0f, wantLean = 0f;
            bool engaged = (State == Phase.Notice && t >= NoticeAt) || State == Phase.Laugh;
            if (engaged && Target != null)
            {
                var n = NeckWorld(); var p = Target.position;
                float dx = p.x - n.x, dy = p.y - n.y;
                float side = Mathf.Clamp(dx / 7f, -1f, 1f);
                wantLook = -side * (Titan ? 0.07f * LookScale : 0.11f) + (dy < 0f ? 0.02f * Mathf.Sign(-side == 0 ? 1 : -side) : 0f);
                wantLean = side;
            }
            Look = Spring(Look, ref LookVel, wantLook, dt, engaged ? 3.2f : 1.6f);
            Lean = Spring(Lean, ref LeanVel, wantLean, dt, engaged ? 3.2f : 1.6f);
            if (Titan)
            {
                float vt = State == Phase.Laugh || (State == Phase.Notice && t >= NoticeAt) ? 1f : 0f;
                // "all of a sudden visible": the air clears fast when it laughs, closes back slowly after
                Visible = Mathf.MoveTowards(Visible, vt, dt * (vt > Visible ? 1.6f : 0.3f));
            }
        }

        /// <summary>Show the drawing for time t (the loop clock is kept by the director).</summary>
        public void Show(float t)
        {
            if (sr == null) OnEnable();
            if (sr == null || Loops == null || Loops.Length == 0) return;
            var l = Loops[Mathf.Clamp(Current, 0, Loops.Length - 1)];
            bool keys = l.Keys != null && l.Keys.Length > 0;
            if (!keys && Rest == null) return;
            if (transform.localPosition != l.LocalPos) transform.localPosition = l.LocalPos;
            sr.GetPropertyBlock(mpb);
            if (UsesVideo)
            {   // the rest drawing underneath, the clip's own frame over it while it plays
                StepVideo(t);
                if (sr.sprite != Rest) sr.sprite = Rest;
                mpb.SetFloat(BlendId, 0f);
                if (shown >= 0 && mix > 0f && players[shown].Rt != null) mpb.SetTexture(VideoTexId, players[shown].Rt);
                mpb.SetFloat(VideoMixId, shown >= 0 ? mix : 0f);
                mpb.SetVector(VideoTexelId, new Vector4(1f / VideoSize.x, 1f / VideoSize.y, 0f, 0f));
            }
            else if (!keys)
            {   // a video build in the editor's stills: the rest drawing
                if (sr.sprite != Rest) sr.sprite = Rest;
                mpb.SetFloat(BlendId, 0f); mpb.SetFloat(VideoMixId, 0f);
            }
            else
            {
                float f = Mathf.Max(0f, (t - LoopStart) * KeyFps);
                int n = l.Keys.Length, i = Mathf.Clamp(Mathf.FloorToInt(f), 0, n - 1);
                float blend = Mathf.Clamp01(f - i);
                if (sr.sprite != l.Keys[i]) sr.sprite = l.Keys[i];
                var next = l.Keys[(i + 1) % n];
                if (next != null) mpb.SetTexture(NextId, next.texture);
                if (l.Flows != null && i < l.Flows.Length && l.Flows[i] != null) { mpb.SetTexture(FlowId, l.Flows[i]); mpb.SetFloat(BlendId, blend); }
                else mpb.SetFloat(BlendId, 0f);
                mpb.SetFloat(VideoMixId, 0f);
            }
            mpb.SetVector(FlowScaleId, new Vector4(l.FlowScale.x, l.FlowScale.y, 0f, 0f));
            mpb.SetVector(PivotId, new Vector4(l.NeckUV.x, l.NeckUV.y, 0f, 0f));
            mpb.SetFloat(AngleId, Look);
            mpb.SetVector(ShiftId, new Vector4(Lean * 0.022f, -Mathf.Abs(Lean) * 0.012f, 0f, 0f));
            mpb.SetFloat(DeckId, l.DeckV);
            mpb.SetFloat(AspectId, l.Aspect > 0f ? l.Aspect : 1f);
            if (Titan && l.Relief != null)
            {
                var cam = Camera.main;
                float shift = cam != null ? Mathf.Clamp((cam.transform.position.x - NeckWorld().x) / 12f, -1f, 1f) : 0f;
                mpb.SetTexture(ReliefTexId, l.Relief);
                mpb.SetFloat(ReliefId, 0.006f); mpb.SetFloat(ReliefShiftId, shift);
                mpb.SetVector(ReliefTexelId, new Vector4(2f / l.Relief.width, 2f / l.Relief.height, 0f, 0f));
                mpb.SetFloat(RimId, 0.55f); mpb.SetFloat(BreathId, 0.012f);
            }
            mpb.SetFloat(SolidId, 1f);
            if (Titan)
            {
                float v = Visible * Visible * (3f - 2f * Visible);
                mpb.SetFloat(VeilId, Mathf.Lerp(VeilRest, 0.04f, v));
                mpb.SetFloat(RevealId, 1f);                                      // always fully there
                mpb.SetVector(MistEdgeId, new Vector4(MistWaist.x, MistWaist.y, 0f, 0f));
                mpb.SetFloat(LookRadiusId, LookRadius);                          // only his head turns, never the massif
                mpb.SetColor(ColorId, Color.white);
            }
            sr.SetPropertyBlock(mpb);
        }
    }
}
