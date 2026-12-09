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
    /// Dragging is the only way to move or drop things: onto another slot to rearrange, outside
    /// the window to drop. Right-click a stack to split it, so a drag takes only part.
    /// The game keeps running behind it.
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

        [Header("Details")]
        [SerializeField] private Text _detailTitle;
        [SerializeField] private Text _detailBody;

        [Header("Splitting a stack")]
        [Tooltip("The slider that picks how many to take. Hidden unless a stack is being split.")]
        [SerializeField] private Slider _splitSlider;

        [Header("Dragging")]
        [Tooltip("The icon that follows the mouse while dragging.")]
        [SerializeField] private Image _dragIcon;
        [SerializeField] private Text _dragCount;

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerLook _look;
        private Health _health;
        private InputAction _openAction;
        private InventorySlotView _hovered;
        private InventorySlotView _dragged;
        private InventorySlotView _split;
        private ItemDefinition _splitItem;
        private int _dragAmount;

        private int SplitAmount => (int)_splitSlider.value;

        private void Awake()
        {
            _openAction = _inputActions.FindAction("Player/Inventory", true);
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
            _splitSlider.onValueChanged.AddListener(HandleSplitAmount);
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
            _splitSlider.onValueChanged.RemoveListener(HandleSplitAmount);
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
            else if (isOpen)
            {
                LetGoOfSlider();
            }
        }

        public void SetOpen(bool isOpen)
        {
            if (_inventory == null)
            {
                return;
            }

            _panel.SetActive(isOpen);
            _look.SetMenuOpen(this, isOpen);
            _hovered = null;
            _split = null;
            StopDragging();
            if (isOpen)
            {
                Refresh();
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
                slot.RightClicked += ToggleSplit;
                slot.HoverStarted += HandleHover;
                slot.HoverEnded += HandleHoverEnd;
            }
            else
            {
                slot.DragStarted -= BeginDrag;
                slot.Dragged -= MoveDrag;
                slot.DragEnded -= EndDrag;
                slot.ReceivedDrop -= DropOn;
                slot.RightClicked -= ToggleSplit;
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

            RefreshSplit();
            ShowDetails();
        }

        // ---------- Splitting ----------

        // Right-click starts a split at half the stack; right-click again calls it off.
        private void ToggleSplit(InventorySlotView slot)
        {
            if (_dragged != null)
            {
                return;
            }

            if (_split == slot || slot.Item == null || slot.Count < 2)
            {
                _split = null;
            }
            else
            {
                _split = slot;
                _splitItem = slot.Item;
                _splitSlider.maxValue = slot.Count - 1;
                _splitSlider.SetValueWithoutNotify(slot.Count / 2);
            }

            Refresh();
        }

        // The stack may have changed under the split, for example by picking up more arrows.
        private void RefreshSplit()
        {
            if (_split != null && (_split.Item != _splitItem || _split.Count < 2))
            {
                _split = null;
            }

            _splitSlider.gameObject.SetActive(_split != null);
            if (_split != null)
            {
                _splitSlider.maxValue = _split.Count - 1;
                _split.ShowSplit(SplitAmount);
            }
        }

        private void HandleSplitAmount(float amount)
        {
            if (_split != null)
            {
                _split.ShowSplit(SplitAmount);
                ShowDetails();
            }
        }

        // A clicked slider stays selected, and the walking keys would then slide it.
        private void LetGoOfSlider()
        {
            EventSystem events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == _splitSlider.gameObject &&
                (Mouse.current == null || !Mouse.current.leftButton.isPressed))
            {
                events.SetSelectedGameObject(null);
            }
        }

        // ---------- Details ----------

        private void ShowDetails()
        {
            if (_split != null)
            {
                string target = _splitItem.UsesHotbar ? " or onto an empty slot" : string.Empty;
                SetDetails(_splitItem, $"Taking {SplitAmount} of {_split.Count}. " +
                    $"Drag the square out of the window to drop them{target}.");
                return;
            }

            ItemDefinition item = _hovered != null ? _hovered.Item : null;
            if (item == null)
            {
                _detailTitle.text = string.Empty;
                _detailBody.text = "Point at an item to see what it is.";
                return;
            }

            SetDetails(item, $"{item.Type}   {_inventory.GetTotal(item)} carried, {item.MaxStack} per " +
                $"{(item.UsesHotbar ? "slot" : "pouch")}\n{item.Description}");
        }

        private void SetDetails(ItemDefinition item, string body)
        {
            _detailTitle.text = item.DisplayName;
            _detailTitle.color = Color.Lerp(item.Color, Color.white, 0.3f);
            _detailBody.text = body;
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

        // ---------- Dragging ----------

        private void BeginDrag(InventorySlotView slot, PointerEventData eventData)
        {
            // Dragging some other square calls off the split.
            if (_split != null && _split != slot)
            {
                _split = null;
                Refresh();
            }

            _dragged = slot;
            _dragAmount = _split == slot ? SplitAmount : slot.Count;
            _dragIcon.sprite = slot.Item.Icon;
            _dragCount.text = _dragAmount > 1 ? _dragAmount.ToString() : string.Empty;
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
            if (from >= 0 && to >= 0 && from != to)
            {
                _inventory.Move(from, to, _dragAmount);
                FinishSplit();
            }
        }

        // Letting go outside the window drops it on the ground.
        private void EndDrag(PointerEventData eventData)
        {
            if (_dragged != null && !RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)_panel.transform, eventData.position))
            {
                int index = System.Array.IndexOf(_hotbarSlots, _dragged);
                if (index >= 0)
                {
                    _inventory.Drop(index, _dragAmount);
                }
                else
                {
                    _inventory.DropFromPouch(_dragged.Item, _dragAmount);
                }

                FinishSplit();
            }

            StopDragging();
        }

        private void FinishSplit()
        {
            if (_split != null)
            {
                _split = null;
                Refresh();
            }
        }

        private void StopDragging()
        {
            _dragged = null;
            _dragIcon.gameObject.SetActive(false);
        }
    }
}
