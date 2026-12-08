using SurvivalGame.Inventory;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Turns the local player's mouse and keys into attacks, blocks and dodges. Presses made
    /// slightly too early are remembered for a moment, so combos don't need perfect timing.
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerLook))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(PlayerWeapons))]
    [DefaultExecutionOrder(-6)] // Just before PlayerCombat.
    public class PlayerCombatInput : NetworkBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;

        [Tooltip("Holding attack longer than this charges a heavy attack, in seconds.")]
        [SerializeField, Min(0.05f)] private float _holdToCharge = 0.2f;

        [Tooltip("How long an early press is remembered, in seconds.")]
        [SerializeField, Min(0f)] private float _bufferTime = 0.3f;

        [Tooltip("A block can only parry if it goes up this soon after pressing the button, in seconds.")]
        [SerializeField, Min(0f)] private float _freshBlockTime = 0.15f;

        private PlayerCombat _combat;
        private PlayerLook _look;
        private Health _health;
        private PlayerWeapons _weapons;
        private InputAction _attackAction;
        private InputAction _blockAction;
        private InputAction _dodgeAction;
        private bool _isHoldingAttack;
        private bool _isHoldingBlock;
        private float _attackPressTime;
        private float _blockPressTime;
        private float _lightBufferedUntil = float.NegativeInfinity;
        private float _dodgeBufferedUntil = float.NegativeInfinity;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _look = GetComponent<PlayerLook>();
            _health = GetComponent<Health>();
            _weapons = GetComponent<PlayerWeapons>();

            _attackAction = _inputActions.FindAction("Player/Attack", true);
            _blockAction = _inputActions.FindAction("Player/Block", true);
            _dodgeAction = _inputActions.FindAction("Player/Dodge", true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                _attackAction.Enable();
                _blockAction.Enable();
                _dodgeAction.Enable();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
            {
                _attackAction.Disable();
                _blockAction.Disable();
                _dodgeAction.Disable();
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            // Ignore clicks while dead, or while the mouse is free (Escape was pressed).
            if (_health.IsDead || !_look.HasControl)
            {
                ForgetInput();
                return;
            }

            UpdateDodge();

            // With the bow out, the mouse buttons belong to PlayerBowInput.
            if (_weapons.Current != WeaponType.Sword)
            {
                _isHoldingAttack = false;
                _lightBufferedUntil = float.NegativeInfinity;
                return;
            }

            UpdateAttack();
            UpdateBlock();
        }

        private void UpdateDodge()
        {
            if (_dodgeAction.WasPressedThisFrame())
            {
                _dodgeBufferedUntil = Time.time + _bufferTime;
            }

            if (Time.time <= _dodgeBufferedUntil && _combat.TryDodge())
            {
                _dodgeBufferedUntil = float.NegativeInfinity;
                _lightBufferedUntil = float.NegativeInfinity;
                _isHoldingAttack = false;
            }
        }

        private void UpdateAttack()
        {
            if (_attackAction.WasPressedThisFrame())
            {
                _isHoldingAttack = true;
                _attackPressTime = Time.time;
            }

            if (_isHoldingAttack && !_attackAction.IsPressed())
            {
                _isHoldingAttack = false;
                if (_combat.Action != CombatAction.Charging)
                {
                    _lightBufferedUntil = Time.time + _bufferTime;
                }
                else if (!_combat.TryHeavyAttack())
                {
                    _combat.StopHolding();
                }
            }

            if (_isHoldingAttack && _combat.Action != CombatAction.Charging &&
                Time.time - _attackPressTime >= _holdToCharge)
            {
                _combat.TryStartCharging();
            }

            if (Time.time <= _lightBufferedUntil && _combat.TryLightAttack())
            {
                _lightBufferedUntil = float.NegativeInfinity;
            }
        }

        private void UpdateBlock()
        {
            if (_blockAction.WasPressedThisFrame())
            {
                _blockPressTime = Time.time;
            }

            _isHoldingBlock = _blockAction.IsPressed();

            if (_isHoldingBlock && !_isHoldingAttack && _combat.Action == CombatAction.Idle)
            {
                _combat.TryBlock(Time.time - _blockPressTime <= _freshBlockTime);
            }
            else if (!_isHoldingBlock && _combat.Action == CombatAction.Blocking)
            {
                _combat.StopHolding();
            }
        }

        private void ForgetInput()
        {
            _isHoldingAttack = false;
            _lightBufferedUntil = float.NegativeInfinity;
            _dodgeBufferedUntil = float.NegativeInfinity;

            if (_combat.Action == CombatAction.Blocking || _combat.Action == CombatAction.Charging)
            {
                _combat.StopHolding();
            }
        }
    }
}
