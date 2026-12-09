namespace SurvivalGame.Inventory
{
    /// <summary>
    /// How a weapon item is used. None means the hands hold no weapon. The axe is the starting
    /// tool: it never takes a loadout slot.
    /// </summary>
    public enum WeaponType : byte
    {
        None,
        Sword,
        Bow,
        Axe,
    }
}
