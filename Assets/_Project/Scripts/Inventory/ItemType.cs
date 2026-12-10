namespace SurvivalGame.Inventory
{
    /// <summary>
    /// What kind of thing an item is. This decides where it is carried: weapons and consumables
    /// take hotbar slots, armor is worn, materials and ammo are just counted in the pouch.
    /// New kinds are added at the end so saved items keep their values.
    /// </summary>
    public enum ItemType : byte
    {
        Weapon,
        Ammo,
        Material,
        Consumable,
        Armor,
        /// <summary>A carved stone sigil: one god, one spell.</summary>
        Sigil,
        /// <summary>Bought from a merchant and used up on the spot (the blessing of Favor).</summary>
        Blessing,
    }
}
