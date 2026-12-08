using System;
using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Loot
{
    /// <summary>
    /// One possible result of a random pick. A bigger weight makes it come up more often
    /// compared with the others in the same list.
    /// </summary>
    [Serializable]
    public class LootPick
    {
        [SerializeField] private ItemDefinition _item;
        [SerializeField, Min(0f)] private float _weight = 1f;
        [SerializeField, Min(1)] private int _minCount = 1;
        [SerializeField, Min(1)] private int _maxCount = 1;

        public ItemDefinition Item => _item;
        public float Weight => _weight;

        public int RollCount()
        {
            return UnityEngine.Random.Range(_minCount, Mathf.Max(_minCount, _maxCount) + 1);
        }
    }
}
