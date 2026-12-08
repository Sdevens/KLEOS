namespace SurvivalGame.Inventory
{
    /// <summary>
    /// What kind of thing an item is. This decides where it is carried: weapons and consumables
    /// take hotbar slots, materials and ammo are just counted in the pouch.
    /// </summary>
    public enum ItemType : byte
    {
        Weapon,
        Ammo,
        Material,
        Consumable,
    }
}
