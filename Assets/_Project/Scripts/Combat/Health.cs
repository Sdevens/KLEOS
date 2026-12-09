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
        private readonly NetworkVariable<float> _max = new NetworkVariable<float>();

        private float _scale = 1f;

        /// <summary>Raised on every computer whenever the value changes.</summary>
        public event Action Changed;

        public float Current => _current.Value;

        public float Max => IsSpawned ? _max.Value : _maxHealth;

        /// <summary>Health from 0 (dead) to 1 (full).</summary>
        public float Normalized => _current.Value / Max;

        public bool IsDead => IsSpawned && _current.Value <= 0f;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _max.Value = _maxHealth * _scale;
                _current.Value = _max.Value;
            }

            _current.OnValueChanged += HandleValueChanged;
        }

        public override void OnNetworkDespawn()
        {
            _current.OnValueChanged -= HandleValueChanged;
        }

        /// <summary>Host only: while true, damage does nothing. Used by the developer god mode.</summary>
        public bool PreventDamage { get; set; }

        /// <summary>Host only, before spawning: multiplies the maximum, for difficulty.</summary>
        public void ScaleMax(float scale)
        {
            _scale = scale;
        }

        /// <summary>
        /// Host only: while false, nobody takes damage (the entry windows, the tunnels and the countdowns between
        /// trials). The trial manager sets it. <see cref="Kill"/> is not affected.
        /// </summary>
        public static bool DamageEnabled { get; set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            DamageEnabled = true;
        }

        /// <summary>Host only: removes all health whatever else is going on (divine fire, developer tools).</summary>
        public void Kill()
        {
            if (IsServer)
            {
                PreventDamage = false;
                _current.Value = 0f;
            }
        }

        /// <summary>Host only.</summary>
        public void ApplyDamage(float damage)
        {
            if (IsServer && !PreventDamage && DamageEnabled)
            {
                _current.Value = Mathf.Max(0f, _current.Value - damage);
            }
        }

        /// <summary>Host only: gives some health back. Does nothing to the dead.</summary>
        public void Heal(float amount)
        {
            if (IsServer && !IsDead)
            {
                _current.Value = Mathf.Min(_max.Value, _current.Value + amount);
            }
        }

        /// <summary>Host only.</summary>
        public void RestoreFull()
        {
            if (IsServer)
            {
                _current.Value = _max.Value;
            }
        }

        private void HandleValueChanged(float previous, float current)
        {
            Changed?.Invoke();
        }
    }
}
