namespace SurvivalGame.Inventory
{
    /// <summary>
    /// The fixed rules about weapon kinds: which swing in the hand, which need two hands and
    /// which may be paired for dual wielding. Everything else asks here.
    /// </summary>
    public static class WeaponTypeRules
    {
        /// <summary>Anything swung in the hand, the axe included.</summary>
        public static bool IsMelee(this WeaponType type)
        {
            return type == WeaponType.Sword || type == WeaponType.Axe || type == WeaponType.Dagger ||
                type == WeaponType.ShortSword || type == WeaponType.Spear || type == WeaponType.Staff;
        }

        /// <summary>Melee weapons that can sit in loadout slots 1 and 2 (everything but the axe).</summary>
        public static bool IsLoadoutMelee(this WeaponType type)
        {
            return type.IsMelee() && type != WeaponType.Axe;
        }

        /// <summary>Spears and staves need both hands, so they can never be paired.</summary>
        public static bool IsTwoHanded(this WeaponType type)
        {
            return type == WeaponType.Spear || type == WeaponType.Staff;
        }

        /// <summary>Only the light one-handers: daggers and short swords.</summary>
        public static bool CanDualWield(this WeaponType type)
        {
            return type == WeaponType.Dagger || type == WeaponType.ShortSword;
        }

        /// <summary>
        /// Dagger + dagger, short sword + dagger and short sword + short sword. The sword,
        /// the axe and two-handed weapons are never paired.
        /// </summary>
        public static bool IsValidPair(WeaponType a, WeaponType b)
        {
            return a.CanDualWield() && b.CanDualWield();
        }
    }
}
