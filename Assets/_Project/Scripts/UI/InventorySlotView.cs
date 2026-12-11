using System;
using SurvivalGame.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
        private Text _pairTag;

        public event Action<InventorySlotView, PointerEventData> DragStarted;
        public event Action<PointerEventData> Dragged;
        public event Action<PointerEventData> DragEnded;

        /// <summary>Something dragged was let go over this square.</summary>
        public event Action<InventorySlotView> ReceivedDrop;

        public event Action<InventorySlotView> RightClicked;

        /// <summary>Plain left click (no Shift).</summary>
        public event Action<InventorySlotView> Clicked;

        /// <summary>Left click with Shift held: the quick "equip or take off" gesture.</summary>
        public event Action<InventorySlotView> ShiftClicked;
        public event Action<InventorySlotView> HoverStarted;
        public event Action<InventorySlotView> HoverEnded;

        /// <summary>
        /// Builds a finished square in code: background, icon, name, count and a caption for empty
        /// squares. The inventory screen makes all of its squares this way.
        /// </summary>
        public static InventorySlotView Create(Transform parent, string objectName, float size, Font font)
        {
            GameObject root = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false);
            ((RectTransform)root.transform).sizeDelta = new Vector2(size, size);

            InventorySlotView view = root.AddComponent<InventorySlotView>();
            view._background = root.GetComponent<Image>();
            SurvivalGame.Menus.UiSkin.SlotFace(view._background);

            Image icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(root.transform, false);
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            RectTransform iconRect = icon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = Vector2.one * (size * 0.6f);
            iconRect.anchoredPosition = new Vector2(0f, size * 0.1f);
            view._icon = icon;

            view._nameText = MakeText(root.transform, "Name", font, Mathf.RoundToInt(size * 0.15f), TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(size - 6f, size * 0.36f), Vector2.up * 2f);
            view._nameText.resizeTextForBestFit = true;
            view._nameText.resizeTextMinSize = 7;
            view._nameText.resizeTextMaxSize = Mathf.Max(8, Mathf.RoundToInt(size * 0.15f));

            view._countText = MakeText(root.transform, "Count", font, Mathf.RoundToInt(size * 0.2f), TextAnchor.UpperRight,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(size - 8f, size * 0.28f), new Vector2(0f, -3f));
            view._countText.fontStyle = FontStyle.Bold;

            view._captionText = MakeText(root.transform, "Caption", font, Mathf.RoundToInt(size * 0.19f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            view._captionText.color = new Color(1f, 1f, 1f, 0.3f);
            view.Paint();
            return view;
        }

        private static Text MakeText(Transform parent, string objectName, Font font, int fontSize, TextAnchor anchor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, Vector2 position)
        {
            Text text = new GameObject(objectName, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return text;
        }

        /// <summary>The item shown here, or null.</summary>
        public ItemDefinition Item { get; private set; }

        public int Count { get; private set; }

        /// <summary>Shows a hotbar slot.</summary>
        public void Show(ItemDefinition item, int count, bool isSelected)
        {
            Set(item, count, isSelected);
            _countText.text = count > 1 ? count.ToString() : string.Empty;
        }

        /// <summary>Shows the count even when it is 1, for crafting squares where the quantity matters.</summary>
        public void ShowAlwaysCount(bool isOn)
        {
            if (isOn && Item != null)
            {
                _countText.text = Count.ToString();
            }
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

            _nameText.text = item != null ? item.ShortName : string.Empty;
            ShowPairTag(item != null && item.Type == ItemType.Weapon && item.WeaponType.CanDualWield());
            _nameText.color = count > 0 ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            Paint();
        }

        /// <summary>
        /// The small gold "PAIR" mark in the top right corner of weapons that can be dual wielded (two in melee slots
        /// 1 and 2 are held together). Made the first time it is needed, so hand-made scene squares get it too.
        /// </summary>
        private void ShowPairTag(bool isShown)
        {
            if (_pairTag == null)
            {
                if (!isShown)
                {
                    return;
                }

                float size = ((RectTransform)transform).rect.width;
                if (size <= 1f)
                {
                    size = ((RectTransform)transform).sizeDelta.x;
                }

                // Top right, under where a stack count would be, so it covers neither the slot's key nor the count.
                _pairTag = MakeText(transform, "Pair Tag", _nameText.font, Mathf.Max(10, Mathf.RoundToInt(size * 0.16f)),
                    TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(size * 0.6f, size * 0.2f), new Vector2(-3f, -size * 0.25f));
                _pairTag.fontStyle = FontStyle.Bold;
                _pairTag.color = new Color(0.95f, 0.75f, 0.25f);
                _pairTag.horizontalOverflow = HorizontalWrapMode.Overflow;
                _pairTag.text = "PAIR";
            }

            _pairTag.enabled = isShown;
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
            else if (eventData.button == PointerEventData.InputButton.Left && Item != null &&
                Keyboard.current != null && Keyboard.current.shiftKey.isPressed)
            {
                ShiftClicked?.Invoke(this);
            }
            else if (eventData.button == PointerEventData.InputButton.Left && Item != null)
            {
                Clicked?.Invoke(this);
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
