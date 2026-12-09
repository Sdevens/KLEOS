using System;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.SurvivalStats
{
    /// <summary>
    /// Stamina for sprinting and fighting. The host keeps the real value, so nobody can
    /// attack for free; the player who owns this character receives a copy for their bar.
    /// </summary>
    public class Stamina : NetworkBehaviour
    {
        [SerializeField, Min(1f)] private float _maxStamina = 100f;

        [Tooltip("Stamina lost per second while sprinting.")]
        [SerializeField, Min(0f)] private float _drainPerSecond = 10f;
        [Tooltip("Scales what attacks, dodges and other actions cost. 0.5 = half the stamina.")]
        [SerializeField, Min(0f)] private float _costMultiplier = 0.5f;

        [Tooltip("Stamina gained per second while resting.")]
        [SerializeField, Min(0f)] private float _regenPerSecond = 25f;

        [Tooltip("Pause before refilling starts after attacking, blocking a hit or dodging, in seconds.")]
        [SerializeField, Min(0f)] private float _regenDelay = 0.6f;

        [Tooltip("After hitting zero, stamina must refill to this fraction of the maximum before sprinting again.")]
        [SerializeField, Range(0f, 1f)] private float _recoveryFraction = 0.2f;

        private readonly NetworkVariable<float> _current = new NetworkVariable<float>(
            readPerm: NetworkVariableReadPermission.Owner);

        private readonly NetworkVariable<bool> _isExhausted = new NetworkVariable<bool>(
            readPerm: NetworkVariableReadPermission.Owner);

        // Sprinting is movement, so the owner reports it. The host does the draining.
        private readonly NetworkVariable<bool> _isSprinting = new NetworkVariable<bool>(
            writePerm: NetworkVariableWritePermission.Owner);

        private float _regenAllowedTime;
        private float _lastSprintTime = float.NegativeInfinity;

        /// <summary>Raised whenever the stamina value or exhausted state changes.</summary>
        public event Action Changed;

        /// <summary>Host only: stops stamina refilling, for example while blocking.</summary>
        public bool RegenPaused { get; set; }

        /// <summary>True after stamina hits zero, until it has partly recovered.</summary>
        public bool IsExhausted => _isExhausted.Value;

        /// <summary>Stamina from 0 (empty) to 1 (full).</summary>
        public float Normalized => _current.Value / _maxStamina;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _current.Value = _maxStamina;
            }

            _current.OnValueChanged += HandleValueChanged;
            _isExhausted.OnValueChanged += HandleExhaustedChanged;
        }

        public override void OnNetworkDespawn()
        {
            _current.OnValueChanged -= HandleValueChanged;
            _isExhausted.OnValueChanged -= HandleExhaustedChanged;
        }

        /// <summary>Owner only: reports whether this player is sprinting.</summary>
        public void SetSprinting(bool isSprinting)
        {
            _isSprinting.Value = isSprinting;
        }

        /// <summary>Host only: whether the player was sprinting within the last few moments.</summary>
        public bool WasSprintingWithin(float seconds)
        {
            return Time.time - _lastSprintTime <= seconds;
        }

        /// <summary>What actions cost compared to the numbers on the attacks.</summary>
        public float CostMultiplier => _costMultiplier;

        public bool CanAfford(float cost)
        {
            return _current.Value >= cost * _costMultiplier;
        }

        /// <summary>Host only: spends stamina, or spends nothing and returns false if there is not enough.</summary>
        public bool TrySpend(float cost)
        {
            if (!IsServer || !CanAfford(cost))
            {
                return false;
            }

            cost *= _costMultiplier;

            if (cost > 0f)
            {
                SetCurrent(_current.Value - cost);
                _regenAllowedTime = Time.time + _regenDelay;
            }

            return true;
        }

        /// <summary>Host only: gives some stamina back, for example for a feinted swing.</summary>
        public void Refund(float amount)
        {
            if (IsServer && amount > 0f)
            {
                SetCurrent(_current.Value + amount);
            }
        }

        /// <summary>Host only: wears stamina down over time, stopping at zero.</summary>
        public void Drain(float amount)
        {
            if (IsServer)
            {
                SetCurrent(_current.Value - amount);
                _regenAllowedTime = Time.time + _regenDelay;
            }
        }

        /// <summary>Host only.</summary>
        public void Empty()
        {
            TrySpend(_current.Value);
        }

        /// <summary>Host only.</summary>
        public void RestoreFull()
        {
            SetCurrent(_maxStamina);
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            if (_isSprinting.Value)
            {
                _lastSprintTime = Time.time;
                SetCurrent(_current.Value - _drainPerSecond * Time.deltaTime);
            }
            else if (!RegenPaused && Time.time >= _regenAllowedTime)
            {
                SetCurrent(_current.Value + _regenPerSecond * Time.deltaTime);
            }
        }

        private void SetCurrent(float value)
        {
            _current.Value = Mathf.Clamp(value, 0f, _maxStamina);

            if (_current.Value <= 0f)
            {
                _isExhausted.Value = true;
            }
            else if (Normalized >= _recoveryFraction)
            {
                _isExhausted.Value = false;
            }
        }

        private void HandleValueChanged(float previous, float current)
        {
            Changed?.Invoke();
        }

        private void HandleExhaustedChanged(bool previous, bool current)
        {
            Changed?.Invoke();
        }
    }
}
