using System;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Which weapon a player is holding. The host keeps the real answer and copies it to
    /// everyone. Your own switch shows on your screen straight away; the host can undo it.
    /// </summary>
    public class PlayerWeapons : NetworkBehaviour
    {
        [Tooltip("How early a switch may arrive at the host and still count, to absorb uneven lag, in seconds.")]
        [SerializeField, Min(0f)] private float _timingTolerance = 0.12f;

        private readonly NetworkVariable<WeaponType> _equipped = new NetworkVariable<WeaponType>();

        private IWeaponSwitchBlocker[] _blockers;
        private WeaponType _predicted;
        private byte _sequence;

        /// <summary>Raised on every computer when the held weapon changes.</summary>
        public event Action Changed;

        public WeaponType Current => IsOwner && !IsServer ? _predicted : _equipped.Value;

        private void Awake()
        {
            _blockers = GetComponents<IWeaponSwitchBlocker>();
        }

        public override void OnNetworkSpawn()
        {
            _predicted = _equipped.Value;
            _equipped.OnValueChanged += HandleEquippedChanged;
        }

        public override void OnNetworkDespawn()
        {
            _equipped.OnValueChanged -= HandleEquippedChanged;
        }

        /// <summary>Owner only: switches to a weapon.</summary>
        public void Select(WeaponType weapon)
        {
            if (!IsOwner || weapon == Current || IsBlocked(0f))
            {
                return;
            }

            _sequence++;
            if (!IsServer)
            {
                _predicted = weapon;
                Changed?.Invoke();
            }

            RequestSelectRpc(weapon, _sequence);
        }

        /// <summary>Owner only: steps through the weapons, for the scroll wheel.</summary>
        public void Cycle(int step)
        {
            int count = Enum.GetValues(typeof(WeaponType)).Length;
            int next = (((int)Current + step) % count + count) % count;
            Select((WeaponType)next);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestSelectRpc(WeaponType weapon, byte sequence)
        {
            if (!Enum.IsDefined(typeof(WeaponType), weapon) || IsBlocked(_timingTolerance))
            {
                CorrectRpc(_equipped.Value, sequence);
                return;
            }

            _equipped.Value = weapon;
        }

        // The host refused a switch, so put the real weapon back.
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void CorrectRpc(WeaponType actual, byte sequence)
        {
            // A newer switch is already on its way, so this answer is out of date.
            if (sequence == _sequence && !IsServer)
            {
                _predicted = actual;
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

        private void HandleEquippedChanged(WeaponType previous, WeaponType current)
        {
            // The owner already switched on their own screen.
            if (!IsOwner || IsServer)
            {
                Changed?.Invoke();
            }
        }
    }
}
