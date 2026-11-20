using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Ochrebound.Core.Movement;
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
        string dir;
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
            .RunTo(29.6f, 1).Jump(1, 0.30f).Wait(0.25f, 1).Wait(1.2f, 0).Wait(0.8f, 0.45f).Wait(1.0f, 0);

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
            string script = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-ochre-capture") dir = args[i + 1];
                if (args[i] == "-ochre-script") script = args[i + 1];
            }
            if (dir == null) { enabled = false; return; }
            Directory.CreateDirectory(dir);
            if (script == "gate2")
            {
                route = Gate2(Body);
                Body.Input.Script = route;
                maxFrames = 60 * 40;   // upper bound; the capture ends one second after the route finishes
            }
            else
            {
                var s = Named(script ?? "gate1");
                Body.Input.Script = s;
                maxFrames = Mathf.CeilToInt(s.Length / 2f) + 30;
            }
            Time.captureFramerate = 60;
            QualitySettings.vSyncCount = 0;
            log = new StringBuilder("frame,x,y,vx,vy,phase,anim,drawing,facing,input\n");
        }

        void LateUpdate()
        {
            if (dir == null) return;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"f{frame:D5}.png"));
            var m = Body.Model;
            log.Append(frame).Append(',').Append(Body.Position.x.ToString("0.0000")).Append(',').Append(Body.Position.y.ToString("0.0000"))
               .Append(',').Append(m.Velocity.X.ToString("0.000")).Append(',').Append(m.Velocity.Y.ToString("0.000"))
               .Append(',').Append(m.Phase).Append(',').Append(Anim.Current).Append(',')
               .Append(Anim.CurrentDrawing != null && Anim.CurrentDrawing.Sprite != null ? Anim.CurrentDrawing.Sprite.name : "-")
               .Append(',').Append(Driver.VisualFacing).Append(',').Append(Body.LastInput.X.ToString("0.00")).Append('\n');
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
