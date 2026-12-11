using System;
using System.Collections.Generic;
using SurvivalGame.Networking;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Everything a player carries. Picked-up items go into the pouch, which has no limit and
    /// stacks identical items. The quick loadout (keys 1 to 5) holds two melee weapons, one
    /// long-range weapon and two heals; a new item fills an empty place that fits by itself
    /// (see <see cref="Add"/>), and otherwise the player drags it there. The wood axe is separate: every player
    /// always has it and it takes no slot. Only the host can change anything. The owner
    /// receives a copy; other players can't see inside.
    /// </summary>
    [RequireComponent(typeof(LatestNetworkTransform))]
    public class PlayerInventory : NetworkBehaviour
    {
        private static readonly List<PlayerInventory> ActivePlayers = new List<PlayerInventory>();

        [SerializeField] private ItemDatabase _database;
        [SerializeField] private ItemPickup _pickupPrefab;
        [Tooltip("Every player always has this and it takes no loadout slot.")]
        [SerializeField] private ItemDefinition _axeItem;
        [Tooltip("The loadout has 5 slots: melee, melee, long range, heal, heal.")]
        [SerializeField, Range(1, 9)] private int _hotbarSize = LoadoutSlots.Count;
        [Tooltip("What a player has in the pouch after spawning or respawning. Leave empty: " +
            "players start with only the axe.")]
        [SerializeField] private ItemAmount[] _startingItems;
        [Tooltip("How far in front of the player a dropped item lands, in meters.")]
        [SerializeField, Min(0f)] private float _dropDistance = 1.5f;
        [Tooltip("How early a drop or move may arrive at the host and still count, in seconds.")]
        [SerializeField, Min(0f)] private float _timingTolerance = 0.12f;

        private readonly NetworkList<ItemStack> _hotbar = new NetworkList<ItemStack>(
            null, NetworkVariableReadPermission.Owner);

        private readonly NetworkList<ItemStack> _pouch = new NetworkList<ItemStack>(
            null, NetworkVariableReadPermission.Owner);

        // Worn armor is seen by everyone, so other players can see the helmet and chest piece.
        private readonly NetworkVariable<ushort> _helmetId = new NetworkVariable<ushort>();
        private readonly NetworkVariable<ushort> _chestId = new NetworkVariable<ushort>();
        private readonly NetworkVariable<ushort> _legsId = new NetworkVariable<ushort>();
        private readonly NetworkVariable<ushort> _bootsId = new NetworkVariable<ushort>();

        private LatestNetworkTransform _networkTransform;
        private IWeaponSwitchBlocker[] _blockers;

        /// <summary>Raised on the host and the owner whenever anything carried changes.</summary>
        public event Action Changed;

        /// <summary>The inventory belonging to this computer's player, or null.</summary>
        public static PlayerInventory Local { get; private set; }

        /// <summary>Every player in the game. The host uses this to see who is near a pickup.</summary>
        public static IReadOnlyList<PlayerInventory> All => ActivePlayers;

        public ItemDatabase Database => _database;

        /// <summary>How many quick loadout slots there are.</summary>
        public int HotbarSize => _hotbarSize;

        /// <summary>The number that stands for "the axe is in hand" in place of a slot.</summary>
        public int AxeSlot => _hotbarSize;

        public ItemDefinition AxeItem => _axeItem;

        /// <summary>The helmet being worn, or null.</summary>
        public ItemDefinition Helmet => _database.Get(_helmetId.Value);

        /// <summary>The chest piece being worn, or null.</summary>
        public ItemDefinition Chest => _database.Get(_chestId.Value);

        /// <summary>The leg armor being worn, or null.</summary>
        public ItemDefinition Legs => _database.Get(_legsId.Value);

        /// <summary>The boots being worn, or null.</summary>
        public ItemDefinition Boots => _database.Get(_bootsId.Value);

        /// <summary>What is worn in a slot, or null.</summary>
        public ItemDefinition GetWorn(ArmorSlot slot)
        {
            NetworkVariable<ushort> worn = GetWornVariable(slot);
            return worn != null ? _database.Get(worn.Value) : null;
        }

        /// <summary>Fraction of damage the worn armor removes, from 0 to 1.</summary>
        public float ArmorReduction
        {
            get
            {
                float total = (Helmet != null ? Helmet.DamageReduction : 0f) +
                    (Chest != null ? Chest.DamageReduction : 0f) +
                    (Legs != null ? Legs.DamageReduction : 0f) +
                    (Boots != null ? Boots.DamageReduction : 0f);
                return Mathf.Clamp(total, 0f, 0.9f);
            }
        }
        public ItemPickup PickupPrefab => _pickupPrefab;
        public Vector3 Position => _networkTransform.LatestPosition;

        /// <summary>How many separate entries are in the pouch.</summary>
        public int PouchCount => _pouch.Count;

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
            _helmetId.OnValueChanged += HandleArmorChanged;
            _chestId.OnValueChanged += HandleArmorChanged;
            _legsId.OnValueChanged += HandleArmorChanged;
            _bootsId.OnValueChanged += HandleArmorChanged;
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
            _helmetId.OnValueChanged -= HandleArmorChanged;
            _chestId.OnValueChanged -= HandleArmorChanged;
            _legsId.OnValueChanged -= HandleArmorChanged;
            _bootsId.OnValueChanged -= HandleArmorChanged;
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

        /// <summary>A loadout slot. The axe slot number gives the axe.</summary>
        public ItemStack GetSlot(int slot)
        {
            if (slot == AxeSlot && _axeItem != null)
            {
                return new ItemStack(_database.GetId(_axeItem), 1);
            }

            return slot >= 0 && slot < _hotbar.Count ? _hotbar[slot] : default;
        }

        public ItemDefinition GetItem(int slot)
        {
            return _database.Get(GetSlot(slot).ItemId);
        }

        public ItemStack GetPouchStack(int index)
        {
            return index >= 0 && index < _pouch.Count ? _pouch[index] : default;
        }

        /// <summary>How many of an item are in the pouch, all stacks together.</summary>
        public int GetCount(ItemDefinition item)
        {
            ushort id = _database.GetId(item);
            int total = 0;
            for (int i = 0; i < _pouch.Count; i++)
            {
                if (_pouch[i].ItemId == id)
                {
                    total += _pouch[i].Count;
                }
            }

            return total;
        }

        /// <summary>
        /// How many of an item can go into a craft. Blade weapons count wherever they are carried (the
        /// loadout too, so a held weapon can be sharpened); everything else counts from the pouch.
        /// </summary>
        public int CountForCrafting(ItemDefinition item)
        {
            return item != null && item.SharpenedVersion != null ? GetTotal(item) : GetCount(item);
        }

        /// <summary>
        /// The weapon a sharpening recipe should use: the one in hand, else one in the loadout, else
        /// one in the pouch. Null if none can be sharpened. Pass -1 for no weapon in hand.
        /// </summary>
        public ItemDefinition FindSharpenable(int heldSlot)
        {
            ItemDefinition held = GetItem(heldSlot);
            if (held != null && held.SharpenedVersion != null)
            {
                return held;
            }

            for (int slot = 0; slot < _hotbar.Count; slot++)
            {
                ItemDefinition item = GetItem(slot);
                if (item != null && item.SharpenedVersion != null)
                {
                    return item;
                }
            }

            for (int i = 0; i < _pouch.Count; i++)
            {
                ItemDefinition item = _database.Get(_pouch[i].ItemId);
                if (item != null && item.SharpenedVersion != null)
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>How many of an item are carried, in the loadout and pouch together.</summary>
        public int GetTotal(ItemDefinition item)
        {
            ushort id = _database.GetId(item);
            int total = GetCount(item);
            for (int i = 0; i < _hotbar.Count; i++)
            {
                if (_hotbar[i].ItemId == id)
                {
                    total += _hotbar[i].Count;
                }
            }

            return total;
        }

        // ---------- Changing (host only) ----------

        /// <summary>
        /// Host only: something new was added with auto-equip allowed (picked up, bought, crafted). Other systems that
        /// own their own slots (spell sigils) use it to equip into an empty slot.
        /// </summary>
        public event Action<ItemDefinition> ServerItemAdded;

        /// <summary>Host only: the same as <see cref="ServerItemAdded"/>, for any player (the narrator watches sigil claims).</summary>
        public static event Action<PlayerInventory, ItemDefinition> AnyServerItemAdded;

        /// <summary>
        /// Host only: gives items to the player and returns how many were taken (all of them). With
        /// <paramref name="autoEquip"/> on, the new item first goes where it is useful when that place is empty:
        /// armor is worn, a weapon goes in an empty loadout slot that fits, a heal tops up the same heal or takes an
        /// empty heal slot. Nothing already equipped is ever replaced. Everything else goes into the pouch, where
        /// identical items always share one stack.
        /// </summary>
        public int Add(ItemDefinition item, int count, bool autoEquip = true)
        {
            if (!IsServer || item == null || count <= 0 || item == _axeItem)
            {
                return 0;
            }

            ushort id = _database.GetId(item);
            if (id == 0)
            {
                return 0;
            }

            int left = count;
            if (autoEquip)
            {
                left -= AutoEquip(item, id, left);
            }

            if (left > 0)
            {
                AddToPouch(id, left);
            }

            if (autoEquip)
            {
                ServerItemAdded?.Invoke(item);
                AnyServerItemAdded?.Invoke(this, item);
            }

            return count;
        }

        // Host only: puts as much of a new item as is sensible into empty places, and returns how many went.
        private int AutoEquip(ItemDefinition item, ushort id, int count)
        {
            if (item.IsArmor)
            {
                NetworkVariable<ushort> worn = GetWornVariable(item.ArmorSlot);
                if (worn != null && worn.Value == 0)
                {
                    worn.Value = id;
                    return 1;
                }

                return 0;
            }

            if (!item.CanBeEquipped)
            {
                return 0;
            }

            if (item.Type == ItemType.Consumable)
            {
                int placed = 0;

                // More of a heal already in a slot tops that slot up first.
                for (int slot = 0; slot < _hotbar.Count && placed < count; slot++)
                {
                    ItemStack stack = _hotbar[slot];
                    if (stack.ItemId == id && stack.Count < item.MaxStack)
                    {
                        int added = Mathf.Min(count - placed, item.MaxStack - stack.Count);
                        _hotbar[slot] = new ItemStack(id, stack.Count + added);
                        placed += added;
                    }
                }

                if (placed == 0)
                {
                    int empty = FindEmptySlotFor(item);
                    if (empty >= 0)
                    {
                        int added = Mathf.Min(count, item.MaxStack);
                        _hotbar[empty] = new ItemStack(id, added);
                        placed += added;
                    }
                }

                return placed;
            }

            int target = FindSlotForNew(item);
            if (target < 0)
            {
                return 0;
            }

            _hotbar[target] = new ItemStack(id, 1);
            return 1;
        }

        /// <summary>Host only: tells every screen to show an item swooshing into this player's pouch.</summary>
        public void ShowPickup(ItemDefinition item, Vector3 from)
        {
            if (IsServer && item != null)
            {
                ShowPickupRpc(_database.GetId(item), from);
            }
        }

        /// <summary>Host only: takes materials or ammo out of the pouch, all or nothing.</summary>
        public bool TryRemove(ItemDefinition item, int count)
        {
            if (!IsServer || count <= 0 || GetCount(item) < count)
            {
                return false;
            }

            ushort id = _database.GetId(item);
            int left = count;
            for (int i = _pouch.Count - 1; i >= 0 && left > 0; i--)
            {
                if (_pouch[i].ItemId != id)
                {
                    continue;
                }

                ItemStack stack = _pouch[i];
                int taken = Mathf.Min(left, stack.Count);
                left -= taken;
                if (taken == stack.Count)
                {
                    _pouch.RemoveAt(i);
                }
                else
                {
                    stack.Count -= (ushort)taken;
                    _pouch[i] = stack;
                }
            }

            return true;
        }

        /// <summary>
        /// Host only: swaps one weapon for another where it is carried. The loadout slot in hand goes
        /// first, then any other loadout slot, then the pouch, so a sharpened weapon takes the old one's place.
        /// </summary>
        public bool TrySwapWeapon(ItemDefinition from, ItemDefinition to, int heldSlot)
        {
            if (!IsServer || from == null || to == null)
            {
                return false;
            }

            ushort fromId = _database.GetId(from);
            ushort toId = _database.GetId(to);
            if (heldSlot >= 0 && heldSlot < _hotbar.Count && _hotbar[heldSlot].ItemId == fromId)
            {
                _hotbar[heldSlot] = new ItemStack(toId, 1);
                return true;
            }

            for (int slot = 0; slot < _hotbar.Count; slot++)
            {
                if (_hotbar[slot].ItemId == fromId)
                {
                    _hotbar[slot] = new ItemStack(toId, 1);
                    return true;
                }
            }

            if (TryRemove(from, 1))
            {
                AddToPouch(toId, 1);
                return true;
            }

            return false;
        }

        /// <summary>Host only: takes items out of one loadout slot.</summary>
        public bool TryRemoveFromSlot(int slot, int count)
        {
            ItemStack stack = GetSlot(slot);
            if (!IsServer || slot >= _hotbar.Count || stack.IsEmpty || stack.Count < count)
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

        /// <summary>Host only: empties the inventory and returns what was in it. The axe stays.</summary>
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

            // Worn armor drops too.
            if (_helmetId.Value != 0)
            {
                taken.Add(new ItemStack(_helmetId.Value, 1));
            }

            if (_chestId.Value != 0)
            {
                taken.Add(new ItemStack(_chestId.Value, 1));
            }

            if (_legsId.Value != 0)
            {
                taken.Add(new ItemStack(_legsId.Value, 1));
            }

            if (_bootsId.Value != 0)
            {
                taken.Add(new ItemStack(_bootsId.Value, 1));
            }

            Clear();
            return taken;
        }

        // The empty loadout slot a new weapon should take, or -1. Weapons fill any empty slot that fits, except that a
        // second weapon of a kind already carried in the other melee slot only goes in when the two make a dual-wield
        // pair (two spears in hand would be pointless; two daggers are a pair).
        private int FindSlotForNew(ItemDefinition item)
        {
            if (item.Type != ItemType.Weapon || !item.CanBeEquipped)
            {
                return -1;
            }

            int empty = FindEmptySlotFor(item);
            if (empty < 0 || !item.WeaponType.IsLoadoutMelee())
            {
                return empty;
            }

            int other = empty == LoadoutSlots.MeleeA ? LoadoutSlots.MeleeB : LoadoutSlots.MeleeA;
            ItemDefinition held = GetItem(other);
            if (held != null && held.WeaponType == item.WeaponType &&
                !WeaponTypeRules.IsValidPair(held.WeaponType, item.WeaponType))
            {
                return -1;
            }

            return empty;
        }

        // The first empty loadout slot the item fits, or -1.
        private int FindEmptySlotFor(ItemDefinition item)
        {
            for (int slot = 0; slot < _hotbar.Count; slot++)
            {
                if (_hotbar[slot].IsEmpty && item.FitsLoadoutSlot(slot))
                {
                    return slot;
                }
            }

            return -1;
        }

        /// <summary>Host only: takes a weapon out of its loadout slot for good, for example when thrown.</summary>
        public ItemDefinition TakeWeaponFromSlot(int slot)
        {
            ItemDefinition item = GetItem(slot);
            if (!IsServer || item == null || item.Type != ItemType.Weapon || !TryRemoveFromSlot(slot, 1))
            {
                return null;
            }

            return item;
        }

        // ---------- Requests from the owner ----------

        /// <summary>Owner only: wears an armor piece from the pouch. Whatever was worn there goes back.</summary>
        public void EquipArmor(int pouchIndex)
        {
            ItemStack stack = GetPouchStack(pouchIndex);
            if (IsOwner && !stack.IsEmpty && _database.Get(stack.ItemId).IsArmor)
            {
                EquipArmorRpc((ushort)pouchIndex, stack.ItemId);
            }
        }

        /// <summary>Owner only: takes a worn armor piece off and puts it in the pouch.</summary>
        public void RemoveArmor(ArmorSlot slot)
        {
            if (IsOwner && slot != ArmorSlot.None)
            {
                RemoveArmorRpc(slot);
            }
        }

        /// <summary>Host only: wears an armor piece straight away, for bots and the developer tools.</summary>
        public bool WearArmor(ItemDefinition item)
        {
            if (!IsServer || item == null || !item.IsArmor)
            {
                return false;
            }

            ushort id = _database.GetId(item);
            NetworkVariable<ushort> worn = GetWornVariable(item.ArmorSlot);
            if (worn.Value != 0)
            {
                AddToPouch(worn.Value, 1);
            }

            worn.Value = id;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Owner only: drops some or all of a loadout slot into the world.</summary>
        public void Drop(int slot, int count)
        {
            if (IsOwner && count > 0 && slot >= 0 && slot < _hotbarSize && !GetSlot(slot).IsEmpty)
            {
                DropRpc((byte)slot, (ushort)count);
            }
        }

        /// <summary>Owner only: drops some or all of one pouch entry.</summary>
        public void DropFromPouch(int index, int count)
        {
            ItemStack stack = GetPouchStack(index);
            if (IsOwner && count > 0 && !stack.IsEmpty)
            {
                DropFromPouchRpc((ushort)index, stack.ItemId, (ushort)count);
            }
        }

        /// <summary>Owner only: equips some of a pouch entry into a loadout slot.</summary>
        public void Equip(int pouchIndex, int slot, int count)
        {
            ItemStack stack = GetPouchStack(pouchIndex);
            if (IsOwner && !stack.IsEmpty && slot >= 0 && slot < _hotbarSize && count > 0 &&
                _database.Get(stack.ItemId).FitsLoadoutSlot(slot))
            {
                EquipRpc((ushort)pouchIndex, stack.ItemId, (byte)slot, (ushort)count);
            }
        }

        /// <summary>Owner only: puts a loadout slot's contents back in the pouch.</summary>
        public void Unequip(int slot)
        {
            if (IsOwner && slot >= 0 && slot < _hotbarSize && !GetSlot(slot).IsEmpty)
            {
                UnequipRpc((byte)slot);
            }
        }

        /// <summary>Owner only: moves or swaps two loadout slots, when both items fit their new places.</summary>
        public void Move(int from, int to, int count)
        {
            if (IsOwner && from != to && !GetSlot(from).IsEmpty && count > 0)
            {
                MoveRpc((byte)from, (byte)to);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void EquipArmorRpc(ushort index, ushort id)
        {
            // The list may have changed since the owner clicked, so check it is the same item.
            if (IsLocked || IsBusy() || index >= _pouch.Count || _pouch[index].ItemId != id)
            {
                return;
            }

            ItemDefinition item = _database.Get(id);
            if (item == null || !item.IsArmor)
            {
                return;
            }

            TakeFromPouch(index, 1);
            WearArmor(item);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RemoveArmorRpc(ArmorSlot slot)
        {
            if (IsLocked || IsBusy())
            {
                return;
            }

            NetworkVariable<ushort> worn = GetWornVariable(slot);
            if (worn != null && worn.Value != 0)
            {
                AddToPouch(worn.Value, 1);
                worn.Value = 0;
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShowPickupRpc(ushort itemId, Vector3 from)
        {
            ItemDefinition item = _database.Get(itemId);
            if (item != null)
            {
                PouchSwoosh.Play(item, from, transform);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DropRpc(byte slot, ushort count)
        {
            ItemStack stack = GetSlot(slot);
            if (IsLocked || IsBusy() || slot >= _hotbarSize || stack.IsEmpty || count == 0)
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
        private void DropFromPouchRpc(ushort index, ushort id, ushort count)
        {
            // The list may have changed since the owner clicked, so check it is the same item.
            if (IsLocked || IsBusy() || index >= _pouch.Count || _pouch[index].ItemId != id || count == 0)
            {
                return;
            }

            ItemStack stack = _pouch[index];
            int dropped = Mathf.Min(count, stack.Count);
            TakeFromPouch(index, dropped);
            Throw(new ItemStack(id, dropped));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void EquipRpc(ushort index, ushort id, byte slot, ushort count)
        {
            if (IsLocked || IsBusy() || slot >= _hotbarSize || index >= _pouch.Count ||
                _pouch[index].ItemId != id || count == 0)
            {
                return;
            }

            ItemDefinition item = _database.Get(id);
            if (item == null || !item.FitsLoadoutSlot(slot))
            {
                return;
            }

            ItemStack source = _pouch[index];
            ItemStack target = _hotbar[slot];
            int moving = Mathf.Min(count, source.Count, item.Type == ItemType.Weapon ? 1 : item.MaxStack);

            if (!target.IsEmpty && target.ItemId == id && item.Type == ItemType.Consumable)
            {
                // More of the same heal: top the stack up.
                moving = Mathf.Min(moving, item.MaxStack - target.Count);
                if (moving <= 0)
                {
                    return;
                }

                TakeFromPouch(index, moving);
                _hotbar[slot] = new ItemStack(id, target.Count + moving);
                return;
            }

            TakeFromPouch(index, moving);
            _hotbar[slot] = new ItemStack(id, moving);

            // Whatever was in the slot goes back to the pouch.
            if (!target.IsEmpty)
            {
                AddToPouch(target.ItemId, target.Count);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void UnequipRpc(byte slot)
        {
            if (IsLocked || IsBusy() || slot >= _hotbarSize || _hotbar[slot].IsEmpty)
            {
                return;
            }

            ItemStack stack = _hotbar[slot];
            _hotbar[slot] = default;
            AddToPouch(stack.ItemId, stack.Count);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void MoveRpc(byte from, byte to)
        {
            if (IsLocked || IsBusy() || from == to || from >= _hotbarSize || to >= _hotbarSize ||
                _hotbar[from].IsEmpty)
            {
                return;
            }

            ItemStack source = _hotbar[from];
            ItemStack target = _hotbar[to];
            if (!_database.Get(source.ItemId).FitsLoadoutSlot(to) ||
                (!target.IsEmpty && !_database.Get(target.ItemId).FitsLoadoutSlot(from)))
            {
                return;
            }

            _hotbar[to] = source;
            _hotbar[from] = target;
        }

        // ---------- Helpers ----------

        // Host only: tosses a stack on the ground in front of the player.
        /// <summary>Host only: throws something this character holds outside the pouch (a spell slot's sigil) onto the ground.</summary>
        public void ServerThrow(ItemDefinition item, int count)
        {
            if (IsServer && item != null && count > 0)
            {
                Throw(new ItemStack(_database.GetId(item), count));
            }
        }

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
            _helmetId.Value = 0;
            _chestId.Value = 0;
            _legsId.Value = 0;
            _bootsId.Value = 0;
        }

        private NetworkVariable<ushort> GetWornVariable(ArmorSlot slot)
        {
            switch (slot)
            {
                case ArmorSlot.Helmet:
                    return _helmetId;
                case ArmorSlot.Chest:
                    return _chestId;
                case ArmorSlot.Legs:
                    return _legsId;
                case ArmorSlot.Boots:
                    return _bootsId;
                default:
                    return null;
            }
        }

        // Host only: removes some of one pouch entry, and the entry itself when it runs out.
        private void TakeFromPouch(int index, int count)
        {
            ItemStack stack = _pouch[index];
            if (count >= stack.Count)
            {
                _pouch.RemoveAt(index);
                return;
            }

            stack.Count -= (ushort)count;
            _pouch[index] = stack;
        }

        // Identical items always share one stack, weapons and armor included (they carry no state of their own).
        private int AddToPouch(ushort id, int count)
        {
            ItemDefinition item = _database.Get(id);
            if (item == null || count <= 0)
            {
                return 0;
            }

            int left = count;
            for (int i = 0; i < _pouch.Count && left > 0; i++)
            {
                ItemStack stack = _pouch[i];
                if (stack.ItemId == id && stack.Count < ushort.MaxValue)
                {
                    int added = Mathf.Min(left, ushort.MaxValue - stack.Count);
                    stack.Count += (ushort)added;
                    _pouch[i] = stack;
                    left -= added;
                }
            }

            while (left > 0)
            {
                int added = Mathf.Min(left, ushort.MaxValue);
                _pouch.Add(new ItemStack(id, added));
                left -= added;
            }

            return count;
        }

        private void HandleListChanged(NetworkListEvent<ItemStack> change)
        {
            Changed?.Invoke();
        }

        private void HandleArmorChanged(ushort previous, ushort current)
        {
            Changed?.Invoke();
        }
    }
}
