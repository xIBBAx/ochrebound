using Ochrebound.Game.World;
using UnityEngine;

namespace Ochrebound.Game.Rendering
{
    /// <summary>
    /// The film print's state (27 Nov 2026, owner: "a cinematic filter that shows the game's raw power realism, you
    /// decide"). The painting, the children and the giants' video are three different media; one print over all of them
    /// (halation, a print density curve, 35 mm grain) makes them read as one place filmed on one stock. The story's
    /// pressure is in it too: when a giant laughs at the children, the frame feels it (Dread). Play only; a still in the
    /// editor is the print at rest.
    /// </summary>
    public static class CinemaPrint
    {
        /// <summary>Off with -ochre-noprint (?ochre-noprint on the web): A/B for timing and colour checks; and off when the
        /// player's quality tier or Options say so (Mode, set by PerformanceGovernor: the four passes are skipped).</summary>
        public static bool Active => !LaunchArgs.Has("ochre-noprint") && Mode != Ochrebound.Core.Performance.PrintMode.Off;

        /// <summary>Full (24 Hz grain), StillGrain (one still grain frame: reduced motion and a lighter laptop load) or Off.</summary>
        public static Ochrebound.Core.Performance.PrintMode Mode = Ochrebound.Core.Performance.PrintMode.Full;

        public const float HalationStrength = 0.55f, HalationFrom = 0.80f, HalationTo = 0.98f;
        /// <summary>At night (SceneLighting.Night) the lamps, windows and fires are the brightest things in the frame by far
        /// and the eye is open wide: the halation keys lower and spills further, so every light glows into the dark air
        /// around it (5 Dec 2026, owner: "make the things more visible at night").</summary>
        public const float NightHalationStrength = 0.80f, NightHalationFrom = 0.56f, NightHalationTo = 0.88f;
        public static readonly Color HalationTint = new Color(1f, 0.55f, 0.30f);
        public const float PrintS = 0.22f;
        public const float GrainAmp = 0.018f, GrainColour = 0.2f, GrainFloor = 0.3f, GrainRate = 24f;
        /// <summary>Seconds for a laugh's weight to come in, and to lift again after it.</summary>
        public const float DreadIn = 1.2f, DreadOut = 2.4f, DreadHoldCap = 20f;
        /// <summary>How hard each laugh lands: Orom-Bael's is the one the whole valley feels.</summary>
        public const float DreadTitan = 1f, DreadRoyal = 0.6f;

        static float ramp, weight, target, heldFor; static int lastFrame = -1;

        /// <summary>Editor stills only (outside Play): the laugh's weight to print with (0: the print at rest).</summary>
        public static float StillDread;

        /// <summary>The laugh's weight in the frame now, 0..1 (eased).</summary>
        public static float Dread
        {
            get
            {
                var forced = LaunchArgs.Value("ochre-print-dread");      // QA stills: a fixed weight
                if (forced != null && float.TryParse(forced, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)) return Mathf.Clamp01(f);
                return Ease(ramp) * weight;
            }
        }

        public static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        /// <summary>World x (m) where the street's air starts to dry and warm toward the Eastern Scar (47-53 m), and where it
        /// is fully so (owner, 29 Nov 2026: "subtle east-to-west atmospheric warmth shift toward the Eastern Scar").</summary>
        public const float AirFrom = 39f, AirTo = 51f;
        /// <summary>The air's warmth for a camera at world x, 0..1 (eased): 0 by the Door, 1 from the Scar to the Walled-Up Arch.</summary>
        public static float AirWarmth(float cameraX) => Ease((cameraX - AirFrom) / (AirTo - AirFrom));

        /// <summary>Once a frame: the laugh's ramp moves toward its target (in on DreadIn, out on DreadOut).</summary>
        public static void Tick(float dt)
        {
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            Step(dt);
        }

        /// <summary>The ramp's step, alone (EditMode tests drive it directly).</summary>
        public static void Step(float dt)
        {
            if (target > 0f) { heldFor += dt; if (heldFor > DreadHoldCap) target = 0f; }      // a laugh that never ended (scene reset)
            ramp = target > 0f ? Mathf.Min(1f, ramp + dt / DreadIn) : Mathf.Max(0f, ramp - dt / DreadOut);
        }

        public static void Laugh(bool titan) { target = 1f; heldFor = 0f; weight = Mathf.Max(ramp > 0f ? weight : 0f, titan ? DreadTitan : DreadRoyal); }
        public static void Settle() { target = 0f; }
        public static void ResetState() { ramp = weight = target = heldFor = 0f; lastFrame = -1; }

        static void OnLaugh(GiantActor g, Transform who) => Laugh(g != null && g.Titan);
        static void OnSettle(GiantActor g) => Settle();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            ResetState();
            GiantDirector.LaughBegan -= OnLaugh; GiantDirector.LaughBegan += OnLaugh;
            GiantDirector.LaughEnded -= OnSettle; GiantDirector.LaughEnded += OnSettle;
        }

        /// <summary>The grain's tile: 256 x 256, R = the grain everyone sees, GBA = a little per-colour grain; Gaussian,
        /// softened to film's clump size (sigma 0.55 px), stored as 0.5 + n x 0.156 (n clipped at 3.2 sigma).</summary>
        public static Texture2D MakeGrain(bool readable = false)
        {
            const int N = 256; var rng = new System.Random(19271127);
            var n = new float[4][];
            for (int c = 0; c < 4; c++)
            {
                var a = new float[N * N];
                for (int i = 0; i < a.Length; i++)
                {   // Box-Muller
                    double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
                    a[i] = (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
                }
                const float w0 = 0.723f, w1 = 0.1385f;                    // Gaussian sigma 0.55 px, wrapped (the tile repeats)
                var b = new float[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    b[y * N + x] = a[y * N + x] * w0 + (a[y * N + (x + 1) % N] + a[y * N + (x + N - 1) % N]) * w1;
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    a[y * N + x] = b[y * N + x] * w0 + (b[((y + 1) % N) * N + x] + b[((y + N - 1) % N) * N + x]) * w1;
                double m = 0, v = 0; foreach (var x in a) m += x; m /= a.Length; foreach (var x in a) v += (x - m) * (x - m);
                float sd = (float)System.Math.Sqrt(v / a.Length);
                for (int i = 0; i < a.Length; i++) a[i] = (float)((a[i] - m) / sd);
                n[c] = a;
            }
            var px = new Color32[N * N];
            byte E(float x) => (byte)Mathf.Clamp(Mathf.RoundToInt((0.5f + Mathf.Clamp(x, -3.2f, 3.2f) * 0.156f) * 255f), 0, 255);
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(E(n[0][i]), E(n[1][i]), E(n[2][i]), E(n[3][i]));
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false, true)
            { name = "Ochrebound print grain", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels32(px); tex.Apply(false, !readable);
            return tex;
        }
    }
}
