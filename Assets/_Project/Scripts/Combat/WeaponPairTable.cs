using System;
using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// The dual-wield pairs: which two weapon kinds make a pair, and the moveset the pair uses.
    /// If melee slots 1 and 2 hold a pair, selecting either wields both. The main hand is the
    /// weapon kind listed first (the short sword in a short sword + dagger pair).
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Game/Weapon Pair Table", fileName = "WeaponPairTable")]
    public class WeaponPairTable : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [Tooltip("Held in the main (right) hand.")]
            public WeaponType Main;
            [Tooltip("Held in the off (left) hand.")]
            public WeaponType Off;
            [Tooltip("The pair's own stats and moveset: faster combos, weaker block.")]
            public MeleeWeapon Moveset;
        }

        [SerializeField] private Entry[] _pairs;

        /// <summary>
        /// Finds the pair for the weapons in melee slots 1 and 2. Swapped is true when the weapon
        /// in slot 2 is the main hand.
        /// </summary>
        public bool TryFind(WeaponType first, WeaponType second, out MeleeWeapon moveset, out bool swapped)
        {
            moveset = null;
            swapped = false;
            if (!WeaponTypeRules.IsValidPair(first, second))
            {
                return false;
            }

            foreach (Entry entry in _pairs)
            {
                if (entry.Main == first && entry.Off == second)
                {
                    moveset = entry.Moveset;
                    return moveset != null;
                }

                if (entry.Main == second && entry.Off == first)
                {
                    moveset = entry.Moveset;
                    swapped = true;
                    return moveset != null;
                }
            }

            return false;
        }
    }
}
