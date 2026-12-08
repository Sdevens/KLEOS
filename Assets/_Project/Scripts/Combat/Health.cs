using System;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Hit points. Only the host can change them; everyone else receives a copy.
    /// </summary>
    public class Health : NetworkBehaviour
    {
        [SerializeField, Min(1f)] private float _maxHealth = 100f;

        private readonly NetworkVariable<float> _current = new NetworkVariable<float>();

        /// <summary>Raised on every computer whenever the value changes.</summary>
        public event Action Changed;

        public float Current => _current.Value;

        public float Max => _maxHealth;

        /// <summary>Health from 0 (dead) to 1 (full).</summary>
        public float Normalized => _current.Value / _maxHealth;

        public bool IsDead => IsSpawned && _current.Value <= 0f;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _current.Value = _maxHealth;
            }

            _current.OnValueChanged += HandleValueChanged;
        }

        public override void OnNetworkDespawn()
        {
            _current.OnValueChanged -= HandleValueChanged;
        }

        /// <summary>Host only.</summary>
        public void ApplyDamage(float damage)
        {
            if (IsServer)
            {
                _current.Value = Mathf.Max(0f, _current.Value - damage);
            }
        }

        /// <summary>Host only.</summary>
        public void RestoreFull()
        {
            if (IsServer)
            {
                _current.Value = _maxHealth;
            }
        }

        private void HandleValueChanged(float previous, float current)
        {
            Changed?.Invoke();
        }
    }
}
