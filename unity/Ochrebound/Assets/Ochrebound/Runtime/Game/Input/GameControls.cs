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
        public static InputAction Move, Jump, Crouch, Interact;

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
            Jump.AddBinding("<Keyboard>/space"); Jump.AddBinding("<Keyboard>/w"); Jump.AddBinding("<Keyboard>/upArrow"); Jump.AddBinding("<Gamepad>/buttonSouth");
            Crouch = Map.AddAction("Crouch", InputActionType.Button);
            Crouch.AddBinding("<Keyboard>/s"); Crouch.AddBinding("<Keyboard>/downArrow");
            // Ctrl tucks down on the desktop only: in a browser Ctrl+W closes the tab, Ctrl+D opens a bookmark dialog that
            // takes the focus (and the key-ups with it), Ctrl+S a save dialog
            if (Application.platform != RuntimePlatform.WebGLPlayer) Crouch.AddBinding("<Keyboard>/leftCtrl");
            Crouch.AddBinding("<Gamepad>/dpad/down"); Crouch.AddBinding("<Gamepad>/buttonEast");
            Interact = Map.AddAction("Interact", InputActionType.Button);
            // one key, one meaning (audit OB-22): W and Up only ever jump; looking and using is E (West or North on a pad)
            Interact.AddBinding("<Keyboard>/e");
            Interact.AddBinding("<Gamepad>/buttonWest"); Interact.AddBinding("<Gamepad>/buttonNorth");
            Map.Enable();
        }

        /// <summary>A rebindable row of the Controls page: an action and the index of its first keyboard binding.</summary>
        public sealed class Row { public string Label; public InputAction Action; public int Binding; }

        public static Row[] Rows => new[]
        {
            new Row { Label = "Walk left", Action = Move, Binding = 1 },          // first 1DAxis composite: negative part
            new Row { Label = "Walk right", Action = Move, Binding = 2 },
            new Row { Label = "Jump", Action = Jump, Binding = 0 },
            new Row { Label = "Tuck down", Action = Crouch, Binding = 0 },
            new Row { Label = "Look, use", Action = Interact, Binding = 0 },
        };

        public static string KeyName(Row r) => r.Action.GetBindingDisplayString(r.Binding);

        public static string PadName(InputAction a)
        {
            foreach (var b in a.bindings)
                if (!b.isComposite && !b.isPartOfComposite && b.effectivePath.StartsWith("<Gamepad>", StringComparison.Ordinal))
                    return InputGlyphs.Pad(b.effectivePath);
            return "";
        }

        /// <summary>Make sure the play controls are listening. Anything that resets the input system (a test fixture, a
        /// device reset) can leave the map enabled but bound to nothing, so when no binding resolves to a device that
        /// exists, the map is built again, keeping the player's rebinding.</summary>
        public static void Ensure()
        {
            Map.Disable(); Map.Enable();
            bool anyDevice = Keyboard.current != null || Gamepad.current != null;
            if (!anyDevice || Jump.controls.Count > 0) return;
            string overrides = Map.SaveBindingOverridesAsJson();
            Map.Disable(); Map.Dispose();
            Build();
            if (!string.IsNullOrEmpty(overrides)) { try { Map.LoadBindingOverridesFromJson(overrides); } catch (Exception) { } }
        }

        public static string SaveOverrides() => Map.SaveBindingOverridesAsJson();

        public static void LoadOverrides(string json)
        {
            Map.RemoveAllBindingOverrides();
            if (!string.IsNullOrEmpty(json)) { try { Map.LoadBindingOverridesFromJson(json); } catch (Exception e) { Debug.LogWarning("Ochrebound: ignoring damaged key bindings: " + e.Message); } }
        }

        /// <summary>Listen for the next key for a row; Esc cancels. The map is off while listening.</summary>
        public static void Rebind(Row r, Action done)
        {
            Map.Disable();
            r.Action.PerformInteractiveRebinding(r.Binding)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(op => { op.Dispose(); Map.Enable(); done?.Invoke(); })
                .OnCancel(op => { op.Dispose(); Map.Enable(); done?.Invoke(); })
                .Start();
        }
    }
}
