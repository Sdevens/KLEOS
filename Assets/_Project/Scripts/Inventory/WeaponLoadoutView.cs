using Unity.Netcode;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Which weapons a player carries in the melee and long-range slots, as item numbers. Sent
    /// to everyone so stowed weapons can be seen on the body, and so other screens know what
    /// the second hand holds when dual wielding. Heals and the pouch stay private.
    /// </summary>
    public struct WeaponLoadoutView : INetworkSerializeByMemcpy
    {
        public ushort MeleeA;
        public ushort MeleeB;
        public ushort Ranged;

        public ushort Get(int slot)
        {
            switch (slot)
            {
                case LoadoutSlots.MeleeA:
                    return MeleeA;
                case LoadoutSlots.MeleeB:
                    return MeleeB;
                case LoadoutSlots.Ranged:
                    return Ranged;
                default:
                    return 0;
            }
        }
    }
}
