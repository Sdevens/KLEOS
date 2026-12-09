using System.Collections.Generic;
using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Crafting
{
    /// <summary>
    /// Every recipe in the game. To add a recipe, make a Recipe asset and add it here.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Game/Recipe Book", fileName = "RecipeBook")]
    public class RecipeBook : ScriptableObject
    {
        [SerializeField] private Recipe[] _recipes;

        public IReadOnlyList<Recipe> Recipes => _recipes;

        /// <summary>The recipe two crafting slots make, or null. Also gives what comes out.</summary>
        public Recipe Find(ItemDefinition itemA, int countA, ItemDefinition itemB, int countB,
            out ItemDefinition result, out int resultCount)
        {
            foreach (Recipe recipe in _recipes)
            {
                if (recipe != null && recipe.TryMatch(itemA, countA, itemB, countB, out result, out resultCount))
                {
                    return recipe;
                }
            }

            result = null;
            resultCount = 0;
            return null;
        }
    }
}
