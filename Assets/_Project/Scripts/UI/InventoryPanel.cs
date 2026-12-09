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
    /// The inventory screen. Press Tab to open it and Tab (or Escape) to close it. The screen is
    /// built in code when the game starts, so it looks the same in every scene:
    /// <list type="bullet">
    /// <item>Left: the four armor squares (helmet, chest, legs, boots) and how much damage they stop.</item>
    /// <item>Middle top: the five loadout squares. Below: the pouch, a scrolling grid with room for everything.</item>
    /// <item>Right: details of whatever the mouse is over.</item>
    /// </list>
    /// Drag a pouch item onto a loadout or armor square to equip it, drag a worn item back onto the
    /// pouch to put it away, and drag out of the window to drop it. Shift+click equips a pouch item
    /// straight away, or takes an equipped one off. Right-click a stack to split it so a drag takes
    /// only part. The game keeps running behind it.
    /// </summary>
    public class InventoryPanel : MonoBehaviour
    {
        private const float WindowWidth = 1040f;
        private const float WindowHeight = 600f;
        private const float LoadoutSize = 84f;
        private const float ArmorSize = 76f;
        private const float PouchCell = 80f;
        private const int PouchColumns = 6;

        private static readonly Color WindowColor = new Color(0.07f, 0.08f, 0.11f, 0.97f);
        private static readonly Color Gold = new Color(0.9f, 0.7f, 0.2f);
        private static readonly Color Muted = new Color(0.62f, 0.65f, 0.72f);
        private static readonly string[] LoadoutNames = { "Melee", "Melee", "Ranged", "Heal", "Heal" };
        private static readonly ArmorSlot[] ArmorOrder = { ArmorSlot.Helmet, ArmorSlot.Chest, ArmorSlot.Legs, ArmorSlot.Boots };

        [SerializeField] private InputActionAsset _inputActions;

        private readonly InventorySlotView[] _loadoutSlots = new InventorySlotView[LoadoutSlots.Count];
        private readonly InventorySlotView[] _armorSlots = new InventorySlotView[4];
        private readonly List<InventorySlotView> _pouchSlots = new List<InventorySlotView>();

        private Font _font;
        private GameObject _root;
        private RectTransform _window;
        private RectTransform _pouchView;
        private RectTransform _pouchContent;
        private Text _detailTitle;
        private Text _detailSub;
        private Text _detailBody;
        private Text _armorSummary;
        private Text _pouchHeader;
        private Text _splitLabel;
        private Slider _splitSlider;
        private Image _dragIcon;
        private Text _dragCount;

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerLook _look;
        private Health _health;
        private InputAction _toggleAction;
        private InventorySlotView _hovered;
        private InventorySlotView _dragged;
        private InventorySlotView _split;
        private ItemDefinition _splitItem;
        private int _dragAmount;

        private int SplitAmount => (int)_splitSlider.value;

        private bool IsOpen => _root.activeSelf;

        private void Awake()
        {
            _toggleAction = _inputActions.FindAction("Player/Inventory", true);
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildScreen();
            _root.SetActive(false);
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
            _splitSlider.onValueChanged.AddListener(HandleSplitAmount);
            _toggleAction.Enable();
            ForEachSlot(slot => Listen(slot, true));
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
            _splitSlider.onValueChanged.RemoveListener(HandleSplitAmount);
            _toggleAction.Disable();
            Unsubscribe();
            ForEachSlot(slot => Listen(slot, false));
        }

        private void Update()
        {
            if (_inventory == null)
            {
                return;
            }

            bool isOpen = IsOpen;
            bool wantsClose = isOpen && (_health.IsDead ||
                (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame));

            if (wantsClose)
            {
                SetOpen(false);
            }
            else if (_toggleAction.WasPressedThisFrame() && (isOpen || _look.HasControl))
            {
                // Tab opens it and closes it.
                SetOpen(!isOpen);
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

            _root.SetActive(isOpen);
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

            // The screen may already be gone if the whole scene is closing.
            if (_root != null)
            {
                _root.SetActive(false);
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

        // ---------- Building the screen ----------

        private void BuildScreen()
        {
            // Older versions of the scene had a hand-made screen here. It is replaced by this one.
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            _root = new GameObject("Inventory Screen", typeof(RectTransform));
            _root.transform.SetParent(transform, false);
            Stretch((RectTransform)_root.transform);

            // A dim backdrop: the world stays visible but the screen is easy to read.
            Image backdrop = MakeImage(_root.transform, "Backdrop", new Color(0f, 0f, 0f, 0.5f));
            Stretch(backdrop.rectTransform);

            Image window = MakeImage(_root.transform, "Window", WindowColor);
            _window = window.rectTransform;
            _window.sizeDelta = new Vector2(WindowWidth, WindowHeight);
            Outline outline = window.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
            outline.effectDistance = new Vector2(2f, -2f);

            MakeLabel(_window, "Title", "INVENTORY", new Vector2(-300f, 262f), new Vector2(400f, 36f), 26,
                FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            MakeLabel(_window, "Close Hint", "Tab to close", new Vector2(420f, 262f), new Vector2(160f, 24f), 13,
                FontStyle.Normal, Muted, TextAnchor.MiddleRight);

            BuildEquipmentColumn();
            BuildLoadoutAndPouch();
            BuildDetailsColumn();

            Divider(new Vector2(-362f, -10f), new Vector2(2f, 480f));
            Divider(new Vector2(240f, -10f), new Vector2(2f, 480f));

            MakeLabel(_window, "Footer",
                "Drag to move   |   Shift+Click to equip or take off   |   Right-click to split a stack   |   Drag outside to drop",
                new Vector2(0f, -280f), new Vector2(1000f, 24f), 13, FontStyle.Normal, Muted, TextAnchor.MiddleCenter);

            // The icon that follows the mouse; always on top.
            _dragIcon = MakeImage(_root.transform, "Drag Icon", Color.white);
            _dragIcon.raycastTarget = false;
            _dragIcon.preserveAspect = true;
            _dragIcon.rectTransform.sizeDelta = new Vector2(60f, 60f);
            _dragCount = MakeLabel(_dragIcon.rectTransform, "Count", string.Empty, new Vector2(18f, -18f),
                new Vector2(56f, 22f), 16, FontStyle.Bold, Color.white, TextAnchor.LowerRight);
            _dragIcon.gameObject.SetActive(false);
        }

        private void BuildEquipmentColumn()
        {
            MakeHeader("EQUIPMENT", new Vector2(-440f, 222f), 150f, false);

            for (int i = 0; i < _armorSlots.Length; i++)
            {
                InventorySlotView slot = InventorySlotView.Create(_window, ArmorOrder[i] + " Slot", ArmorSize, _font);
                ((RectTransform)slot.transform).anchoredPosition = new Vector2(-440f, 160f - i * 86f);
                slot.SetCaption(ArmorOrder[i].ToString());
                _armorSlots[i] = slot;
            }

            _armorSummary = MakeLabel(_window, "Armor Summary", string.Empty, new Vector2(-440f, -200f),
                new Vector2(150f, 60f), 14, FontStyle.Normal, Muted, TextAnchor.UpperCenter);
            _armorSummary.supportRichText = true;
        }

        private void BuildLoadoutAndPouch()
        {
            MakeHeader("LOADOUT", new Vector2(-340f, 222f), 200f, true);

            for (int i = 0; i < _loadoutSlots.Length; i++)
            {
                float x = -60f + (i - 2) * 100f;
                InventorySlotView slot = InventorySlotView.Create(_window, "Loadout " + (i + 1), LoadoutSize, _font);
                ((RectTransform)slot.transform).anchoredPosition = new Vector2(x, 160f);
                slot.SetCaption(LoadoutNames[i]);
                _loadoutSlots[i] = slot;

                MakeLabel(_window, "Key " + (i + 1), (i + 1).ToString(), new Vector2(x, 106f), new Vector2(60f, 20f), 13,
                    FontStyle.Bold, Gold, TextAnchor.MiddleCenter);
            }

            _pouchHeader = MakeHeader("POUCH", new Vector2(-340f, 74f), 300f, true);

            // The pouch: a scrolling grid.
            Image view = MakeImage(_window, "Pouch View", new Color(0f, 0f, 0f, 0.28f));
            _pouchView = view.rectTransform;
            _pouchView.sizeDelta = new Vector2(560f, 300f);
            _pouchView.anchoredPosition = new Vector2(-60f, -88f);

            RectTransform viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D))
                .GetComponent<RectTransform>();
            viewport.SetParent(_pouchView, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-14f, 0f);

            _pouchContent = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup),
                typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            _pouchContent.SetParent(viewport, false);
            _pouchContent.anchorMin = new Vector2(0f, 1f);
            _pouchContent.anchorMax = new Vector2(1f, 1f);
            _pouchContent.pivot = new Vector2(0.5f, 1f);
            _pouchContent.sizeDelta = Vector2.zero;

            GridLayoutGroup grid = _pouchContent.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(PouchCell, PouchCell);
            grid.spacing = new Vector2(8f, 8f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = PouchColumns;
            _pouchContent.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // A thin scrollbar on the right.
            Image barBackground = MakeImage(_pouchView, "Scrollbar", new Color(1f, 1f, 1f, 0.06f));
            RectTransform barRect = barBackground.rectTransform;
            barRect.anchorMin = new Vector2(1f, 0f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(1f, 0.5f);
            barRect.sizeDelta = new Vector2(10f, 0f);
            barRect.anchoredPosition = Vector2.zero;
            RectTransform slidingArea = new GameObject("Sliding Area", typeof(RectTransform)).GetComponent<RectTransform>();
            slidingArea.SetParent(barRect, false);
            Stretch(slidingArea);
            Image handle = MakeImage(slidingArea, "Handle", new Color(Gold.r, Gold.g, Gold.b, 0.7f));
            handle.rectTransform.sizeDelta = Vector2.zero;
            Scrollbar scrollbar = barBackground.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = _pouchContent;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private void BuildDetailsColumn()
        {
            MakeHeader("DETAILS", new Vector2(380f, 222f), 220f, false);

            _detailTitle = MakeLabel(_window, "Detail Title", string.Empty, new Vector2(380f, 180f), new Vector2(230f, 34f),
                22, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            _detailSub = MakeLabel(_window, "Detail Subtitle", string.Empty, new Vector2(380f, 148f), new Vector2(230f, 24f),
                13, FontStyle.Normal, Muted, TextAnchor.MiddleLeft);
            _detailBody = MakeLabel(_window, "Detail Body", string.Empty, new Vector2(380f, 20f), new Vector2(230f, 200f),
                15, FontStyle.Normal, new Color(0.88f, 0.9f, 0.95f), TextAnchor.UpperLeft);

            // Appears only while a stack is being split.
            _splitLabel = MakeLabel(_window, "Split Label", string.Empty, new Vector2(380f, -170f), new Vector2(230f, 24f),
                14, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
            _splitSlider = MakeSlider(_window, new Vector2(380f, -200f), new Vector2(220f, 22f));
            _splitSlider.gameObject.SetActive(false);
            _splitLabel.gameObject.SetActive(false);
        }

        private Text MakeHeader(string text, Vector2 center, float width, bool leftAligned)
        {
            Text label = MakeLabel(_window, text + " Header", text, center, new Vector2(width, 26f), 15, FontStyle.Bold,
                Gold, leftAligned ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            if (leftAligned)
            {
                // The position given is the left edge of the text.
                label.rectTransform.anchoredPosition = new Vector2(center.x + width * 0.5f, center.y);
            }

            Image line = MakeImage(_window, text + " Line", new Color(Gold.r, Gold.g, Gold.b, 0.35f));
            line.rectTransform.sizeDelta = new Vector2(width, 2f);
            line.rectTransform.anchoredPosition = new Vector2(label.rectTransform.anchoredPosition.x, center.y - 16f);
            line.raycastTarget = false;
            return label;
        }

        private void Divider(Vector2 center, Vector2 size)
        {
            Image line = MakeImage(_window, "Divider", new Color(1f, 1f, 1f, 0.08f));
            line.rectTransform.anchoredPosition = center;
            line.rectTransform.sizeDelta = size;
            line.raycastTarget = false;
        }

        private static Image MakeImage(Transform parent, string objectName, Color color)
        {
            Image image = new GameObject(objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            return image;
        }

        private Text MakeLabel(Transform parent, string objectName, string text, Vector2 position, Vector2 size,
            int fontSize, FontStyle style, Color color, TextAnchor alignment)
        {
            Text label = new GameObject(objectName, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = _font;
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.rectTransform.sizeDelta = size;
            label.rectTransform.anchoredPosition = position;
            return label;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Slider MakeSlider(Transform parent, Vector2 position, Vector2 size)
        {
            GameObject root = new GameObject("Split Slider", typeof(RectTransform), typeof(Slider));
            root.transform.SetParent(parent, false);
            RectTransform rootRect = (RectTransform)root.transform;
            rootRect.sizeDelta = size;
            rootRect.anchoredPosition = position;

            Image back = MakeImage(root.transform, "Background", new Color(1f, 1f, 1f, 0.15f));
            back.rectTransform.anchorMin = new Vector2(0f, 0.35f);
            back.rectTransform.anchorMax = new Vector2(1f, 0.65f);
            back.rectTransform.offsetMin = Vector2.zero;
            back.rectTransform.offsetMax = Vector2.zero;

            RectTransform fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(root.transform, false);
            fillArea.anchorMin = new Vector2(0f, 0.35f);
            fillArea.anchorMax = new Vector2(1f, 0.65f);
            fillArea.offsetMin = new Vector2(5f, 0f);
            fillArea.offsetMax = new Vector2(-5f, 0f);
            Image fill = MakeImage(fillArea, "Fill", new Color(Gold.r, Gold.g, Gold.b, 0.8f));
            fill.rectTransform.sizeDelta = Vector2.zero;

            RectTransform handleArea = new GameObject("Handle Slide Area", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(root.transform, false);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(10f, 0f);
            handleArea.offsetMax = new Vector2(-10f, 0f);
            Image handle = MakeImage(handleArea, "Handle", Color.white);
            handle.rectTransform.sizeDelta = new Vector2(16f, 0f);

            Slider slider = root.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = true;
            slider.minValue = 1;
            slider.maxValue = 2;
            return slider;
        }

        // ---------- Listening to the squares ----------

        private void ForEachSlot(System.Action<InventorySlotView> action)
        {
            foreach (InventorySlotView slot in _loadoutSlots)
            {
                action(slot);
            }

            foreach (InventorySlotView slot in _armorSlots)
            {
                action(slot);
            }

            foreach (InventorySlotView slot in _pouchSlots)
            {
                action(slot);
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
                slot.ShiftClicked += QuickMove;
                slot.HoverStarted += HandleHover;
                slot.HoverEnded += HandleHoverEnd;
            }
            else
            {
                slot.DragStarted -= BeginDrag;
                slot.Dragged -= MoveDrag;
                slot.DragEnded -= EndDrag;
                slot.RightClicked -= ToggleSplit;
                slot.ShiftClicked -= QuickMove;
                slot.HoverStarted -= HandleHover;
                slot.HoverEnded -= HandleHoverEnd;
            }
        }

        // ---------- Showing what is carried ----------

        private void Refresh()
        {
            if (!IsOpen)
            {
                return;
            }

            for (int i = 0; i < _loadoutSlots.Length; i++)
            {
                _loadoutSlots[i].Show(_inventory.GetItem(i), _inventory.GetSlot(i).Count, i == _hotbar.SelectedSlot ||
                    (_hotbar.IsDualWielding && (i == _hotbar.MainSlot || i == _hotbar.OffSlot)));
            }

            for (int i = 0; i < _armorSlots.Length; i++)
            {
                _armorSlots[i].Show(_inventory.GetWorn(ArmorOrder[i]), 1, false);
            }

            float reduction = _inventory.ArmorReduction;
            _armorSummary.text = reduction > 0f
                ? $"Armor\n<color=#E6B333>{reduction * 100f:0}%</color> less damage"
                : "No armor worn.\nShift+Click armor in the pouch to wear it.";

            // One square per pouch entry; the squares are reused as the pouch grows and shrinks.
            int count = _inventory.PouchCount;
            _pouchHeader.text = count == 0 ? "POUCH" : $"POUCH  ({count})";
            while (_pouchSlots.Count < count)
            {
                InventorySlotView slot = InventorySlotView.Create(_pouchContent, "Pouch " + _pouchSlots.Count, PouchCell, _font);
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

        // ---------- Quick equip (Shift+click) ----------

        // Pouch item: put it on or in the best loadout square. Worn or equipped item: put it back in the pouch.
        private void QuickMove(InventorySlotView slot)
        {
            if (_dragged != null || slot.Item == null)
            {
                return;
            }

            int fromLoadout = System.Array.IndexOf(_loadoutSlots, slot);
            int fromArmor = System.Array.IndexOf(_armorSlots, slot);
            int fromPouch = _pouchSlots.IndexOf(slot);

            if (fromLoadout >= 0)
            {
                _inventory.Unequip(fromLoadout);
            }
            else if (fromArmor >= 0)
            {
                _inventory.RemoveArmor(ArmorOrder[fromArmor]);
            }
            else if (fromPouch >= 0)
            {
                ItemDefinition item = slot.Item;
                if (item.IsArmor)
                {
                    _inventory.EquipArmor(fromPouch);
                }
                else if (item.CanBeEquipped)
                {
                    int target = FindLoadoutTarget(item);
                    if (target >= 0)
                    {
                        _inventory.Equip(fromPouch, target, _split == slot ? SplitAmount : slot.Count);
                    }
                }
            }

            FinishSplit();
        }

        // A stack of the same heal with room, else an empty square that fits, else the first square that fits.
        private int FindLoadoutTarget(ItemDefinition item)
        {
            int firstFit = -1;
            int firstEmpty = -1;
            for (int slot = 0; slot < _loadoutSlots.Length; slot++)
            {
                if (!item.FitsLoadoutSlot(slot))
                {
                    continue;
                }

                ItemStack there = _inventory.GetSlot(slot);
                if (item.Type == ItemType.Consumable && _inventory.GetItem(slot) == item && there.Count < item.MaxStack)
                {
                    return slot;
                }

                if (firstFit < 0)
                {
                    firstFit = slot;
                }

                if (firstEmpty < 0 && there.IsEmpty)
                {
                    firstEmpty = slot;
                }
            }

            return firstEmpty >= 0 ? firstEmpty : firstFit;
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
            _splitLabel.gameObject.SetActive(_split != null);
            if (_split != null)
            {
                _splitSlider.maxValue = _split.Count - 1;
                _split.ShowSplit(SplitAmount);
                _splitLabel.text = $"Take {SplitAmount} of {_split.Count}";
            }
        }

        private void HandleSplitAmount(float amount)
        {
            if (_split != null)
            {
                _split.ShowSplit(SplitAmount);
                _splitLabel.text = $"Take {SplitAmount} of {_split.Count}";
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
                SetDetails(_splitItem, "Stack", $"Taking {SplitAmount} of {_split.Count}.\n\nDrag the square onto a loadout " +
                    "square to equip them, or out of the window to drop them.");
                return;
            }

            ItemDefinition item = _hovered != null ? _hovered.Item : null;
            if (item == null)
            {
                _detailTitle.text = string.Empty;
                _detailSub.text = string.Empty;
                _detailBody.text = _inventory.PouchCount == 0
                    ? "Your pouch is empty.\n\nWalk over items or press E to pick them up."
                    : "Hover an item to read about it.\n\nShift+Click an item in the pouch to equip it.\n\n" +
                    "Weapons and heals go in the loadout, armor goes on your body.";
                return;
            }

            string body = item.Description;
            if (item.IsArmor)
            {
                body += $"\n\nStops {item.DamageReduction * 100f:0}% of the damage you take.";
            }
            else if (item.Type == ItemType.Consumable && item.HealAmount > 0f)
            {
                body += $"\n\nHeals {item.HealAmount:0} health over {item.HealDuration:0} seconds.";
            }

            int carried = _inventory.GetTotal(item);
            if (carried > 1)
            {
                body += $"\n\nYou carry {carried}.";
            }

            bool isEquipped = _hovered != null && (System.Array.IndexOf(_loadoutSlots, _hovered) >= 0 ||
                System.Array.IndexOf(_armorSlots, _hovered) >= 0);
            if (isEquipped)
            {
                body += "\n\nShift+Click to take it off.";
            }
            else if (item.IsArmor || item.CanBeEquipped)
            {
                body += "\n\nShift+Click to equip it.";
            }

            SetDetails(item, DescribeType(item), body);
        }

        private static string DescribeType(ItemDefinition item)
        {
            if (item.IsArmor)
            {
                return $"Armor  -  {item.ArmorSlot}";
            }

            return item.Type == ItemType.Weapon ? $"Weapon  -  {item.WeaponType}" : item.Type.ToString();
        }

        private void SetDetails(ItemDefinition item, string subtitle, string body)
        {
            _detailTitle.text = item.DisplayName;
            _detailTitle.color = Color.Lerp(item.Color, Color.white, 0.3f);
            _detailSub.text = subtitle;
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
            int fromLoadout = System.Array.IndexOf(_loadoutSlots, _dragged);
            int fromPouch = _pouchSlots.IndexOf(_dragged);
            int fromArmorIndex = System.Array.IndexOf(_armorSlots, _dragged);
            int toLoadout = FindSlotAt(_loadoutSlots, point);
            int toArmorIndex = FindSlotAt(_armorSlots, point);
            bool inWindow = RectTransformUtility.RectangleContainsScreenPoint(_window, point);
            bool inPouch = RectTransformUtility.RectangleContainsScreenPoint(_pouchView, point);

            if (!inWindow)
            {
                // Letting go outside the window drops it on the ground (worn armor is taken off first).
                if (fromLoadout >= 0)
                {
                    _inventory.Drop(fromLoadout, _dragAmount);
                }
                else if (fromPouch >= 0)
                {
                    _inventory.DropFromPouch(fromPouch, _dragAmount);
                }
                else if (fromArmorIndex >= 0)
                {
                    _inventory.RemoveArmor(ArmorOrder[fromArmorIndex]);
                }

                FinishSplit();
            }
            else if (fromPouch >= 0 && toArmorIndex >= 0)
            {
                // Only the right kind of armor goes on a square.
                ItemDefinition item = _dragged.Item;
                if (item != null && item.IsArmor && item.ArmorSlot == ArmorOrder[toArmorIndex])
                {
                    _inventory.EquipArmor(fromPouch);
                }

                FinishSplit();
            }
            else if (fromArmorIndex >= 0 && inPouch)
            {
                _inventory.RemoveArmor(ArmorOrder[fromArmorIndex]);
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
            else if (fromLoadout >= 0 && inPouch)
            {
                _inventory.Unequip(fromLoadout);
                FinishSplit();
            }

            StopDragging();
        }

        private static int FindSlotAt(InventorySlotView[] slots, Vector2 point)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)slots[i].transform, point))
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
