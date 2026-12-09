using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Number keys and the scroll wheel pick the local player's loadout slot; Q takes out the axe
    /// and G drops what is in hand.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(PlayerLook))]
    [RequireComponent(typeof(PlayerIdentity))]
    [RequireComponent(typeof(PlayerControls))]
    [DefaultExecutionOrder(-8)] // Switch first, so combat sees the new item this frame.
    public class PlayerHotbarInput : NetworkBehaviour
    {
        // Some computers report one wheel click as 1, others as 120.
        private const float LargeScrollStep = 120f;

        [SerializeField] private InputActionAsset _inputActions;

        [Header("Scroll wheel")]
        [Tooltip("Wheel clicks needed to move one slot. Higher is less sensitive.")]
        [SerializeField, Min(0.5f)] private float _clicksPerSwitch = 1f;
        [Tooltip("Scrolling is ignored for this long after a switch, so one flick can't skip slots, in seconds.")]
        [SerializeField, Min(0f)] private float _scrollCooldown = 0.12f;
        [Tooltip("Half-finished scrolling is forgotten after this long without moving the wheel, in seconds.")]
        [SerializeField, Min(0f)] private float _scrollForgetTime = 0.4f;

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerLook _look;
        private PlayerIdentity _identity;
        private PlayerControls _controls;
        private InputAction[] _slotActions;
        private InputAction _previousAction;
        private InputAction _nextAction;
        private InputAction _scrollAction;
        private InputAction _axeAction;
        private float _scrolled;
        private float _lastScrollTime;
        private float _nextScrollTime;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _hotbar = GetComponent<PlayerHotbar>();
            _look = GetComponent<PlayerLook>();
            _identity = GetComponent<PlayerIdentity>();
            _controls = GetComponent<PlayerControls>();

            // One action per number key: Hotbar1, Hotbar2, and so on.
            _slotActions = new InputAction[_inventory.HotbarSize];
            for (int i = 0; i < _slotActions.Length; i++)
            {
                _slotActions[i] = _inputActions.FindAction($"Player/Hotbar{i + 1}", false);
            }

            _previousAction = _inputActions.FindAction("Player/HotbarPrevious", true);
            _nextAction = _inputActions.FindAction("Player/HotbarNext", true);
            _scrollAction = _inputActions.FindAction("Player/HotbarScroll", true);
            _axeAction = _inputActions.FindAction("Player/AxeToggle", true);
        }

        public override void OnNetworkSpawn()
        {
            SetActionsEnabled(true);
        }

        public override void OnNetworkDespawn()
        {
            SetActionsEnabled(false);
        }

        private void SetActionsEnabled(bool isEnabled)
        {
            if (!_identity.IsLocalHuman)
            {
                return;
            }

            foreach (InputAction action in _slotActions)
            {
                Toggle(action, isEnabled);
            }

            Toggle(_previousAction, isEnabled);
            Toggle(_nextAction, isEnabled);
            Toggle(_scrollAction, isEnabled);
            Toggle(_axeAction, isEnabled);
        }

        private static void Toggle(InputAction action, bool isEnabled)
        {
            if (isEnabled)
            {
                action?.Enable();
            }
            else
            {
                action?.Disable();
            }
        }

        private void Update()
        {
            if (!IsSpawned || !_identity.IsLocalHuman || !_look.HasControl)
            {
                return;
            }

            for (int i = 0; i < _slotActions.Length; i++)
            {
                if (_slotActions[i] != null && _slotActions[i].WasPressedThisFrame())
                {
                    _hotbar.Select(i);
                }
            }

            // G drops what is in hand. The axe can't be dropped.
            if (_controls.DropItem.WasPressedThisFrame && !_hotbar.IsAxeSelected)
            {
                _inventory.Drop(_hotbar.SelectedSlot, _inventory.GetSlot(_hotbar.SelectedSlot).Count);
            }

            if (_axeAction.WasPressedThisFrame())
            {
                _hotbar.ToggleAxe();
            }

            if (_previousAction.WasPressedThisFrame())
            {
                _hotbar.Cycle(-1);
            }
            else if (_nextAction.WasPressedThisFrame())
            {
                _hotbar.Cycle(1);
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
                _hotbar.Cycle(_scrolled > 0f ? -1 : 1);
                _scrolled = 0f;
                _nextScrollTime = Time.time + _scrollCooldown;
            }
        }
    }
}
