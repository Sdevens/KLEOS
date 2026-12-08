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
        [SerializeField] private InputActionAsset _inputActions;

        [Tooltip("Shortest time between scroll switches, so one flick doesn't switch twice, in seconds.")]
        [SerializeField, Min(0f)] private float _scrollCooldown = 0.15f;

        private PlayerWeapons _weapons;
        private PlayerLook _look;
        private InputAction _swordAction;
        private InputAction _bowAction;
        private InputAction _scrollAction;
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

            float scroll = _scrollAction.ReadValue<float>();
            if (scroll != 0f && Time.time >= _nextScrollTime)
            {
                _nextScrollTime = Time.time + _scrollCooldown;
                _weapons.Cycle(scroll > 0f ? -1 : 1);
            }
        }
    }
}
