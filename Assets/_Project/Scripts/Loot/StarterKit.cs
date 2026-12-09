using System;
using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Loot
{
    /// <summary>One basic loadout a starting chest may hold: a melee weapon or a valid dual-wield pair.</summary>
    [Serializable]
    public class StarterKit
    {
        [SerializeField] private string _name = "Kit";
        [Tooltip("One weapon, or the two weapons of a pair listed in the Weapon Pair Table.")]
        [SerializeField] private ItemDefinition[] _items;

        public string Name => _name;
        public ItemDefinition[] Items => _items;
    }
}
