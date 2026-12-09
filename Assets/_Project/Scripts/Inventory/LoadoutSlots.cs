namespace SurvivalGame.Inventory
{
    /// <summary>
    /// What each quick loadout slot (keys 1 to 5) is for.
    /// </summary>
    public static class LoadoutSlots
    {
        /// <summary>Slots 1 and 2: handheld melee weapons.</summary>
        public const int MeleeA = 0;

        public const int MeleeB = 1;

        /// <summary>Slot 3: one long-range weapon.</summary>
        public const int Ranged = 2;

        /// <summary>Slots 4 and 5: heals.</summary>
        public const int HealA = 3;

        public const int HealB = 4;

        public const int Count = 5;
    }
}
