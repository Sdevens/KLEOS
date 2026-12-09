using System;
using System.Collections.Generic;
using SurvivalGame.Networking;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Everything a player carries: the hotbar slots for weapons and consumables, and the pouch
    /// that counts materials and ammo. Only the host can change it. The owner receives a copy;
    /// other players can't see inside it.
    /// </summary>
    [RequireComponent(typeof(LatestNetworkTransform))]
    public class PlayerInventory : NetworkBehaviour
    {
        private static readonly List<PlayerInventory> ActivePlayers = new List<PlayerInventory>();

        [SerializeField] private ItemDatabase _database;
        [SerializeField] private ItemPickup _pickupPrefab;
        [Tooltip("The hotbar and inventory screens have 5 squares; add more there if you raise this.")]
        [SerializeField, Range(1, 9)] private int _hotbarSize = 5;
        [Tooltip("What a player has after spawning or respawning.")]
        [SerializeField] private ItemAmount[] _startingItems;
        [Tooltip("How far in front of the player a dropped item lands, in meters.")]
        [SerializeField, Min(0f)] private float _dropDistance = 1.5f;
        [Tooltip("How early a drop or move may arrive at the host and still count, in seconds.")]
        [SerializeField, Min(0f)] private float _timingTolerance = 0.12f;

        private readonly NetworkList<ItemStack> _hotbar = new NetworkList<ItemStack>(
            null, NetworkVariableReadPermission.Owner);

        private readonly NetworkList<ItemStack> _pouch = new NetworkList<ItemStack>(
            null, NetworkVariableReadPermission.Owner);

        private LatestNetworkTransform _networkTransform;
        private IWeaponSwitchBlocker[] _blockers;

        /// <summary>Raised on the host and the owner whenever anything carried changes.</summary>
        public event Action Changed;

        /// <summary>The inventory belonging to this computer's player, or null.</summary>
        public static PlayerInventory Local { get; private set; }

        /// <summary>Every player in the game. The host uses this to see who is near a pickup.</summary>
        public static IReadOnlyList<PlayerInventory> All => ActivePlayers;

        public ItemDatabase Database => _database;
        public int HotbarSize => _hotbarSize;
        public ItemPickup PickupPrefab => _pickupPrefab;
        public Vector3 Position => _networkTransform.LatestPosition;

        /// <summary>Host only: true while the player can't pick up, drop or move items (dead).</summary>
        public bool IsLocked { get; set; }

        private void Awake()
        {
            _networkTransform = GetComponent<LatestNetworkTransform>();
            _blockers = GetComponents<IWeaponSwitchBlocker>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                IsLocked = false;
                GiveStartingItems();
            }

            _hotbar.OnListChanged += HandleListChanged;
            _pouch.OnListChanged += HandleListChanged;
            ActivePlayers.Add(this);
            if (GetComponent<PlayerIdentity>().IsLocalHuman)
            {
                Local = this;
            }
        }

        public override void OnNetworkDespawn()
        {
            _hotbar.OnListChanged -= HandleListChanged;
            _pouch.OnListChanged -= HandleListChanged;
            ActivePlayers.Remove(this);
            if (Local == this)
            {
                Local = null;
            }
        }

        public override void OnDestroy()
        {
            ActivePlayers.Remove(this);
            base.OnDestroy();
        }

        // ---------- Reading (host and owner) ----------

        public ItemStack GetSlot(int slot)
        {
            return slot >= 0 && slot < _hotbar.Count ? _hotbar[slot] : default;
        }

        public ItemDefinition GetItem(int slot)
        {
            return _database.Get(GetSlot(slot).ItemId);
        }

        /// <summary>How many of a material or ammo are in the pouch.</summary>
        public int GetCount(ItemDefinition item)
        {
            int index = FindInPouch(_database.GetId(item));
            return index >= 0 ? _pouch[index].Count : 0;
        }

        /// <summary>How many of an item are carried, in the hotbar and pouch together.</summary>
        public int GetTotal(ItemDefinition item)
        {
            if (!item.UsesHotbar)
            {
                return GetCount(item);
            }

            ushort id = _database.GetId(item);
            int total = 0;
            for (int i = 0; i < _hotbar.Count; i++)
            {
                if (_hotbar[i].ItemId == id)
                {
                    total += _hotbar[i].Count;
                }
            }

            return total;
        }

        /// <summary>Whether at least one more of this item fits.</summary>
        public bool HasRoom(ItemDefinition item)
        {
            if (!item.UsesHotbar)
            {
                return GetCount(item) < item.MaxStack;
            }

            ushort id = _database.GetId(item);
            for (int i = 0; i < _hotbar.Count; i++)
            {
                if (_hotbar[i].IsEmpty || (_hotbar[i].ItemId == id && _hotbar[i].Count < item.MaxStack))
                {
                    return true;
                }
            }

            return false;
        }

        // ---------- Changing (host only) ----------

        /// <summary>Host only: puts items in and returns how many fitted.</summary>
        public int Add(ItemDefinition item, int count)
        {
            if (!IsServer || item == null || count <= 0)
            {
                return 0;
            }

            ushort id = _database.GetId(item);
            if (id == 0)
            {
                return 0;
            }

            return item.UsesHotbar ? AddToHotbar(id, item.MaxStack, count) : AddToPouch(id, item.MaxStack, count);
        }

        /// <summary>Host only: takes materials or ammo out, all or nothing.</summary>
        public bool TryRemove(ItemDefinition item, int count)
        {
            if (!IsServer)
            {
                return false;
            }

            int index = FindInPouch(_database.GetId(item));
            if (index < 0 || _pouch[index].Count < count)
            {
                return false;
            }

            ItemStack stack = _pouch[index];
            stack.Count -= (ushort)count;
            _pouch[index] = stack;
            return true;
        }

        /// <summary>Host only: takes items out of one hotbar slot.</summary>
        public bool TryRemoveFromSlot(int slot, int count)
        {
            ItemStack stack = GetSlot(slot);
            if (!IsServer || stack.IsEmpty || stack.Count < count)
            {
                return false;
            }

            stack.Count -= (ushort)count;
            _hotbar[slot] = stack.Count > 0 ? stack : default;
            return true;
        }

        /// <summary>Host only: empties the inventory and hands over the starting items.</summary>
        public void GiveStartingItems()
        {
            if (!IsServer)
            {
                return;
            }

            Clear();
            foreach (ItemAmount amount in _startingItems)
            {
                Add(amount.Item, amount.Count);
            }
        }

        /// <summary>Host only: empties the inventory and returns what was in it.</summary>
        public List<ItemStack> TakeEverything()
        {
            List<ItemStack> taken = new List<ItemStack>();
            if (!IsServer)
            {
                return taken;
            }

            foreach (ItemStack stack in _hotbar)
            {
                if (!stack.IsEmpty)
                {
                    taken.Add(stack);
                }
            }

            foreach (ItemStack stack in _pouch)
            {
                if (!stack.IsEmpty)
                {
                    taken.Add(stack);
                }
            }

            Clear();
            return taken;
        }

        /// <summary>
        /// Host only: puts a stack into a hotbar slot, throwing out whatever was there. Used to
        /// swap items when the hotbar is full. Returns how many went in.
        /// </summary>
        public int SwapIntoSlot(int slot, ItemDefinition item, int count)
        {
            if (!IsServer || IsLocked || IsBusy() || !item.UsesHotbar || slot < 0 || slot >= _hotbar.Count)
            {
                return 0;
            }

            ItemStack old = _hotbar[slot];
            int taken = Mathf.Min(count, item.MaxStack);
            _hotbar[slot] = new ItemStack(_database.GetId(item), taken);
            if (!old.IsEmpty)
            {
                Throw(old);
            }

            return taken;
        }

        // ---------- Requests from the owner ----------

        /// <summary>Owner only: drops some or all of a hotbar slot into the world.</summary>
        public void Drop(int slot, int count)
        {
            if (IsOwner && count > 0 && !GetSlot(slot).IsEmpty)
            {
                DropRpc((byte)slot, (ushort)count);
            }
        }

        /// <summary>Owner only: drops some or all of a material or ammo.</summary>
        public void DropFromPouch(ItemDefinition item, int count)
        {
            if (IsOwner && count > 0 && GetCount(item) > 0)
            {
                DropFromPouchRpc(_database.GetId(item), (ushort)count);
            }
        }

        /// <summary>
        /// Owner only: drags some or all of one hotbar slot onto another. Moving only part of a
        /// stack splits it.
        /// </summary>
        public void Move(int from, int to, int count)
        {
            if (IsOwner && count > 0 && from != to && !GetSlot(from).IsEmpty)
            {
                MoveRpc((byte)from, (byte)to, (ushort)count);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DropRpc(byte slot, ushort count)
        {
            ItemStack stack = GetSlot(slot);
            if (IsLocked || IsBusy() || stack.IsEmpty || count == 0)
            {
                return;
            }

            int dropped = Mathf.Min(count, stack.Count);
            if (TryRemoveFromSlot(slot, dropped))
            {
                Throw(new ItemStack(stack.ItemId, dropped));
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DropFromPouchRpc(ushort id, ushort count)
        {
            ItemDefinition item = _database.Get(id);
            if (IsLocked || IsBusy() || item == null || item.UsesHotbar)
            {
                return;
            }

            int dropped = Mathf.Min(count, GetCount(item));
            if (dropped > 0 && TryRemove(item, dropped))
            {
                Throw(new ItemStack(id, dropped));
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void MoveRpc(byte from, byte to, ushort count)
        {
            ItemStack source = GetSlot(from);
            if (IsLocked || IsBusy() || from == to || to >= _hotbar.Count || source.IsEmpty || count == 0)
            {
                return;
            }

            ItemStack target = GetSlot(to);
            int moving = Mathf.Min(count, source.Count);
            int maxStack = _database.Get(source.ItemId).MaxStack;

            // Into an empty slot, or onto more of the same item.
            if (target.IsEmpty || (target.ItemId == source.ItemId && target.Count < maxStack))
            {
                int held = target.IsEmpty ? 0 : target.Count;
                int moved = Mathf.Min(moving, maxStack - held);
                source.Count -= (ushort)moved;
                _hotbar[to] = new ItemStack(source.ItemId, held + moved);
                _hotbar[from] = source.Count > 0 ? source : default;
                return;
            }

            // Otherwise the two slots trade places, which only a whole stack can do.
            if (moving == source.Count)
            {
                _hotbar[to] = source;
                _hotbar[from] = target;
            }
        }

        // ---------- Helpers ----------

        // Host only: tosses a stack on the ground in front of the player.
        private void Throw(ItemStack stack)
        {
            // A little scatter, so repeated drops don't hide inside each other.
            Vector3 forward = _networkTransform.LatestRotation * Quaternion.Euler(0f, UnityEngine.Random.Range(-25f, 25f), 0f) *
                Vector3.forward;
            ItemPickup.Spawn(_pickupPrefab, stack, Position, Position + forward * _dropDistance, this);
        }

        // Items can't be juggled in the middle of a swing, a dodge or a stun.
        private bool IsBusy()
        {
            foreach (IWeaponSwitchBlocker blocker in _blockers)
            {
                if (blocker.BlocksWeaponSwitch(_timingTolerance))
                {
                    return true;
                }
            }

            return false;
        }

        private void Clear()
        {
            _hotbar.Clear();
            for (int i = 0; i < _hotbarSize; i++)
            {
                _hotbar.Add(default);
            }

            _pouch.Clear();
        }

        private int AddToHotbar(ushort id, int maxStack, int count)
        {
            int left = count;

            // Top up stacks of the same item first, then use empty slots.
            for (int i = 0; i < _hotbar.Count && left > 0; i++)
            {
                ItemStack stack = _hotbar[i];
                if (stack.ItemId == id && stack.Count < maxStack)
                {
                    int added = Mathf.Min(left, maxStack - stack.Count);
                    stack.Count += (ushort)added;
                    _hotbar[i] = stack;
                    left -= added;
                }
            }

            for (int i = 0; i < _hotbar.Count && left > 0; i++)
            {
                if (_hotbar[i].IsEmpty)
                {
                    int added = Mathf.Min(left, maxStack);
                    _hotbar[i] = new ItemStack(id, added);
                    left -= added;
                }
            }

            return count - left;
        }

        private int AddToPouch(ushort id, int maxStack, int count)
        {
            int index = FindInPouch(id);
            int held = index >= 0 ? _pouch[index].Count : 0;
            int added = Mathf.Min(count, maxStack - held);
            if (added <= 0)
            {
                return 0;
            }

            ItemStack stack = new ItemStack(id, held + added);
            if (index >= 0)
            {
                _pouch[index] = stack;
            }
            else
            {
                _pouch.Add(stack);
            }

            return added;
        }

        private int FindInPouch(ushort id)
        {
            for (int i = 0; i < _pouch.Count; i++)
            {
                if (_pouch[i].ItemId == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private void HandleListChanged(NetworkListEvent<ItemStack> change)
        {
            Changed?.Invoke();
        }
    }
}
