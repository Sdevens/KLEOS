using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Hold left click to draw, release to shoot. Hold right click to aim.
    /// </summary>
    [RequireComponent(typeof(PlayerBow))]
    [RequireComponent(typeof(PlayerLook))]
    [RequireComponent(typeof(PlayerControls))]
    [DefaultExecutionOrder(-7)] // Before PlayerBow.
    public class PlayerBowInput : NetworkBehaviour
    {
        private PlayerBow _bow;
        private PlayerLook _look;
        private PlayerControls _controls;
        private bool _wantsDraw;

        private void Awake()
        {
            _bow = GetComponent<PlayerBow>();
            _look = GetComponent<PlayerLook>();
            _controls = GetComponent<PlayerControls>();
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            // Escape frees the mouse, which also lowers the bow. So does a countdown.
            if (!_look.HasControl || PlayerControls.Frozen)
            {
                _wantsDraw = false;
                _bow.SetAimHeld(false);
                _bow.CancelDraw();
                return;
            }

            // The same buttons as sword attack and block; which one applies depends on the weapon.
            _bow.SetAimHeld(_controls.Block.IsPressed);

            if (_controls.Attack.WasPressedThisFrame)
            {
                _wantsDraw = true;
            }

            if (!_controls.Attack.IsPressed)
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
