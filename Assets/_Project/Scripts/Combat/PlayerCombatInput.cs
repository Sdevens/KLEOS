using SurvivalGame.Inventory;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Turns the local player's mouse and keys into attacks, blocks and dodges. Presses made
    /// slightly too early are remembered for a moment, so combos don't need perfect timing.
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerLook))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(PlayerControls))]
    [DefaultExecutionOrder(-6)] // Just before PlayerCombat.
    public class PlayerCombatInput : NetworkBehaviour
    {
        [Tooltip("Holding attack longer than this charges a heavy attack, in seconds.")]
        [SerializeField, Min(0.05f)] private float _holdToCharge = 0.2f;

        [Tooltip("How long an early press is remembered, in seconds.")]
        [SerializeField, Min(0f)] private float _bufferTime = 0.3f;

        [Tooltip("A block can only parry if it goes up this soon after pressing the button, in seconds.")]
        [SerializeField, Min(0f)] private float _freshBlockTime = 0.15f;

        private PlayerCombat _combat;
        private PlayerLook _look;
        private Health _health;
        private PlayerHotbar _hotbar;
        private PlayerControls _controls;
        private bool _isHoldingAttack;
        private bool _isHoldingBlock;
        private float _attackPressTime;
        private float _blockPressTime;
        private float _lightBufferedUntil = float.NegativeInfinity;
        private float _dodgeBufferedUntil = float.NegativeInfinity;
        private float _kickBufferedUntil = float.NegativeInfinity;
        private float _throwBufferedUntil = float.NegativeInfinity;
        private PlayerBow _bow;

        /// <summary>How long attack must be held before a charge starts, in seconds.</summary>
        public float HoldToCharge => _holdToCharge;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _look = GetComponent<PlayerLook>();
            _health = GetComponent<Health>();
            _hotbar = GetComponent<PlayerHotbar>();
            _controls = GetComponent<PlayerControls>();
            _bow = GetComponent<PlayerBow>();
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            // Ignore clicks while dead, during a countdown, or while the mouse is free.
            if (_health.IsDead || !_look.HasControl || PlayerControls.Frozen)
            {
                ForgetInput();
                return;
            }

            UpdateDodge();
            UpdateMoves();

            // A bow with an enemy right in front can't be drawn: clicks bash with it instead.
            if (_combat.IsBashing)
            {
                UpdateBash();
                return;
            }

            // With the bow out, the mouse buttons belong to PlayerBowInput.
            if (!_hotbar.Current.IsMelee())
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
            if (_controls.Dodge.WasPressedThisFrame)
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

        // Kick (F), feint (V) and throw (middle mouse). These work whatever else is going on, as
        // long as the combat rules allow them.
        private void UpdateMoves()
        {
            if (_controls.Kick.WasPressedThisFrame)
            {
                _kickBufferedUntil = Time.time + _bufferTime;
            }

            if (Time.time <= _kickBufferedUntil)
            {
                // A kick interrupts drawing the bow.
                if (_hotbar.Current == WeaponType.Bow && _combat.Action == CombatAction.Idle)
                {
                    _bow.CancelDraw();
                }

                if (_combat.TryKick())
                {
                    _kickBufferedUntil = float.NegativeInfinity;
                    _lightBufferedUntil = float.NegativeInfinity;
                    _isHoldingAttack = false;
                }
            }

            if (_controls.Feint.WasPressedThisFrame && _combat.TryFeint())
            {
                _lightBufferedUntil = float.NegativeInfinity;
                _isHoldingAttack = false;
            }

            if (_controls.Throw.WasPressedThisFrame)
            {
                _throwBufferedUntil = Time.time + _bufferTime;
            }

            if (Time.time <= _throwBufferedUntil && _combat.TryThrow())
            {
                _throwBufferedUntil = float.NegativeInfinity;
                _lightBufferedUntil = float.NegativeInfinity;
                _isHoldingAttack = false;
            }
        }

        // Only quick light strikes, no charging, blocking or sprint attacks.
        private void UpdateBash()
        {
            _isHoldingAttack = false;
            if (_controls.Attack.WasPressedThisFrame)
            {
                _lightBufferedUntil = Time.time + _bufferTime;
            }

            if (Time.time <= _lightBufferedUntil && _combat.TryLightAttack())
            {
                _lightBufferedUntil = float.NegativeInfinity;
            }
        }

        private void UpdateAttack()
        {
            if (_controls.Attack.WasPressedThisFrame)
            {
                _isHoldingAttack = true;
                _attackPressTime = Time.time;
            }

            if (_isHoldingAttack && !_controls.Attack.IsPressed)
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
            if (_controls.Block.WasPressedThisFrame)
            {
                _blockPressTime = Time.time;
            }

            _isHoldingBlock = _controls.Block.IsPressed;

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
            _kickBufferedUntil = float.NegativeInfinity;
            _throwBufferedUntil = float.NegativeInfinity;

            if (_combat.Action == CombatAction.Blocking || _combat.Action == CombatAction.Charging)
            {
                _combat.StopHolding();
            }
        }
    }
}
