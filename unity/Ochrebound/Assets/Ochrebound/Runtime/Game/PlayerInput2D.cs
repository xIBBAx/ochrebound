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
        bool jumpLatched, jumpHeld;
        float moveX;
        int step;

        void OnEnable() { GameControls.Ensure(); }

        void Update()
        {
            if (Script != null) return;
            if (GameControls.Jump.WasPressedThisFrame() || TouchInput.JumpPressed) jumpLatched = true;
            // the stick and the held jump are sampled here, once a frame, right after the Input System's own update; the
            // fixed steps read this sample. Reading the actions inside FixedUpdate read the state between the Input
            // System's updates (its read-value cache flags exactly that: "cached unprocessed value unexpectedly became
            // outdated", found by LiveStreetTests 28 Nov 2026). The latency is the same: its update runs after FixedUpdate.
            moveX = GameControls.Move.ReadValue<float>();
            jumpHeld = GameControls.Jump.IsPressed();
        }

        /// <summary>Called once per fixed step by the controller.</summary>
        public MoveInput Consume()
        {
            MoveInput m;
            if (Script != null) m = Script.Sample(step);
            else if (Blocked) { m = default; jumpLatched = false; }
            else
            {
                float x = moveX;
                if (TouchInput.Active && Mathf.Abs(TouchInput.X) > 0.01f) x = TouchInput.X;
                if (Mathf.Abs(x) < 0.2f) x = 0f; // dead zone
                m = new MoveInput { X = x, JumpPressed = jumpLatched, JumpHeld = jumpHeld || TouchInput.JumpHeld };
                jumpLatched = false;
            }
            step++;
            return m;
        }
    }
}
