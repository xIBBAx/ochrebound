using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ochrebound.Game
{
    /// <summary>
    /// A per-step record of input and the body (audit OB-01), switched on with -ochre-input-trace [FILE] on the desktop
    /// or ?ochre-input-trace on the web (lines go to the browser console as OCHRE_INPUT ...). One line whenever anything
    /// in it changes, plus a heartbeat each second: the raw keys, what the Input System actions say, what the body was
    /// given (LastInput), the headroom probe and what blocked it, and the movement model's crouch and phase. Splits a
    /// lost key-up (raw key still down) from a false standing check (Headroom false with nothing overhead).
    /// </summary>
    public static class InputTrace
    {
        static bool? on;
        static string file;
        static readonly StringBuilder log = new StringBuilder();
        static string last;
        static float lastBeat;
        public static bool On
        {
            get
            {
                if (on == null) { on = LaunchArgs.Has("ochre-input-trace"); file = LaunchArgs.Value("ochre-input-trace"); if (file == "1" || LaunchArgs.Web) file = null; }
                return on.Value;
            }
        }

        public static void Step(PlatformerController b)
        {
            if (!On) return;
            var kb = Keyboard.current;
            string raw = kb == null ? "-" :
                $"{(kb.aKey.isPressed ? "A" : "")}{(kb.dKey.isPressed ? "D" : "")}{(kb.leftArrowKey.isPressed ? "<" : "")}{(kb.rightArrowKey.isPressed ? ">" : "")}" +
                $"{(kb.sKey.isPressed ? "S" : "")}{(kb.downArrowKey.isPressed ? "v" : "")}{(kb.leftCtrlKey.isPressed ? "^" : "")}{(kb.spaceKey.isPressed ? "_" : "")}{(kb.wKey.isPressed ? "W" : "")}{(kb.upArrowKey.isPressed ? "u" : "")}";
            var m = b.Model; var c = b.Contacts; var i = b.LastInput;
            string s = $"raw={raw} page={WebSync.BrowserKeys} act[crouch={(GameControls.Crouch.IsPressed() ? 1 : 0)} jump={(GameControls.Jump.IsPressed() ? 1 : 0)} move={GameControls.Move.ReadValue<float>():0.##}]" +
                       $" in[x={i.X:0.##} c={(i.Crouch ? 1 : 0)} jp={(i.JumpPressed ? 1 : 0)} jh={(i.JumpHeld ? 1 : 0)}] headroom={(c.Headroom ? 1 : 0)} blocker={b.HeadroomBlocker ?? "-"}" +
                       $" crouching={(m.Crouching ? 1 : 0)} phase={m.Phase} grounded={(c.Grounded ? 1 : 0)} blocked={(PlayerInput2D.Blocked ? 1 : 0)}";
            if (s == last && Time.time - lastBeat < 1f) return;
            if (i.JumpPressed || m.JumpedThisStep) s += m.JumpedThisStep ? " JUMPED" : " jump-refused";
            last = s; lastBeat = Time.time;
            Write($"t={Time.time:0.000} step={b.Steps} x={b.Position.x:0.00} y={b.Position.y:0.000} {s}");
        }

        public static void Note(string s) { if (On) Write($"t={Time.time:0.000} note {s}"); }

        static void Write(string line)
        {
            if (file == null) { WebSync.Log("OCHRE_INPUT " + line); return; }
            log.Append(line).Append('\n');
            if (log.Length > 4096) Flush();
        }

        public static void Flush()
        {
            if (file == null || log.Length == 0) return;
            try { System.IO.File.AppendAllText(file, log.ToString()); } catch { }
            log.Clear();
        }
    }
}
