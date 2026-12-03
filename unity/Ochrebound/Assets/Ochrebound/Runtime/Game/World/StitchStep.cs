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
    /// the page's grain and back together. Presses made while a stitch is still settling wait their turn (up to two), so
    /// quick clicks chain stitch after stitch, about four a second.
    ///   Which way: a click toward the side of her it lands on; Q (pad: right shoulder) the way the stick points, else
    ///   the way she faces; a tap on the street on a touch screen, toward the tap.
    ///   Where: never through a wall (the box lifted 0.95 m: over the market terraces' 0.8 m lips, not through a house),
    ///   onto stone found within 1.15 m above and 1.6 m below the feet, the whole box clear, the middle of it on stone;
    ///   shorter if it has to be, at least 0.8 m, or not at all.
    ///   When: in the street only (not up the dye-makers' stair, on the High Parapet, through the laundry arch, in a rest,
    ///   a menu or a pause); a press that closed a menu is not a stitch.
    /// Silent: no sound is added (the street's music and sounds are as they were).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class StitchStep : MonoBehaviour
    {
        /// <summary>One stitch: three of Kai's strides (he measured it), metres.</summary>
        public const float Stride = 3.0f;
        public const float MinStride = 0.8f;
        const float Lift = 0.95f, Up = 1.15f, Down = 1.6f;

        public static StitchStep Instance { get; private set; }
        public int Stitches { get; private set; }
        public int Refused { get; private set; }
        public Vector2 LastTravel { get; private set; }
        /// <summary>How the last stitch's way was chosen (tests, the trace).</summary>
        public string LastWhy { get; private set; } = "";
        public PlatformerController Ishia => ishia;
        public PlatformerController Kai => kai;
        public StitchPixels IshiaPixels => pi;
        public StitchPixels KaiPixels => pk;

        PlatformerController ishia, kai;
        CharacterAnimationDriver ishiaDrawing;
        StitchPixels pi, pk;
        ScarfRibbon si, sk;
        CameraFocus focus;
        int queued, queuedDir; float queuedAt;
        float freeFor, walkedFor;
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
            pi = Attach(ishia, out si);
            if (kai != null) pk = Attach(kai, out sk);
            focus = FindAnyObjectByType<CameraFocus>();
            Debug.Log($"[Ochrebound] stitch: the thimbles are on (Ishia{(kai != null ? " and Kai" : "")}), {Stride} m a stitch, cells {StitchPixels.CellM} m");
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

        bool Free()
        {
            if (MenuRoot.Blocking || PlayerInput2D.Blocked || WorldPauseClock.Paused || Time.timeScale < 0.5f) return false;
            if (HomeArch.Instance != null && HomeArch.Instance.State != HomeArch.Stage.Street) return false;
            if (DepthClimbPath.Busy || StreetExpression.Busy || ViewfinderMode.Active) return false;   // (the Viewfinder: Q zooms, a click frames)
            if (VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet) return false;
            if (ishia.DrawOverride != null || (kai != null && kai.DrawOverride != null)) return false;
            return true;
        }

        void Update()
        {
            if (ishia == null) return;
            if (!Free()) { freeFor = 0f; queued = 0; return; }
            freeFor += Time.unscaledDeltaTime;
            // the hint, once: after 2.5 s of walking (the web page's loading cover lifts long after the street is free,
            // so time alone told it to no one), and never to a player who has already found the stitch
            if (!told && ishia.Model != null && Mathf.Abs(ishia.Model.Velocity.X) > 0.3f) walkedFor += Time.unscaledDeltaTime;
            if (!told && walkedFor > 2.5f) { told = true; Postcard.Whisper((TouchInput.Active ? "Tap the street" : "Click, or Q") + "  ·  Noor's thimbles carry them a stitch ahead"); }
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
            if (pressed && freeFor > 0.25f)                  // the press that closed a menu is not a stitch
            {
                queued = Mathf.Min(queued + 1, 3); queuedAt = Time.time;
                if (dir != 0 || queued == 1) queuedDir = dir;
            }
            if (queued > 0 && Time.time - queuedAt > 0.9f) queued = 0;          // a press long gone stale is dropped
            if (queued > 0 && pi.ReadyForNext && (pk == null || pk.ReadyForNext || !pk.Active))
            {
                queued--;
                int way = queuedDir != 0 ? queuedDir : Facing();
                LastWhy = $"pressed way {queuedDir}, stick {(GameControls.Move != null ? GameControls.Move.ReadValue<float>() : 0f):0.##}, facing {(ishiaDrawing != null ? ishiaDrawing.VisualFacing : 0)} -> {way}";
                if (!Take(way)) { Refused++; queued = 0; }
            }
        }

        int Facing()
        {
            float stick = GameControls.Move != null ? GameControls.Move.ReadValue<float>() : 0f;
            if (TouchInput.Active && Mathf.Abs(TouchInput.X) > 0.3f) stick = TouchInput.X;
            if (Mathf.Abs(stick) > 0.3f) return stick > 0f ? 1 : -1;
            if (ishiaDrawing != null && ishiaDrawing.VisualFacing != 0) return ishiaDrawing.VisualFacing;
            return ishia.Model != null && ishia.Model.Facing < 0 ? -1 : 1;
        }

        int Side(float worldX)
        {
            float dx = worldX - ishia.RenderPosition.x;
            return Mathf.Abs(dx) < 0.3f ? 0 : (dx > 0f ? 1 : -1);
        }

        int ClickSide(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return 0;
            Vector3 at = cam.WorldToScreenPoint(new Vector3(ishia.RenderPosition.x, ishia.RenderPosition.y + 0.7f, 0f));
            float dx = screen.x - at.x;
            return Mathf.Abs(dx) < Screen.width * 0.02f ? 0 : (dx > 0f ? 1 : -1);
        }

        /// <summary>One stitch toward dir (+1 right, -1 left). False: nowhere to land (nothing moves).</summary>
        public bool Take(int dir)
        {
            if (ishia == null || dir == 0) return false;
            // how far the way is open for both (Kai ahead of her on that side must not be stitched into a wall)
            float reach = Mathf.Min(Stride, ishia.ClearAhead(dir, Stride, Lift));
            if (kai != null) reach = Mathf.Min(reach, kai.ClearAhead(dir, Stride, Lift) + Mathf.Max(0f, (ishia.Position.x - kai.Position.x) * dir));
            if (!Landing(ishia, dir, reach, out var to, out float went)) { Debug.Log($"[Ochrebound] stitch: no footing {dir:+0;-0} of x {ishia.Position.x:0.00}"); return false; }
            Vector2 move = to - ishia.Position;
            Vector2 kTo = Vector2.zero; bool kaiGoes = false;
            if (kai != null)
            {
                // he keeps his place beside her: the same stitch, set down on his own stone, never nearer her than the two
                // keep apart (Companion.Contact), on the side of her he was on
                float side = Mathf.Sign(kai.Position.x - ishia.Position.x); if (side == 0f) side = -dir;
                float want = kai.Position.x + move.x;
                for (int i = 0; i <= 8 && !kaiGoes; i++)
                {
                    float x = want + (i == 0 ? 0f : ((i & 1) == 1 ? 1f : -1f) * ((i + 1) / 2) * 0.15f);
                    if ((x - to.x) * side < 0.85f) continue;
                    if (Footing(kai, new Vector2(x, kai.Position.y + move.y), out kTo)) kaiGoes = true;
                }
            }
            // the cells leave from where each is drawn now; then the bodies are where the stitch put them
            pi.Begin(move, 0f);
            Vector2 kMove = kaiGoes ? kTo - kai.Position : Vector2.zero;
            if (kaiGoes) pk.Begin(kMove, 0.07f);                    // Kai a beat after her
            ishia.Blink(to);
            if (si != null) si.Shift(move);
            if (kaiGoes) { kai.Blink(kTo); if (sk != null) sk.Shift(kMove); }
            if (focus != null) focus.Glide();
            Stitches++; LastTravel = move; told = true;
            Debug.Log($"[Ochrebound] stitch {Stitches}: Ishia {move.x:+0.00;-0.00} m to x {to.x:0.00}" + (kaiGoes ? $", Kai to x {kTo.x:0.00}" : kai != null ? ", Kai walks (no footing beside her)" : ""));
            return true;
        }

        /// <summary>The farthest landing toward dir within reach (m), stepping back 0.1 m at a time to MinStride.</summary>
        bool Landing(PlatformerController b, int dir, float reach, out Vector2 to, out float went)
        {
            to = b.Position; went = 0f;
            for (float d = reach; d >= MinStride - 1e-4f; d -= 0.1f)
                if (Footing(b, new Vector2(b.Position.x + dir * d, b.Position.y), out to)) { went = d; return true; }
            return false;
        }

        /// <summary>Stone to stand on at near.x: within Up above and Down below near.y, the box clear, its middle on stone.</summary>
        static bool Footing(PlatformerController b, Vector2 near, out Vector2 to)
        {
            to = near;
            float y = b.SurfaceY(near.x, near.y + Up);
            if (float.IsNegativeInfinity(y) || y < near.y - Down || y > near.y + Up - 0.05f) return false;
            var at = new Vector2(near.x, y + 0.01f);
            if (b.Embedded(at)) return false;
            float half = b.BoxSize.x * 0.5f;
            float l = b.SurfaceY(near.x - half * 0.6f, y + 0.3f), r = b.SurfaceY(near.x + half * 0.6f, y + 0.3f);
            if (float.IsNegativeInfinity(l) || float.IsNegativeInfinity(r) || Mathf.Abs(l - y) > 0.08f || Mathf.Abs(r - y) > 0.08f) return false;
            to = at;
            return true;
        }
    }
}
