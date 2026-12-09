using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Player
{
    /// <summary>
    /// Mouse look for the local player. Left/right turns the whole character, up/down tilts
    /// the point the camera follows.
    /// </summary>
    [DefaultExecutionOrder(-10)] // Turn first, so movement this frame uses the new direction.
    [RequireComponent(typeof(PlayerIdentity))]
    public class PlayerLook : NetworkBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private Transform _cameraTarget;
        [SerializeField, Min(0f)] private float _mouseSensitivity = 0.06f;
        [Tooltip("How far up the player can look, in degrees.")]
        [SerializeField, Range(0f, 89f)] private float _maxLookUp = 60f;
        [Tooltip("How far down the player can look, in degrees.")]
        [SerializeField, Range(0f, 89f)] private float _maxLookDown = 70f;

        private readonly HashSet<object> _openMenus = new HashSet<object>();

        private PlayerIdentity _identity;
        private InputAction _lookAction;
        private float _pitch;

        /// <summary>
        /// True while the mouse is captured by the game. Stays false for the click that captures
        /// it, so clicking back into the window doesn't swing the sword.
        /// </summary>
        public bool HasControl { get; private set; }

        /// <summary>True while a screen such as the inventory has the mouse.</summary>
        public bool IsMenuOpen => _openMenus.Count > 0;

        /// <summary>How far up or down the player looks, in degrees. Positive is down.</summary>
        public float Pitch => _pitch;

        /// <summary>Scales mouse speed, for example while aiming.</summary>
        public float SensitivityMultiplier { get; set; } = 1f;

        private void Awake()
        {
            _identity = GetComponent<PlayerIdentity>();
            _lookAction = _inputActions.FindAction("Player/Look", true);
        }

        public override void OnNetworkSpawn()
        {
            if (_identity.IsLocalHuman)
            {
                _lookAction.Enable();
                SetCursorLocked(true);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (_identity.IsLocalHuman)
            {
                _lookAction.Disable();
                _openMenus.Clear();
                SetCursorLocked(false);
            }
        }

        /// <summary>
        /// Local player only: frees the mouse for a menu. The mouse is taken back once every
        /// menu that asked for it has closed.
        /// </summary>
        public void SetMenuOpen(object menu, bool isOpen)
        {
            bool changed = isOpen ? _openMenus.Add(menu) : _openMenus.Remove(menu);
            if (changed)
            {
                HasControl = false;
                SetCursorLocked(!IsMenuOpen);
            }
        }

        /// <summary>Bots only: turns the body and tilts the head.</summary>
        public void SetAim(float yaw, float pitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _pitch = Mathf.Clamp(pitch, -_maxLookUp, _maxLookDown);
            _cameraTarget.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            // A bot has no mouse; it is always ready to act.
            if (_identity.IsBot)
            {
                HasControl = true;
                return;
            }

            // While a menu is open, clicks belong to the menu.
            if (IsMenuOpen)
            {
                return;
            }

            HasControl = Cursor.lockState == CursorLockMode.Locked;

            // Escape frees the mouse; clicking the game captures it again.
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(false);
            }
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            // Mouse movement is already "per frame", so it must not be multiplied by deltaTime.
            Vector2 look = _lookAction.ReadValue<Vector2>() * (_mouseSensitivity * SensitivityMultiplier);
            transform.Rotate(0f, look.x, 0f);
            _pitch = Mathf.Clamp(_pitch - look.y, -_maxLookUp, _maxLookDown);
            _cameraTarget.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
