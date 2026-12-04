using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ochrebound.Game
{
    /// <summary>
    /// The play controls, shared by movement, interaction, street expression, viewfinder, ledger, postcard, touch and
    /// both Controls leaves (the web title ledger and the in-game Options ledger), so a key the player rebinds changes
    /// everywhere (including world glyphs and prompts) and persists cleanly across restarts and browsers.
    /// Menus keep fixed keys (arrows, Enter, Esc; d-pad, A, B), so a player can never rebind themselves out of a menu.
    /// </summary>
    public static class GameControls
    {
        public static InputActionMap Map { get; private set; }
        public static InputAction Move, Jump, Interact, Climb, Descend, Stitch;
        public static InputAction Rest, Beckon, Hour, Viewfinder, Ledger, Postcard;

        /// <summary>A rebindable row of the Controls leaf: stable logical id, action, primary keyboard binding index, default path.</summary>
        public sealed class Row
        {
            public string Id;
            public string Label;
            public string Note;
            public InputAction Action;
            public int Binding;
            public string DefaultPath;
            public string AltPath;      // optional secondary keyboard key (arrows / Tab) that yields if another row claims it
            public string AltLabel;
            public string PadHint;
        }

        // Secondary bindings that automatically yield when another action claims their key as its primary binding.
        struct SecondarySlot
        {
            public string OwnerId;
            public Func<InputAction> Action;
            public int BindingIndex;
            public string Path;
        }

        static readonly SecondarySlot[] Secondaries =
        {
            new SecondarySlot { OwnerId = "left",    Action = () => Move,    BindingIndex = 4, Path = "<Keyboard>/leftArrow" },
            new SecondarySlot { OwnerId = "right",   Action = () => Move,    BindingIndex = 5, Path = "<Keyboard>/rightArrow" },
            new SecondarySlot { OwnerId = "climb",   Action = () => Climb,   BindingIndex = 1, Path = "<Keyboard>/upArrow" },
            new SecondarySlot { OwnerId = "descend", Action = () => Descend, BindingIndex = 1, Path = "<Keyboard>/downArrow" },
            new SecondarySlot { OwnerId = "ledger",  Action = () => Ledger,  BindingIndex = 1, Path = "<Keyboard>/tab" },
        };

        static Row[] rows;
        public static Row[] Rows => rows;

        static GameControls() { Build(); }

        static void Build()
        {
            Map = new InputActionMap("Play");
            Move = Map.AddAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");           // 0, 1, 2
            Move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow"); // 3, 4, 5
            Move.AddBinding("<Gamepad>/leftStick/x");                                                                        // 6
            Move.AddBinding("<Gamepad>/dpad/x");                                                                             // 7

            Jump = Map.AddAction("Jump", InputActionType.Button);
            // owner, 28 Nov 2026: Space (pad South) jumps, and nothing else does; W / Up are the depth keys now
            Jump.AddBinding("<Keyboard>/space"); Jump.AddBinding("<Gamepad>/buttonSouth");

            // W / Up / d-pad up: climb into the depth where a path invites it (DepthClimbPath / HomeArch); S / Down / d-pad down: back
            Climb = Map.AddAction("Climb", InputActionType.Button);
            Climb.AddBinding("<Keyboard>/w"); Climb.AddBinding("<Keyboard>/upArrow"); Climb.AddBinding("<Gamepad>/dpad/up");

            Descend = Map.AddAction("Descend", InputActionType.Button);
            Descend.AddBinding("<Keyboard>/s"); Descend.AddBinding("<Keyboard>/downArrow"); Descend.AddBinding("<Gamepad>/dpad/down");

            Interact = Map.AddAction("Interact", InputActionType.Button);
            Interact.AddBinding("<Keyboard>/e"); Interact.AddBinding("<Gamepad>/buttonWest");

            // the thimbles (owner, 2-3 Dec 2026): every press is one stitch; Q, left click, or RB (never Shift: Sticky Keys)
            Stitch = Map.AddAction("Stitch", InputActionType.Button);
            Stitch.AddBinding("<Keyboard>/q"); Stitch.AddBinding("<Mouse>/leftButton"); Stitch.AddBinding("<Gamepad>/rightShoulder");

            Rest = Map.AddAction("Rest", InputActionType.Button);
            Rest.AddBinding("<Keyboard>/r");

            Beckon = Map.AddAction("Beckon", InputActionType.Button);
            Beckon.AddBinding("<Keyboard>/c");

            Hour = Map.AddAction("Hour", InputActionType.Button);
            Hour.AddBinding("<Keyboard>/h");

            Viewfinder = Map.AddAction("Viewfinder", InputActionType.Button);
            Viewfinder.AddBinding("<Keyboard>/v");

            Ledger = Map.AddAction("Ledger", InputActionType.Button);
            Ledger.AddBinding("<Keyboard>/l"); Ledger.AddBinding("<Keyboard>/tab");

            Postcard = Map.AddAction("Postcard", InputActionType.Button);
            Postcard.AddBinding("<Keyboard>/p"); Postcard.AddBinding("<Gamepad>/buttonNorth");

            rows = new[]
            {
                new Row { Id = "left",       Label = "Walk left",       Note = "Walking only. Kai keeps close to Ishia.",                                              Action = Move,       Binding = 1, DefaultPath = "<Keyboard>/a",     AltPath = "<Keyboard>/leftArrow",  AltLabel = "\u2190", PadHint = "Stick" },
                new Row { Id = "right",      Label = "Walk right",      Note = "Walking only. Kai keeps close to Ishia.",                                              Action = Move,       Binding = 2, DefaultPath = "<Keyboard>/d",     AltPath = "<Keyboard>/rightArrow", AltLabel = "\u2192", PadHint = "Stick" },
                new Row { Id = "jump",       Label = "Jump",            Note = "A short hop over a step or a gap.",                                                    Action = Jump,       Binding = 0, DefaultPath = "<Keyboard>/space", PadHint = "pad" },
                new Row { Id = "climb",      Label = "Climb / Enter",   Note = "Up a stair, through the arch, or into a path where one invites you.",                  Action = Climb,      Binding = 0, DefaultPath = "<Keyboard>/w",     AltPath = "<Keyboard>/upArrow",    AltLabel = "\u2191", PadHint = "D-pad" },
                new Row { Id = "descend",    Label = "Come down",       Note = "Step back down a stair or leave a room back to the street.",                           Action = Descend,    Binding = 0, DefaultPath = "<Keyboard>/s",     AltPath = "<Keyboard>/downArrow",  AltLabel = "\u2193", PadHint = "D-pad" },
                new Row { Id = "interact",   Label = "Look, read",      Note = "Inspect a quiet mark, press stack or sealed stone.",                                   Action = Interact,   Binding = 0, DefaultPath = "<Keyboard>/e",     PadHint = "pad" },
                new Row { Id = "stitch",     Label = "Stitch ahead",    Note = "Snap forward through the ochre seam in the direction you face.",                       Action = Stitch,     Binding = 0, DefaultPath = "<Keyboard>/q",     PadHint = "pad" },
                new Row { Id = "rest",       Label = "Rest, gaze",      Note = "Pause to turn and look out over the quarter together.",                                Action = Rest,       Binding = 0, DefaultPath = "<Keyboard>/r" },
                new Row { Id = "beckon",     Label = "Beckon",          Note = "Call softly to birds, moths and Comma on the sheets.",                                 Action = Beckon,     Binding = 0, DefaultPath = "<Keyboard>/c" },
                new Row { Id = "hour",       Label = "Hour of Day",     Note = "Cycle the sunlight over the quarter without breaking stride.",                         Action = Hour,       Binding = 0, DefaultPath = "<Keyboard>/h" },
                new Row { Id = "viewfinder", Label = "Viewfinder",      Note = "Frame and compose a quiet picture of the street (Esc returns).",                       Action = Viewfinder, Binding = 0, DefaultPath = "<Keyboard>/v" },
                new Row { Id = "ledger",     Label = "Field Ledger",    Note = "Open Ishia and Kai\u2019s street notebook of places walked and quiet notes.",          Action = Ledger,     Binding = 0, DefaultPath = "<Keyboard>/l",     AltPath = "<Keyboard>/tab",        AltLabel = "Tab" },
                new Row { Id = "postcard",   Label = "Keep a Postcard", Note = "A clean picture of the view, saved for you.",                                          Action = Postcard,   Binding = 0, DefaultPath = "<Keyboard>/p",     PadHint = "pad" },
            };

            Map.Enable();
        }

        public static Row FindRow(string id)
        {
            if (string.IsNullOrEmpty(id) || rows == null) return null;
            for (int i = 0; i < rows.Length; i++)
                if (string.Equals(rows[i].Id, id, StringComparison.OrdinalIgnoreCase)) return rows[i];
            return null;
        }

        /// <summary>Current effective binding path for a rebindable row (always normalized to &lt;Keyboard&gt;/...).</summary>
        public static string EffectivePath(Row r)
        {
            if (r == null || r.Action == null || r.Binding < 0 || r.Binding >= r.Action.bindings.Count) return "";
            return NormalizeKeyPath(r.Action.bindings[r.Binding].effectivePath);
        }

        /// <summary>Clean short label for a row's active keyboard key (used in HUD glyphs, prompts and the Controls leaf).</summary>
        public static string KeyName(Row r)
        {
            if (r == null) return "";
            return FormatKeyPath(EffectivePath(r), r.Action, r.Binding);
        }

        /// <summary>Clean short key label by logical slot id (e.g. "interact" -> "E" or rebound key).</summary>
        public static string KeyShort(string id)
        {
            var r = FindRow(id);
            return r != null ? KeyName(r) : "";
        }

        /// <summary>Full row value shown in the Controls leaf (primary key, optional active alt key, optional gamepad button).</summary>
        public static string RowValueDisplay(Row r)
        {
            if (r == null) return "";
            string key = KeyName(r);
            bool altActive = !string.IsNullOrEmpty(r.AltPath) && !IsPrimaryClaimedByOther(r.AltPath, r.Id)
                             && !string.Equals(EffectivePath(r), r.AltPath, StringComparison.OrdinalIgnoreCase);
            string pad = r.PadHint == "pad" ? PadName(r.Action) : (r.PadHint ?? "");
            var sb = new StringBuilder(key);
            if (altActive && !string.IsNullOrEmpty(r.AltLabel)) sb.Append("  \u00B7  ").Append(r.AltLabel);
            if (!string.IsNullOrEmpty(pad)) sb.Append("  \u00B7  ").Append(pad);
            return sb.ToString();
        }

        static bool IsPrimaryClaimedByOther(string path, string ownerId)
        {
            if (string.IsNullOrEmpty(path) || rows == null) return false;
            for (int i = 0; i < rows.Length; i++)
                if (!string.Equals(rows[i].Id, ownerId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(EffectivePath(rows[i]), path, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>Keys Windows answers itself when pressed repeatedly or held (owner, 3 Dec 2026: Sticky / Filter / Toggle Keys).</summary>
        public static readonly string[] OsShortcutKeys = { "<Keyboard>/shift", "<Keyboard>/leftShift", "<Keyboard>/rightShift", "<Keyboard>/numLock" };

        static readonly HashSet<string> BrowserReservedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "<Keyboard>/escape",
            "<Keyboard>/shift", "<Keyboard>/leftShift", "<Keyboard>/rightShift",
            "<Keyboard>/numLock", "<Keyboard>/capsLock", "<Keyboard>/scrollLock",
            "<Keyboard>/leftMeta", "<Keyboard>/rightMeta", "<Keyboard>/leftWindows", "<Keyboard>/rightWindows",
            "<Keyboard>/leftCommand", "<Keyboard>/rightCommand", "<Keyboard>/leftApple", "<Keyboard>/rightApple",
            "<Keyboard>/contextMenu", "<Keyboard>/printScreen", "<Keyboard>/pause",
            "<Keyboard>/f1", "<Keyboard>/f2", "<Keyboard>/f3", "<Keyboard>/f4",
            "<Keyboard>/f5", "<Keyboard>/f6", "<Keyboard>/f7", "<Keyboard>/f8",
            "<Keyboard>/f9", "<Keyboard>/f10", "<Keyboard>/f11", "<Keyboard>/f12",
            "<Keyboard>/anyKey",
        };

        public static bool IsOsShortcut(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string n = NormalizeKeyPath(path);
            foreach (var k in OsShortcutKeys) if (string.Equals(n, k, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>True when a key path is forbidden for play bindings (Esc, Sticky/Toggle keys, OS meta, F1-F12, non-keyboard).</summary>
        public static bool IsReservedPath(string path, out string reason)
        {
            reason = null;
            string n = NormalizeKeyPath(path);
            if (string.IsNullOrEmpty(n) || !n.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase))
            {
                reason = "Choose a keyboard key, or press Esc to cancel.";
                return true;
            }
            if (string.Equals(n, "<Keyboard>/escape", StringComparison.OrdinalIgnoreCase))
            {
                reason = "Esc stays on Pause and cancels rebinding.";
                return true;
            }
            if (IsOsShortcut(n))
            {
                reason = "Shift and Num Lock are reserved by the system (Sticky / Toggle Keys) \u2014 choose another key.";
                return true;
            }
            if (string.Equals(n, "<Keyboard>/capsLock", StringComparison.OrdinalIgnoreCase) || string.Equals(n, "<Keyboard>/scrollLock", StringComparison.OrdinalIgnoreCase))
            {
                reason = "Lock keys cannot be bound \u2014 choose another key.";
                return true;
            }
            if (BrowserReservedKeys.Contains(n))
            {
                reason = "That key is reserved by the browser or system \u2014 choose another key.";
                return true;
            }
            return false;
        }

        /// <summary>Normalize control path forms like "/Keyboard/a" or "&lt;Keyboard&gt;/A" to canonical "&lt;Keyboard&gt;/a".</summary>
        public static string NormalizeKeyPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string p = path.Trim();
            if (p.StartsWith("/Keyboard/", StringComparison.OrdinalIgnoreCase)) p = "<Keyboard>/" + p.Substring("/Keyboard/".Length);
            else if (p.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase)) p = "<Keyboard>/" + p.Substring("<Keyboard>/".Length);
            else return p;
            string k = p.Substring("<Keyboard>/".Length);
            if (k.Length == 1) k = k.ToLowerInvariant();
            else k = char.ToLowerInvariant(k[0]) + k.Substring(1);
            return "<Keyboard>/" + k;
        }

        /// <summary>Clean Cormorant-safe display name for a keyboard control path.</summary>
        public static string FormatKeyPath(string path, InputAction fallbackAction = null, int fallbackBinding = -1)
        {
            string n = NormalizeKeyPath(path);
            if (n.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase))
            {
                string k = n.Substring("<Keyboard>/".Length);
                if (k.Length == 1 && char.IsLetterOrDigit(k[0])) return k.ToUpperInvariant();
                switch (k.ToLowerInvariant())
                {
                    case "space": return "Space";
                    case "tab": return "Tab";
                    case "enter": return "Enter";
                    case "numpadenter": return "Num Enter";
                    case "backspace": return "Backspace";
                    case "delete": return "Delete";
                    case "insert": return "Insert";
                    case "home": return "Home";
                    case "end": return "End";
                    case "pageup": return "PgUp";
                    case "pagedown": return "PgDn";
                    case "leftarrow": return "\u2190";
                    case "rightarrow": return "\u2192";
                    case "uparrow": return "\u2191";
                    case "downarrow": return "\u2193";
                    case "leftctrl": case "ctrl": return "L Ctrl";
                    case "rightctrl": return "R Ctrl";
                    case "leftalt": case "alt": return "L Alt";
                    case "rightalt": return "R Alt";
                    case "minus": return "-";
                    case "equals": return "=";
                    case "leftbracket": return "[";
                    case "rightbracket": return "]";
                    case "semicolon": return ";";
                    case "quote": return "'";
                    case "comma": return ",";
                    case "period": return ".";
                    case "slash": return "/";
                    case "backslash": return "Backslash";
                    case "backquote": return "Grave";
                    case "numpadplus": return "Num +";
                    case "numpadminus": return "Num -";
                    case "numpadmultiply": return "Num *";
                    case "numpaddivide": return "Num /";
                    case "numpadperiod": return "Num .";
                }
                if (k.StartsWith("numpad", StringComparison.OrdinalIgnoreCase) && k.Length == 7 && char.IsDigit(k[6]))
                    return "Num " + k[6];
                if (k.StartsWith("digit", StringComparison.OrdinalIgnoreCase) && k.Length == 6 && char.IsDigit(k[5]))
                    return k[5].ToString();
            }
            if (fallbackAction != null && fallbackBinding >= 0 && fallbackBinding < fallbackAction.bindings.Count)
                return fallbackAction.GetBindingDisplayString(fallbackBinding, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            return n;
        }

        /// <summary>True when every rebindable slot is on its authored default key.</summary>
        public static bool AllDefault()
        {
            if (rows == null) return true;
            for (int i = 0; i < rows.Length; i++)
                if (!string.Equals(EffectivePath(rows[i]), rows[i].DefaultPath, StringComparison.OrdinalIgnoreCase))
                    return false;
            return true;
        }

        /// <summary>
        /// Assign a new keyboard path to `row`. Rejects reserved keys with `rejectReason`. If another rebindable row
        /// already uses `keyPath`, atomically swaps their keys so no action is ever left unbound or double-bound.
        /// Updates secondary bindings (arrows / Tab) so a primary claim never double-triggers a secondary action.
        /// </summary>
        public static bool TryBind(Row row, string keyPath, out string swappedLabel, out string rejectReason)
        {
            swappedLabel = null;
            rejectReason = null;
            if (row == null || row.Action == null) { rejectReason = "Invalid control slot."; return false; }
            string n = NormalizeKeyPath(keyPath);
            if (IsReservedPath(n, out rejectReason)) return false;

            string prev = EffectivePath(row);
            if (string.Equals(prev, n, StringComparison.OrdinalIgnoreCase)) return true;

            // Atomic conflict swap if another slot owns this key
            for (int i = 0; i < rows.Length; i++)
            {
                var other = rows[i];
                if (other == row) continue;
                if (string.Equals(EffectivePath(other), n, StringComparison.OrdinalIgnoreCase))
                {
                    SetSlotPath(other, prev);
                    swappedLabel = other.Label;
                    break;
                }
            }
            SetSlotPath(row, n);
            SyncSecondaryConflicts();
            return true;
        }

        static void SetSlotPath(Row r, string path)
        {
            string n = NormalizeKeyPath(path);
            if (string.Equals(n, r.DefaultPath, StringComparison.OrdinalIgnoreCase))
                r.Action.RemoveBindingOverride(r.Binding);
            else
                r.Action.ApplyBindingOverride(r.Binding, n);
        }

        /// <summary>True when a row's secondary binding (arrows / Tab) is currently active and not yielded to another slot.</summary>
        public static bool SecondaryActive(string slotId)
        {
            for (int i = 0; i < Secondaries.Length; i++)
            {
                if (!string.Equals(Secondaries[i].OwnerId, slotId, StringComparison.OrdinalIgnoreCase)) continue;
                var act = Secondaries[i].Action();
                if (act == null || Secondaries[i].BindingIndex >= act.bindings.Count) return false;
                return !string.IsNullOrEmpty(act.bindings[Secondaries[i].BindingIndex].effectivePath);
            }
            return false;
        }

        /// <summary>Suppress any secondary arrow/Tab binding whose key has been claimed as a primary key by another action.</summary>
        static void SyncSecondaryConflicts()
        {
            for (int i = 0; i < Secondaries.Length; i++)
            {
                var sec = Secondaries[i];
                var act = sec.Action();
                if (act == null || sec.BindingIndex >= act.bindings.Count) continue;
                if (IsPrimaryClaimedByOther(sec.Path, sec.OwnerId))
                    act.ApplyBindingOverride(sec.BindingIndex, string.Empty);
                else
                    act.RemoveBindingOverride(sec.BindingIndex);
            }
        }

        /// <summary>Reset all custom overrides back to authored defaults.</summary>
        public static void ResetDefaults()
        {
            Map.RemoveAllBindingOverrides();
        }

        /// <summary>Any binding override that lands on an OS/browser reserved key goes back to the game's own key. Returns how many.</summary>
        public static int ScrubOsShortcuts()
        {
            int n = 0;
            foreach (var a in Map.actions)
                for (int i = 0; i < a.bindings.Count; i++)
                {
                    string ov = a.bindings[i].overridePath;
                    if (!string.IsNullOrEmpty(ov) && (IsOsShortcut(ov) || BrowserReservedKeys.Contains(NormalizeKeyPath(ov))))
                    {
                        a.RemoveBindingOverride(i);
                        n++;
                    }
                }
            if (n > 0) Debug.Log($"[Ochrebound] controls: {n} key(s) reserved by the system went back to the game's own");
            SyncSecondaryConflicts();
            return n;
        }

        public static string PadName(InputAction a)
        {
            if (a == null) return "";
            foreach (var b in a.bindings)
                if (!b.isComposite && !b.isPartOfComposite && b.effectivePath.StartsWith("<Gamepad>", StringComparison.Ordinal))
                    return InputGlyphs.Pad(b.effectivePath);
            return "";
        }

        static InputActionRebindingExtensions.RebindingOperation activeRebind;

        /// <summary>Make sure the play controls are listening. Rebuilds on device reset while keeping custom bindings.</summary>
        public static void Ensure()
        {
            if (activeRebind != null) return;
            if (!Map.enabled) Map.Enable();
            bool anyDevice = Keyboard.current != null || Gamepad.current != null;
            if (!anyDevice || Jump.controls.Count > 0) return;
            string overrides = SaveOverrides();
            Map.Disable(); Map.Dispose();
            Build();
            LoadOverrides(overrides);
        }

        /// <summary>A fresh map on the devices that exist now, keeping the player's rebinding (used by PlayMode tests).</summary>
        public static void Fresh()
        {
            CancelRebind();
            string overrides = SaveOverrides();
            Map.Disable(); Map.Dispose();
            Build();
            LoadOverrides(overrides);
        }

        /// <summary>
        /// Deterministic, GUID-free JSON map of non-default bindings by stable slot id (shared identically with webgl_living.html):
        /// "" when all controls are defaults, otherwise e.g. {"jump":"&lt;Keyboard&gt;/k","stitch":"&lt;Keyboard&gt;/f"}.
        /// </summary>
        public static string SaveOverrides()
        {
            if (rows == null) return "";
            var list = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < rows.Length; i++)
            {
                string cur = EffectivePath(rows[i]);
                if (!string.IsNullOrEmpty(cur) && !string.Equals(cur, rows[i].DefaultPath, StringComparison.OrdinalIgnoreCase))
                    list.Add(new KeyValuePair<string, string>(rows[i].Id, cur));
            }
            if (list.Count == 0) return "";
            list.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            var sb = new StringBuilder("{");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(EscapeJson(list[i].Key)).Append("\":\"").Append(EscapeJson(list[i].Value)).Append('"');
            }
            sb.Append('}');
            return sb.ToString();
        }

        /// <summary>Load either our canonical slot-map JSON or legacy Unity InputActionMap override JSON safely.</summary>
        public static void LoadOverrides(string json)
        {
            Map.RemoveAllBindingOverrides();
            if (!string.IsNullOrWhiteSpace(json))
            {
                string trimmed = json.Trim();
                if (trimmed.StartsWith("{\"bindings\":", StringComparison.Ordinal))
                {
                    try { Map.LoadBindingOverridesFromJson(trimmed); }
                    catch (Exception e) { Debug.LogWarning("Ochrebound: ignoring damaged legacy key bindings: " + e.Message); }
                }
                else
                {
                    var pairs = ParseFlatStringMap(trimmed);
                    if (pairs != null)
                    {
                        foreach (var kv in pairs)
                        {
                            var r = FindRow(kv.Key);
                            if (r == null) continue;
                            TryBind(r, kv.Value, out _, out _);
                        }
                    }
                    else
                    {
                        Debug.LogWarning("Ochrebound: ignoring unreadable key bindings");
                    }
                }
            }
            ScrubOsShortcuts();
        }

        static string EscapeJson(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");

        /// <summary>Minimal zero-dependency parser for flat {"id":"path",...} JSON objects; returns null if malformed.</summary>
        static Dictionary<string, string> ParseFlatStringMap(string s)
        {
            if (string.IsNullOrEmpty(s) || s[0] != '{' || s[s.Length - 1] != '}') return null;
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int i = 1, end = s.Length - 1;
            void SkipWs() { while (i < end && char.IsWhiteSpace(s[i])) i++; }
            string ReadStr()
            {
                SkipWs();
                if (i >= end || s[i] != '"') return null;
                i++;
                var sb = new StringBuilder();
                while (i < end)
                {
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\' && i < end)
                    {
                        char esc = s[i++];
                        if (esc == '"' || esc == '\\' || esc == '/') sb.Append(esc);
                        else if (esc == 'n') sb.Append('\n');
                        else if (esc == 't') sb.Append('\t');
                        else sb.Append(esc);
                    }
                    else sb.Append(c);
                }
                return null;
            }
            SkipWs();
            if (i >= end) return map;
            while (i < end)
            {
                string k = ReadStr(); if (k == null) return null;
                SkipWs(); if (i >= end || s[i] != ':') return null; i++;
                string v = ReadStr(); if (v == null) return null;
                map[k] = v;
                SkipWs();
                if (i >= end) break;
                if (s[i] != ',') return null;
                i++;
            }
            return map;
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

        /// <summary>Legacy interactive rebind helper (used by PauseMenu.cs); prefers conflict-swapping via TryBind.</summary>
        public static void Rebind(Row r, Action done)
        {
            CancelRebind();
            Map.Disable();
            var rebind = r.Action.PerformInteractiveRebinding(r.Binding)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsExcluding("<Mouse>");
            foreach (var k in BrowserReservedKeys)
                if (!string.Equals(k, "<Keyboard>/escape", StringComparison.OrdinalIgnoreCase))
                    rebind = rebind.WithControlsExcluding(k);
            activeRebind = rebind
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(op =>
                {
                    string picked = op.selectedControl != null ? op.selectedControl.path : null;
                    if (activeRebind == op) activeRebind = null;
                    op.Dispose();
                    if (!string.IsNullOrEmpty(picked)) TryBind(r, picked, out _, out _);
                    Map.Enable();
                    done?.Invoke();
                })
                .OnCancel(op => { if (activeRebind == op) activeRebind = null; op.Dispose(); Map.Enable(); done?.Invoke(); })
                .Start();
        }
    }
}
