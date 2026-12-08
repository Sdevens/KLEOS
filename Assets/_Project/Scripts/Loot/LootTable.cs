using System.Collections.Generic;
using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Loot
{
    /// <summary>
    /// What a mob or chest can give. It is an asset, so drop chances can be tuned in the
    /// Inspector without touching code.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Game/Loot Table", fileName = "LootTable")]
    public class LootTable : ScriptableObject
    {
        [Header("Random picks")]
        [Tooltip("Fewest picks from the list below.")]
        [SerializeField, Min(0)] private int _minPicks = 1;
        [SerializeField, Min(0)] private int _maxPicks = 3;
        [SerializeField] private LootPick[] _picks;

        [Header("Bonus items, each rolled on its own")]
        [SerializeField] private LootChance[] _bonuses;

        /// <summary>Rolls the table once. The same item rolled twice is added together.</summary>
        public List<ItemStack> Roll(ItemDatabase database)
        {
            List<ItemStack> results = new List<ItemStack>();

            int picks = Random.Range(_minPicks, Mathf.Max(_minPicks, _maxPicks) + 1);
            for (int i = 0; i < picks; i++)
            {
                LootPick pick = ChoosePick();
                if (pick != null)
                {
                    AddTo(results, database, pick.Item, pick.RollCount());
                }
            }

            foreach (LootChance bonus in _bonuses)
            {
                if (Random.value < bonus.Chance)
                {
                    AddTo(results, database, bonus.Item, bonus.RollCount());
                }
            }

            return results;
        }

        private LootPick ChoosePick()
        {
            float total = 0f;
            foreach (LootPick pick in _picks)
            {
                total += pick.Weight;
            }

            float roll = Random.value * total;
            foreach (LootPick pick in _picks)
            {
                roll -= pick.Weight;
                if (roll <= 0f && pick.Weight > 0f)
                {
                    return pick;
                }
            }

            return null;
        }

        private static void AddTo(List<ItemStack> results, ItemDatabase database, ItemDefinition item, int count)
        {
            ushort id = database.GetId(item);
            if (id == 0)
            {
                return;
            }

            // Items that don't stack, such as weapons, stay as separate pickups.
            if (item.MaxStack > 1)
            {
                for (int i = 0; i < results.Count; i++)
                {
                    if (results[i].ItemId == id)
                    {
                        results[i] = new ItemStack(id, results[i].Count + count);
                        return;
                    }
                }
            }

            results.Add(new ItemStack(id, count));
        }
    }
}
