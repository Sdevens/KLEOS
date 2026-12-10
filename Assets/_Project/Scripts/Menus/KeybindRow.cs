using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// One line of the key list: what the key does and a button that shows the key. Click the button, press
    /// the new key. Esc cancels. A key that already does something else is refused.
    /// </summary>
    public class KeybindRow
    {
        private static readonly List<KeybindRow> All = new List<KeybindRow>();
        private static KeybindRow _rebinding;
        private static int _finishedFrame = -1;

        /// <summary>True while waiting for a key, and for the rest of the frame it ended (so Esc only cancels the rebind).</summary>
        public static bool IsBusy => _rebinding != null || _finishedFrame == Time.frameCount;

        private readonly string _actionPath;
        private readonly string _partName;
        private readonly Button _button;
        private readonly Text _message;
        private InputActionRebindingExtensions.RebindingOperation _operation;

        private KeybindRow(Transform parent, string label, string actionPath, string partName, Text message)
        {
            _actionPath = actionPath;
            _partName = partName;
            _message = message;

            RectTransform row = UiKit.SettingRow(parent, label, 260f, out Text _);
            _button = UiKit.MakeButton(row, string.Empty, Begin, 260f, 50f, 24);
            All.Add(this);
            Refresh();
        }

        /// <summary>Builds the whole list of rebindable keys under a parent.</summary>
        public static void BuildAll(Transform parent, Text message)
        {
            All.Clear();
            (string, string, string)[] keys =
            {
                ("Move forward", "Player/Move", "up"), ("Move back", "Player/Move", "down"),
                ("Move left", "Player/Move", "left"), ("Move right", "Player/Move", "right"),
                ("Attack / use", "Player/Attack", null), ("Block / aim", "Player/Block", null),
                ("Dodge", "Player/Dodge", null), ("Kick", "Player/Kick", null), ("Feint", "Player/Feint", null),
                ("Throw dagger", "Player/Throw", null), ("Jump", "Player/Jump", null), ("Run / sprint", "Player/Sprint", null),
                ("Crouch", "Player/Crouch", null), ("Auto-run", "Player/AutoSprint", null),
                ("Interact / pick up", "Player/Interact", null), ("Drop item", "Player/DropItem", null),
                ("Wood axe", "Player/AxeToggle", null), ("Inventory", "Player/Inventory", null),
                ("Map", "Player/Map", null), ("Journal", "Player/Journal", null),
                ("Cast spell", "Player/CastSpell", null), ("Next spell", "Player/CycleSpell", null),
                ("Slot 1", "Player/Hotbar1", null), ("Slot 2", "Player/Hotbar2", null), ("Slot 3", "Player/Hotbar3", null),
                ("Slot 4", "Player/Hotbar4", null), ("Slot 5", "Player/Hotbar5", null),
            };

            foreach ((string label, string action, string part) in keys)
            {
                if (GameSettings.Actions != null && GameSettings.Actions.FindAction(action) != null)
                {
                    new KeybindRow(parent, label, action, part, message);
                }
            }
        }

        public static void RefreshAll()
        {
            foreach (KeybindRow row in All)
            {
                row.Refresh();
            }
        }

        private InputAction Action => GameSettings.Actions != null ? GameSettings.Actions.FindAction(_actionPath) : null;

        // The binding this row controls: the first keyboard or mouse one (for movement, the named direction).
        private int FindIndex(InputAction action)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite)
                {
                    continue;
                }

                if (_partName != null)
                {
                    if (binding.isPartOfComposite && binding.name == _partName)
                    {
                        return i;
                    }

                    continue;
                }

                string path = binding.effectivePath ?? string.Empty;
                if (!binding.isPartOfComposite && (path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>")))
                {
                    return i;
                }
            }

            return -1;
        }

        public void Refresh()
        {
            InputAction action = Action;
            int index = action != null ? FindIndex(action) : -1;
            string text = index < 0 ? "-" : InputControlPath.ToHumanReadableString(action.bindings[index].effectivePath,
                InputControlPath.HumanReadableStringOptions.OmitDevice);
            UiKit.SetText(_button, text);
        }

        private void Begin()
        {
            InputAction action = Action;
            int index = action != null ? FindIndex(action) : -1;
            if (index < 0 || _rebinding != null)
            {
                return;
            }

            _rebinding = this;
            _message.color = UiKit.Muted;
            _message.text = Loc.T("set.rebind.hint");
            UiKit.SetText(_button, Loc.T("set.rebind.press"));

            bool wasEnabled = action.enabled;
            action.Disable();
            string oldOverride = action.bindings[index].overridePath;

            _operation = action.PerformInteractiveRebinding(index)
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Gamepad>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(op =>
                {
                    Finish(action, index, oldOverride, wasEnabled);
                })
                .OnCancel(op =>
                {
                    Finish(action, index, oldOverride, wasEnabled, true);
                })
                .Start();
        }

        private void Finish(InputAction action, int index, string oldOverride, bool wasEnabled, bool cancelled = false)
        {
            _operation?.Dispose();
            _operation = null;
            _rebinding = null;
            _finishedFrame = Time.frameCount;

            string taken = cancelled ? null : FindConflict(action, index);
            if (taken != null || cancelled)
            {
                // Put the old key back.
                if (string.IsNullOrEmpty(oldOverride))
                {
                    action.RemoveBindingOverride(index);
                }
                else
                {
                    action.ApplyBindingOverride(index, oldOverride);
                }

                _message.color = UiKit.Bad;
                _message.text = taken != null ? Loc.F("set.rebind.taken", taken) : string.Empty;
            }
            else
            {
                _message.text = string.Empty;
                GameSettings.SaveBindings();
            }

            if (wasEnabled)
            {
                action.Enable();
            }

            RefreshAll();
        }

        // The name of another action already using the key just chosen, or null.
        private static string FindConflict(InputAction changed, int index)
        {
            string path = changed.bindings[index].effectivePath;
            foreach (InputAction other in GameSettings.Actions.FindActionMap("Player").actions)
            {
                for (int i = 0; i < other.bindings.Count; i++)
                {
                    if (other == changed && i == index)
                    {
                        continue;
                    }

                    InputBinding binding = other.bindings[i];
                    if (!binding.isComposite && binding.effectivePath == path &&
                        (path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>")))
                    {
                        // A different binding of the same action (movement arrows) also counts.
                        return other.name;
                    }
                }
            }

            return null;
        }
    }
}
