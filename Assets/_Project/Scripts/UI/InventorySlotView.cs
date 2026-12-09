using System;
using SurvivalGame.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// One square of the loadout or pouch: the item's icon, name and count. In the inventory
    /// screen it reports hovering, clicking and dragging.
    /// </summary>
    public class InventorySlotView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private Image _background;
        [SerializeField] private Image _icon;
        [SerializeField] private Text _nameText;
        [SerializeField] private Text _countText;
        [Tooltip("Optional. Says what the slot is for, such as Melee. Shown only while the slot is empty.")]
        [SerializeField] private Text _captionText;
        [SerializeField] private Color _normalColor = new Color(0.08f, 0.09f, 0.12f, 0.7f);
        [SerializeField] private Color _hoverColor = new Color(0.28f, 0.31f, 0.4f, 0.9f);
        [SerializeField] private Color _selectedColor = new Color(0.85f, 0.65f, 0.15f, 0.9f);
        [Tooltip("Colour of the count while this stack is being split.")]
        [SerializeField] private Color _splitColor = new Color(1f, 0.85f, 0.3f);

        private bool _isSelected;
        private bool _isHovered;

        public event Action<InventorySlotView, PointerEventData> DragStarted;
        public event Action<PointerEventData> Dragged;
        public event Action<PointerEventData> DragEnded;

        /// <summary>Something dragged was let go over this square.</summary>
        public event Action<InventorySlotView> ReceivedDrop;

        public event Action<InventorySlotView> RightClicked;
        public event Action<InventorySlotView> HoverStarted;
        public event Action<InventorySlotView> HoverEnded;

        /// <summary>The item shown here, or null.</summary>
        public ItemDefinition Item { get; private set; }

        public int Count { get; private set; }

        /// <summary>Shows a hotbar slot.</summary>
        public void Show(ItemDefinition item, int count, bool isSelected)
        {
            Set(item, count, isSelected);
            _countText.text = count > 1 ? count.ToString() : string.Empty;
        }

        /// <summary>Sets the words shown while the slot is empty.</summary>
        public void SetCaption(string caption)
        {
            if (_captionText != null)
            {
                _captionText.text = caption;
            }
        }

        /// <summary>Shows how much of this stack the next drag will take.</summary>
        public void ShowSplit(int amount)
        {
            _countText.text = $"{amount}/{Count}";
            _countText.color = _splitColor;
        }

        private void Set(ItemDefinition item, int count, bool isSelected)
        {
            _countText.color = Color.white;
            Item = item;
            Count = count;
            _isSelected = isSelected;

            _icon.enabled = item != null;
            if (item != null)
            {
                _icon.sprite = item.Icon;
                _icon.color = Color.white;
            }

            if (_captionText != null)
            {
                _captionText.enabled = item == null;
            }

            _nameText.text = item != null ? item.DisplayName : string.Empty;
            _nameText.color = count > 0 ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            Paint();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Item != null && Count > 0)
            {
                DragStarted?.Invoke(this, eventData);
            }
        }

        // Only the left button drags; the others must not finish a drag early.
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                Dragged?.Invoke(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                DragEnded?.Invoke(eventData);
            }
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                ReceivedDrop?.Invoke(this);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                RightClicked?.Invoke(this);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            Paint();
            HoverStarted?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            Paint();
            HoverEnded?.Invoke(this);
        }

        // Closing the screen doesn't send "pointer left", so forget the hover here.
        private void OnDisable()
        {
            _isHovered = false;
        }

        private void Paint()
        {
            _background.color = _isSelected ? _selectedColor : _isHovered ? _hoverColor : _normalColor;
        }
    }
}
