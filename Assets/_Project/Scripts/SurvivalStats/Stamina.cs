using System;
using UnityEngine;

namespace SurvivalGame.SurvivalStats
{
    /// <summary>
    /// Holds a stamina value that drains while something (like sprinting) is using it
    /// and refills the rest of the time.
    /// </summary>
    public class Stamina : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float _maxStamina = 100f;

        [Tooltip("Stamina lost per second while sprinting.")]
        [SerializeField, Min(0f)] private float _drainPerSecond = 20f;

        [Tooltip("Stamina gained per second while not sprinting.")]
        [SerializeField, Min(0f)] private float _regenPerSecond = 15f;

        [Tooltip("After hitting zero, stamina must refill to this fraction of the maximum before it can be used again.")]
        [SerializeField, Range(0f, 1f)] private float _recoveryFraction = 0.2f;

        private float _current;

        /// <summary>Raised whenever the stamina value changes.</summary>
        public event Action Changed;

        /// <summary>Set to true by whatever is currently using stamina.</summary>
        public bool IsDraining { get; set; }

        /// <summary>True after stamina hits zero, until it has partly recovered.</summary>
        public bool IsExhausted { get; private set; }

        /// <summary>Stamina from 0 (empty) to 1 (full).</summary>
        public float Normalized => _current / _maxStamina;

        private void Awake()
        {
            _current = _maxStamina;
        }

        private void Update()
        {
            float previous = _current;
            float ratePerSecond = IsDraining ? -_drainPerSecond : _regenPerSecond;
            _current = Mathf.Clamp(_current + ratePerSecond * Time.deltaTime, 0f, _maxStamina);

            if (_current <= 0f)
            {
                IsExhausted = true;
            }
            else if (IsExhausted && Normalized >= _recoveryFraction)
            {
                IsExhausted = false;
            }

            if (!Mathf.Approximately(previous, _current))
            {
                Changed?.Invoke();
            }
        }
    }
}
