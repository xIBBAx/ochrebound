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
    /// into a render texture that GiantLit draws over the rest drawing (the loops' shared first frame). Two lanes, each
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
        [Tooltip("The Titan's waist of mist, in its texture's uv height (from, to)")] public Vector2 MistWaist = new Vector2(0.0f, 0.17f);   // below the chin: the laughing mouth stays clear

        [NonSerialized] public Phase State = Phase.Help;
        [NonSerialized] public int Current, LastHelp = -1, LastLaugh = -1;
        [NonSerialized] public float LoopStart, NoticeAt, LaughAt = -999f;   // LaughAt: when the current (or last) laugh began
        [NonSerialized] public float ShiftAt = -999f;                         // the Titan: when its latest helping move began (a landslide of a movement)
        [NonSerialized] public Transform Target;
        [NonSerialized] public int QueuedLaugh = -1, PendingHelp = -1;   // chosen ahead by the director: prepared before they are needed
        [NonSerialized] public float Look, LookVel, Lean, LeanVel, Visible;

        SpriteRenderer sr;
        MaterialPropertyBlock mpb;

        // play: lane 0 holds the current or next helping loop, lane 1 the current or next laugh
        sealed class Lane
        {
            public VideoPlayer Vp; public RenderTexture Rt;
            public int Loop = -1; public bool Prepared, Started, Finished, Failed;
            public float StartedAt;
        }
        Lane[] lanes;
        int shown = -1, runLoop = -1; float runStart = float.NaN, mix, lastShowT = -1f;
        static readonly int VideoTexId = Shader.PropertyToID("_VideoTex"), VideoMixId = Shader.PropertyToID("_VideoMix"), VideoTexelId = Shader.PropertyToID("_VideoTexel");

        /// <summary>True when this giant plays its loops from video (play mode, a v4 build).</summary>
        public bool UsesVideo => Application.isPlaying && Rest != null && VideoSize.x > 0 && Loops != null && Loops.Length > 0 && !string.IsNullOrEmpty(Loops[0].File);

        static string UrlFor(string file)
        {
            string root = Application.streamingAssetsPath;
            return root.Contains("://") ? root + "/" + file : Path.Combine(root, file);
        }

        void EnsureLanes()
        {
            if (lanes != null) return;
            lanes = new Lane[2];
            for (int i = 0; i < 2; i++)
            {
                var L = new Lane();
                var go = new GameObject($"{DisplayName} video lane {i}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                L.Rt = new RenderTexture(VideoSize.x, VideoSize.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { name = $"{DisplayName} lane {i}", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, useMipMap = false };
                L.Rt.Create();
                var vp = go.AddComponent<VideoPlayer>();
                vp.playOnAwake = false; vp.source = VideoSource.Url; vp.renderMode = VideoRenderMode.RenderTexture; vp.targetTexture = L.Rt;
                vp.audioOutputMode = VideoAudioOutputMode.None; vp.isLooping = false; vp.skipOnDrop = true; vp.waitForFirstFrame = true;
                vp.prepareCompleted += _ => L.Prepared = true;
                vp.loopPointReached += _ => L.Finished = true;
                vp.errorReceived += (_, msg) => { L.Failed = true; Debug.LogWarning($"[giant] {DisplayName}: {msg}"); };
                L.Vp = vp;
                lanes[i] = L;
            }
        }

        void Load(Lane L, int loop)
        {
            if (loop < 0 || loop >= Loops.Length || string.IsNullOrEmpty(Loops[loop].File)) return;
            if (L.Loop == loop && !L.Started && !L.Finished && !L.Failed) return;          // already loaded and unplayed
            L.Loop = loop; L.Prepared = L.Started = L.Finished = L.Failed = false;
            L.Vp.Stop(); L.Vp.url = UrlFor(Loops[loop].File); L.Vp.Prepare();
        }

        bool Running(Lane L) => L.Started && !L.Finished && !L.Failed;

        /// <summary>Has the current loop played out (the director moves on only then; a clip that starts late is never cut).</summary>
        public bool LoopDone(float t)
        {
            float dur = Duration(Current);
            if (!UsesVideo || lanes == null) return t >= LoopStart + dur;
            if (t < LoopStart) return false;
            var L = lanes[IsLaugh(Current) ? 1 : 0];
            if (L.Loop == Current && (L.Finished || L.Failed)) return true;
            if (L.Loop == Current && L.Started) return t >= L.StartedAt + dur + 3f;     // a stalled decode never holds him for ever
            return t >= LoopStart + dur + 4f;                                          // never prepared: he stays at rest
        }

        void StepVideo(float t)
        {
            EnsureLanes();
            float dt = lastShowT < 0f ? 0f : Mathf.Clamp(t - lastShowT, 0f, 0.1f); lastShowT = t;
            bool laugh = IsLaugh(Current);
            var L = lanes[laugh ? 1 : 0];
            if (runLoop != Current || runStart != LoopStart)
            {   // a new run of a loop: a lane whose earlier run of it is over is loaded afresh
                runLoop = Current; runStart = LoopStart;
                if (L.Loop == Current && (L.Started || L.Failed)) L.Loop = -1;
            }
            // keep both lanes loaded with what comes next (prepared while he rests or does the other thing)
            int helpWant = !laugh ? Current : PendingHelp, laughWant = laugh ? Current : QueuedLaugh;
            if (helpWant >= 0 && !Running(lanes[0]) && !(shown == 0 && mix > 0.01f)) Load(lanes[0], helpWant);
            if (laughWant >= 0 && !Running(lanes[1]) && !(shown == 1 && mix > 0.01f)) Load(lanes[1], laughWant);
            if (t >= LoopStart && L.Loop == Current && L.Prepared && !L.Started && !L.Failed)
            { L.Vp.Play(); L.Started = true; L.StartedAt = t; }
            bool live = L.Loop == Current && L.Started && !L.Finished && !L.Failed && L.Vp.frame >= 1;
            int li = laugh ? 1 : 0;
            if (live) shown = li;
            float want = live ? 1f : 0f;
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
            if (lanes == null) return;
            foreach (var L in lanes) { if (L.Vp != null) L.Vp.Stop(); if (L.Rt != null) { L.Rt.Release(); Destroy(L.Rt); } }
            lanes = null;
        }

        public float Duration(int i) => Loops == null || i < 0 || i >= Loops.Length ? 1f
            : Loops[i].Frames > 0 ? Loops[i].Frames / 24f : Loops[i].Keys != null && Loops[i].Keys.Length > 0 ? Loops[i].Keys.Length / KeyFps : 1f;
        public bool IsLaugh(int i) => Loops != null && i >= 0 && i < Loops.Length && Loops[i].Laugh;

        /// <summary>The point the giant looks from (its neck), in world space, for aiming at a target.</summary>
        public Vector3 NeckWorld()
        {
            if (sr == null) OnEnable();
            if (sr == null || sr.sprite == null) return transform.position;
            var b = sr.sprite.bounds; var l = Loops[Mathf.Clamp(Current, 0, Loops.Length - 1)];
            return transform.TransformPoint(new Vector3(b.min.x + l.NeckUV.x * b.size.x, b.min.y + l.NeckUV.y * b.size.y, 0f));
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
            if (lanes != null) foreach (var L in lanes) { L.Vp.Stop(); L.Loop = -1; L.Prepared = L.Started = L.Finished = L.Failed = false; }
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
                wantLook = -side * (Titan ? 0.07f : 0.11f) + (dy < 0f ? 0.02f * Mathf.Sign(-side == 0 ? 1 : -side) : 0f);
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
                if (shown >= 0 && mix > 0f) mpb.SetTexture(VideoTexId, lanes[shown].Rt);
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
                mpb.SetFloat(LookRadiusId, 0.45f);                               // only his head turns, never the massif
                mpb.SetColor(ColorId, Color.white);
            }
            sr.SetPropertyBlock(mpb);
        }
    }
}
