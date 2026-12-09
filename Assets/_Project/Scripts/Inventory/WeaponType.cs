namespace SurvivalGame.Inventory
{
    /// <summary>
    /// How a weapon item is used. None means the hands hold no weapon. The axe is the starting
    /// tool: it never takes a loadout slot. New kinds are added at the end so saved items keep
    /// their values.
    /// </summary>
    public enum WeaponType : byte
    {
        None,
        Sword,
        Bow,
        Axe,
        Dagger,
        ShortSword,
        Spear,
        Staff,
    }
}
