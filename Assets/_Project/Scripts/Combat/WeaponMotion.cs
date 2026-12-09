using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Small movements shared by every held weapon: bobbing in step while walking or running, and
    /// rising into the hand after switching. Looks only, and works for other players too.
    /// </summary>
    [RequireComponent(typeof(PlayerHotbar))]
    public class WeaponMotion : MonoBehaviour
    {
        [Header("Bobbing")]
        [Tooltip("How far a weapon moves with each step at a run, in meters.")]
        [SerializeField, Min(0f)] private float _bobDistance = 0.05f;
        [SerializeField, Min(0f)] private float _stepsPerMeter = 0.45f;
        [Tooltip("Speed that counts as a full run, in meters per second.")]
        [SerializeField, Min(0.1f)] private float _runSpeed = 7f;
        [SerializeField, Min(0.01f)] private float _smoothTime = 0.12f;

        [Header("Switching")]
        [SerializeField, Min(0.01f)] private float _equipTime = 0.22f;
        [Tooltip("Where a weapon rises from, relative to where it is held.")]
        [SerializeField] private Vector3 _equipFrom = new Vector3(0f, -0.45f, -0.25f);

        private PlayerHotbar _hotbar;
        private ItemDefinition _held;
        private Vector3 _lastPosition;
        private float _speed;
        private float _speedChange;
        private float _phase;
        private float _equip = 1f;

        /// <summary>Add this to a weapon's position (walking bob plus the rise after switching, used by the bow).</summary>
        public Vector3 Offset { get; private set; }

        /// <summary>Only the walking bob. Melee weapons have their own draw and stow poses.</summary>
        public Vector3 Bob { get; private set; }

        /// <summary>0 when still, 1 at a full run.</summary>
        public float Run => Mathf.Clamp01(_speed / _runSpeed);

        private void Awake()
        {
            _hotbar = GetComponent<PlayerHotbar>();
        }

        private void OnEnable()
        {
            _hotbar.Changed += StartEquip;
            _lastPosition = transform.position;
        }

        private void OnDisable()
        {
            _hotbar.Changed -= StartEquip;
        }

        // The hotbar also reports pickups and the like; only a new item in hand is raised.
        private void StartEquip()
        {
            ItemDefinition held = _hotbar.HeldItem;
            if (held != _held)
            {
                _held = held;
                _equip = 0f;
            }
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f)
            {
                return;
            }

            Vector3 moved = transform.position - _lastPosition;
            _lastPosition = transform.position;
            moved.y = 0f;

            // A teleport is not running very fast.
            float speed = Mathf.Min(moved.magnitude / Time.deltaTime, _runSpeed);
            _speed = Mathf.SmoothDamp(_speed, speed, ref _speedChange, _smoothTime);
            _phase += _speed * _stepsPerMeter * Mathf.PI * Time.deltaTime;
            _equip = Mathf.MoveTowards(_equip, 1f, Time.deltaTime / _equipTime);

            Vector3 bob = new Vector3(Mathf.Sin(_phase) * 0.5f, -Mathf.Abs(Mathf.Cos(_phase)), 0f) *
                (_bobDistance * Run);
            Bob = bob;
            Offset = bob + _equipFrom * (1f - Mathf.SmoothStep(0f, 1f, _equip));
        }
    }
}
