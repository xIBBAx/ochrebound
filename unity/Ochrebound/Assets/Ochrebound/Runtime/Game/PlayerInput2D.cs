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
        bool jumpLatched;
        int step;

        void OnEnable() { GameControls.Ensure(); }

        void Update()
        {
            if (Script == null && (GameControls.Jump.WasPressedThisFrame() || TouchInput.JumpPressed)) jumpLatched = true;
        }

        /// <summary>Called once per fixed step by the controller.</summary>
        public MoveInput Consume()
        {
            MoveInput m;
            if (Script != null) m = Script.Sample(step);
            else if (Blocked) { m = default; jumpLatched = false; }
            else
            {
                float x = GameControls.Move.ReadValue<float>();
                if (TouchInput.Active && Mathf.Abs(TouchInput.X) > 0.01f) x = TouchInput.X;
                if (Mathf.Abs(x) < 0.2f) x = 0f; // dead zone
                bool stickDown = Gamepad.current != null && Gamepad.current.leftStick.ReadValue().y < -0.6f
                                 && Mathf.Abs(Gamepad.current.leftStick.ReadValue().x) < 0.7f;
                m = new MoveInput { X = x, JumpPressed = jumpLatched || GameControls.Jump.WasPressedThisFrame(), JumpHeld = GameControls.Jump.IsPressed() || TouchInput.JumpHeld,
                                    Crouch = GameControls.Crouch.IsPressed() || stickDown || TouchInput.Crouch };
                jumpLatched = false;
            }
            step++;
            return m;
        }
    }
}
