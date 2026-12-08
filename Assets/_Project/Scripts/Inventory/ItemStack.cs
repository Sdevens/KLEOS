using System;
using Unity.Netcode;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Some number of one item, small enough to send over the network. The item is stored as
    /// its number in the Item Database; 0 means nothing.
    /// </summary>
    public struct ItemStack : INetworkSerializable, IEquatable<ItemStack>
    {
        public ushort ItemId;
        public ushort Count;

        public ItemStack(ushort itemId, int count)
        {
            ItemId = itemId;
            Count = (ushort)count;
        }

        public bool IsEmpty => ItemId == 0 || Count == 0;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ItemId);
            serializer.SerializeValue(ref Count);
        }

        public bool Equals(ItemStack other)
        {
            return ItemId == other.ItemId && Count == other.Count;
        }
    }
}
