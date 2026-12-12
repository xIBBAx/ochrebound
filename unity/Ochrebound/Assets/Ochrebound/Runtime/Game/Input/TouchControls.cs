using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ochrebound.Game
{
    /// <summary>
    /// On-screen controls for phones and touch screens: walk left and right (bottom left), jump and look
    /// (bottom right), pause (top right), drawn as paper tabs. Shown on mobile browsers and on any device after a touch;
    /// multi-touch (walk and jump together). Runs before every other script each frame, so a tap is never missed or
    /// read twice.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class TouchControls : MonoBehaviour
    {
        [Serializable] public sealed class Pad { public SpriteRenderer Tab; public TextMeshPro Label; }
        public Pad Left, Right, Jump, Look, Pause;
        public Camera Cam;
        float lastTouch = -999f, alpha = -1f;

        Pad[] All => new[] { Left, Right, Jump, Look, Pause };

        void Start()
        {
            foreach (var pad in All) if (pad?.Label != null) Menu.TypeScale.World(pad.Label);
            SetAlpha(0f);
        }

        static bool Hit(Pad p, Vector2 w)
        {
            if (p == null || p.Tab == null) return false;
            // from the tab's own size and place (a switched-off renderer reports empty bounds); generous for thumbs
            var t = p.Tab.transform;
            var b = new Bounds(t.position, Vector3.Scale(p.Tab.sprite != null ? p.Tab.sprite.bounds.size : Vector3.one, t.lossyScale));
            b.Expand(new Vector3(0.18f, 0.18f, 10f));
            return b.Contains(new Vector3(w.x, w.y, b.center.z));
        }

        void Update()
        {
            TouchInput.ClearPresses();
            var ts = Touchscreen.current;
            float x = 0f; bool jumpHeld = false, any = false;
            if (ts != null && Cam != null)
            {
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed && !t.press.wasPressedThisFrame) continue;
                    any = true;
                    Vector2 w = Cam.ScreenToWorldPoint(t.position.ReadValue());
                    if (Hit(Left, w)) x -= 1f;
                    if (Hit(Right, w)) x += 1f;
                    if (Hit(Jump, w)) { jumpHeld = true; if (t.press.wasPressedThisFrame) TouchInput.JumpPressed = true; }
                    if (t.press.wasPressedThisFrame && Hit(Look, w)) TouchInput.InteractPressed = true;
                    if (t.press.wasPressedThisFrame && Hit(Pause, w)) TouchInput.PausePressed = true;
                    // a tap on the street itself, no tab under it: a stitch toward it (the thimbles)
                    if (t.press.wasPressedThisFrame && !Hit(Left, w) && !Hit(Right, w) && !Hit(Jump, w) && !Hit(Look, w) && !Hit(Pause, w))
                    { TouchInput.StitchPressed = true; TouchInput.StitchX = w.x; }
                }
            }
            if (any) lastTouch = Time.unscaledTime;
            bool show = Application.isMobilePlatform || Time.unscaledTime - lastTouch < 30f;
            TouchInput.Active = show;
            TouchInput.X = Mathf.Clamp(x, -1f, 1f); TouchInput.JumpHeld = jumpHeld;
            float target = show ? (PlayerInput2D.Blocked ? 0.35f : 0.9f) : 0f;
            if (!Mathf.Approximately(alpha, target)) SetAlpha(Mathf.MoveTowards(Mathf.Max(alpha, 0f), target, Time.unscaledDeltaTime * 4f));
        }

        void SetAlpha(float a)
        {
            alpha = a;
            foreach (var p in All)
            {
                if (p == null) continue;
                bool on = a > 0.001f;                             // hidden tabs are switched off, not drawn at zero
                if (p.Tab != null) { if (p.Tab.gameObject.activeSelf != on) p.Tab.gameObject.SetActive(on); var c = p.Tab.color; c.a = a; p.Tab.color = c; }
                if (p.Label != null) { if (p.Label.gameObject.activeSelf != on) p.Label.gameObject.SetActive(on); p.Label.alpha = a; }
            }
        }

        public bool Touches(Vector2 world)
        {
            foreach (var p in All) if (TouchInput.Active && Hit(p, world)) return true;
            return false;
        }
    }
}
