using System.Text;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The Tab screen: the hotbar, which can be rearranged by dragging, and how many materials
    /// and arrows are in the pouch. The game keeps running behind it.
    /// </summary>
    public class InventoryPanel : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;
        [Tooltip("The visible screen. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _panel;
        [Tooltip("One square per hotbar slot, left to right.")]
        [SerializeField] private InventorySlotView[] _slots;
        [SerializeField] private Text _materialsText;
        [Tooltip("The coloured square that follows the mouse while dragging.")]
        [SerializeField] private Image _dragIcon;

        private readonly StringBuilder _builder = new StringBuilder();

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerLook _look;
        private InputAction _openAction;
        private int _dragFrom = -1;

        private void Awake()
        {
            _openAction = _inputActions.FindAction("Player/Inventory", true);
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
            _openAction.Enable();

            foreach (InventorySlotView slot in _slots)
            {
                slot.DragStarted += BeginDrag;
                slot.Dragged += MoveDrag;
                slot.DragEnded += EndDrag;
                slot.ReceivedDrop += DropOn;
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

            foreach (InventorySlotView slot in _slots)
            {
                slot.DragStarted -= BeginDrag;
                slot.Dragged -= MoveDrag;
                slot.DragEnded -= EndDrag;
                slot.ReceivedDrop -= DropOn;
            }
        }

        private void Update()
        {
            if (_inventory == null)
            {
                return;
            }

            bool isOpen = _panel.activeSelf;
            bool wantsClose = isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

            // Tab only opens it while playing, not while the mouse is already free.
            if (_openAction.WasPressedThisFrame() && (isOpen || _look.HasControl))
            {
                SetOpen(!isOpen);
            }
            else if (wantsClose)
            {
                SetOpen(false);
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
            EndDrag();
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

        private void Refresh()
        {
            if (!_panel.activeSelf)
            {
                return;
            }

            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Show(_inventory.GetItem(i), _inventory.GetSlot(i).Count, i == _hotbar.SelectedSlot);
            }

            _builder.Clear();
            AppendCounts(ItemType.Material);
            _builder.AppendLine();
            AppendCounts(ItemType.Ammo);
            _materialsText.text = _builder.ToString();
        }

        private void AppendCounts(ItemType type)
        {
            foreach (ItemDefinition item in _inventory.Database.Items)
            {
                if (item.Type == type)
                {
                    _builder.AppendLine($"{item.DisplayName}:  {_inventory.GetCount(item)} / {item.MaxStack}");
                }
            }
        }

        private void BeginDrag(InventorySlotView slot, PointerEventData eventData)
        {
            _dragFrom = System.Array.IndexOf(_slots, slot);
            _dragIcon.color = slot.IconColor;
            _dragIcon.gameObject.SetActive(true);
            MoveDrag(eventData);
        }

        private void MoveDrag(PointerEventData eventData)
        {
            if (_dragFrom >= 0)
            {
                _dragIcon.rectTransform.position = eventData.position;
            }
        }

        // The host does the moving; the squares update when its answer arrives.
        private void DropOn(InventorySlotView slot)
        {
            if (_dragFrom >= 0)
            {
                _inventory.Move(_dragFrom, System.Array.IndexOf(_slots, slot));
            }
        }

        private void EndDrag()
        {
            _dragFrom = -1;
            _dragIcon.gameObject.SetActive(false);
        }
    }
}
