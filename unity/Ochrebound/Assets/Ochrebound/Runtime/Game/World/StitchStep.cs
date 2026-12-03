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
    /// metres along the street at once, Kai keeping his place beside her, and StitchPixels draws them coming apart into
    /// the page's grain and back together.
    ///   Presses: at most one a frame (a click, Q, the pad's right shoulder and a tap in the same frame are one press),
    ///   held in a ring of MaxQueued, each with its own way and its own expiry (PressLifetime): quick presses chain stitch
    ///   after stitch, in the order and the ways they were made; in a flood past the ring the oldest waiting press gives
    ///   way to the newest (the stitches follow the latest presses), never piled up.
    ///   Which way: a click toward the side of her it lands on; Q (pad: right shoulder) the way the stick points when the
    ///   stitch goes, else the way she faces; a tap on the street on a touch screen, toward the tap.
    ///   Where: never through a wall (the box lifted WallLift: over the market terraces' 0.8 m lips, not through a
    ///   house), onto stone found within StepUpReach above and DropReach below the feet, the whole box clear, the middle of
    ///   it on stone; shorter if it has to be, at least MinStride, or not at all. From the air too: she lands on the stone
    ///   under the landing, her fall cancelled (the stride runs on at the pace she had).
    ///   When: in the street. A rest (R) or a beckon (C) is left at the press (it unwinds as a walk would unwind it) and the
    ///   stitch goes the moment they are free; the dye-makers' stair, the High Parapet, the laundry arch, a menu, a page, the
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
        /// <summary>Presses waiting at most (one stitch running, these after it).</summary>
        public const int MaxQueued = 3;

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
        [Tooltip("A press waiting longer than this is dropped (s). It outlasts the ring: the last of three quick presses waits two stitches' rhythm (~0.36 s each) for its turn")]
        [SerializeField, Range(0.8f, 1.5f)] float pressLifetime = 1.0f;
        [Tooltip("Presses in the first moments after the street is free again belong to the menu that just closed (s)")]
        [SerializeField, Range(0f, 0.6f)] float menuCloseGuard = 0.25f;
        [Tooltip("A click this close to her (share of the screen's width) goes the way she faces")]
        [SerializeField, Range(0f, 0.1f)] float clickDeadZone = 0.02f;
        [Tooltip("A tap this close to her (m) goes the way she faces")]
        [SerializeField, Range(0f, 1f)] float tapDeadZone = 0.3f;
        [Tooltip("The stick decides the way past this deflection")]
        [SerializeField, Range(0.05f, 0.9f)] float stickDeadZone = 0.3f;

        [Header("Kai")]
        [Tooltip("Kai's cells leave this long after hers (s)")]
        [SerializeField, Range(0f, 0.3f)] float kaiBeat = 0.07f;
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
        /// <summary>Presses that gave way to newer ones while the ring was full (a flood never piles up).</summary>
        public int Dropped { get; private set; }
        /// <summary>Presses that waited past their lifetime (dropped).</summary>
        public int Expired { get; private set; }
        /// <summary>Presses waiting now.</summary>
        public int Waiting => count;
        public Vector2 LastTravel { get; private set; }
        /// <summary>How the last stitch's way was chosen (tests, the trace).</summary>
        public string LastWhy { get; private set; } = "";
        public PlatformerController Ishia => ishia;
        public PlatformerController Kai => kai;
        public StitchPixels IshiaPixels => pi;
        public StitchPixels KaiPixels => pk;

        PlatformerController ishia, kai;
        CharacterAnimationDriver ishiaDrawing;
        Companion kaiCompanion;
        StitchPixels pi, pk;
        ScarfRibbon si, sk;
        CameraFocus focus;
        float freeFor, walkedFor;
        int pressedFrame = -1;
        static bool told;

        // the ring of waiting presses: way (+1, -1, or 0 = decided when it goes) and when it was made (unscaled s)
        readonly int[] ringWay = new int[MaxQueued];
        readonly float[] ringAt = new float[MaxQueued];
        int head, count;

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
        void OnDisable() { Clear(); }

        void Start()
        {
            foreach (var pc in FindObjectsByType<PlatformerController>(FindObjectsInactive.Exclude))
            {
                if (pc.GetComponent<Companion>() != null) kai = pc;
                else if (pc.KeepClearOf != null || ishia == null) ishia = pc;
            }
            if (ishia == null) { Debug.LogWarning("[Ochrebound] stitch: Ishia is not in the street"); enabled = false; return; }
            ishiaDrawing = ishia.GetComponent<CharacterAnimationDriver>();
            pi = Attach(ishia, out si);
            if (kai != null) { pk = Attach(kai, out sk); kaiCompanion = kai.GetComponent<Companion>(); }
            focus = FindAnyObjectByType<CameraFocus>();
            Debug.Log($"[Ochrebound] stitch: the thimbles are on (Ishia{(kai != null ? " and Kai" : "")}), {strideMetres} m a stitch, cells {StitchPixels.CellM} m");
        }

        StitchPixels Attach(PlatformerController b, out ScarfRibbon scarf)
        {
            scarf = null;
            foreach (var s in FindObjectsByType<ScarfRibbon>(FindObjectsInactive.Exclude)) if (s != null && s.Body == b) scarf = s;
            var p = b.GetComponent<StitchPixels>() ?? b.gameObject.AddComponent<StitchPixels>();
            p.Body = b;
            var d = b.GetComponent<CharacterAnimationDriver>();
            p.Sprite = d != null ? d.Sprite : b.GetComponentInChildren<SpriteRenderer>();
            p.Scarf = scarf != null ? scarf.GetComponent<MeshRenderer>() : null;
            p.Shadow = b.GetComponentInChildren<GroundShadow>(true);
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

        /// <summary>A stitch may go now: readable, and no rest or beckon still holding them (a press asks those to end).</summary>
        bool Free() => Readable() && !StreetExpression.Busy;

        void Clear() { head = 0; count = 0; }

        void Enqueue(int way)
        {
            // a flood past the ring: the oldest waiting press gives way to this one, so the stitches follow the player's
            // latest presses (a reversal shows at once) and the ring never grows
            if (count >= MaxQueued) { Dequeue(); Dropped++; }
            int i = (head + count) % MaxQueued;
            ringWay[i] = way; ringAt[i] = Time.unscaledTime; count++;
        }

        int Dequeue()
        {
            int way = ringWay[head];
            head = (head + 1) % MaxQueued; count--;
            return way;
        }

        void Update()
        {
            if (ishia == null) return;
            if (!Readable()) { freeFor = 0f; Clear(); return; }
            freeFor += Time.unscaledDeltaTime;
            // the hint, once: after a few seconds of walking (the web page's loading cover lifts long after the street is
            // free, so time alone told it to no one), and never to a player who has already found the stitch
            if (!told && ishia.Model != null && Mathf.Abs(ishia.Model.Velocity.X) > walkingSpeed) walkedFor += Time.unscaledDeltaTime;
            if (!told && walkedFor > hintAfterWalking) { told = true; Postcard.Whisper((TouchInput.Active ? "Tap the street" : "Click, or Q") + "  ·  Noor's thimbles carry them a stitch ahead"); }
            ReadPress();
            // presses expire one by one, oldest first
            while (count > 0 && Time.unscaledTime - ringAt[head] > pressLifetime) { Dequeue(); Expired++; }
            if (count == 0) return;
            if (StreetExpression.Busy) { StreetExpression.Leave(); return; }      // a rest or a beckon unwinds, then the stitch
            if (!pi.ReadyForNext || (pk != null && pk.Active && !pk.ReadyForNext)) return;
            int pressed = Dequeue();
            int way = pressed != 0 ? pressed : Facing();
            LastWhy = $"pressed way {pressed}, stick {(GameControls.Move != null ? GameControls.Move.ReadValue<float>() : 0f):0.##}, facing {(ishiaDrawing != null ? ishiaDrawing.VisualFacing : 0)} -> {way}";
            if (!Take(way)) { Refused++; Clear(); }
        }

        /// <summary>This frame's press, if any: one at most, however many devices pressed in it.</summary>
        void ReadPress()
        {
            if (pressedFrame == Time.frameCount) return;
            int dir = 0; bool pressed = false;
            var mouse = Mouse.current;
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (GameControls.Stitch != null && GameControls.Stitch.WasPressedThisFrame())
            {
                // a touch screen's taps also arrive as mouse clicks: there the tap on the street decides (below)
                if (!(click && TouchInput.Active)) pressed = true;
                if (click && !TouchInput.Active) dir = ClickSide(mouse.position.ReadValue());
            }
            if (TouchInput.StitchPressed) { pressed = true; dir = Side(TouchInput.StitchX); }
            if (!pressed || freeFor <= menuCloseGuard) return;           // the press that closed a menu is not a stitch
            pressedFrame = Time.frameCount;
            Enqueue(dir);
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
            if (!(reach >= MinStride - 1e-4f) || !Landing(ishia, dir, reach, out var to, out _) || !Finite(to))
            {
                Debug.Log($"[Ochrebound] stitch: no footing {dir:+0;-0} of x {ishia.Position.x:0.00}");
                return false;
            }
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
            // the cells leave from where each is drawn now; then the bodies are where the stitch put them
            pi.Begin(move, 0f);
            Vector2 kMove = kaiGoes ? kTo - kai.Position : Vector2.zero;
            if (kaiGoes) pk.Begin(kMove, kaiBeat);                   // Kai a beat after her
            ishia.Blink(to);
            if (si != null) si.Shift(move);
            if (kaiGoes) { kai.Blink(kTo); if (sk != null) sk.Shift(kMove); }
            if (kaiCompanion != null) kaiCompanion.AfterWarp();       // his stranded / hop memory starts clean
            if (focus != null) focus.Glide();
            Stitches++; LastTravel = move; told = true;
            Debug.Log($"[Ochrebound] stitch {Stitches}: Ishia {move.x:+0.00;-0.00} m to x {to.x:0.00}" + (kaiGoes ? $", Kai to x {kTo.x:0.00}" : kai != null ? ", Kai walks (no footing beside her)" : ""));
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
