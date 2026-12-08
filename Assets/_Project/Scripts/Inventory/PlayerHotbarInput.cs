using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Number keys and the scroll wheel pick the local player's hotbar slot. Q drops one of the
    /// item in hand; keep holding Q to drop the rest of the stack.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(PlayerLook))]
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

        [Tooltip("Holding Q this long drops the whole stack, in seconds.")]
        [SerializeField, Min(0.1f)] private float _dropStackHoldTime = 0.5f;

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerLook _look;
        private InputAction[] _slotActions;
        private InputAction _previousAction;
        private InputAction _nextAction;
        private InputAction _scrollAction;
        private InputAction _dropAction;
        private float _scrolled;
        private float _lastScrollTime;
        private float _nextScrollTime;
        private float _dropStackTime = float.PositiveInfinity;
        private int _dropSlot;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _hotbar = GetComponent<PlayerHotbar>();
            _look = GetComponent<PlayerLook>();

            // One action per number key: Hotbar1, Hotbar2, and so on.
            _slotActions = new InputAction[_inventory.HotbarSize];
            for (int i = 0; i < _slotActions.Length; i++)
            {
                _slotActions[i] = _inputActions.FindAction($"Player/Hotbar{i + 1}", false);
            }

            _previousAction = _inputActions.FindAction("Player/HotbarPrevious", true);
            _nextAction = _inputActions.FindAction("Player/HotbarNext", true);
            _scrollAction = _inputActions.FindAction("Player/HotbarScroll", true);
            _dropAction = _inputActions.FindAction("Player/Drop", true);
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
            if (!IsOwner)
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
            Toggle(_dropAction, isEnabled);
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
            if (!IsSpawned || !IsOwner || !_look.HasControl)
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

            if (_previousAction.WasPressedThisFrame())
            {
                _hotbar.Cycle(-1);
            }
            else if (_nextAction.WasPressedThisFrame())
            {
                _hotbar.Cycle(1);
            }

            UpdateScroll();

            UpdateDrop();
        }

        private void UpdateDrop()
        {
            if (_dropAction.WasPressedThisFrame())
            {
                _dropSlot = _hotbar.SelectedSlot;
                _dropStackTime = Time.time + _dropStackHoldTime;
                _inventory.Drop(_dropSlot, false);
            }
            else if (!_dropAction.IsPressed() || _hotbar.SelectedSlot != _dropSlot)
            {
                _dropStackTime = float.PositiveInfinity;
            }
            else if (Time.time >= _dropStackTime)
            {
                _dropStackTime = float.PositiveInfinity;
                _inventory.Drop(_dropSlot, true);
            }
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
