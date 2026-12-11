using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Player
{
    /// <summary>
    /// Mouse look for the local player, third-person shooter style. The mouse turns the camera only.
    /// Movement is relative to the camera; the body turns toward the way you run, stays still when you
    /// stand still, and turns quickly to face the camera while fighting or aiming.
    /// </summary>
    [DefaultExecutionOrder(-10)] // Turn first, so movement this frame uses the new direction.
    [RequireComponent(typeof(PlayerIdentity))]
    public class PlayerLook : NetworkBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [SerializeField] private Transform _cameraTarget;
        [SerializeField, Min(0f)] private float _mouseSensitivity = 0.03f;
        [Tooltip("How far up the player can look, in degrees.")]
        [SerializeField, Range(0f, 89f)] private float _maxLookUp = 60f;
        [Tooltip("How far down the player can look, in degrees.")]
        [SerializeField, Range(0f, 89f)] private float _maxLookDown = 70f;

        [Header("Body turning (third-person shooter style)")]
        [Tooltip("How fast the body turns toward the way you are running, in degrees per second. Standing still, the body does not turn.")]
        [SerializeField, Min(1f)] private float _moveTurnSpeed = 720f;
        [Tooltip("How fast the body turns to face the camera while attacking, blocking or aiming (degrees per second).")]
        [SerializeField, Min(1f)] private float _combatTurnSpeed = 1080f;

        private readonly HashSet<object> _openMenus = new HashSet<object>();

        private PlayerIdentity _identity;
        private InputAction _lookAction;
        private float _pitch;
        private float _cameraYaw;
        private float _lastBodyYaw;
        private PlayerControls _controls;
        private PlayerController _controller;
        private Combat.PlayerCombat _combat;
        private Combat.PlayerBow _bow;

        /// <summary>
        /// True while the mouse is captured by the game. Stays false for the click that captures
        /// it, so clicking back into the window doesn't swing the sword.
        /// </summary>
        public bool HasControl { get; private set; }

        /// <summary>True while a screen such as the inventory has the mouse.</summary>
        public bool IsMenuOpen => _openMenus.Count > 0;

        /// <summary>How far up or down the player looks, in degrees. Positive is down.</summary>
        public float Pitch => _pitch;

        /// <summary>Which way the camera looks, as a world yaw in degrees.</summary>
        public float CameraYaw => _cameraYaw;

        private readonly HashSet<object> _lookTakers = new HashSet<object>();
        private Vector2 _takenLook;

        /// <summary>True while something (holding a puzzle mirror) uses the mouse instead of the camera.</summary>
        public bool IsLookTaken => _lookTakers.Count > 0;

        /// <summary>
        /// Local player only: while taken, mouse movement stops turning the camera and is collected instead, for
        /// <see cref="ConsumeTakenLook"/> (degrees, x right, y up, already scaled by the look sensitivity).
        /// </summary>
        public void TakeLook(object who, bool taken)
        {
            if (taken ? _lookTakers.Add(who) : _lookTakers.Remove(who))
            {
                _takenLook = Vector2.zero;
            }
        }

        /// <summary>The mouse movement collected since the last call while the look is taken.</summary>
        public Vector2 ConsumeTakenLook()
        {
            Vector2 taken = _takenLook;
            _takenLook = Vector2.zero;
            return taken;
        }

        /// <summary>Scales mouse speed, for example while aiming.</summary>
        public float SensitivityMultiplier { get; set; } = 1f;

        private void Awake()
        {
            _identity = GetComponent<PlayerIdentity>();
            _lookAction = _inputActions.FindAction("Player/Look", true);
            _controls = GetComponent<PlayerControls>();
            _controller = GetComponent<PlayerController>();
            _combat = GetComponent<Combat.PlayerCombat>();
            _bow = GetComponent<Combat.PlayerBow>();
            _cameraYaw = _lastBodyYaw = transform.eulerAngles.y;
        }

        public override void OnNetworkSpawn()
        {
            _cameraYaw = _lastBodyYaw = transform.eulerAngles.y;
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
            _cameraYaw = _lastBodyYaw = yaw;
            _pitch = Mathf.Clamp(pitch, -_maxLookUp, _maxLookDown);
            _cameraTarget.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        // True while the body should face where the camera looks: swinging, blocking, drawing or aiming.
        private bool WantsToFaceCamera(out bool instant)
        {
            instant = false;
            if (_controls != null && (_controls.Attack.WasPressedThisFrame || _controls.Block.WasPressedThisFrame))
            {
                instant = true;
                return true;
            }

            if (_controls != null && (_controls.Attack.IsPressed || _controls.Block.IsPressed))
            {
                return true;
            }

            if (_combat != null && (_combat.Action == Combat.CombatAction.Charging ||
                _combat.Action == Combat.CombatAction.Attacking || _combat.Action == Combat.CombatAction.Blocking))
            {
                return true;
            }

            return _bow != null && (_bow.IsAiming || _bow.IsDrawing);
        }

        // The camera stays where the mouse put it. The body turns to face the camera while fighting,
        // turns toward the run direction while moving, and stays put when standing still.
        private void UpdateBody()
        {
            float body = transform.eulerAngles.y;

            // Something else (a teleport, a respawn) turned the body: carry the camera with it. A mantle or a ladder
            // turns the body toward the wall; the camera stays where the player put it.
            if (_controller == null || !_controller.IsScriptedMove)
            {
                _cameraYaw += Mathf.DeltaAngle(_lastBodyYaw, body);
            }

            float wanted = 0f;
            float speed = _moveTurnSpeed;
            Vector2 move = _controller != null ? _controller.MoveInput : Vector2.zero;
            if (_controller != null && _controller.IsScriptedMove)
            {
                // A mantle or a ladder holds the body's facing; the camera still turns freely.
            }
            else if (WantsToFaceCamera(out bool instant))
            {
                wanted = Mathf.DeltaAngle(body, _cameraYaw);
                speed = instant ? float.MaxValue : _combatTurnSpeed;
            }
            else if (move.sqrMagnitude > 0.01f)
            {
                float heading = _cameraYaw + Mathf.Atan2(move.x, move.y) * Mathf.Rad2Deg;
                wanted = Mathf.DeltaAngle(body, heading);
            }

            if (Mathf.Abs(wanted) > 0.001f)
            {
                float step = speed >= float.MaxValue ? Mathf.Abs(wanted) : speed * Time.deltaTime;
                body += Mathf.Clamp(wanted, -step, step);
                transform.rotation = Quaternion.Euler(0f, body, 0f);
            }

            _lastBodyYaw = transform.eulerAngles.y;
            _cameraTarget.localRotation = Quaternion.Euler(_pitch, Mathf.DeltaAngle(_lastBodyYaw, _cameraYaw), 0f);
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
                _cameraYaw = _lastBodyYaw = transform.eulerAngles.y;
                return;
            }

            // While a menu is open, clicks belong to the menu.
            if (IsMenuOpen)
            {
                return;
            }

            HasControl = Cursor.lockState == CursorLockMode.Locked;

            // Escape opens the in-match menu, which takes the mouse itself; clicking the game captures it again.
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                UpdateBody();
                return;
            }

            // Mouse movement is already "per frame", so it must not be multiplied by deltaTime.
            Vector2 look = _lookAction.ReadValue<Vector2>() *
                (_mouseSensitivity * SensitivityMultiplier * Menus.GameSettings.LookSensitivity);
            if (_lookTakers.Count > 0)
            {
                // Something else has the mouse: collect it (up is positive) and leave the camera still.
                _takenLook += look;
                UpdateBody();
                return;
            }

            if (Menus.GameSettings.InvertY)
            {
                look.y = -look.y;
            }

            // Carry the camera with a body turned by something else (a teleport), but not by a mantle or a ladder.
            float bodyBefore = transform.eulerAngles.y;
            bool carry = _controller == null || !_controller.IsScriptedMove;
            _cameraYaw += (carry ? Mathf.DeltaAngle(_lastBodyYaw, bodyBefore) : 0f) + look.x;
            _lastBodyYaw = bodyBefore;
            float angle = Menus.GameSettings.LookAngle;
            _pitch = Mathf.Clamp(_pitch - look.y, -_maxLookUp * angle, _maxLookDown * angle);
            UpdateBody();
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
