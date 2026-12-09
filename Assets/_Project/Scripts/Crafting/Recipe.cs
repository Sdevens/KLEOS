using System.Collections.Generic;
using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Crafting
{
    /// <summary>
    /// One crafting recipe: up to two kinds of ingredient (each with a quantity) make one result.
    /// It is an asset, so new recipes need no code: make one, list it in the Recipe Book.
    /// A "sharpening" recipe takes its listed ingredients plus any weapon that has a sharpened
    /// version, and makes that sharpened version.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Game/Recipe", fileName = "Recipe")]
    public class Recipe : ScriptableObject
    {
        [Tooltip("Shown in the list. Leave empty to use the result's name.")]
        [SerializeField] private string _displayName;
        [Tooltip("One or two kinds of ingredient. For a sharpening recipe list only the Metal Scrap.")]
        [SerializeField] private ItemAmount[] _inputs;
        [Tooltip("What is made. Leave the item empty for a sharpening recipe.")]
        [SerializeField] private ItemAmount _output;
        [Tooltip("Also needs one weapon that can be sharpened, and makes its sharpened version.")]
        [SerializeField] private bool _sharpensWeapon;

        public IReadOnlyList<ItemAmount> Inputs => _inputs;

        public ItemAmount Output => _output;

        public bool SharpensWeapon => _sharpensWeapon;

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrEmpty(_displayName))
                {
                    return _displayName;
                }

                return _sharpensWeapon || _output.Item == null ? "Sharpen a weapon"
                    : _output.Count > 1 ? $"{_output.Item.DisplayName} x{_output.Count}" : _output.Item.DisplayName;
        }
        }

        /// <summary>The picture for the list: the result, or the first ingredient for sharpening.</summary>
        public Sprite Icon => _output.Item != null ? _output.Item.Icon
            : _inputs != null && _inputs.Length > 0 ? _inputs[0].Item.Icon : null;

        /// <summary>
        /// Whether two crafting slots hold exactly what this recipe needs, and what it would make. An empty slot is
        /// an item of null. Quantities must match the recipe exactly.
        /// </summary>
        public bool TryMatch(ItemDefinition itemA, int countA, ItemDefinition itemB, int countB,
            out ItemDefinition result, out int resultCount)
        {
            result = null;
            resultCount = 0;

            List<KeyValuePair<ItemDefinition, int>> held = new List<KeyValuePair<ItemDefinition, int>>();
            if (itemA != null && countA > 0)
            {
                held.Add(new KeyValuePair<ItemDefinition, int>(itemA, countA));
            }

            if (itemB != null && countB > 0)
            {
                if (held.Count == 1 && held[0].Key == itemB)
                {
                    return false;
                }

                held.Add(new KeyValuePair<ItemDefinition, int>(itemB, countB));
            }

            int expected = _inputs.Length + (_sharpensWeapon ? 1 : 0);
            if (held.Count != expected)
            {
                return false;
            }

            foreach (ItemAmount input in _inputs)
            {
                int index = held.FindIndex(pair => pair.Key == input.Item);
                if (index < 0 || held[index].Value != input.Count)
                {
                    return false;
                }

                held.RemoveAt(index);
            }

            if (!_sharpensWeapon)
            {
                result = _output.Item;
                resultCount = _output.Count;
                return result != null;
            }

            // What is left must be one weapon that can be sharpened.
            if (held.Count != 1 || held[0].Value != 1 || held[0].Key.SharpenedVersion == null)
            {
                return false;
            }

            result = held[0].Key.SharpenedVersion;
            resultCount = 1;
            return true;
        }

        /// <summary>The weapon in the pouch that a sharpening recipe would use, or null.</summary>
        public static ItemDefinition FindSharpenable(PlayerInventory inventory)
        {
            for (int i = 0; i < inventory.PouchCount; i++)
            {
                ItemDefinition item = inventory.Database.Get(inventory.GetPouchStack(i).ItemId);
                if (item != null && item.SharpenedVersion != null)
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>What the pouch lacks for one craft, such as "Wood x2". Empty when it can be made.</summary>
        public string DescribeMissing(PlayerInventory inventory)
        {
            List<string> missing = new List<string>();
            foreach (ItemAmount input in _inputs)
            {
                int lacking = input.Count - inventory.GetCount(input.Item);
                if (lacking > 0)
                {
                    missing.Add($"{input.Item.DisplayName} x{lacking}");
                }
            }

            if (_sharpensWeapon && FindSharpenable(inventory) == null)
            {
                missing.Add("a blade weapon");
            }

            return string.Join(", ", missing);
        }

        public bool CanCraft(PlayerInventory inventory)
        {
            return DescribeMissing(inventory).Length == 0;
        }

        /// <summary>The ingredients written out for the list, such as "Wood x1  +  Feather x1".</summary>
        public string DescribeInputs()
        {
            List<string> parts = new List<string>();
            foreach (ItemAmount input in _inputs)
            {
                parts.Add($"{input.Item.DisplayName} x{input.Count}");
            }

            if (_sharpensWeapon)
            {
                parts.Add("any blade weapon");
            }

            return string.Join("  +  ", parts);
        }
    }
}
