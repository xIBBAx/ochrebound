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
        static readonly System.Collections.Generic.List<PlayerInput2D> active = new System.Collections.Generic.List<PlayerInput2D>();
        static float quarantineUntil = -1f;
        public static bool Blocked
        {
            get
            {
                if (locks.Count > 0)
                {
                    locks.RemoveWhere(o => o == null || (o is UnityEngine.Object uo && uo == null));
                    if (locks.Count > 0) return true;
                }
                return Time.time < quarantineUntil;
            }
        }
        /// <summary>A lock is held now (the short quarantine after the last one is released aside).</summary>
        public static bool Locked
        {
            get
            {
                locks.RemoveWhere(o => o == null || (o is UnityEngine.Object uo && uo == null));
                return locks.Count > 0;
            }
        }
        public static void Lock(object owner) { if (owner != null) locks.Add(owner); }
        public static void Unlock(object owner, float quarantine = 0f)
        {
            if (locks.Remove(owner) && quarantine > 0f) quarantineUntil = Mathf.Max(quarantineUntil, Time.time + quarantine);
        }
        public static void ClearAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var p = active[i];
                if (p == null) { active.RemoveAt(i); continue; }
                p.ClearLocal();
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { locks.Clear(); active.Clear(); quarantineUntil = -1f; }
        bool jumpLatched, jumpHeld;
        float moveX;
        int step;

        void ClearLocal() { moveX = 0f; jumpHeld = false; jumpLatched = false; }

        void OnEnable() { GameControls.Ensure(); if (!active.Contains(this)) active.Add(this); }
        void OnDisable() { active.Remove(this); ClearLocal(); }
        void OnApplicationFocus(bool focus) { if (!focus) ClearLocal(); }
        void OnApplicationPause(bool paused) { if (paused) ClearLocal(); }

        void Update()
        {
            if (Script != null) return;
            if (Blocked || Time.timeScale <= 0f) { ClearLocal(); return; }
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
