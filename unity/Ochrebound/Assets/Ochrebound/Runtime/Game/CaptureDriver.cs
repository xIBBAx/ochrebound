using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Ochrebound.Core.Movement;
using Unity.Cinemachine;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Deterministic gameplay capture for review: `Ochrebound.exe -ochre-capture DIR -ochre-script NAME`
    /// replays a fixed input script at a locked 60 fps, writes every rendered frame as PNG plus a
    /// telemetry line (position, velocity, drawing), then quits. The same script always produces the same
    /// motion, so before/after captures compare like for like.
    /// </summary>
    public sealed class CaptureDriver : MonoBehaviour
    {
        public PlatformerController Body;
        public CharacterAnimationDriver Driver;
        public FrameAnimator Anim;
        string dir, telemetryPath;   // telemetry-only: a live playtest (real keyboard) logs without capturing
        int frame, maxFrames;
        StringBuilder log;

        sealed class Script : PlayerInput2D.IScript
        {
            readonly List<(int start, int end, float x, bool jump)> spans = new List<(int, int, float, bool)>();
            readonly HashSet<int> presses = new HashSet<int>();
            public int Length;
            public Script Hold(float seconds, float x, bool jumpHeld = false)
            {
                int s = Length, e = Length + Mathf.RoundToInt(seconds * 120f);
                spans.Add((s, e, x, jumpHeld));
                Length = e;
                return this;
            }
            public Script Jump(float seconds, float x, float held)
            {
                presses.Add(Length);
                Hold(held, x, true);
                return Hold(Mathf.Max(0f, seconds - held), x, false);
            }
            public MoveInput Sample(int step)
            {
                foreach (var s in spans)
                    if (step >= s.start && step < s.end)
                        return new MoveInput { X = s.x, JumpHeld = s.jump, JumpPressed = presses.Contains(step) };
                return default;
            }
        }

        /// <summary>
        /// A route autopilot for capture: each action holds input until its condition is met, so jumps
        /// fire where the body actually is (blind timed inputs cannot land a ledge course reliably).
        /// Deterministic: the body runs at a fixed 120 Hz step, so the same route gives the same frames.
        /// </summary>
        sealed class Route : PlayerInput2D.IScript
        {
            readonly PlatformerController body;
            readonly List<System.Func<int, MoveInput?>> acts = new List<System.Func<int, MoveInput?>>();
            int index, started = -1;
            public Route(PlatformerController b) { body = b; }
            public Route Wait(float seconds, float x)
            {
                int n = Mathf.RoundToInt(seconds * 120f);
                acts.Add(t => t < n ? new MoveInput { X = x } : (MoveInput?)null);
                return this;
            }
            public Route RunTo(float targetX, float x)
            {
                acts.Add(t => (x > 0 ? body.Position.x < targetX : body.Position.x > targetX) && t < 1200
                    ? new MoveInput { X = x } : (MoveInput?)null);
                return this;
            }
            /// <summary>Press jump now, hold it for `held` seconds, steer `x`, and wait for touchdown.</summary>
            public Route Jump(float x, float held)
            {
                int h = Mathf.RoundToInt(held * 120f);
                acts.Add(t => t == 0 ? new MoveInput { X = x, JumpHeld = true, JumpPressed = true }
                    : t < h ? new MoveInput { X = x, JumpHeld = true }
                    : (t < 12 || !body.Contacts.Grounded) && t < 600 ? new MoveInput { X = x } : (MoveInput?)null);
                return this;
            }
            /// <summary>Tuck down for `seconds`, steering `x` (0 = crouch in place).</summary>
            public Route CrouchHold(float seconds, float x)
            {
                int n = Mathf.RoundToInt(seconds * 120f);
                acts.Add(t => t < n ? new MoveInput { X = x, Crouch = true } : (MoveInput?)null);
                return this;
            }
            /// <summary>Crouch-walk until the body passes targetX.</summary>
            public Route CrouchTo(float targetX, float x)
            {
                acts.Add(t => (x > 0 ? body.Position.x < targetX : body.Position.x > targetX) && t < 2400
                    ? new MoveInput { X = x, Crouch = true } : (MoveInput?)null);
                return this;
            }
            /// <summary>Press interact once (inspect), standing still.</summary>
            public Route Interact()
            {
                acts.Add(t => { if (t == 0) InteractInput.ScriptedPulseFrame = Time.frameCount; return t < 2 ? new MoveInput() : (MoveInput?)null; });
                return this;
            }
            public int Length => 120 * 30;
            public MoveInput Sample(int step)
            {
                while (index < acts.Count)
                {
                    if (started < 0) started = step;
                    var m = acts[index](step - started);
                    if (m.HasValue) return m.Value;
                    index++; started = -1;
                }
                return default;
            }
            public bool Done => index >= acts.Count;
        }

        Route route;
        int doneAt = -1;


        /// <summary>Gate 2 feel course: idle, full run, abrupt turnaround, brake, full and short jumps in
        /// place, low ledge, high ledge, bank under the shelf, a 4 m gap, landing, walk, idle.</summary>
        static Route Gate2(PlatformerController b) => new Route(b)
            .Wait(1.2f, 0).RunTo(10.5f, 1).RunTo(7.0f, -1).Wait(0.6f, 0)
            .Jump(0, 0.30f).Wait(0.5f, 0).Jump(0, 0.05f).Wait(0.5f, 0)
            .RunTo(13.4f, 1).Jump(1, 0.30f).RunTo(18.6f, 1).Jump(1, 0.30f).RunTo(23.2f, 1).Jump(1, 0.30f)
            .RunTo(29.6f, 1).Jump(1, 0.30f).Wait(0.25f, 1)
            .RunTo(40.8f, 1).CrouchHold(0.6f, 0).CrouchTo(45.9f, 1).CrouchHold(0.3f, 0).Wait(0.7f, 0)
            .Wait(1.1f, 0.2f).Wait(1.2f, 0);

        /// <summary>Camera acceptance (flat floor only): idle, sprint, running jump, landing, abrupt turnaround,
        /// standing jump, jump the other way, crouch and crouch-walk. The lens must not change size and the
        /// camera must not move vertically at any point (tools/qa/camera_check.py).</summary>
        static Route CamTest(PlatformerController b) => new Route(b)
            .Wait(1.0f, 0).RunTo(8.0f, 1).Jump(1, 0.30f).RunTo(13.4f, 1).RunTo(6.0f, -1).Wait(0.6f, 0)
            .Jump(0, 0.30f).Wait(0.6f, 0).Jump(-1, 0.30f).Wait(0.9f, 0)
            .CrouchHold(1.0f, 0).CrouchTo(-2.5f, -1).CrouchHold(0.4f, 0).Wait(1.0f, 0)
            .RunTo(-8.0f, -1).Wait(0.25f, 0).RunTo(-4.0f, 1).Wait(1.0f, 0);

        /// <summary>The Sunlit Margin, end to end: the notice board, the steps, Hesper's bridge (stand on it: it
        /// gives), the tower ledges to Comma, the lintel on the Pillar stair, and all three Pillars.</summary>
        static Route Margin(PlatformerController b) => new Route(b)
            .Wait(1.0f, 0).RunTo(8.4f, 1).Wait(0.35f, 0).Interact().Wait(2.6f, 0)
            .RunTo(22.6f, 1).Jump(1, 0.30f).RunTo(25.6f, 1).Jump(1, 0.25f)
            .RunTo(30.0f, 1).Wait(0.35f, 0).Interact().Wait(2.4f, 0)
            .RunTo(41.0f, 1).Wait(0.4f, 0).Interact().Wait(2.4f, 0)
            .RunTo(56.7f, 1).Wait(0.35f, 0).Jump(0.45f, 0.30f).Wait(0.2f, 0).RunTo(59.8f, 0.6f).Jump(0.5f, 0.30f)
            .RunTo(61.9f, 0.5f).Wait(0.35f, 0).Interact().Wait(2.6f, 0)
            .RunTo(64.4f, 0.7f).Wait(0.3f, 0).Jump(0.35f, 0.12f).Wait(0.25f, 0).Interact().Wait(2.4f, 0)
            .Jump(0.6f, 0.30f).RunTo(75.4f, 1).Wait(0.35f, 0).Interact().Wait(3.2f, 0)
            .RunTo(86.4f, 1).Wait(0.35f, 0).Interact().Wait(2.6f, 0)
            .RunTo(97.4f, 1).Wait(0.35f, 0).Interact().Wait(2.8f, 0).Wait(0.8f, 0);

        static Script Named(string name)
        {
            switch (name)
            {
                case "gate1":   // idle, accelerate, full run, abrupt turnaround, run back, jumps, landing, idle
                    return new Script().Hold(1.6f, 0).Hold(1.8f, 1).Hold(1.2f, -1).Hold(0.6f, 0)
                        .Jump(1.1f, 0, 0.30f).Hold(0.5f, 0).Hold(0.6f, 1).Jump(1.2f, 1, 0.30f)
                        .Hold(0.4f, 1).Jump(0.9f, 1, 0.10f).Hold(1.0f, 0).Hold(0.8f, 0.45f).Hold(1.2f, 0);
                case "turns":
                    return new Script().Hold(0.6f, 0).Hold(1.2f, 1).Hold(1.0f, -1).Hold(1.0f, 1).Hold(0.8f, 0);
                case "jumps":
                    return new Script().Hold(0.6f, 0).Jump(1.2f, 0, 0.35f).Jump(1.0f, 0, 0.08f).Hold(0.4f, 1).Jump(1.3f, 1, 0.35f).Hold(0.8f, 0);
                default:
                    throw new ArgumentException("unknown capture script " + name);
            }
        }

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            string script = LaunchArgs.Value("ochre-script");
            dir = LaunchArgs.Value("ochre-capture");
            telemetryPath = LaunchArgs.Value("ochre-telemetry");
            perfPath = LaunchArgs.Value("ochre-perf");
            if (LaunchArgs.Web) { dir = null; telemetryPath = null; }            // a browser has no files to write
            if (perfPath != null)
            {
                // performance run: the scripted route in real time, uncapped, frame times measured; nothing is captured
                route = script == "gate2" ? Gate2(Body) : script == "camtest" ? CamTest(Body) : Margin(Body);
                Body.Input.Script = route;
                QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
                perfMotion = LaunchArgs.Has("ochre-perf-motion") && !LaunchArgs.Web;   // telemetry costs CPU: only when asked
                // development builds only: Unity's profiler written to a file for the whole route (tools: ProfileReport)
                if (Debug.isDebugBuild && LaunchArgs.Value("ochre-profile") is string prof && !LaunchArgs.Web)
                {
                    UnityEngine.Profiling.Profiler.maxUsedMemory = 256 * 1024 * 1024;
                    UnityEngine.Profiling.Profiler.logFile = prof;
                    UnityEngine.Profiling.Profiler.enableBinaryLog = true;
                    UnityEngine.Profiling.Profiler.enabled = true;
                }
                if (LaunchArgs.Has("ochre-perf-baseline"))                   // A/B: the same build without the polish layer
                {
                    foreach (var t in FindObjectsByType<TouchControls>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Destroy(t.gameObject);
                    foreach (var m in FindObjectsByType<PauseMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Destroy(m.gameObject);
                    foreach (var g in FindObjectsByType<InputGlyphTracker>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Destroy(g.gameObject);
                }
                if (perfMotion) log = new StringBuilder(Header);
                perf = new StringBuilder($"# gpu={SystemInfo.graphicsDeviceName}; api={SystemInfo.graphicsDeviceType}; cpu={SystemInfo.processorType}; " +
                                         $"screen={Screen.width}x{Screen.height}; unity={Application.unityVersion}\nframe,dt_ms,cpu_ms,gpu_ms,x,camx\n");
                return;
            }
            if (dir == null && telemetryPath != null)
            {
                log = new StringBuilder(Header);
                return;   // real input, real frame rate: just record what happens
            }
            if (dir == null) { enabled = false; return; }
            Directory.CreateDirectory(dir);
            if (script == "gate2" || script == "margin" || script == "camtest")
            {
                route = script == "gate2" ? Gate2(Body) : script == "camtest" ? CamTest(Body) : Margin(Body);
                Body.Input.Script = route;
                maxFrames = 60 * 150;   // upper bound; the capture ends one second after the route finishes
            }
            else
            {
                var s = Named(script ?? "gate1");
                Body.Input.Script = s;
                maxFrames = Mathf.CeilToInt(s.Length / 2f) + 30;
            }
            Time.captureFramerate = 60;
            QualitySettings.vSyncCount = 0;

            log = new StringBuilder(Header);
        }

        const string Header = "frame,x,y,vx,vy,phase,anim,drawing,facing,input,rx,visx,offset,mode,crouch,camx,camy,ortho,live,time\n";

        void OnApplicationQuit() { if (telemetryPath != null && dir == null && log != null) File.WriteAllText(telemetryPath, log.ToString()); }

        string perfPath; StringBuilder perf; int perfFrame; float perfDoneAt = -1f; bool perfMotion;
        readonly List<float> dts = new List<float>();

        /// <summary>The run in one line (the browser build prints it to the console as OCHRE_PERF {...}).</summary>
        string PerfSummary()
        {
            var d = dts.Count > 30 ? dts.GetRange(30, dts.Count - 30) : new List<float>(dts);
            d.Sort();
            float P(float q) => d.Count == 0 ? 0f : d[Mathf.Clamp((int)(q * (d.Count - 1)), 0, d.Count - 1)];
            float mean = 0f; foreach (var x in d) mean += x; mean /= Mathf.Max(1, d.Count);
            int over = 0; foreach (var x in d) if (x > 16.7f) over++;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return "{" + $"\"gpu\":\"{SystemInfo.graphicsDeviceName}\",\"api\":\"{SystemInfo.graphicsDeviceType}\",\"screen\":\"{Screen.width}x{Screen.height}\"," +
                   $"\"frames\":{d.Count},\"mean_ms\":{mean.ToString("0.00", ci)},\"p50_ms\":{P(0.5f).ToString("0.00", ci)},\"p95_ms\":{P(0.95f).ToString("0.00", ci)}," +
                   $"\"p99_ms\":{P(0.99f).ToString("0.00", ci)},\"max_ms\":{(d.Count > 0 ? d[d.Count - 1] : 0f).ToString("0.0", ci)},\"over_16_7\":{over}" + "}";
        }
        readonly FrameTiming[] timing = new FrameTiming[1];

        void Perf()
        {
            FrameTimingManager.CaptureFrameTimings();
            double cpu = -1, gpu = -1;
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0) { cpu = timing[0].cpuFrameTime; gpu = timing[0].gpuFrameTime; }
            dts.Add(Time.unscaledDeltaTime * 1000f);
            perf.Append(perfFrame++).Append(',').Append((Time.unscaledDeltaTime * 1000f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture))
                .Append(',').Append(cpu.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(gpu.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture))
                .Append(',').Append(Body.Position.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                .Append(',').Append(Camera.main != null ? Camera.main.transform.position.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "").Append('\n');
            if (perfMotion) { AppendTelemetry(); frame++; }
            if (route != null && route.Done && perfDoneAt < 0) perfDoneAt = Time.unscaledTime;
            if ((perfDoneAt >= 0 && Time.unscaledTime > perfDoneAt + 1f) || perfFrame > 60 * 300)
            {
                if (LaunchArgs.Web) { Debug.Log("OCHRE_PERF " + PerfSummary()); perf = null; return; }   // no files, no quit on the web
                File.WriteAllText(perfPath, perf.ToString());
                if (UnityEngine.Profiling.Profiler.enabled) { UnityEngine.Profiling.Profiler.enabled = false; UnityEngine.Profiling.Profiler.logFile = null; }
                // the same run's telemetry, where motion_gate.py --capture CHAR=DIR looks for it (no frames are captured)
                if (perfMotion)
                {
                    string runDir = Path.Combine(Path.GetDirectoryName(perfPath), Path.GetFileNameWithoutExtension(perfPath) + "_run");
                    Directory.CreateDirectory(runDir);
                    File.WriteAllText(Path.Combine(runDir, "telemetry.csv"), log.ToString());
                }
                Application.Quit();
            }
        }

        /// <summary>One telemetry row (the columns tools/qa/motion_gate.py reads for foot drift in the build).</summary>
        void AppendTelemetry()
        {
            var m = Body.Model;
            log.Append(frame).Append(',').Append(Body.Position.x.ToString("0.0000")).Append(',').Append(Body.Position.y.ToString("0.0000"))
               .Append(',').Append(m.Velocity.X.ToString("0.000")).Append(',').Append(m.Velocity.Y.ToString("0.000"))
               .Append(',').Append(m.Phase).Append(',').Append(Anim.Current).Append(',')
               .Append(Anim.CurrentDrawing != null && Anim.CurrentDrawing.Sprite != null ? Anim.CurrentDrawing.Sprite.name : "-")
               .Append(',').Append(Driver.VisualFacing).Append(',').Append(Body.LastInput.X.ToString("0.00"))
               .Append(',').Append(Body.RenderPosition.x.ToString("0.00000")).Append(',').Append(Anim.transform.position.x.ToString("0.00000"))
               .Append(',').Append(Driver.FootLockOffset.ToString("0.00000")).Append(',').Append(Driver.Mode).Append(',').Append(m.Crouching ? 1 : 0);
            var cam = Camera.main;
            if (cam != null)
            {
                var brain = cam.GetComponent<CinemachineBrain>();
                string live = brain != null && brain.ActiveVirtualCamera != null ? brain.ActiveVirtualCamera.Name : "-";
                if (brain != null && brain.IsBlending) live += "+blend";
                log.Append(',').Append(cam.transform.position.x.ToString("0.00000")).Append(',').Append(cam.transform.position.y.ToString("0.00000"))
                   .Append(',').Append(cam.orthographicSize.ToString("0.00000")).Append(',').Append(live);
            }
            else log.Append(",,,,");
            log.Append(',').Append(Time.unscaledTime.ToString("0.0000")).Append('\n');
        }

        void LateUpdate()
        {
            if (perf != null) { Perf(); return; }
            if (dir == null && telemetryPath == null) return;
            if (dir != null) ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"f{frame:D5}.png"));
            AppendTelemetry();
            if (dir == null)
            {
                frame++;
                if (frame % 120 == 0) File.WriteAllText(telemetryPath, log.ToString());
                return;
            }
            frame++;
            if (route != null && route.Done && doneAt < 0) doneAt = frame;
            if (frame >= maxFrames || (doneAt >= 0 && frame >= doneAt + 60))
            {
                File.WriteAllText(Path.Combine(dir, "telemetry.csv"), log.ToString());
                Application.Quit();
            }
        }
    }
}
