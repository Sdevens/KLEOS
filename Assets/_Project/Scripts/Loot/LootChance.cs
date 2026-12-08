using System;
using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Loot
{
    /// <summary>
    /// A bonus item that is rolled on its own: 0.25 means it appears one time in four.
    /// </summary>
    [Serializable]
    public class LootChance
    {
        [SerializeField] private ItemDefinition _item;
        [SerializeField, Range(0f, 1f)] private float _chance = 0.25f;
        [SerializeField, Min(1)] private int _minCount = 1;
        [SerializeField, Min(1)] private int _maxCount = 1;

        public ItemDefinition Item => _item;
        public float Chance => _chance;

        public int RollCount()
        {
            return UnityEngine.Random.Range(_minCount, Mathf.Max(_minCount, _maxCount) + 1);
        }
    }
}
