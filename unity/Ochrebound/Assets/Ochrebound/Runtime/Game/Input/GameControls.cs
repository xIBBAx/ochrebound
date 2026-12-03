using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ochrebound.Game
{
    /// <summary>
    /// The play controls, shared by movement, interaction, touch and the Controls page, so a key the player rebinds
    /// changes everywhere and is saved with the settings. Menus keep fixed keys (arrows, Enter, Esc; d-pad, A, B), so a
    /// player can never rebind themselves out of the menu.
    /// </summary>
    public static class GameControls
    {
        public static InputActionMap Map { get; private set; }
        public static InputAction Move, Jump, Interact, Climb, Descend, Stitch;

        static GameControls() { Build(); }

        static void Build()
        {
            Map = new InputActionMap("Play");
            Move = Map.AddAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            Move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            Move.AddBinding("<Gamepad>/leftStick/x");
            Move.AddBinding("<Gamepad>/dpad/x");
            Jump = Map.AddAction("Jump", InputActionType.Button);
            // owner, 28 Nov 2026: Space (pad South) jumps, and nothing else does; W / Up are the depth keys now
            Jump.AddBinding("<Keyboard>/space"); Jump.AddBinding("<Gamepad>/buttonSouth");
            // W / Up / d-pad up: climb into the depth where a path invites it (DepthClimbPath); S / Down / d-pad down: back
            Climb = Map.AddAction("Climb", InputActionType.Button);
            Climb.AddBinding("<Keyboard>/w"); Climb.AddBinding("<Keyboard>/upArrow"); Climb.AddBinding("<Gamepad>/dpad/up");
            Descend = Map.AddAction("Descend", InputActionType.Button);
            Descend.AddBinding("<Keyboard>/s"); Descend.AddBinding("<Keyboard>/downArrow"); Descend.AddBinding("<Gamepad>/dpad/down");
            // no ducking (owner, 26 Nov 2026: "walk only - no running, no sprinting, no ducking"): the old Crouch action is gone
            Interact = Map.AddAction("Interact", InputActionType.Button);
            // one key, one meaning (audit OB-22): looking and using (the chronicle) is E, West (X) on a pad; North (Y) keeps
            // a postcard (MenuRoot)
            Interact.AddBinding("<Keyboard>/e");
            Interact.AddBinding("<Gamepad>/buttonWest");
            // the thimbles (owner, 2 Dec 2026: "on multiple clicks ... the fast teleportation should happen again and again"):
            // every press is one stitch, a click toward the side clicked; Q and a pad's right shoulder toward the way
            // they face or the stick points (keyboard first: the Controls page rebinds a row's first binding). Not Shift
            // (owner, 3 Dec 2026): five quick Shift presses open Windows' Sticky Keys prompt, which no page can stop
            Stitch = Map.AddAction("Stitch", InputActionType.Button);
            Stitch.AddBinding("<Keyboard>/q"); Stitch.AddBinding("<Mouse>/leftButton"); Stitch.AddBinding("<Gamepad>/rightShoulder");
            Map.Enable();
        }

        /// <summary>A rebindable row of the Controls page: an action and the index of its first keyboard binding.</summary>
        public sealed class Row { public string Label; public InputAction Action; public int Binding; }

        public static Row[] Rows => new[]
        {
            new Row { Label = "Walk left", Action = Move, Binding = 1 },          // first 1DAxis composite: negative part
            new Row { Label = "Walk right", Action = Move, Binding = 2 },
            new Row { Label = "Jump", Action = Jump, Binding = 0 },
            new Row { Label = "Climb", Action = Climb, Binding = 0 },
            new Row { Label = "Come down", Action = Descend, Binding = 0 },
            new Row { Label = "Look, use", Action = Interact, Binding = 0 },
            new Row { Label = "Stitch ahead", Action = Stitch, Binding = 0 },
        };

        public static string KeyName(Row r) => r.Action.GetBindingDisplayString(r.Binding);

        public static string PadName(InputAction a)
        {
            foreach (var b in a.bindings)
                if (!b.isComposite && !b.isPartOfComposite && b.effectivePath.StartsWith("<Gamepad>", StringComparison.Ordinal))
                    return InputGlyphs.Pad(b.effectivePath);
            return "";
        }

        static InputActionRebindingExtensions.RebindingOperation activeRebind;

        /// <summary>Make sure the play controls are listening. Anything that resets the input system (a test fixture, a
        /// device reset) can leave the map enabled but bound to nothing, so when no binding resolves to a device that
        /// exists, the map is built again, keeping the player's rebinding. Never toggles an already-enabled map (which
        /// would drop held keys) or interrupts an active interactive rebind.</summary>
        public static void Ensure()
        {
            if (activeRebind != null) return;
            if (!Map.enabled) Map.Enable();
            bool anyDevice = Keyboard.current != null || Gamepad.current != null;
            if (!anyDevice || Jump.controls.Count > 0) return;
            string overrides = Map.SaveBindingOverridesAsJson();
            Map.Disable(); Map.Dispose();
            Build();
            if (!string.IsNullOrEmpty(overrides)) { try { Map.LoadBindingOverridesFromJson(overrides); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("restoring key bindings after a device change", e); } }
        }

        /// <summary>A fresh map on the devices that exist now, keeping the player's rebinding. For the PlayMode tests
        /// (2 Dec 2026): their InputTestFixture gives every test a fresh input system (new devices, its own update count)
        /// while this static map lives on, and the street tests showed both ways that goes wrong: the first test of a run
        /// had its W ignored, and a test after one that pressed W saw a W nobody pressed (the home arch opened by itself).</summary>
        public static void Fresh()
        {
            CancelRebind();
            string overrides = Map.SaveBindingOverridesAsJson();
            Map.Disable(); Map.Dispose();
            Build();
            if (!string.IsNullOrEmpty(overrides)) { try { Map.LoadBindingOverridesFromJson(overrides); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("restoring key bindings on a fresh map", e); } }
        }

        public static string SaveOverrides() => Map.SaveBindingOverridesAsJson();

        public static void LoadOverrides(string json)
        {
            Map.RemoveAllBindingOverrides();
            if (!string.IsNullOrEmpty(json)) { try { Map.LoadBindingOverridesFromJson(json); } catch (Exception e) { Debug.LogWarning("Ochrebound: ignoring damaged key bindings: " + e.Message); } }
        }

        /// <summary>Cancel and dispose any in-flight interactive rebind, restoring the play action map cleanly.</summary>
        public static void CancelRebind()
        {
            var op = activeRebind;
            if (op == null) return;
            activeRebind = null;
            op.Cancel();
            op.Dispose();
            if (!Map.enabled) Map.Enable();
        }

        /// <summary>Listen for the next key for a row; Esc cancels. The map is off while listening.</summary>
        public static void Rebind(Row r, Action done)
        {
            CancelRebind();
            Map.Disable();
            activeRebind = r.Action.PerformInteractiveRebinding(r.Binding)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(op => { if (activeRebind == op) activeRebind = null; op.Dispose(); Map.Enable(); done?.Invoke(); })
                .OnCancel(op => { if (activeRebind == op) activeRebind = null; op.Dispose(); Map.Enable(); done?.Invoke(); })
                .Start();
        }
    }
}
