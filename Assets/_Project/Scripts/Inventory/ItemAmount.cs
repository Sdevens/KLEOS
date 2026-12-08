using System;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// An item and how many, for filling in by hand in the Inspector.
    /// </summary>
    [Serializable]
    public class ItemAmount
    {
        [SerializeField] private ItemDefinition _item;
        [SerializeField, Min(1)] private int _count = 1;

        public ItemDefinition Item => _item;
        public int Count => _count;
    }
}
