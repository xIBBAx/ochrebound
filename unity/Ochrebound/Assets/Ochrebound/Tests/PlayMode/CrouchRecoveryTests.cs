using System.Collections;
using NUnit.Framework;
using Ochrebound.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ochrebound.Tests
{
    /// <summary>
    /// Audit OB-01 (Ishia stayed tucked down after S was let go, and Space did nothing), in the real Sunlit Margin with real
    /// key events from the Input System's test fixture, for both travellers: on the same flat paving, at the dyer and at
    /// the Presshouse, ten holds and releases per crouch key; every release stands her up and the next Space jumps.
    /// A real low ceiling still keeps the tuck (and refuses the jump) until there is room; landing with the key held lands
    /// tucked and the release stands; a focus loss mid-hold releases the key. Nothing is recorded; no save is written
    /// (no token lies on the tested ground).
    /// </summary>
    public class CrouchRecoveryTests : InputTestFixture
    {
        Keyboard kb; string savedChar;

        public override void Setup()
        {
            base.Setup();
            kb = InputSystem.AddDevice<Keyboard>();
            GameControls.Ensure();
            Time.captureDeltaTime = 1f / 60f;
            savedChar = PlayerPrefs.GetString(CharacterRoster.PrefKey, "ishia");
            PlayerPrefs.SetInt("ochre.opening", 0);
        }

        public override void TearDown()
        {
            Time.captureDeltaTime = 0f; Time.timeScale = 1f;
            PlayerPrefs.SetString(CharacterRoster.PrefKey, savedChar);
            PlayerPrefs.DeleteKey("ochre.opening");
            base.TearDown();
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Hold(ButtonControl key, int frames)
        {
            Press(key, queueEventOnly: true); yield return Frames(frames);
            Release(key, queueEventOnly: true); yield return null;
        }

        IEnumerator Margin(string who)
        {
            PlayerPrefs.SetString(CharacterRoster.PrefKey, who);
            SceneManager.LoadScene("SunlitMargin");
            yield return Frames(3);
            for (int i = 0; i < 120 && PlayerInput2D.Blocked; i++) yield return null;
            GameControls.Ensure();          // the scene's settings re-apply the bindings; resolve them against the test keyboard
            yield return null;
        }

        static PlatformerController Body() => Object.FindAnyObjectByType<PlatformerController>();

        static string State(PlatformerController b) =>
            $"[blocked {PlayerInput2D.Blocked}, input {(b.Input != null ? (b.Input.Script != null ? "scripted" : "live") : "none")}, last c={b.LastInput.Crouch} jp={b.LastInput.JumpPressed}, " +
            $"act crouch={GameControls.Crouch.IsPressed()} jump={GameControls.Jump.IsPressed()} enabled={GameControls.Map.enabled}, kb current={(Keyboard.current != null ? Keyboard.current.deviceId : -1)}, " +
            $"phase {b.Model.Phase}, grounded {b.Contacts.Grounded}, headroom {b.Contacts.Headroom}, steps {b.Steps}, y {b.Position.y:0.000}, " +
            $"crouch controls [{string.Join(",", System.Linq.Enumerable.Select(GameControls.Crouch.controls, c => c.path))}] enabled {GameControls.Crouch.enabled} phase {GameControls.Crouch.phase}, " +
            $"interact controls [{string.Join(",", System.Linq.Enumerable.Select(GameControls.Interact.controls, c => c.path))}], devices {InputSystem.devices.Count}, " +
            $"kb enabled {(Keyboard.current != null && Keyboard.current.enabled)}, bg {InputSystem.settings.backgroundBehavior}, " +
            $"guard resets {InputGuard.FocusResets} stale {InputGuard.StaleReleases}, s raw {(Keyboard.current != null && Keyboard.current.sKey.isPressed)}, frame {Time.frameCount}, focused {Application.isFocused}]";

        IEnumerator StandAt(PlatformerController b, float x, float y = 0f)
        {
            b.Teleport(new Vector2(x, y + 0.02f));
            b.Model.Velocity = default;
            yield return Frames(20);
            Assert.That(b.Contacts.Grounded, Is.True, $"grounded at x {x}");
        }

        /// <summary>Hold the key, let go, wait a beat: standing. Space: a jump.</summary>
        IEnumerator Trial(PlatformerController b, ButtonControl key, string where, int n)
        {
            Press(key, queueEventOnly: true);
            bool tucked = false;
            for (int i = 0; i < 18; i++) { yield return null; tucked |= b.Model.Crouching; }
            Assert.That(tucked, Is.True, $"{where}, {key.name} trial {n}: holding the key tucks down {State(b)}");
            Release(key, queueEventOnly: true); yield return null;
            yield return Frames(6);
            Assert.That(b.Model.Crouching, Is.False, $"{where}, {key.name} trial {n}: stands after the release (headroom {b.Contacts.Headroom}, blocker {b.HeadroomBlocker ?? "none"}, key still down {key.isPressed})");
            int jumps = b.Model.JumpCount;
            yield return Hold(kb.spaceKey, 4);
            Assert.That(b.Model.JumpCount, Is.EqualTo(jumps + 1), $"{where}, {key.name} trial {n}: Space jumps after standing {State(b)}");
            for (int i = 0; i < 180 && !(b.Contacts.Grounded && b.Model.Phase == Ochrebound.Core.Movement.MovePhase.Grounded); i++) yield return null;
            yield return Frames(8);
        }

        IEnumerator TenTrialsEverywhere(string who)
        {
            yield return Margin(who);
            var b = Body();
            Assert.That(b, Is.Not.Null);
            foreach (var (where, x) in new[] { ("flat paving", 3.0f), ("the dyer", 6.3f), ("the Presshouse", 13.6f) })
                foreach (var key in new[] { kb.sKey, kb.downArrowKey })
                {
                    yield return StandAt(b, x);
                    for (int n = 1; n <= 10; n++)
                    {
                        // run right, let go, then tuck (the audit's sequence), every other trial
                        if (n % 2 == 0) { yield return Hold(kb.dKey, 20); yield return Frames(2); }
                        yield return Trial(b, key, $"{who} at {where}", n);
                        b.Teleport(new Vector2(x, b.Position.y)); yield return Frames(4);
                    }
                }
        }

        [UnityTest] public IEnumerator IshiaStandsAfterEveryRelease() => TenTrialsEverywhere("ishia");
        [UnityTest] public IEnumerator KaiStandsAfterEveryRelease() => TenTrialsEverywhere("kai");

        /// <summary>The root cause, measured on the real paving: the old standing check (the whole standing box, from 2 cm
        /// above the feet) is decided by Box2D's ~1 cm contact skin on the floor and on the query box, so a traveller standing
        /// on the market terrace at slightly different heights gets different answers ("no headroom" with nothing above).
        /// The new check asks only about the space above the tucked body.</summary>
        [UnityTest]
        public IEnumerator TheOldStandingCheckTouchedTheFloorTheNewOneDoesNot()
        {
            yield return Margin("ishia");
            var b = Body();
            int mask = 1 << 8;
            var stand = b.BoxSize - new Vector2(0.02f, 0.02f);
            int oldHits = 0, newHits = 0, samples = 0;
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (float x in new[] { 3.0f, 6.3f, 9.0f, 13.6f, 18.0f })
                foreach (float dy in new[] { 0f, 0.0005f, 0.001f, 0.002f, 0.005f, 0.008f, 0.01f, 0.012f })
                {
                    var feet = new Vector2(x, dy);
                    var hit = Physics2D.OverlapBox(feet + new Vector2(0f, b.BoxSize.y * 0.5f + 0.01f), stand, 0f, mask);   // the old formula
                    if (hit != null) { oldHits++; names.Add(hit.name); }
                    var size = new Vector2(b.BoxSize.x - 0.04f, b.BoxSize.y - 0.86f - 0.02f);                                // the new one
                    if (Physics2D.OverlapBox(feet + new Vector2(0f, (0.86f + b.BoxSize.y) * 0.5f), size, 0f, mask) != null) newHits++;
                    samples++;
                }
            Debug.Log($"OCHRE_ROOT_CAUSE old standing check reported a blocker in {oldHits}/{samples} open-paving samples ({string.Join(",", names)}); new check {newHits}/{samples}");
            Assert.That(newHits, Is.EqualTo(0), "the new check never sees the floor");
            Assert.That(oldHits, Is.GreaterThan(0), "the old check saw the floor as a ceiling (the stuck crouch)");
        }

        [UnityTest]
        public IEnumerator ALowCeilingStillKeepsTheTuck()
        {
            yield return Margin("ishia");
            var b = Body();
            yield return StandAt(b, 2.0f);
            // a real low ceiling over her: a solid world box from 1.0 m to 1.4 m above the paving
            var lid = new GameObject("test low ceiling") { layer = 8 };
            lid.transform.position = new Vector3(2.0f, 1.2f, 0);
            lid.AddComponent<BoxCollider2D>().size = new Vector2(2.4f, 0.4f);
            Press(kb.sKey, queueEventOnly: true); yield return Frames(10);
            Release(kb.sKey, queueEventOnly: true); yield return Frames(10);
            Assert.That(b.Model.Crouching, Is.True, "button released under the low ceiling: stays tucked");
            Assert.That(b.HeadroomBlocker, Is.EqualTo("test low ceiling"), "the probe names what is overhead");
            int jumps = b.Model.JumpCount;
            yield return Hold(kb.spaceKey, 4);
            Assert.That(b.Model.JumpCount, Is.EqualTo(jumps), "no jump into the ceiling");
            Press(kb.dKey, queueEventOnly: true);
            for (int i = 0; i < 240 && b.Model.Crouching; i++) yield return null;
            Release(kb.dKey, queueEventOnly: true); yield return null;
            Assert.That(b.Model.Crouching, Is.False, "stands as soon as she is out from under it");
            Assert.That(b.Position.x, Is.GreaterThan(3.2f - 0.25f), "and that is where the ceiling ends");
            Object.Destroy(lid);
        }

        [UnityTest]
        public IEnumerator LandingWithTheKeyHeldLandsTuckedAndTheReleaseStands()
        {
            yield return Margin("kai");
            var b = Body();
            b.Teleport(new Vector2(4.0f, 1.6f)); b.Model.Velocity = default;
            Press(kb.sKey, queueEventOnly: true);
            for (int i = 0; i < 30 && b.Contacts.Grounded; i++) yield return null;      // airborne first (contacts are from the last step)
            Assert.That(b.Contacts.Grounded, Is.False, "falling");
            for (int i = 0; i < 120 && !b.Contacts.Grounded; i++) yield return null;
            yield return Frames(4);
            Assert.That(b.Model.Crouching, Is.True, "lands into the tuck");
            Release(kb.sKey, queueEventOnly: true); yield return Frames(4);
            Assert.That(b.Model.Crouching, Is.False);
            int jumps = b.Model.JumpCount;
            yield return Hold(kb.spaceKey, 4);
            Assert.That(b.Model.JumpCount, Is.EqualTo(jumps + 1));
        }

        [UnityTest]
        public IEnumerator FocusLostMidHoldReleasesTheKey()
        {
            yield return Margin("ishia");
            var b = Body();
            yield return StandAt(b, 3.0f);
            Press(kb.sKey, queueEventOnly: true); yield return Frames(10);
            Assert.That(b.Model.Crouching, Is.True);
            // the window loses focus while S is held (its key-up then goes to another window and never arrives here)
            var guard = Object.FindAnyObjectByType<InputGuard>(FindObjectsInactive.Include);
            Assert.That(guard, Is.Not.Null, "the input guard runs in every scene");
            guard.SendMessage("OnApplicationFocus", false);
            yield return Frames(6);
            Assert.That(kb.sKey.isPressed, Is.False, "the key is released");
            Assert.That(b.Model.Crouching, Is.False, "and she stands");
            int jumps = b.Model.JumpCount;
            yield return Hold(kb.spaceKey, 4);
            Assert.That(b.Model.JumpCount, Is.EqualTo(jumps + 1));
        }
    }
}
