using UnityEngine;
using UnityEngine.InputSystem;

namespace Ochrebound.Game
{
    /// <summary>
    /// A small readout for acceptance footage (motion steer, 22 Nov): the keys held, the signed horizontal and vertical
    /// velocity, facing, ground phase, jumps and landings so far, headroom and crouch, the clip and drawing on screen,
    /// and the simulation step. Only with -ochre-overlay on the desktop or ?ochre-overlay in a browser; never otherwise.
    /// </summary>
    public sealed class MotionOverlay : MonoBehaviour
    {
        static MotionOverlay instance;
        GUIStyle style; PlatformerController body; CharacterAnimationDriver driver; FrameAnimator anim;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null || !LaunchArgs.Has("ochre-overlay")) return;
            var go = new GameObject("Motion overlay"); DontDestroyOnLoad(go);
            instance = go.AddComponent<MotionOverlay>();
        }

        void OnGUI()
        {
            if (body == null) { body = FindAnyObjectByType<PlatformerController>(); driver = FindAnyObjectByType<CharacterAnimationDriver>(); anim = driver != null ? driver.Anim : null; }
            if (body == null || body.Model == null) return;
            if (style == null) { style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 52), richText = true }; style.normal.textColor = Color.white; }
            var kb = Keyboard.current; var m = body.Model; var i = body.LastInput;
            string keys = kb == null ? "-" :
                $"{(kb.aKey.isPressed || kb.leftArrowKey.isPressed ? "←" : "·")}{(kb.dKey.isPressed || kb.rightArrowKey.isPressed ? "→" : "·")} " +
                $"{(kb.spaceKey.isPressed || kb.wKey.isPressed || kb.upArrowKey.isPressed ? "JUMP" : "jump")} {(kb.sKey.isPressed || kb.downArrowKey.isPressed ? "TUCK" : "tuck")}";
            string txt =
                $"keys {keys}   input x {i.X:+0.00;-0.00; 0.00}\n" +
                $"vx {m.Velocity.X:+0.00;-0.00; 0.00} m/s   vy {m.Velocity.Y:+0.00;-0.00; 0.00} m/s   facing {(m.Facing > 0 ? "right" : "left")}\n" +
                $"{m.Phase}{(m.Crouching ? "  tucked" : "")}{(m.Skidding ? "  skid" : "")}   jumps {m.JumpCount}  landings {m.LandCount}   headroom {(body.Contacts.Headroom ? 1 : 0)}\n" +
                $"clip {(driver != null ? driver.Mode : "-")}  drawing {(anim != null && anim.CurrentDrawing != null && anim.CurrentDrawing.Sprite != null ? anim.CurrentDrawing.Sprite.name : "-")}   step {body.Steps}   x {body.Position.x:0.00}";
            var r = new Rect(12, Screen.height - style.fontSize * 5.6f - 12, Screen.width * 0.62f, style.fontSize * 5.6f);
            GUI.color = new Color(0, 0, 0, 0.55f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 8, r.y + 4, r.width - 16, r.height - 8), txt, style);
        }
    }
}
