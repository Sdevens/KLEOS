using System;
using SurvivalGame.Combat;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Which loadout slot, or the wood axe, a player has in hand. The host keeps the real answer. Your own switch
    /// shows on your screen straight away; the host can undo it. Other players are only told
    /// which item you are holding, not what else you carry.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    public class PlayerHotbar : NetworkBehaviour
    {
        [Tooltip("How early a switch may arrive at the host and still count, to absorb uneven lag, in seconds.")]
        [SerializeField, Min(0f)] private float _timingTolerance = 0.12f;

        [Tooltip("Which weapon kinds make a dual-wield pair, and each pair's moveset.")]
        [SerializeField] private WeaponPairTable _pairs;

        private readonly NetworkVariable<byte> _selected = new NetworkVariable<byte>();
        private readonly NetworkVariable<ushort> _heldId = new NetworkVariable<ushort>();
        private readonly NetworkVariable<WeaponLoadoutView> _loadout = new NetworkVariable<WeaponLoadoutView>();

        private PlayerInventory _inventory;
        private IWeaponSwitchBlocker[] _blockers;
        private IWeaponSelectBlocker[] _selectBlockers;
        private bool _dualDirty = true;
        private MeleeWeapon _pairMoveset;
        private int _mainSlot;
        private int _offSlot = -1;
        private byte _predicted;
        private byte _sequence;
        private int _lastLoadoutSlot;

        /// <summary>Raised on every computer when the slot or the item in hand may have changed.</summary>
        public event Action Changed;

        public int SelectedSlot => IsOwner && !IsServer ? _predicted : _selected.Value;

        /// <summary>The item in hand, or null for empty hands.</summary>
        public ItemDefinition HeldItem => IsOwner || IsServer
            ? _inventory.GetItem(SelectedSlot)
            : _inventory.Database.Get(_heldId.Value);

        /// <summary>
        /// True when melee slots 1 and 2 hold a valid pair and one of them is selected, so both
        /// weapons are in the hands.
        /// </summary>
        public bool IsDualWielding
        {
            get
            {
                RefreshDual();
                return _pairMoveset != null;
            }
        }

        /// <summary>The pair's own moveset and stats while dual wielding, otherwise null.</summary>
        public MeleeWeapon PairMoveset
        {
            get
            {
                RefreshDual();
                return _pairMoveset;
            }
        }

        /// <summary>The loadout slot of the weapon in the main hand. The selected slot unless dual wielding.</summary>
        public int MainSlot
        {
            get
            {
                RefreshDual();
                return _mainSlot;
            }
        }

        /// <summary>The loadout slot of the off-hand weapon, or -1 when not dual wielding.</summary>
        public int OffSlot
        {
            get
            {
                RefreshDual();
                return _offSlot;
            }
        }

        /// <summary>
        /// The moveset of what is in the hands: the pair's while dual wielding, otherwise the held
        /// weapon's own. Null for the bow, heals and empty hands.
        /// </summary>
        public MeleeWeapon CurrentMelee
        {
            get
            {
                if (IsDualWielding)
                {
                    return _pairMoveset;
                }

                ItemDefinition held = HeldItem;
                return held != null && held.Type == ItemType.Weapon ? held.MeleeWeapon : null;
            }
        }

        /// <summary>The weapon in the main hand, or null.</summary>
        public ItemDefinition MainHandItem => IsDualWielding ? GetWeaponInSlot(_mainSlot) : HeldItem;

        /// <summary>The weapon in the off hand, or null when not dual wielding.</summary>
        public ItemDefinition OffHandItem => IsDualWielding ? GetWeaponInSlot(_offSlot) : null;

        /// <summary>
        /// A weapon in melee slot 1 or 2, the long-range slot or the axe, as known on this computer.
        /// Everyone can see these, which is how stowed weapons show on the body.
        /// </summary>
        public ItemDefinition GetWeaponInSlot(int slot)
        {
            if (slot == _inventory.AxeSlot)
            {
                return _inventory.AxeItem;
            }

            if (IsOwner || IsServer)
            {
                return _inventory.GetItem(slot);
            }

            return _inventory.Database.Get(_loadout.Value.Get(slot));
        }

        /// <summary>The kind of weapon in hand, or None.</summary>
        public WeaponType Current
        {
            get
            {
                ItemDefinition item = HeldItem;
                return item != null && item.Type == ItemType.Weapon ? item.WeaponType : WeaponType.None;
            }
        }

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _blockers = GetComponents<IWeaponSwitchBlocker>();
            _selectBlockers = GetComponents<IWeaponSelectBlocker>();
        }

        public override void OnNetworkSpawn()
        {
            // Everyone starts with the axe in hand.
            if (IsServer)
            {
                _selected.Value = (byte)_inventory.AxeSlot;
            }

            _predicted = _selected.Value;
            _selected.OnValueChanged += HandleSelectedChanged;
            _heldId.OnValueChanged += HandleHeldChanged;
            _loadout.OnValueChanged += HandleLoadoutChanged;
            _inventory.Changed += HandleInventoryChanged;
        }

        // Runs once the inventory has been filled.
        protected override void OnNetworkPostSpawn()
        {
            HandleInventoryChanged();
        }

        public override void OnNetworkDespawn()
        {
            _selected.OnValueChanged -= HandleSelectedChanged;
            _heldId.OnValueChanged -= HandleHeldChanged;
            _loadout.OnValueChanged -= HandleLoadoutChanged;
            _inventory.Changed -= HandleInventoryChanged;
        }

        /// <summary>True while the wood axe is in hand.</summary>
        public bool IsAxeSelected => SelectedSlot == _inventory.AxeSlot;

        /// <summary>Owner only: Q. Takes out the axe, or goes back to what was in hand before.</summary>
        public void ToggleAxe()
        {
            if (!IsAxeSelected)
            {
                Select(_inventory.AxeSlot);
                return;
            }

            // Back to whatever was in hand before. If that slot has since been emptied, use the
            // first slot that has something.
            int target = _lastLoadoutSlot;
            for (int i = 0; i < _inventory.HotbarSize && _inventory.GetSlot(target).IsEmpty; i++)
            {
                target = i;
            }

            Select(target);
        }

        /// <summary>Owner only: switches to a loadout slot, or to the axe.</summary>
        public void Select(int slot)
        {
            if (!IsOwner || slot < 0 || slot > _inventory.AxeSlot || slot == SelectedSlot || IsBlocked(0f) ||
                IsSelectBlocked(0f))
            {
                return;
            }

            if (SelectedSlot != _inventory.AxeSlot)
            {
                _lastLoadoutSlot = SelectedSlot;
            }

            _sequence++;
            if (!IsServer)
            {
                _predicted = (byte)slot;
                NotifyChanged();
            }

            RequestSelectRpc((byte)slot, _sequence);
        }

        /// <summary>Owner only: steps through the loadout slots, for the scroll wheel.</summary>
        public void Cycle(int step)
        {
            int count = _inventory.HotbarSize;
            int from = IsAxeSelected ? _lastLoadoutSlot : SelectedSlot;
            Select(((from + step) % count + count) % count);
        }

        /// <summary>Host only: picks a slot without any checks, for example after the held weapon was thrown.</summary>
        public void SelectOnServer(int slot)
        {
            if (IsServer && slot >= 0 && slot <= _inventory.AxeSlot)
            {
                _selected.Value = (byte)slot;
                ForceSelectRpc((byte)slot);
            }
        }

        /// <summary>Host only: goes back to the axe in hand, for example after respawning.</summary>
        public void ResetSelection()
        {
            if (IsServer)
            {
                byte axe = (byte)_inventory.AxeSlot;
                _selected.Value = axe;
                ForceSelectRpc(axe);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestSelectRpc(byte slot, byte sequence)
        {
            if (slot > _inventory.AxeSlot || IsBlocked(_timingTolerance) || IsSelectBlocked(_timingTolerance))
            {
                CorrectRpc(_selected.Value, sequence);
                return;
            }

            _selected.Value = slot;
        }

        // The host refused a switch, so put the real slot back.
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void CorrectRpc(byte actual, byte sequence)
        {
            // A newer switch is already on its way, so this answer is out of date.
            if (sequence == _sequence && !IsServer)
            {
                _predicted = actual;
                NotifyChanged();
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void ForceSelectRpc(byte slot)
        {
            if (!IsServer)
            {
                _predicted = slot;
                NotifyChanged();
            }
        }

        private bool IsSelectBlocked(float tolerance)
        {
            foreach (IWeaponSelectBlocker blocker in _selectBlockers)
            {
                if (blocker.BlocksWeaponSelect(tolerance))
                {
                    return true;
                }
            }

            return false;
        }

        private void NotifyChanged()
        {
            _dualDirty = true;
            Changed?.Invoke();
        }

        // Works out whether the two melee slots form a pair, and which hand each goes in.
        private void RefreshDual()
        {
            if (!_dualDirty)
            {
                return;
            }

            _dualDirty = false;
            _pairMoveset = null;
            _mainSlot = SelectedSlot;
            _offSlot = -1;

            if (_pairs == null || (SelectedSlot != LoadoutSlots.MeleeA && SelectedSlot != LoadoutSlots.MeleeB))
            {
                return;
            }

            ItemDefinition a = GetWeaponInSlot(LoadoutSlots.MeleeA);
            ItemDefinition b = GetWeaponInSlot(LoadoutSlots.MeleeB);
            if (a != null && b != null && _pairs.TryFind(a.WeaponType, b.WeaponType, out MeleeWeapon moveset,
                    out bool swapped))
            {
                _pairMoveset = moveset;
                _mainSlot = swapped ? LoadoutSlots.MeleeB : LoadoutSlots.MeleeA;
                _offSlot = swapped ? LoadoutSlots.MeleeA : LoadoutSlots.MeleeB;
            }
        }

        private bool IsBlocked(float tolerance)
        {
            foreach (IWeaponSwitchBlocker blocker in _blockers)
            {
                if (blocker.BlocksWeaponSwitch(tolerance))
                {
                    return true;
                }
            }

            return false;
        }

        private void HandleSelectedChanged(byte previous, byte current)
        {
            ShareHeldItem();

            // The owner already switched on their own screen.
            if (!IsOwner || IsServer)
            {
                NotifyChanged();
            }
        }

        private void HandleInventoryChanged()
        {
            ShareHeldItem();
            if (IsOwner || IsServer)
            {
                NotifyChanged();
            }
        }

        private void HandleHeldChanged(ushort previous, ushort current)
        {
            if (!IsOwner && !IsServer)
            {
                NotifyChanged();
            }
        }

        // Other players' screens learn about stowed weapons here.
        private void HandleLoadoutChanged(WeaponLoadoutView previous, WeaponLoadoutView current)
        {
            if (!IsOwner && !IsServer)
            {
                NotifyChanged();
            }
        }

        // Host only: tells everyone what is in this player's hand.
        private void ShareHeldItem()
        {
            if (IsServer)
            {
                _heldId.Value = _inventory.GetSlot(_selected.Value).ItemId;
                _loadout.Value = new WeaponLoadoutView
                {
                    MeleeA = _inventory.GetSlot(LoadoutSlots.MeleeA).ItemId,
                    MeleeB = _inventory.GetSlot(LoadoutSlots.MeleeB).ItemId,
                    Ranged = _inventory.GetSlot(LoadoutSlots.Ranged).ItemId,
                };
            }
        }
    }
}
