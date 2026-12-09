using System;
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

        private readonly NetworkVariable<byte> _selected = new NetworkVariable<byte>();
        private readonly NetworkVariable<ushort> _heldId = new NetworkVariable<ushort>();

        private PlayerInventory _inventory;
        private IWeaponSwitchBlocker[] _blockers;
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
            if (!IsOwner || slot < 0 || slot > _inventory.AxeSlot || slot == SelectedSlot || IsBlocked(0f))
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
                Changed?.Invoke();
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
            if (slot > _inventory.AxeSlot || IsBlocked(_timingTolerance))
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
                Changed?.Invoke();
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void ForceSelectRpc(byte slot)
        {
            if (!IsServer)
            {
                _predicted = slot;
                Changed?.Invoke();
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
                Changed?.Invoke();
            }
        }

        private void HandleInventoryChanged()
        {
            ShareHeldItem();
            if (IsOwner || IsServer)
            {
                Changed?.Invoke();
            }
        }

        private void HandleHeldChanged(ushort previous, ushort current)
        {
            if (!IsOwner && !IsServer)
            {
                Changed?.Invoke();
            }
        }

        // Host only: tells everyone what is in this player's hand.
        private void ShareHeldItem()
        {
            if (IsServer)
            {
                _heldId.Value = _inventory.GetSlot(_selected.Value).ItemId;
            }
        }
    }
}
