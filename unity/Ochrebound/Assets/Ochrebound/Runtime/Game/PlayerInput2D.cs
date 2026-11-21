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
        // Input locks: anything that takes the controls (the Atelier, a cinematic) holds a lock; the body stands still
        // while any lock is held, and for a short quarantine after the last one is released, so a key held through a
        // cinematic does not throw the character the moment play resumes.
        static readonly System.Collections.Generic.HashSet<object> locks = new System.Collections.Generic.HashSet<object>();
        static float quarantineUntil = -1f;
        public static bool Blocked => locks.Count > 0 || Time.time < quarantineUntil;
        public static void Lock(object owner) => locks.Add(owner);
        public static void Unlock(object owner, float quarantine = 0f)
        {
            if (locks.Remove(owner) && quarantine > 0f) quarantineUntil = Mathf.Max(quarantineUntil, Time.time + quarantine);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { locks.Clear(); quarantineUntil = -1f; }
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
