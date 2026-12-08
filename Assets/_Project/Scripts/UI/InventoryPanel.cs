using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The Tab screen. Hotbar on top, pouch below, and details of whatever the mouse is over.
    /// Drag to rearrange, drag outside the window to throw away a stack, right-click or Q to
    /// drop one (with Shift, all). The game keeps running behind it.
    /// </summary>
    public class InventoryPanel : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [Tooltip("The visible screen. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _panel;
        [Tooltip("One square per hotbar slot, left to right.")]
        [SerializeField] private InventorySlotView[] _hotbarSlots;
        [Tooltip("One square per material and ammo type, in Item Database order.")]
        [SerializeField] private InventorySlotView[] _pouchSlots;
        [SerializeField] private Text _detailTitle;
        [SerializeField] private Text _detailBody;
        [Tooltip("The icon that follows the mouse while dragging.")]
        [SerializeField] private Image _dragIcon;

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerLook _look;
        private Health _health;
        private InputAction _openAction;
        private InputAction _dropAction;
        private InventorySlotView _hovered;
        private InventorySlotView _dragged;

        private void Awake()
        {
            _openAction = _inputActions.FindAction("Player/Inventory", true);
            _dropAction = _inputActions.FindAction("Player/Drop", true);
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
            _openAction.Enable();

            foreach (InventorySlotView slot in _hotbarSlots)
            {
                Listen(slot, true);
            }

            foreach (InventorySlotView slot in _pouchSlots)
            {
                Listen(slot, true);
            }
        }

        private void Start()
        {
            _panel.SetActive(false);
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
            _openAction.Disable();
            Unsubscribe();

            foreach (InventorySlotView slot in _hotbarSlots)
            {
                Listen(slot, false);
            }

            foreach (InventorySlotView slot in _pouchSlots)
            {
                Listen(slot, false);
            }
        }

        private void Update()
        {
            if (_inventory == null)
            {
                return;
            }

            bool isOpen = _panel.activeSelf;
            bool wantsClose = isOpen && (_health.IsDead ||
                (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame));

            // Tab only opens it while playing, not while the mouse is already free.
            if (_openAction.WasPressedThisFrame() && (isOpen || _look.HasControl))
            {
                SetOpen(!isOpen);
            }
            else if (wantsClose)
            {
                SetOpen(false);
            }
            else if (isOpen && _hovered != null && _dropAction.WasPressedThisFrame())
            {
                DropFrom(_hovered, IsShiftHeld());
            }
        }

        public void SetOpen(bool isOpen)
        {
            if (_inventory == null)
            {
                return;
            }

            _panel.SetActive(isOpen);
            _look.SetMenuOpen(isOpen);
            _hovered = null;
            StopDragging();
            if (isOpen)
            {
                Refresh();
            }
        }

        /// <summary>Drops one item, or the whole stack, from a square.</summary>
        public void DropFrom(InventorySlotView slot, bool all)
        {
            if (_inventory == null || slot.Item == null)
            {
                return;
            }

            int index = System.Array.IndexOf(_hotbarSlots, slot);
            if (index >= 0)
            {
                _inventory.Drop(index, all);
            }
            else
            {
                _inventory.DropFromPouch(slot.Item, all);
            }
        }

        private void Attach(LocalPlayer player)
        {
            _inventory = player.Inventory;
            _hotbar = player.Hotbar;
            _look = player.Look;
            _health = player.Health;
            _hotbar.Changed += Refresh;
        }

        private void Detach()
        {
            Unsubscribe();

            // The panel may already be gone if the whole scene is closing.
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void Unsubscribe()
        {
            if (_inventory != null)
            {
                _hotbar.Changed -= Refresh;
                _inventory = null;
            }
        }

        private void Listen(InventorySlotView slot, bool isListening)
        {
            if (isListening)
            {
                slot.DragStarted += BeginDrag;
                slot.Dragged += MoveDrag;
                slot.DragEnded += EndDrag;
                slot.ReceivedDrop += DropOn;
                slot.RightClicked += HandleRightClick;
                slot.HoverStarted += HandleHover;
                slot.HoverEnded += HandleHoverEnd;
            }
            else
            {
                slot.DragStarted -= BeginDrag;
                slot.Dragged -= MoveDrag;
                slot.DragEnded -= EndDrag;
                slot.ReceivedDrop -= DropOn;
                slot.RightClicked -= HandleRightClick;
                slot.HoverStarted -= HandleHover;
                slot.HoverEnded -= HandleHoverEnd;
            }
        }

        private void Refresh()
        {
            if (!_panel.activeSelf)
            {
                return;
            }

            for (int i = 0; i < _hotbarSlots.Length; i++)
            {
                _hotbarSlots[i].Show(_inventory.GetItem(i), _inventory.GetSlot(i).Count, i == _hotbar.SelectedSlot);
            }

            int next = 0;
            foreach (ItemDefinition item in _inventory.Database.Items)
            {
                if (!item.UsesHotbar && next < _pouchSlots.Length)
                {
                    _pouchSlots[next++].ShowPouch(item, _inventory.GetCount(item));
                }
            }

            ShowDetails();
        }

        private void ShowDetails()
        {
            ItemDefinition item = _hovered != null ? _hovered.Item : null;
            if (item == null)
            {
                _detailTitle.text = string.Empty;
                _detailBody.text = "Point at an item to see what it is.";
                return;
            }

            _detailTitle.text = item.DisplayName;
            _detailTitle.color = Color.Lerp(item.Color, Color.white, 0.3f);
            _detailBody.text = $"{item.Type}   {_inventory.GetTotal(item)} carried, {item.MaxStack} per " +
                $"{(item.UsesHotbar ? "slot" : "pouch")}\n{item.Description}";
        }

        private void HandleHover(InventorySlotView slot)
        {
            _hovered = slot;
            ShowDetails();
        }

        private void HandleHoverEnd(InventorySlotView slot)
        {
            if (_hovered == slot)
            {
                _hovered = null;
                ShowDetails();
            }
        }

        private void HandleRightClick(InventorySlotView slot)
        {
            DropFrom(slot, IsShiftHeld());
        }

        private void BeginDrag(InventorySlotView slot, PointerEventData eventData)
        {
            _dragged = slot;
            _dragIcon.sprite = slot.Item.Icon;
            _dragIcon.gameObject.SetActive(true);
            MoveDrag(eventData);
        }

        private void MoveDrag(PointerEventData eventData)
        {
            if (_dragged != null)
            {
                _dragIcon.rectTransform.position = eventData.position;
            }
        }

        // The host does the moving; the squares update when its answer arrives.
        private void DropOn(InventorySlotView slot)
        {
            int from = System.Array.IndexOf(_hotbarSlots, _dragged);
            int to = System.Array.IndexOf(_hotbarSlots, slot);
            if (from >= 0 && to >= 0)
            {
                _inventory.Move(from, to);
            }
        }

        // Letting go outside the window throws the stack on the ground.
        private void EndDrag(PointerEventData eventData)
        {
            if (_dragged != null && !RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)_panel.transform, eventData.position))
            {
                DropFrom(_dragged, true);
            }

            StopDragging();
        }

        private void StopDragging()
        {
            _dragged = null;
            _dragIcon.gameObject.SetActive(false);
        }

        private static bool IsShiftHeld()
        {
            return Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
        }
    }
}
