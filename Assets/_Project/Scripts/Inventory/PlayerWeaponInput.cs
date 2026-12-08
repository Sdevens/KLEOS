using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Number keys and the scroll wheel pick the local player's weapon.
    /// </summary>
    [RequireComponent(typeof(PlayerWeapons))]
    [RequireComponent(typeof(PlayerLook))]
    [DefaultExecutionOrder(-8)] // Switch first, so combat sees the new weapon this frame.
    public class PlayerWeaponInput : NetworkBehaviour
    {
        // Some computers report one wheel click as 1, others as 120.
        private const float LargeScrollStep = 120f;

        [SerializeField] private InputActionAsset _inputActions;

        [Header("Scroll wheel")]
        [Tooltip("Wheel clicks needed to switch weapon. Higher is less sensitive.")]
        [SerializeField, Min(0.5f)] private float _clicksPerSwitch = 2f;
        [Tooltip("Scrolling is ignored for this long after a switch, so one flick can't switch twice, in seconds.")]
        [SerializeField, Min(0f)] private float _scrollCooldown = 0.3f;
        [Tooltip("Half-finished scrolling is forgotten after this long without moving the wheel, in seconds.")]
        [SerializeField, Min(0f)] private float _scrollForgetTime = 0.4f;

        private PlayerWeapons _weapons;
        private PlayerLook _look;
        private InputAction _swordAction;
        private InputAction _bowAction;
        private InputAction _scrollAction;
        private float _scrolled;
        private float _lastScrollTime;
        private float _nextScrollTime;

        private void Awake()
        {
            _weapons = GetComponent<PlayerWeapons>();
            _look = GetComponent<PlayerLook>();

            _swordAction = _inputActions.FindAction("Player/Weapon1", true);
            _bowAction = _inputActions.FindAction("Player/Weapon2", true);
            _scrollAction = _inputActions.FindAction("Player/WeaponScroll", true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                _swordAction.Enable();
                _bowAction.Enable();
                _scrollAction.Enable();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
            {
                _swordAction.Disable();
                _bowAction.Disable();
                _scrollAction.Disable();
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner || !_look.HasControl)
            {
                return;
            }

            if (_swordAction.WasPressedThisFrame())
            {
                _weapons.Select(WeaponType.Sword);
            }
            else if (_bowAction.WasPressedThisFrame())
            {
                _weapons.Select(WeaponType.Bow);
            }

            UpdateScroll();
        }

        private void UpdateScroll()
        {
            float scroll = _scrollAction.ReadValue<float>();
            if (scroll == 0f || Time.time < _nextScrollTime)
            {
                return;
            }

            if (Mathf.Abs(scroll) >= LargeScrollStep * 0.5f)
            {
                scroll /= LargeScrollStep;
            }

            // Start counting again after a pause or a change of direction.
            if (Time.time - _lastScrollTime > _scrollForgetTime || scroll * _scrolled < 0f)
            {
                _scrolled = 0f;
            }

            _lastScrollTime = Time.time;
            _scrolled += scroll;

            if (Mathf.Abs(_scrolled) >= _clicksPerSwitch)
            {
                _weapons.Cycle(_scrolled > 0f ? -1 : 1);
                _scrolled = 0f;
                _nextScrollTime = Time.time + _scrollCooldown;
            }
        }
    }
}
