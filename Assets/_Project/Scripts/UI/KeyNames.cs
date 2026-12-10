using System.Collections.Generic;
using SurvivalGame.Menus;
using UnityEngine.InputSystem;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The key a player action is bound to right now, as short text for on-screen hints ("F", "R", "Shift").
    /// Reads the input asset with the player's own remapping applied, so hints never show a stale key.
    /// </summary>
    public static class KeyNames
    {
        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
        private static int _cachedFrame = -1;

        /// <summary>The keyboard key of an action in the Player map, for example "CastSpell". Falls back to the given text.</summary>
        public static string Of(string action, string fallback = "?")
        {
            // Rebinding is rare: the names are looked up again about once a second.
            int frame = UnityEngine.Time.frameCount;
            if (frame - _cachedFrame >= 60 || frame < _cachedFrame)
            {
                Cache.Clear();
                _cachedFrame = frame;
            }

            if (Cache.TryGetValue(action, out string known))
            {
                return known;
            }

            string name = fallback;
            InputActionAsset asset = GameSettings.Actions;
            InputAction found = asset != null ? asset.FindAction("Player/" + action) : null;
            if (found != null)
            {
                for (int i = 0; i < found.bindings.Count; i++)
                {
                    InputBinding binding = found.bindings[i];
                    if (binding.isComposite || binding.isPartOfComposite)
                    {
                        continue;
                    }

                    string path = binding.effectivePath;
                    if (path.StartsWith("<Keyboard>") || path.StartsWith("<Mouse>"))
                    {
                        name = found.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
                        break;
                    }
                }
            }

            Cache[action] = name;
            return name;
        }
    }
}
