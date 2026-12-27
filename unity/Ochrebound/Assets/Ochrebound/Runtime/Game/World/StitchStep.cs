using Ochrebound.Game.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Noor's thimbles (2 Dec 2026, owner: "give ishia and kai a teleportation speed power ... on multiple clicks the fast
    /// teleportation should happen again and again ... as if the pixels of their body are deteriorating and then coming
    /// back"; the story is docs/STORY.md, "The thimbles"). Every press is one stitch: both children are carried Stride
    /// metres along the street at once, Kai keeping his place beside her, and StitchInk draws the stitch around them: the
    /// ink husk of the pose they left, the seam that snaps shut behind them, their arrival (their drawings are never
    /// hidden: they are where they landed on the press frame).
    ///   Presses (owner, 3 Dec 2026: "trigger strictly on Q KeyDown ... resolve the teleport IMMEDIATELY on that exact
    ///   click frame"): every press stitches on the frame it is made, at once, read in Update (never a FixedUpdate later);
    ///   a stitch still drawing is taken over in that same frame (its seam snaps shut, a new husk is left). Nothing waits,
    ///   so nothing fires after the presses stop. At most one press a frame (a click, Q, the pad's right shoulder and a tap
    ///   in one frame are one press).
    ///   Which way: a click toward the side of her it lands on; Q (pad: right shoulder) the way the stick points when the
    ///   stitch goes, else the way she faces; a tap on the street on a touch screen, toward the tap.
    ///   Where: never through a wall (the box lifted WallLift: over the market terraces' 0.8 m lips, not through a
    ///   house), onto stone found within StepUpReach above and DropReach below the feet, the whole box clear, the middle of
    ///   it on stone; shorter if it has to be, at least MinStride, or not at all. From the air too: she lands on the stone
    ///   under the landing, her fall cancelled (the stride runs on at the pace she had).
    ///   When: in the street. A rest (R) or a beckon (C) is let go in the press's frame and the stitch goes in it too (the
    ///   husk keeps the pose they left); the dye-makers' stair, the High Parapet, the laundry arch, a menu, a page, the
    ///   Viewfinder or the pause take no presses at all; a press that closed a menu is not a stitch (MenuCloseGuard).
    /// Silent: no sound is added (the street's music and sounds are as they were).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class StitchStep : MonoBehaviour
    {
        /// <summary>One stitch, metres: two and a half of Kai's strides (owner, 3 Dec 2026: "slightly shorter", was 3).</summary>
        public const float DefaultStride = 2.5f;
        /// <summary>The shortest stitch worth taking (m): less reads as a stumble, not a stitch.</summary>
        public const float MinStride = 0.8f;
        /// <summary>How hard a stitch yanks the scarf back the way they came (m/s at the tails' tips).</summary>
        public const float ScarfWhip = 5.5f;

        [Header("Reach")]
        [Tooltip("Metres a stitch carries them (the landing may be shorter where a wall or a drop stops it)")]
        [SerializeField, Range(1.5f, 3.5f)] float strideMetres = DefaultStride;
        [Tooltip("Height the clear-way box is lifted off the feet (m): over a terrace lip, never through a house")]
        [SerializeField, Range(0.3f, 1.5f)] float wallLift = 0.95f;
        [Tooltip("Stone this far above the feet may be landed on (m)")]
        [SerializeField, Range(0.3f, 2f)] float stepUpReach = 1.15f;
        [Tooltip("Stone this far below the feet may be landed on (m)")]
        [SerializeField, Range(0.3f, 3f)] float dropReach = 1.6f;
        [Tooltip("A landing that does not fit steps back by this much at a time (m)")]
        [SerializeField, Range(0.02f, 0.3f)] float landingStepBack = 0.1f;
        [Tooltip("Both edges of the feet must stand within this of the landing's level (m)")]
        [SerializeField, Range(0.02f, 0.2f)] float footLevelTolerance = 0.08f;
        [Tooltip("Share of the half-width of the feet tested for stone at either side")]
        [SerializeField, Range(0.2f, 1f)] float footSpread = 0.6f;

        [Header("Presses")]
        [Tooltip("Presses in the first moments after the street is free again belong to the menu that just closed (s)")]
        [SerializeField, Range(0f, 0.6f)] float menuCloseGuard = 0.25f;
        [Tooltip("A click this close to her (share of the screen's width) goes the way she faces")]
        [SerializeField, Range(0f, 0.1f)] float clickDeadZone = 0.02f;
        [Tooltip("A tap this close to her (m) goes the way she faces")]
        [SerializeField, Range(0f, 1f)] float tapDeadZone = 0.3f;
        [Tooltip("The stick decides the way past this deflection")]
        [SerializeField, Range(0.05f, 0.9f)] float stickDeadZone = 0.3f;

        [Header("Kai")]
        [Tooltip("Kai's seam, arrival and dust come this long after hers (s); his husk is left at once")]
        [SerializeField, Range(0f, 0.3f)] float kaiBeat = 0.05f;
        [Tooltip("Kai's landing is looked for this far either side of his place, a step at a time (m)")]
        [SerializeField, Range(0.05f, 0.4f)] float kaiSearchStep = 0.15f;
        [Tooltip("Steps either side tried for Kai's landing")]
        [SerializeField, Range(1, 8)] int kaiSearchSteps = 4;

        [Header("Hint")]
        [Tooltip("The thimbles' hint comes after this much walking (s)")]
        [SerializeField, Range(0.5f, 6f)] float hintAfterWalking = 2.5f;
        [Tooltip("Walking means faster than this (m/s)")]
        [SerializeField, Range(0.05f, 1f)] float walkingSpeed = 0.3f;

        public static StitchStep Instance { get; private set; }
        /// <summary>Metres a stitch carries them (Inspector: Reach / Stride Metres).</summary>
        public float Stride { get => strideMetres; set => strideMetres = Mathf.Clamp(value, MinStride, 3.5f); }
        public int Stitches { get; private set; }
        public int Refused { get; private set; }
        /// <summary>Presses that arrived in a frame that already had one (one press a frame).</summary>
        public int Coalesced { get; private set; }
        /// <summary>Frames between a press and its stitch: always 0 (tests).</summary>
        public int LastLatencyFrames { get; private set; }
        public Vector2 LastTravel { get; private set; }
        /// <summary>How the last stitch's way was chosen (tests, the trace); built only when read.</summary>
        public string LastWhy => $"pressed way {whyPressed}, stick {whyStick:0.##}, facing {whyFacing} -> {whyWay}";
        public PlatformerController Ishia => ishia;
        public PlatformerController Kai => kai;
        public StitchInk IshiaInk => pi;
        public StitchInk KaiInk => pk;

        PlatformerController ishia, kai;
        CharacterAnimationDriver ishiaDrawing, kaiDrawing;
        Companion kaiCompanion;
        StitchInk pi, pk;
        ScarfRibbon si, sk;
        CameraFocus focus;
        float freeFor, walkedFor, summaryAt;
        int pressedFrame = -1, whyPressed, whyFacing, whyWay, summarised;
        float whyStick;
        static bool told;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; told = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null) return;
            var go = new GameObject("Stitch (the thimbles)");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<StitchStep>();
        }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            foreach (var pc in FindObjectsByType<PlatformerController>(FindObjectsInactive.Exclude))
            {
                if (pc.GetComponent<Companion>() != null) kai = pc;
                else if (pc.KeepClearOf != null || ishia == null) ishia = pc;
            }
            if (ishia == null) { Debug.LogWarning("[Ochrebound] stitch: Ishia is not in the street"); enabled = false; return; }
            ishiaDrawing = ishia.GetComponent<CharacterAnimationDriver>();
            pi = Attach(ishia, out si, true);
            if (kai != null) { pk = Attach(kai, out sk, false); kaiCompanion = kai.GetComponent<Companion>(); kaiDrawing = kai.GetComponent<CharacterAnimationDriver>(); }
            pi.Partner = pk; if (pk != null) pk.Partner = pi;              // the seams are drawn behind both children
            // every press's work readied now (pools, both shaders compiled, every drawing measured over the next frames)
            pi.Prewarm(ishiaDrawing != null && ishiaDrawing.Anim != null ? ishiaDrawing.Anim.Art : null);
            if (pk != null) { var kd = kai.GetComponent<CharacterAnimationDriver>(); pk.Prewarm(kd != null && kd.Anim != null ? kd.Anim.Art : null); }
            focus = FindAnyObjectByType<CameraFocus>();
            Debug.Log($"[Ochrebound] stitch: the thimbles are on (Ishia{(kai != null ? " and Kai" : "")}), {strideMetres} m a stitch");
        }

        StitchInk Attach(PlatformerController b, out ScarfRibbon scarf, bool lead)
        {
            scarf = null;
            foreach (var s in FindObjectsByType<ScarfRibbon>(FindObjectsInactive.Exclude)) if (s != null && s.Body == b) scarf = s;
            var p = b.GetComponent<StitchInk>() ?? b.gameObject.AddComponent<StitchInk>();
            p.Body = b; p.Lead = lead;
            var d = b.GetComponent<CharacterAnimationDriver>();
            p.Driver = d;
            p.Sprite = d != null ? d.Sprite : b.GetComponentInChildren<SpriteRenderer>();
            p.Dust = b.GetComponent<FootDust>() ?? b.GetComponentInChildren<FootDust>(true);
            return p;
        }

        /// <summary>Presses are read at all: the street is theirs (no menu, page, pause, Viewfinder, scripted path).</summary>
        bool Readable()
        {
            if (MenuRoot.Blocking || PlayerInput2D.Blocked || WorldPauseClock.Paused || Time.timeScale < 0.5f) return false;
            if (HomeArch.Instance != null && HomeArch.Instance.State != HomeArch.Stage.Street) return false;
            if (DepthClimbPath.Busy || ViewfinderMode.Active) return false;   // (the Viewfinder: Q zooms, a click frames)
            if (VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet) return false;
            if (ishia.DrawOverride != null || (kai != null && kai.DrawOverride != null)) return false;
            return true;
        }

        void Update()
        {
            if (ishia == null) return;
            if (!Readable()) { freeFor = 0f; return; }
            freeFor += Time.unscaledDeltaTime;
            // the hint, once: after a few seconds of walking (the web page's loading cover lifts long after the street is
            // free, so time alone told it to no one), and never to a player who has already found the stitch
            if (!told && ishia.Model != null && Mathf.Abs(ishia.Model.Velocity.X) > walkingSpeed) walkedFor += Time.unscaledDeltaTime;
            if (!told && walkedFor > hintAfterWalking) { told = true; Postcard.Whisper((TouchInput.Active ? "Tap the street" : "Click, or Q") + "  ·  Noor's thimbles carry them a stitch ahead"); }
            if (!ReadPress(out int pressed))
            {
                if (Stitches != summarised) Summarise();
                return;
            }
            // the press's own frame: a rest or a beckon is let go now, and so is a beat between them (her talking with her
            // hands, his nod): the husk keeps the pose they left; then the stitch
            if (StreetExpression.Busy) StreetExpression.Leave(immediate: true);
            if (SiblingDirector.Instance != null) SiblingDirector.Instance.Release();
            else { if (ishiaDrawing != null) ishiaDrawing.EndGestureNow(); if (kaiDrawing != null) kaiDrawing.EndGestureNow(); }
            int way = pressed != 0 ? pressed : Facing();
            whyPressed = pressed; whyWay = way; whyFacing = ishiaDrawing != null ? ishiaDrawing.VisualFacing : 0;
            whyStick = GameControls.Move != null ? GameControls.Move.ReadValue<float>() : 0f;
            LastLatencyFrames = Time.frameCount - pressedFrame;
            if (!Take(way)) { Refused++; Audio.WorldSoundscape.Refusal(ishia); }
            Summarise();
        }

        /// <summary>One line a second while they stitch (never a line per press: a flood of presses would flood the log).</summary>
        void Summarise()
        {
            if (Stitches == summarised || Time.unscaledTime - summaryAt < 1f) return;
            Debug.Log($"[Ochrebound] stitch: {Stitches - summarised} in the last {(summarised == 0 ? 0f : Time.unscaledTime - summaryAt):0.0} s, last {LastTravel.x:+0.00;-0.00} m to x {ishia.Position.x:0.00}, refused {Refused}");
            summarised = Stitches; summaryAt = Time.unscaledTime;
        }

        /// <summary>This frame's press, if any (way: +1, -1, or 0 = decide by the stick or her facing): one at most, however
        /// many devices pressed in it.</summary>
        bool ReadPress(out int way)
        {
            way = 0;
            int dir = 0; bool pressed = false;
            var mouse = Mouse.current;
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            int sources = 0;
            if (GameControls.Stitch != null && GameControls.Stitch.WasPressedThisFrame())
            {
                // a touch screen's taps also arrive as mouse clicks: there the tap on the street decides (below)
                if (!(click && TouchInput.Active)) { pressed = true; sources += PressedControls(GameControls.Stitch); }
                if (click && !TouchInput.Active) dir = ClickSide(mouse.position.ReadValue());
            }
            if (TouchInput.StitchPressed) { pressed = true; dir = Side(TouchInput.StitchX); sources++; }
            if (!pressed || freeFor <= menuCloseGuard) return false;     // the press that closed a menu is not a stitch
            // Q and a click (or a tap) landing in the same frame are one press: one stitch, the rest counted, never queued
            if (sources > 1) Coalesced += sources - 1;
            pressedFrame = Time.frameCount;
            way = dir;
            return true;
        }

        /// <summary>How many of an action's buttons went down this frame (an action bound to Q and the mouse reports
        /// one press for both; this tells them apart without allocating).</summary>
        static int PressedControls(UnityEngine.InputSystem.InputAction action)
        {
            int n = 0;
            var controls = action.controls;
            for (int i = 0; i < controls.Count; i++)
                if (controls[i] is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame) n++;
            return Mathf.Max(1, n);
        }

        int Facing()
        {
            float stick = GameControls.Move != null ? GameControls.Move.ReadValue<float>() : 0f;
            if (TouchInput.Active && Mathf.Abs(TouchInput.X) > stickDeadZone) stick = TouchInput.X;
            if (Mathf.Abs(stick) > stickDeadZone) return stick > 0f ? 1 : -1;
            if (ishiaDrawing != null && ishiaDrawing.VisualFacing != 0) return ishiaDrawing.VisualFacing;
            return ishia.Model != null && ishia.Model.Facing < 0 ? -1 : 1;
        }

        int Side(float worldX)
        {
            float dx = worldX - ishia.RenderPosition.x;
            return Mathf.Abs(dx) < tapDeadZone ? 0 : (dx > 0f ? 1 : -1);
        }

        int ClickSide(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return 0;
            Vector3 at = cam.WorldToScreenPoint(new Vector3(ishia.RenderPosition.x, ishia.RenderPosition.y + 0.7f, 0f));
            float dx = screen.x - at.x;
            return Mathf.Abs(dx) < Screen.width * clickDeadZone ? 0 : (dx > 0f ? 1 : -1);
        }

        static bool Finite(Vector2 v) => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.x) && !float.IsInfinity(v.y);

        /// <summary>One stitch toward dir (+1 right, -1 left). False: nowhere to land (nothing moves).</summary>
        public bool Take(int dir)
        {
            if (ishia == null || dir == 0 || !Finite(ishia.Position)) return false;
            float stride = Mathf.Clamp(strideMetres, MinStride, 3.5f);
            // how far the way is open for both (Kai ahead of her on that side must not be stitched into a wall)
            float reach = Mathf.Min(stride, ishia.ClearAhead(dir, stride, wallLift));
            if (kai != null) reach = Mathf.Min(reach, kai.ClearAhead(dir, stride, wallLift) + Mathf.Max(0f, (ishia.Position.x - kai.Position.x) * dir));
            if (!(reach >= MinStride - 1e-4f) || !Landing(ishia, dir, reach, out var to, out _) || !Finite(to)) return false;
            Vector2 move = to - ishia.Position;
            Vector2 kTo = Vector2.zero; bool kaiGoes = false;
            if (kai != null && Finite(kai.Position))
            {
                // he keeps his place beside her: the same stitch, set down on his own stone, never nearer her than the two
                // keep apart (Companion.Contact), on the side of her he was on
                float side = Mathf.Sign(kai.Position.x - ishia.Position.x); if (side == 0f) side = -dir;
                float want = kai.Position.x + move.x;
                float contact = kaiCompanion != null ? kaiCompanion.Contact : 0.85f;
                for (int i = 0; i <= 2 * kaiSearchSteps && !kaiGoes; i++)
                {
                    float x = want + (i == 0 ? 0f : ((i & 1) == 1 ? 1f : -1f) * ((i + 1) / 2) * kaiSearchStep);
                    if ((x - to.x) * side < contact) continue;
                    if (Footing(kai, new Vector2(x, kai.Position.y + move.y), out kTo) && Finite(kTo)) kaiGoes = true;
                }
            }
            // the husks are left where each was drawn last frame; then the bodies are where the stitch put them, this frame
            pi.Begin(move, 0f);
            Vector2 kMove = kaiGoes ? kTo - kai.Position : Vector2.zero;
            if (kaiGoes) pk.Begin(kMove, kaiBeat);                   // Kai's seam and arrival a beat after hers
            var fog = NightFog.Instance;
            if (fog != null)
            {
                fog.Stitch(ishia.Position, to, 0f);
                if (kaiGoes) fog.Stitch(kai.Position, kTo, kaiBeat);
            }
            Audio.WorldSoundscape.Stitch(ishia.Position, to, kaiGoes, kaiGoes ? kai.Position : default, kTo, kaiBeat);
            ishia.Blink(to);
            if (si != null) { si.Shift(move); si.Whip(move, ScarfWhip); }
            if (kaiGoes) { kai.Blink(kTo); if (sk != null) { sk.Shift(kMove); sk.Whip(kMove, ScarfWhip * 0.8f); } }
            if (kaiCompanion != null) kaiCompanion.AfterWarp();       // his stranded / hop memory starts clean
            if (focus != null) focus.Glide();
            Stitches++; LastTravel = move; told = true;
            return true;
        }

        /// <summary>The farthest landing toward dir within reach (m), stepping back landingStepBack at a time to MinStride.</summary>
        bool Landing(PlatformerController b, int dir, float reach, out Vector2 to, out float went)
        {
            to = b.Position; went = 0f;
            float step = Mathf.Max(0.02f, landingStepBack);
            for (float d = reach; d >= MinStride - 1e-4f; d -= step)
                if (Footing(b, new Vector2(b.Position.x + dir * d, b.Position.y), out to)) { went = d; return true; }
            return false;
        }

        /// <summary>Stone to stand on at near.x: within stepUpReach above and dropReach below near.y, the box clear, its
        /// middle on stone, both edges of the feet level with it.</summary>
        bool Footing(PlatformerController b, Vector2 near, out Vector2 to)
        {
            to = near;
            float y = b.SurfaceY(near.x, near.y + stepUpReach);
            if (float.IsNegativeInfinity(y) || float.IsNaN(y) || y < near.y - dropReach || y > near.y + stepUpReach - 0.05f) return false;
            var at = new Vector2(near.x, y + 0.01f);
            if (b.Embedded(at)) return false;
            float half = b.BoxSize.x * 0.5f * footSpread;
            float l = b.SurfaceY(near.x - half, y + 0.3f), r = b.SurfaceY(near.x + half, y + 0.3f);
            if (float.IsNegativeInfinity(l) || float.IsNegativeInfinity(r) || Mathf.Abs(l - y) > footLevelTolerance || Mathf.Abs(r - y) > footLevelTolerance) return false;
            to = at;
            return true;
        }
    }
}
