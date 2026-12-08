using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// The list of every item. The network sends an item's position in this list instead of the
    /// item itself, so every player's game must use the same list.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Game/Item Database", fileName = "ItemDatabase")]
    public class ItemDatabase : ScriptableObject
    {
        [SerializeField] private ItemDefinition[] _items;

        public IReadOnlyList<ItemDefinition> Items => _items;

        /// <summary>The item with this number, or null for 0.</summary>
        public ItemDefinition Get(ushort id)
        {
            return id > 0 && id <= _items.Length ? _items[id - 1] : null;
        }

        /// <summary>The item's number, or 0 if it was left out of the list.</summary>
        public ushort GetId(ItemDefinition item)
        {
            for (int i = 0; i < _items.Length; i++)
            {
                if (_items[i] == item)
                {
                    return (ushort)(i + 1);
                }
            }

            Debug.LogError($"{(item != null ? item.name : "An empty item")} is not in the Item Database.", this);
            return 0;
        }
    }
}
