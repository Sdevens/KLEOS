using System;
using SurvivalGame.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// One square of the hotbar: the item's colour, name and count. In the inventory screen it
    /// can also be dragged onto another square.
    /// </summary>
    public class InventorySlotView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        [SerializeField] private Image _background;
        [SerializeField] private Image _icon;
        [SerializeField] private Text _nameText;
        [SerializeField] private Text _countText;
        [SerializeField] private Color _normalColor = new Color(0f, 0f, 0f, 0.45f);
        [SerializeField] private Color _selectedColor = new Color(1f, 0.85f, 0.2f, 0.85f);

        private bool _hasItem;

        public event Action<InventorySlotView, PointerEventData> DragStarted;
        public event Action<PointerEventData> Dragged;
        public event Action DragEnded;

        /// <summary>Something dragged was let go over this square.</summary>
        public event Action<InventorySlotView> ReceivedDrop;

        public Color IconColor => _icon.color;

        public void Show(ItemDefinition item, int count, bool isSelected)
        {
            _hasItem = item != null;
            _background.color = isSelected ? _selectedColor : _normalColor;
            _icon.enabled = _hasItem;
            _icon.color = _hasItem ? item.Color : Color.clear;
            _nameText.text = _hasItem ? item.DisplayName : string.Empty;
            _countText.text = count > 1 ? count.ToString() : string.Empty;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_hasItem)
            {
                DragStarted?.Invoke(this, eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            Dragged?.Invoke(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            DragEnded?.Invoke();
        }

        public void OnDrop(PointerEventData eventData)
        {
            ReceivedDrop?.Invoke(this);
        }
    }
}
