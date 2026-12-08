using System;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// A player's arrows. Only the host can change the count; the owner receives a copy.
    /// </summary>
    public class Quiver : NetworkBehaviour
    {
        [SerializeField, Min(0)] private int _startingArrows = 20;
        [Tooltip("TESTING: shooting never uses up arrows.")]
        [SerializeField] private bool _infiniteArrows;

        private readonly NetworkVariable<int> _count = new NetworkVariable<int>(
            readPerm: NetworkVariableReadPermission.Owner);

        /// <summary>Raised whenever the number of arrows changes.</summary>
        public event Action Changed;

        public int Count => _count.Value;

        public bool IsInfinite => _infiniteArrows;

        public bool HasArrows => _infiniteArrows || _count.Value > 0;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _count.Value = _startingArrows;
            }

            _count.OnValueChanged += HandleCountChanged;
        }

        public override void OnNetworkDespawn()
        {
            _count.OnValueChanged -= HandleCountChanged;
        }

        /// <summary>Host only: takes one arrow out, or returns false if there are none.</summary>
        public bool TryTakeArrow()
        {
            if (!IsServer || !HasArrows)
            {
                return false;
            }

            if (!_infiniteArrows)
            {
                _count.Value--;
            }

            return true;
        }

        /// <summary>Host only.</summary>
        public void Refill()
        {
            if (IsServer)
            {
                _count.Value = _startingArrows;
            }
        }

        private void HandleCountChanged(int previous, int current)
        {
            Changed?.Invoke();
        }
    }
}
