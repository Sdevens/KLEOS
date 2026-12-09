using System.Collections.Generic;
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
    /// The inventory screen. Hold Tab to look inside, or press I to open it and I again to close.
    /// The five loadout squares sit on top; below them is the pouch, a scrolling grid with room
    /// for everything picked up. Drag from the pouch onto a loadout square to equip it, drag a
    /// loadout item back onto the pouch to put it away, and drag out of the window to drop it.
    /// Right-click a stack to split it, so a drag takes only part. Armor goes on by dragging it from
    /// the pouch onto the Helmet square (left of the loadout) or the Chest square (right of it), and
    /// comes off by dragging it back onto the pouch. The game keeps running behind it.
    /// </summary>
    public class InventoryPanel : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [Tooltip("The visible screen. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _panel;
        [Tooltip("One square per loadout slot, left to right: melee, melee, long range, heal, heal.")]
        [SerializeField] private InventorySlotView[] _hotbarSlots;

        [Header("Pouch")]
        [Tooltip("The area that shows the pouch. Items dropped here are put away.")]
        [SerializeField] private RectTransform _pouchView;
        [Tooltip("The grid the pouch squares are made in. Needs a layout group.")]
        [SerializeField] private RectTransform _pouchContent;
        [Tooltip("A square to copy for each pouch entry. Keep it switched off.")]
        [SerializeField] private InventorySlotView _pouchTemplate;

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

        private static readonly string[] SlotCaptions = { "Melee", "Melee", "Ranged", "Heal", "Heal" };

        private readonly List<InventorySlotView> _pouchSlots = new List<InventorySlotView>();

        // The two armor squares are copies of the last loadout square, made when the screen starts.
        private InventorySlotView _helmetSlot;
        private InventorySlotView _chestSlot;

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerLook _look;
        private Health _health;
        private InputAction _holdAction;
        private InputAction _toggleAction;
        private InventorySlotView _hovered;
        private InventorySlotView _dragged;
        private InventorySlotView _split;
        private ItemDefinition _splitItem;
        private int _dragAmount;
        private bool _openedByHolding;

        private int SplitAmount => (int)_splitSlider.value;

        private void Awake()
        {
            _holdAction = _inputActions.FindAction("Player/Inventory", true);
            _toggleAction = _inputActions.FindAction("Player/InventoryToggle", true);
            _pouchTemplate.gameObject.SetActive(false);

            for (int i = 0; i < _hotbarSlots.Length && i < SlotCaptions.Length; i++)
            {
                _hotbarSlots[i].SetCaption(SlotCaptions[i]);
            }

            _helmetSlot = MakeArmorSlot("Helmet", -270f);
            _chestSlot = MakeArmorSlot("Chest", 270f);
        }

        // A smaller square beside the loadout row, for one piece of worn armor.
        private InventorySlotView MakeArmorSlot(string caption, float x)
        {
            InventorySlotView source = _hotbarSlots[_hotbarSlots.Length - 1];
            InventorySlotView slot = Instantiate(source, source.transform.parent);
            slot.name = caption + " Slot";
            RectTransform rect = (RectTransform)slot.transform;
            rect.anchoredPosition = new Vector2(x, ((RectTransform)source.transform).anchoredPosition.y);
            rect.sizeDelta = new Vector2(64f, 64f);
            slot.SetCaption(caption);
            return slot;
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
            _splitSlider.onValueChanged.AddListener(HandleSplitAmount);
            _holdAction.Enable();
            _toggleAction.Enable();

            foreach (InventorySlotView slot in _hotbarSlots)
            {
                Listen(slot, true);
            }

            foreach (InventorySlotView slot in _pouchSlots)
            {
                Listen(slot, true);
            }

            Listen(_helmetSlot, true);
            Listen(_chestSlot, true);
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
            _holdAction.Disable();
            _toggleAction.Disable();
            Unsubscribe();

            foreach (InventorySlotView slot in _hotbarSlots)
            {
                Listen(slot, false);
            }

            foreach (InventorySlotView slot in _pouchSlots)
            {
                Listen(slot, false);
            }

            Listen(_helmetSlot, false);
            Listen(_chestSlot, false);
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

            if (wantsClose)
            {
                SetOpen(false);
            }
            else if (_toggleAction.WasPressedThisFrame() && (isOpen || _look.HasControl))
            {
                // I opens it and closes it, whichever way it was opened.
                _openedByHolding = false;
                SetOpen(!isOpen);
            }
            else if (!isOpen && _holdAction.WasPressedThisFrame() && _look.HasControl)
            {
                // Tab shows it only while held.
                _openedByHolding = true;
                SetOpen(true);
            }
            else if (isOpen && _openedByHolding && _holdAction.WasReleasedThisFrame())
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
                slot.RightClicked += ToggleSplit;
                slot.HoverStarted += HandleHover;
                slot.HoverEnded += HandleHoverEnd;
            }
            else
            {
                slot.DragStarted -= BeginDrag;
                slot.Dragged -= MoveDrag;
                slot.DragEnded -= EndDrag;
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
                _hotbarSlots[i].Show(_inventory.GetItem(i), _inventory.GetSlot(i).Count, i == _hotbar.SelectedSlot ||
                    (_hotbar.IsDualWielding && (i == _hotbar.MainSlot || i == _hotbar.OffSlot)));
            }

            _helmetSlot.Show(_inventory.Helmet, 1, false);
            _chestSlot.Show(_inventory.Chest, 1, false);

            // One square per pouch entry; the squares are reused as the pouch grows and shrinks.
            int count = _inventory.PouchCount;
            while (_pouchSlots.Count < count)
            {
                InventorySlotView slot = Instantiate(_pouchTemplate, _pouchContent);
                Listen(slot, true);
                _pouchSlots.Add(slot);
            }

            for (int i = 0; i < _pouchSlots.Count; i++)
            {
                bool inUse = i < count;
                _pouchSlots[i].gameObject.SetActive(inUse);
                if (inUse)
                {
                    ItemStack stack = _inventory.GetPouchStack(i);
                    _pouchSlots[i].Show(_inventory.Database.Get(stack.ItemId), stack.Count, false);
                }
            }

            // A hovered square may have been emptied or moved under the mouse.
            if (_hovered != null && !_hovered.gameObject.activeInHierarchy)
            {
                _hovered = null;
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
            if (_split != null && (_split.Item != _splitItem || _split.Count < 2 || !_split.gameObject.activeSelf))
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
                SetDetails(_splitItem, $"Taking {SplitAmount} of {_split.Count}. " +
                    "Drag the square out of the window to drop them.");
                return;
            }

            ItemDefinition item = _hovered != null ? _hovered.Item : null;
            if (item == null)
            {
                _detailTitle.text = string.Empty;
                _detailBody.text = _inventory.PouchCount == 0
                    ? "Your pouch is empty. Walk over items or press E to pick them up."
                    : "Drag items from the pouch onto the loadout squares to equip them. " +
                    "Drag armor onto the Helmet or Chest square to wear it.";
                return;
            }

            string extra = item.IsArmor ? $"\nTakes {item.DamageReduction * 100f:0}% off damage you take." : string.Empty;
            SetDetails(item, $"{item.Type}   {_inventory.GetTotal(item)} carried\n{item.Description}{extra}");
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

        // Where the square was let go decides what happens. The host does the real work; the
        // squares update when its answer arrives.
        private void EndDrag(PointerEventData eventData)
        {
            if (_dragged == null)
            {
                return;
            }

            Vector2 point = eventData.position;
            int fromLoadout = System.Array.IndexOf(_hotbarSlots, _dragged);
            int fromPouch = _pouchSlots.IndexOf(_dragged);
            int toLoadout = FindLoadoutSlotAt(point);
            ArmorSlot fromArmor = _dragged == _helmetSlot ? ArmorSlot.Helmet
                : _dragged == _chestSlot ? ArmorSlot.Chest : ArmorSlot.None;
            ArmorSlot toArmor = _helmetSlot != null && Contains(_helmetSlot, point) ? ArmorSlot.Helmet
                : _chestSlot != null && Contains(_chestSlot, point) ? ArmorSlot.Chest : ArmorSlot.None;
            bool inWindow = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_panel.transform, point);

            if (!inWindow)
            {
                // Letting go outside the window drops it on the ground.
                if (fromLoadout >= 0)
                {
                    _inventory.Drop(fromLoadout, _dragAmount);
                }
                else if (fromPouch >= 0)
                {
                    _inventory.DropFromPouch(fromPouch, _dragAmount);
                }

                FinishSplit();
            }
            else if (fromPouch >= 0 && toArmor != ArmorSlot.None)
            {
                // Only the right kind of armor goes on a square.
                ItemDefinition item = _dragged.Item;
                if (item != null && item.IsArmor && item.ArmorSlot == toArmor)
                {
                    _inventory.EquipArmor(fromPouch);
                }

                FinishSplit();
            }
            else if (fromArmor != ArmorSlot.None && RectTransformUtility.RectangleContainsScreenPoint(_pouchView, point))
            {
                _inventory.RemoveArmor(fromArmor);
            }
            else if (fromPouch >= 0 && toLoadout >= 0)
            {
                _inventory.Equip(fromPouch, toLoadout, _dragAmount);
                FinishSplit();
            }
            else if (fromLoadout >= 0 && toLoadout >= 0)
            {
                _inventory.Move(fromLoadout, toLoadout, _dragAmount);
                FinishSplit();
            }
            else if (fromLoadout >= 0 && RectTransformUtility.RectangleContainsScreenPoint(_pouchView, point))
            {
                _inventory.Unequip(fromLoadout);
                FinishSplit();
            }

            StopDragging();
        }

        private static bool Contains(InventorySlotView slot, Vector2 point)
        {
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)slot.transform, point);
        }

        private int FindLoadoutSlotAt(Vector2 point)
        {
            for (int i = 0; i < _hotbarSlots.Length; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_hotbarSlots[i].transform, point))
                {
                    return i;
                }
            }

            return -1;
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
