using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Hold left click to draw, release to shoot. Hold right click to aim.
    /// </summary>
    [RequireComponent(typeof(PlayerBow))]
    [RequireComponent(typeof(PlayerLook))]
    [DefaultExecutionOrder(-7)] // Before PlayerBow.
    public class PlayerBowInput : NetworkBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;

        private PlayerBow _bow;
        private PlayerLook _look;
        private InputAction _drawAction;
        private InputAction _aimAction;
        private bool _wantsDraw;

        private void Awake()
        {
            _bow = GetComponent<PlayerBow>();
            _look = GetComponent<PlayerLook>();

            // The same buttons as sword attack and block; which one applies depends on the weapon.
            _drawAction = _inputActions.FindAction("Player/Attack", true);
            _aimAction = _inputActions.FindAction("Player/Block", true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                _drawAction.Enable();
                _aimAction.Enable();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
            {
                _drawAction.Disable();
                _aimAction.Disable();
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            // Escape frees the mouse, which also lowers the bow.
            if (!_look.HasControl)
            {
                _wantsDraw = false;
                _bow.SetAimHeld(false);
                _bow.CancelDraw();
                return;
            }

            _bow.SetAimHeld(_aimAction.IsPressed());

            if (_drawAction.WasPressedThisFrame())
            {
                _wantsDraw = true;
            }

            if (!_drawAction.IsPressed())
            {
                _wantsDraw = false;
                _bow.Release();
            }
            else if (_wantsDraw && !_bow.IsDrawing)
            {
                // Keeps trying, so pressing slightly before the cooldown ends still works.
                _bow.TryStartDraw();
            }
        }
    }
}
