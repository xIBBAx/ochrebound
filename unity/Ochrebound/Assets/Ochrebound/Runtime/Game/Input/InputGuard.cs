using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Ochrebound.Game
{
    /// <summary>
    /// Keeps the engine's idea of the keyboard honest (audit OB-01: Ishia stayed tucked down after S was let go).
    ///  * Focus lost (another window, a browser dialog, the tab hidden): every key and button is released at once, so a
    ///    key-up the game never saw cannot leave a key held. The next real key-down presses it again.
    ///  * On the web the page also tracks which play keys are physically down (OchreSync.jslib). When the engine still
    ///    holds a key the browser has seen go up, for more than a few frames, only that key is released (a held run key is
    ///    never dropped).
    ///  * While the tab is hidden the town's sound pauses with it (AudioPause), and resumes with the tab.
    /// Runs before everything that reads input.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class InputGuard : MonoBehaviour
    {
        static InputGuard instance;
        public static int StaleReleases { get; private set; }
        public static int FocusResets { get; private set; }
        int seenFocusLost, resetFrame = -1;
        readonly Dictionary<Key, int> staleFrames = new Dictionary<Key, int>(Tracked.Length);

        // the bit each play key has in the page's mask (must match OchreSync.jslib)
        static readonly (Key key, int bit)[] Tracked =
        {
            (Key.A, 1), (Key.D, 2), (Key.LeftArrow, 4), (Key.RightArrow, 8), (Key.Space, 16), (Key.W, 32), (Key.UpArrow, 64),
            (Key.S, 128), (Key.DownArrow, 256), (Key.LeftCtrl, 512), (Key.E, 1024), (Key.Escape, 2048), (Key.RightCtrl, 4096), (Key.Enter, 8192),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; StaleReleases = 0; FocusResets = 0; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Input guard") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<InputGuard>();
        }

        void Start()
        {
            seenFocusLost = WebSync.FocusLostCount;
        }
        void OnDestroy() { AudioPause.Set(this, false); if (instance == this) instance = null; }

        void OnApplicationFocus(bool focus) { if (!focus) ReleaseAll("focus lost"); }
        void OnApplicationPause(bool paused) { if (paused) ReleaseAll("paused"); }
        void OnApplicationQuit() { InputTrace.Flush(); }

        /// <summary>Called by the host web page on window blur / tab hide so keys never stick across focus transitions.</summary>
        public static void TriggerFocusReset(string why) { if (instance != null) instance.ReleaseAll(why); else PlayerInput2D.ClearAll(); }

        bool toldFirstFrame;

#if UNITY_WEBGL && !UNITY_EDITOR
        bool pointerPrepared;

        // A stationary first click otherwise creates the UI module's pointer state
        // and resolves its position bindings during the match cut. Initialise only
        // an untouched Unity position channel, off the paper and back. No mouse
        // warp, DOM event, button, scroll or delta, and no write over real input.
        void PreparePointer()
        {
            if (pointerPrepared || !Menu.TitleWindow.Active) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            pointerPrepared = true;
            if (mouse.position.ReadValue() != Vector2.zero || mouse.press.isPressed) return;
            InputState.Change(mouse.position, -Vector2.one);
            InputState.Change(mouse.position, Vector2.zero);
        }
#endif

        void Update()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!toldFirstFrame) PreparePointer();
#endif
            // the host page keeps its loader up until the game has really drawn (no black canvas between them, OB-21)
            if (!toldFirstFrame && Time.frameCount > 3) { toldFirstFrame = true; WebSync.FirstFrame(); }
            if (WebSync.FocusLostCount != seenFocusLost) ReleaseAll("page lost focus");
            AudioPause.Set(this, WebSync.PageHidden);
            int mask = WebSync.BrowserKeys;
            var kb = Keyboard.current;
            if (mask < 0 || kb == null) return;
            List<Key> stale = null;
            foreach (var (key, bit) in Tracked)
            {
                bool engine = kb[key].isPressed, browser = (mask & bit) != 0;
                if (engine && !browser)
                {
                    staleFrames.TryGetValue(key, out int n);
                    staleFrames[key] = ++n;
                    if (n >= 4) (stale ??= new List<Key>()).Add(key);     // a key-up is delivered within a frame or two
                }
                else staleFrames.Remove(key);
            }
            if (stale == null) return;
            var state = new KeyboardState();
            foreach (var k in kb.allKeys) if (k.isPressed && !stale.Contains(k.keyCode)) state.Set(k.keyCode, true);
            InputSystem.QueueStateEvent(kb, state);
            foreach (var k in stale) staleFrames.Remove(k);
            StaleReleases += stale.Count;
            InputTrace.Note("released keys the browser saw go up: " + string.Join(",", stale));
        }

        void ReleaseAll(string why)
        {
            // A window blur can arrive through PageBlur, OnApplicationFocus and the
            // numeric web bridge. Acknowledge it here, before resetting any devices.
            int serial = WebSync.FocusLostCount;
            if (LaunchArgs.Web && resetFrame == Time.frameCount && serial == seenFocusLost) return;
            seenFocusLost = serial;
            resetFrame = Time.frameCount;
            FocusResets++;
            if (Keyboard.current != null) InputSystem.ResetDevice(Keyboard.current);
            for (int i = 0; i < Gamepad.all.Count; i++) if (Gamepad.all[i] != null) InputSystem.ResetDevice(Gamepad.all[i]);
            if (Touchscreen.current != null) InputSystem.ResetDevice(Touchscreen.current);
            TouchInput.X = 0f; TouchInput.JumpHeld = false; TouchInput.ClearPresses();
            PlayerInput2D.ClearAll();
            staleFrames.Clear();
            if (InputTrace.On) InputTrace.Note("released every key: " + why);
        }
    }

    /// <summary>Sound pauses while anything asks for it (the pause menu, a hidden tab), and only then.</summary>
    public static class AudioPause
    {
        static readonly HashSet<object> owners = new HashSet<object>();
        public static void Set(object owner, bool paused)
        {
            bool changed = paused ? owners.Add(owner) : owners.Remove(owner);
            if (changed) AudioListener.pause = owners.Count > 0;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { owners.Clear(); }
    }
}
