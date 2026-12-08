using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.SurvivalStats
{
    /// <summary>
    /// Left click with a consumable in hand uses one. The host removes it from the inventory
    /// and restores the health a little at a time.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(PlayerLook))]
    [RequireComponent(typeof(Health))]
    public class PlayerConsumables : NetworkBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [Tooltip("How early a use may arrive at the host and still count, in seconds.")]
        [SerializeField, Min(0f)] private float _timingTolerance = 0.12f;

        private readonly NetworkVariable<bool> _isHealing = new NetworkVariable<bool>(
            readPerm: NetworkVariableReadPermission.Owner);

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerLook _look;
        private Health _health;
        private IWeaponSwitchBlocker[] _blockers;
        private InputAction _useAction;
        private float _healLeft;
        private float _healPerSecond;

        /// <summary>Host and owner: true while a consumable is still restoring health.</summary>
        public bool IsHealing => _isHealing.Value;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _hotbar = GetComponent<PlayerHotbar>();
            _look = GetComponent<PlayerLook>();
            _health = GetComponent<Health>();
            _blockers = GetComponents<IWeaponSwitchBlocker>();

            // The same button as attacking; which one applies depends on what is in hand.
            _useAction = _inputActions.FindAction("Player/Attack", true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                StopHealing();
            }

            if (IsOwner)
            {
                _useAction.Enable();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
            {
                _useAction.Disable();
            }
        }

        /// <summary>Owner only: uses the item in hand, if it is a consumable.</summary>
        public void Use()
        {
            ItemDefinition item = _hotbar.HeldItem;
            if (IsOwner && item != null && item.Type == ItemType.Consumable)
            {
                UseRpc();
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsOwner && _look.HasControl && _useAction.WasPressedThisFrame())
            {
                Use();
            }

            if (IsServer && _isHealing.Value)
            {
                Heal();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void UseRpc()
        {
            ItemDefinition item = _hotbar.HeldItem;

            // Not wasted: refused at full health or while one is already working.
            if (item == null || item.Type != ItemType.Consumable || _inventory.IsLocked || _isHealing.Value ||
                _health.IsDead || _health.Current >= _health.Max || IsBusy())
            {
                return;
            }

            if (_inventory.TryRemoveFromSlot(_hotbar.SelectedSlot, 1))
            {
                _healLeft = item.HealAmount;
                _healPerSecond = item.HealAmount / item.HealDuration;
                _isHealing.Value = true;
            }
        }

        // Host only.
        private void Heal()
        {
            if (_health.IsDead)
            {
                StopHealing();
                return;
            }

            float amount = Mathf.Min(_healLeft, _healPerSecond * Time.deltaTime);
            _health.Heal(amount);
            _healLeft -= amount;
            if (_healLeft <= 0f)
            {
                StopHealing();
            }
        }

        private void StopHealing()
        {
            _healLeft = 0f;
            _isHealing.Value = false;
        }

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
    }
}
