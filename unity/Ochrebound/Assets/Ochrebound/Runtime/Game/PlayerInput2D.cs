using Ochrebound.Core.Movement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ochrebound.Game
{
    /// <summary>Keyboard and controller, read every rendered frame and latched for the next fixed step,
    /// so a press is never lost between physics steps. Scripted input replaces it for captures and tests.</summary>
    public sealed class PlayerInput2D : MonoBehaviour
    {
        public interface IScript { MoveInput Sample(int step); }
        public IScript Script;
        public static bool Blocked;   // a panel (the Atelier) is open: the body stands still
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Blocked = false; }
        InputAction move, jump, crouch;
        bool jumpLatched;
        int step;

        void OnEnable()
        {
            move = new InputAction("move", InputActionType.Value);
            move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick/x");
            move.AddBinding("<Gamepad>/dpad/x");
            jump = new InputAction("jump", InputActionType.Button);
            jump.AddBinding("<Keyboard>/space");
            jump.AddBinding("<Keyboard>/w");
            jump.AddBinding("<Keyboard>/upArrow");
            jump.AddBinding("<Gamepad>/buttonSouth");
            crouch = new InputAction("crouch", InputActionType.Button);   // tuck down
            crouch.AddBinding("<Keyboard>/s");
            crouch.AddBinding("<Keyboard>/downArrow");
            crouch.AddBinding("<Keyboard>/leftCtrl");
            crouch.AddBinding("<Gamepad>/dpad/down");
            crouch.AddBinding("<Gamepad>/buttonEast");
            move.Enable();
            jump.Enable();
            crouch.Enable();
        }

        void OnDisable() { move?.Disable(); jump?.Disable(); crouch?.Disable(); }

        void Update()
        {
            if (Script == null && jump.WasPressedThisFrame()) jumpLatched = true;
        }

        /// <summary>Called once per fixed step by the controller.</summary>
        public MoveInput Consume()
        {
            MoveInput m;
            if (Script != null) m = Script.Sample(step);
            else if (Blocked) { m = default; jumpLatched = false; }
            else
            {
                float x = move.ReadValue<float>();
                if (Mathf.Abs(x) < 0.2f) x = 0f; // dead zone
                bool stickDown = Gamepad.current != null && Gamepad.current.leftStick.ReadValue().y < -0.6f
                                 && Mathf.Abs(Gamepad.current.leftStick.ReadValue().x) < 0.7f;
                m = new MoveInput { X = x, JumpPressed = jumpLatched || jump.WasPressedThisFrame(), JumpHeld = jump.IsPressed(),
                                    Crouch = crouch.IsPressed() || stickDown };
                jumpLatched = false;
            }
            step++;
            return m;
        }
    }
}
