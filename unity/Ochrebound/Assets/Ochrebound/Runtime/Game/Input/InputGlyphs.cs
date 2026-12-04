using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

namespace Ochrebound.Game
{
    /// <summary>
    /// Which device the player is using (keyboard and mouse, a controller, or touch), so every prompt shows only the keys
    /// for that device: "Enter" or "A" (or "Cross" on a PlayStation pad), never both at once. Tokens like {confirm} in a
    /// prompt resolve through here; the Controls page's rebinding shows up in the prompts at once.
    /// </summary>
    public static class InputGlyphs
    {
        public enum Scheme { Keyboard, Gamepad, Touch }
        public static Scheme Current { get; private set; } = Scheme.Keyboard;
        public static bool PlayStation { get; private set; }
        public static event Action Changed;

        public static void Use(Scheme s, bool playStation = false)
        {
            if (s == Current && playStation == PlayStation) return;
            Current = s; PlayStation = playStation; Changed?.Invoke();
        }

        public static string Pad(string path)
        {
            bool ps = PlayStation;
            if (path.EndsWith("buttonSouth")) return ps ? "Cross" : "A";
            if (path.EndsWith("buttonEast")) return ps ? "Circle" : "B";
            if (path.EndsWith("buttonWest")) return ps ? "Square" : "X";
            if (path.EndsWith("buttonNorth")) return ps ? "Triangle" : "Y";
            if (path.EndsWith("rightShoulder")) return ps ? "R1" : "RB";
            if (path.EndsWith("leftShoulder")) return ps ? "L1" : "LB";
            if (path.EndsWith("start")) return ps ? "Options" : "Start";
            if (path.Contains("dpad")) return "D-pad";
            if (path.Contains("leftStick")) return "Left stick";
            return path.Substring(path.LastIndexOf('/') + 1);
        }

        /// <summary>The words for one token on the current device.</summary>
        public static string Token(string name)
        {
            bool pad = Current == Scheme.Gamepad, touch = Current == Scheme.Touch;
            switch (name)
            {
                case "confirm": return touch ? "Tap" : pad ? Pad("buttonSouth") : "Enter";
                case "back": return touch ? "Tap outside" : pad ? Pad("buttonEast") : "Esc";
                case "atelier": return touch ? "Tap the slip" : pad ? Pad("buttonNorth") : "W";
                case "choose": return touch ? "Tap a name" : pad ? "D-pad" : "Left / Right";
                case "nav": return pad ? "D-pad" : "↑ ↓";
                case "pause": return touch ? "Pause" : pad ? Pad("start") : "Esc";
                case "skip": return touch ? "Hold a finger" : pad ? Pad("buttonEast") : "Esc";
                case "interact": return touch ? "Look" : pad ? GameControls.PadName(GameControls.Interact) : GameControls.KeyShort("interact");
                case "jump": return touch ? "Jump" : pad ? GameControls.PadName(GameControls.Jump) : GameControls.KeyShort("jump");
                case "climb": return touch ? "Climb" : pad ? GameControls.PadName(GameControls.Climb) : GameControls.KeyShort("climb");
                case "descend": return touch ? "Back" : pad ? GameControls.PadName(GameControls.Descend) : GameControls.KeyShort("descend");
                case "stitch": return touch ? "Stitch" : pad ? GameControls.PadName(GameControls.Stitch) : GameControls.KeyShort("stitch");
                case "rest": return GameControls.KeyShort("rest");
                case "beckon": return GameControls.KeyShort("beckon");
                case "hour": return GameControls.KeyShort("hour");
                case "viewfinder": return GameControls.KeyShort("viewfinder");
                case "ledger": return GameControls.KeyShort("ledger");
                case "postcard": return pad ? GameControls.PadName(GameControls.Postcard) : GameControls.KeyShort("postcard");
            }
            return name;
        }

        public static string Resolve(string template)
        {
            if (string.IsNullOrEmpty(template)) return template;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < template.Length; i++)
            {
                if (template[i] == '{')
                {
                    int j = template.IndexOf('}', i);
                    if (j > i) { sb.Append(Token(template.Substring(i + 1, j - i - 1))); i = j; continue; }
                }
                sb.Append(template[i]);
            }
            return sb.ToString();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (UnityEngine.Object.FindAnyObjectByType<InputGlyphTracker>() != null) return;
            var go = new GameObject("Input glyphs") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<InputGlyphTracker>();
        }

        internal static void Poll()
        {
            var k = Keyboard.current; var m = Mouse.current; var g = Gamepad.current; var t = Touchscreen.current;
            if (k != null && k.anyKey.wasPressedThisFrame) Use(Scheme.Keyboard);
            else if (m != null && (m.leftButton.wasPressedThisFrame || m.delta.ReadValue().sqrMagnitude > 400f)) Use(Scheme.Keyboard);
            else if (g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame
                                   || g.startButton.wasPressedThisFrame || g.leftStick.ReadValue().sqrMagnitude > 0.36f || g.dpad.ReadValue().sqrMagnitude > 0.5f))
                Use(Scheme.Gamepad, g is DualShockGamepad);
            else if (t != null && t.primaryTouch.press.wasPressedThisFrame) Use(Scheme.Touch);
        }
    }
}
