using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Crafting;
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
    /// built in code when the game starts, so it looks the same in every scene. Four columns:
    /// <list type="bullet">
    /// <item>Equipment: the four armor squares (helmet, chest, legs, boots) and how much damage they stop.</item>
    /// <item>Loadout and pouch: the five loadout squares, and below them the pouch, a scrolling grid with room for everything.</item>
    /// <item>Crafting: two ingredient slots make one result, with the full recipe list below.</item>
    /// <item>Details of whatever the mouse is over.</item>
    /// </list>
    /// Drag a pouch item onto a loadout or armor square to equip it, drag a worn item back onto the
    /// pouch to put it away, and drag out of the window to drop it. Shift+click equips a pouch item
    /// straight away, or takes an equipped one off. Right-click a stack to split it so a drag takes
    /// only part. Click a recipe to fill the crafting slots, or drag materials into them yourself.
    /// The game keeps running behind it.
    /// </summary>
    public class InventoryPanel : MonoBehaviour
    {
        // The window is built at this size, then shrunk and pushed to the right so the world stays in view.
        private const float WindowScale = 0.72f;
        private const float WindowWidth = 1360f;
        private const float WindowHeight = 640f;
        private const float LoadoutSize = 84f;
        private const float ArmorSize = 76f;
        private const float PouchCell = 76f;
        private const int PouchColumns = 6;
        private const float CraftSlotSize = 66f;
        private const float RecipeRowHeight = 54f;
        private const float RecipeButtonsWidth = 74f;

        // Where a recipe row's words end, measured from the row's right edge: clear of the Make / All buttons (whose left
        // edge is at 58 + (74 - 16) / 2 = 87) with a small gap.
        private const float RecipeTextRight = 92f;
        private const float SpellSlotSize = 68f;

        private static readonly Color WindowColor = new Color(0.07f, 0.08f, 0.11f, 0.55f);
        private static readonly Color Gold = new Color(0.9f, 0.7f, 0.2f);
        private static readonly Color Muted = new Color(0.62f, 0.65f, 0.72f);
        private static readonly Color Warning = new Color(0.9f, 0.5f, 0.42f);
        private static readonly string[] LoadoutNames = { "Melee", "Melee", "Ranged", "Heal", "Heal" };
        private static readonly ArmorSlot[] ArmorOrder = { ArmorSlot.Helmet, ArmorSlot.Chest, ArmorSlot.Legs, ArmorSlot.Boots };

        /// <summary>One line of the recipe list.</summary>
        private class RecipeRow
        {
            public Recipe Recipe;
            public Image Background;
            public Image Icon;
            public Text Name;
            public Text Detail;
            public Button Make;
            public Button All;
            public Text AllLabel;
            public int Order;
        }

        [SerializeField] private InputActionAsset _inputActions;

        private readonly InventorySlotView[] _loadoutSlots = new InventorySlotView[LoadoutSlots.Count];
        private readonly InventorySlotView[] _armorSlots = new InventorySlotView[4];
        private readonly List<InventorySlotView> _pouchSlots = new List<InventorySlotView>();
        private readonly InventorySlotView[] _craftSlots = new InventorySlotView[2];
        private readonly ItemDefinition[] _craftItems = new ItemDefinition[2];
        private readonly int[] _craftCounts = new int[2];
        private readonly List<RecipeRow> _recipeRows = new List<RecipeRow>();
        private readonly InventorySlotView[] _spellSlots = new InventorySlotView[SurvivalGame.Magic.PlayerMagic.SlotCount];

        private Font _font;
        private GameObject _root;
        private RectTransform _window;
        private RectTransform _pouchView;
        private RectTransform _pouchContent;
        private RectTransform _recipeContent;
        private Text _detailTitle;
        private Text _detailSub;
        private Text _detailBody;
        private SurvivalGame.Combat.BowWeapon _bow;
        private Text _armorSummary;
        private Text _pouchHeader;
        private Text _splitLabel;
        private Slider _splitSlider;
        private Image _dragIcon;
        private Text _dragCount;
        private InventorySlotView _resultSlot;
        private Button _craftButton;
        private Text _craftButtonLabel;
        private Button _clearButton;
        private Button _craftMaxButton;
        private Text _craftMaxLabel;
        private Text _recipeHeader;
        private GameObject _recipeNote;
        private Text _recipeNoteText;
        private Text _spellInfo;
        private SurvivalGame.Magic.PlayerMagic _magic;

        // Craft Max: how many more crafts to start after the one running, and with what.
        private int _queueLeft;
        private readonly ItemDefinition[] _queueItems = new ItemDefinition[2];
        private readonly int[] _queueCounts = new int[2];
        private Text _craftStatus;
        private RectTransform _craftProgress;

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerLook _look;
        private Health _health;
        private PlayerCrafting _crafting;
        private InputAction _toggleAction;
        private InventorySlotView _hovered;
        private InventorySlotView _dragged;
        private InventorySlotView _split;
        private ItemDefinition _splitItem;
        private int _dragAmount;
        private string _craftNote;

        /// <summary>True while the screen is showing. The lobby panel steps aside for it.</summary>
        public static bool IsShown { get; private set; }

        private static RectTransform _shownWindow;

        /// <summary>
        /// Where the inventory window is on the screen, in pixels (empty while it is closed), so other HUD pieces such as
        /// the pickup feed can keep out of its way.
        /// </summary>
        public static Rect WindowScreenRect
        {
            get
            {
                if (!IsShown || _shownWindow == null)
                {
                    return Rect.zero;
                }

                Vector3[] corners = new Vector3[4];
                _shownWindow.GetWorldCorners(corners);
                Canvas canvas = _shownWindow.GetComponentInParent<Canvas>().rootCanvas;
                Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
        }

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
            _craftButton.onClick.AddListener(HandleCraftButton);
            _craftMaxButton.onClick.AddListener(HandleCraftMaxButton);
            _clearButton.onClick.AddListener(ClearCraftSlots);
            _toggleAction.Enable();
            ForEachSlot(slot => Listen(slot, true));
            foreach (InventorySlotView slot in _craftSlots)
            {
                ListenToCraftSlot(slot, true);
            }

            ListenToCraftSlot(_resultSlot, true);
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
            IsShown = false;
            _splitSlider.onValueChanged.RemoveListener(HandleSplitAmount);
            _craftButton.onClick.RemoveListener(HandleCraftButton);
            _craftMaxButton.onClick.RemoveListener(HandleCraftMaxButton);
            _clearButton.onClick.RemoveListener(ClearCraftSlots);
            _toggleAction.Disable();
            Unsubscribe();
            ForEachSlot(slot => Listen(slot, false));
            foreach (InventorySlotView slot in _craftSlots)
            {
                ListenToCraftSlot(slot, false);
            }

            ListenToCraftSlot(_resultSlot, false);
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

            if (IsOpen)
            {
                UpdateProgressBar();
            }
        }

        public void SetOpen(bool isOpen)
        {
            if (_inventory == null)
            {
                return;
            }

            _root.SetActive(isOpen);
            IsShown = isOpen;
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

            PlayerBow bow = player.GetComponent<PlayerBow>();
            _bow = bow != null ? bow.Bow : null;

            _crafting = player.GetComponent<PlayerCrafting>();
            if (_crafting != null)
            {
                _crafting.StateChanged += Refresh;
                _crafting.Finished += HandleCraftFinished;
                BuildRecipeRows();
            }

            _magic = player.GetComponent<SurvivalGame.Magic.PlayerMagic>();
            if (_magic != null)
            {
                _magic.SlotsChanged += Refresh;
            }
        }

        private void Detach()
        {
            Unsubscribe();

            // The screen may already be gone if the whole scene is closing.
            IsShown = false;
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
                if (_crafting != null)
                {
                    _crafting.StateChanged -= Refresh;
                    _crafting.Finished -= HandleCraftFinished;
                }

                if (_magic != null)
                {
                    _magic.SlotsChanged -= Refresh;
                }

                _crafting = null;
                _magic = null;
                _queueLeft = 0;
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

            // No backdrop: the window is see-through and sits to the right, so you can craft while walking.
            Image window = MakeImage(_root.transform, "Window", WindowColor);
            _window = window.rectTransform;
            _window.anchorMin = new Vector2(1f, 0.5f);
            _window.anchorMax = new Vector2(1f, 0.5f);
            _window.pivot = new Vector2(1f, 0.5f);
            _window.anchoredPosition = new Vector2(-20f, 0f);
            _window.localScale = new Vector3(WindowScale, WindowScale, 1f);
            _window.sizeDelta = new Vector2(WindowWidth, WindowHeight);
            _shownWindow = _window;
            // A thin gold frame. (An Outline effect copies the whole see-through window in gold behind it, tinting it tan.)
            Color frame = new Color(Gold.r, Gold.g, Gold.b, 0.6f);
            Vector2[] mins = { new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Vector2(1f, 0f) };
            Vector2[] maxs = { Vector2.one, new Vector2(1f, 0f), new Vector2(0f, 1f), Vector2.one };
            Vector2[] offMin = { new Vector2(0f, -2f), Vector2.zero, Vector2.zero, new Vector2(-2f, 0f) };
            Vector2[] offMax = { Vector2.zero, new Vector2(0f, 2f), new Vector2(2f, 0f), Vector2.zero };
            for (int i = 0; i < 4; i++)
            {
                Image strip = MakeImage(_window, "Frame", frame);
                strip.raycastTarget = false;
                strip.rectTransform.anchorMin = mins[i];
                strip.rectTransform.anchorMax = maxs[i];
                strip.rectTransform.offsetMin = offMin[i];
                strip.rectTransform.offsetMax = offMax[i];
            }

            MakeLabel(_window, "Title", "INVENTORY", new Vector2(-460f, 290f), new Vector2(400f, 36f), 26,
                FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            MakeLabel(_window, "Close Hint", "Tab to close", new Vector2(580f, 290f), new Vector2(160f, 24f), 13,
                FontStyle.Normal, Muted, TextAnchor.MiddleRight);

            BuildEquipmentColumn();
            BuildLoadoutAndPouch();
            BuildCraftingColumn();
            BuildDetailsColumn();

            Divider(new Vector2(-512f, -12f), new Vector2(2f, 540f));
            Divider(new Vector2(72f, -12f), new Vector2(2f, 540f));
            Divider(new Vector2(408f, -12f), new Vector2(2f, 540f));

            MakeLabel(_window, "Footer",
                "Drag to move   |   Shift+Click: equip, take off, or send a material to crafting   |   " +
                "Right-click to split a stack   |   Drag out of the window to drop",
                new Vector2(0f, -298f), new Vector2(1300f, 24f), 13, FontStyle.Normal, Muted, TextAnchor.MiddleCenter);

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
            MakeHeader("EQUIPMENT", new Vector2(-675f, 246f), 150f);

            for (int i = 0; i < _armorSlots.Length; i++)
            {
                InventorySlotView slot = InventorySlotView.Create(_window, ArmorOrder[i] + " Slot", ArmorSize, _font);
                ((RectTransform)slot.transform).anchoredPosition = new Vector2(-600f, 176f - i * 88f);
                slot.SetCaption(ArmorOrder[i].ToString());
                _armorSlots[i] = slot;
            }

            _armorSummary = MakeLabel(_window, "Armor Summary", string.Empty, new Vector2(-600f, -215f),
                new Vector2(150f, 90f), 14, FontStyle.Normal, Muted, TextAnchor.UpperCenter);
            _armorSummary.supportRichText = true;
        }

        private void BuildLoadoutAndPouch()
        {
            MakeHeader("LOADOUT", new Vector2(-490f, 246f), 540f);

            for (int i = 0; i < _loadoutSlots.Length; i++)
            {
                float x = -220f + (i - 2) * 100f;
                InventorySlotView slot = InventorySlotView.Create(_window, "Loadout " + (i + 1), LoadoutSize, _font);
                ((RectTransform)slot.transform).anchoredPosition = new Vector2(x, 176f);
                slot.SetCaption(LoadoutNames[i]);
                _loadoutSlots[i] = slot;

                MakeLabel(_window, "Key " + (i + 1), (i + 1).ToString(), new Vector2(x, 122f), new Vector2(60f, 20f), 13,
                    FontStyle.Bold, Gold, TextAnchor.MiddleCenter);
            }

            // Spells: the three sigil slots, handled like the rest of your gear.
            MakeHeader("SPELLS", new Vector2(-490f, 96f), 540f);
            for (int i = 0; i < _spellSlots.Length; i++)
            {
                InventorySlotView slot = InventorySlotView.Create(_window, "Spell " + (i + 1), SpellSlotSize, _font);
                ((RectTransform)slot.transform).anchoredPosition = new Vector2(-420f + i * 90f, 40f);
                slot.SetCaption("Spell " + (i + 1));
                _spellSlots[i] = slot;
            }

            _spellInfo = MakeLabel(_window, "Spell Info", string.Empty, new Vector2(-55f, 40f), new Vector2(210f, 70f), 13,
                FontStyle.Normal, Muted, TextAnchor.MiddleLeft);
            _spellInfo.supportRichText = true;

            _pouchHeader = MakeHeader("POUCH", new Vector2(-490f, -12f), 540f);

            // The pouch: a scrolling grid.
            MakeScrollView("Pouch View", new Vector2(540f, 238f), new Vector2(-220f, -153f), out _pouchContent);
            _pouchView = (RectTransform)_pouchContent.parent.parent;

            GridLayoutGroup grid = _pouchContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(PouchCell, PouchCell);
            grid.spacing = new Vector2(8f, 8f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = PouchColumns;
            _pouchContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private void BuildCraftingColumn()
        {
            MakeHeader("CRAFTING", new Vector2(96f, 246f), 292f);

            // Two ingredients, one result:  [slot] + [slot] = [result]
            float[] xs = { 140f, 240f };
            for (int i = 0; i < _craftSlots.Length; i++)
            {
                InventorySlotView slot = InventorySlotView.Create(_window, "Craft Slot " + (i + 1), CraftSlotSize, _font);
                ((RectTransform)slot.transform).anchoredPosition = new Vector2(xs[i], 176f);
                slot.SetCaption("Slot " + (i + 1));
                _craftSlots[i] = slot;
            }

            MakeLabel(_window, "Plus", "+", new Vector2(190f, 176f), new Vector2(30f, 36f), 26, FontStyle.Bold, Muted,
                TextAnchor.MiddleCenter);
            MakeLabel(_window, "Equals", "=", new Vector2(292f, 176f), new Vector2(30f, 36f), 26, FontStyle.Bold, Muted,
                TextAnchor.MiddleCenter);

            _resultSlot = InventorySlotView.Create(_window, "Craft Result", CraftSlotSize, _font);
            ((RectTransform)_resultSlot.transform).anchoredPosition = new Vector2(345f, 176f);
            _resultSlot.SetCaption("Result");

            _craftStatus = MakeLabel(_window, "Craft Status", string.Empty, new Vector2(242f, 124f), new Vector2(292f, 34f), 13,
                FontStyle.Normal, Muted, TextAnchor.MiddleCenter);
            _craftStatus.supportRichText = true;

            _craftButton = MakeButton("Craft Button", "Craft 1", new Vector2(150f, 88f), new Vector2(104f, 34f),
                new Color(0.62f, 0.45f, 0.1f), out _craftButtonLabel);
            _craftMaxButton = MakeButton("Craft Max Button", "Craft Max", new Vector2(262f, 88f), new Vector2(112f, 34f),
                new Color(0.5f, 0.36f, 0.08f), out _craftMaxLabel);
            _clearButton = MakeButton("Clear Button", "Clear", new Vector2(355f, 88f), new Vector2(62f, 34f),
                new Color(0.3f, 0.33f, 0.42f), out _);

            // Fills up while a craft is under way.
            Image track = MakeImage(_window, "Craft Progress Track", new Color(1f, 1f, 1f, 0.08f));
            track.rectTransform.sizeDelta = new Vector2(292f, 6f);
            track.rectTransform.anchoredPosition = new Vector2(242f, 62f);
            track.raycastTarget = false;
            Image fill = MakeImage(track.transform, "Fill", new Color(Gold.r, Gold.g, Gold.b, 0.9f));
            fill.raycastTarget = false;
            _craftProgress = fill.rectTransform;
            Stretch(_craftProgress);
            _craftProgress.anchorMax = new Vector2(0f, 1f);

            _recipeHeader = MakeHeader("RECIPES", new Vector2(96f, 34f), 292f);
            MakeScrollView("Recipe View", new Vector2(292f, 282f), new Vector2(242f, -131f), out _recipeContent);

            VerticalLayoutGroup list = _recipeContent.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = 4f;
            list.padding = new RectOffset(4, 4, 4, 4);
            list.childControlWidth = true;
            list.childControlHeight = true;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;
            _recipeContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Shown at the top of the list when nothing uses what is in the slots.
            _recipeNote = new GameObject("No Recipe Note", typeof(RectTransform), typeof(LayoutElement));
            _recipeNote.transform.SetParent(_recipeContent, false);
            _recipeNote.GetComponent<LayoutElement>().preferredHeight = 54f;
            _recipeNoteText = MakeRowText(_recipeNote.transform, "Text", 13, FontStyle.Italic, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f));
            _recipeNoteText.color = Warning;
            _recipeNote.SetActive(false);
        }

        private void BuildDetailsColumn()
        {
            MakeHeader("DETAILS", new Vector2(428f, 246f), 240f);

            _detailTitle = MakeLabel(_window, "Detail Title", string.Empty, new Vector2(548f, 204f), new Vector2(240f, 34f),
                22, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            _detailSub = MakeLabel(_window, "Detail Subtitle", string.Empty, new Vector2(548f, 174f), new Vector2(240f, 24f),
                13, FontStyle.Normal, Muted, TextAnchor.MiddleLeft);
            // Tall enough for a weapon's whole card: stat bars, strengths, weaknesses and dual wielding.
            _detailBody = MakeLabel(_window, "Detail Body", string.Empty, new Vector2(548f, -12f), new Vector2(244f, 350f),
                13, FontStyle.Normal, new Color(0.9f, 0.88f, 0.82f), TextAnchor.UpperLeft);
            _detailBody.supportRichText = true;
            _detailBody.lineSpacing = 0.95f;

            // Appears only while a stack is being split.
            _splitLabel = MakeLabel(_window, "Split Label", string.Empty, new Vector2(548f, -190f), new Vector2(240f, 24f),
                14, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
            _splitSlider = MakeSlider(_window, new Vector2(548f, -220f), new Vector2(230f, 22f));
            _splitSlider.gameObject.SetActive(false);
            _splitLabel.gameObject.SetActive(false);
        }

        // Builds the recipe list from the player's recipe book, once.
        private void BuildRecipeRows()
        {
            if (_recipeRows.Count > 0 || _crafting.Book == null)
            {
                return;
            }

            foreach (Recipe recipe in _crafting.Book.Recipes)
            {
                if (recipe == null)
                {
                    continue;
                }

                RecipeRow row = new RecipeRow { Recipe = recipe };
                Image background = MakeImage(_recipeContent, "Recipe " + recipe.name, new Color(1f, 1f, 1f, 0.08f));
                row.Background = background;
                background.gameObject.AddComponent<LayoutElement>().preferredHeight = RecipeRowHeight;

                Button button = background.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                ColorBlock colors = button.colors;
                colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
                colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                button.colors = colors;
                Recipe captured = recipe;
                button.onClick.AddListener(() => FillFromRecipe(captured));

                row.Icon = MakeImage(background.transform, "Icon", Color.white);
                row.Icon.raycastTarget = false;
                row.Icon.preserveAspect = true;
                row.Icon.sprite = recipe.Icon;
                row.Icon.rectTransform.anchorMin = row.Icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                row.Icon.rectTransform.sizeDelta = new Vector2(38f, 38f);
                row.Icon.rectTransform.anchoredPosition = new Vector2(26f, 0f);

                // The words stop short of the Make / All buttons and shrink to fit one line, so a long name
                // ("Healing Herb Bundle") or ingredient list is never cut off or hidden under a button.
                row.Name = MakeRowText(background.transform, "Name", 15, FontStyle.Bold, TextAnchor.LowerLeft,
                    new Vector2(0f, 0.55f), new Vector2(1f, 1f), new Vector2(52f, 0f), new Vector2(-RecipeTextRight, -3f));
                row.Name.text = recipe.DisplayName;
                FitOneLine(row.Name, 10, 15);
                row.Detail = MakeRowText(background.transform, "Detail", 12, FontStyle.Normal, TextAnchor.UpperLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 0.55f), new Vector2(52f, 3f), new Vector2(-RecipeTextRight, 0f));
                row.Detail.supportRichText = true;
                FitOneLine(row.Detail, 9, 12);

                // One click crafts: Make (one) and All (as many as the pouch allows), right on the row.
                row.Make = MakeRowButton(background.transform, "Make", new Vector2(-58f, 12f), new Color(0.62f, 0.45f, 0.1f), out _);
                row.Make.onClick.AddListener(() => QuickCraft(captured, false));
                row.All = MakeRowButton(background.transform, "All", new Vector2(-58f, -12f), new Color(0.42f, 0.32f, 0.1f), out row.AllLabel);
                row.All.onClick.AddListener(() => QuickCraft(captured, true));
                row.Order = _recipeRows.Count;
                _recipeRows.Add(row);
            }
        }

        // A small button on the right of a recipe row.
        private Button MakeRowButton(Transform row, string text, Vector2 position, Color color, out Text label)
        {
            Image background = MakeImage(row, text + " Button", color);
            RectTransform rect = background.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(RecipeButtonsWidth - 16f, 21f);
            rect.anchoredPosition = position;
            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.35f);
            button.colors = colors;
            label = MakeLabel(background.transform, "Label", text, Vector2.zero, Vector2.zero, 13, FontStyle.Bold, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            return button;
        }

        // Make / All on a recipe row: fill the squares from the recipe and start at once.
        private void QuickCraft(Recipe recipe, bool all)
        {
            if (_crafting == null || _crafting.IsCrafting)
            {
                return;
            }

            FillFromRecipe(recipe);
            if (string.IsNullOrEmpty(_craftNote))
            {
                StartCrafting(all ? MaxCrafts() : 1);

                // The run carries its own copy of the ingredients; the squares empty so the whole list stays in view.
                ClearSlotData();
                RefreshCrafting();
            }
        }

        // How many times a recipe can be made from what is carried (sharpening: once at a time).
        private int CraftableCount(Recipe recipe)
        {
            if (!recipe.CanCraft(_inventory))
            {
                return 0;
            }

            int count = int.MaxValue;
            foreach (ItemAmount input in recipe.Inputs)
            {
                count = Mathf.Min(count, _inventory.CountForCrafting(input.Item) / Mathf.Max(1, input.Count));
            }

            return recipe.SharpensWeapon ? Mathf.Min(1, count) : count == int.MaxValue ? 1 : count;
        }

        // "Wood 3/1  +  Feather 0/1": what you have of each ingredient against what one craft needs, green or red.
        private string DescribeHaveNeed(Recipe recipe)
        {
            System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
            foreach (ItemAmount input in recipe.Inputs)
            {
                int have = _inventory.CountForCrafting(input.Item);
                string color = have >= input.Count ? "8FDB8F" : "E6806B";
                parts.Add($"{input.Item.DisplayName} <color=#{color}>{have}/{input.Count}</color>");
            }

            if (recipe.SharpensWeapon)
            {
                bool blade = _inventory.FindSharpenable(-1) != null;
                parts.Add(blade ? "<color=#8FDB8F>a blade</color>" : "<color=#E6806B>a blade weapon</color>");
            }

            return string.Join("  +  ", parts);
        }

        private static void FitOneLine(Text text, int smallest, int largest)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = smallest;
            text.resizeTextMaxSize = largest;
        }

        private Text MakeRowText(Transform parent, string objectName, int fontSize, FontStyle style, TextAnchor alignment,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            Text text = MakeLabel(parent, objectName, string.Empty, Vector2.zero, Vector2.zero, fontSize, style, Color.white,
                alignment);
            text.rectTransform.anchorMin = anchorMin;
            text.rectTransform.anchorMax = anchorMax;
            text.rectTransform.offsetMin = offsetMin;
            text.rectTransform.offsetMax = offsetMax;
            return text;
        }

        // A dark scrolling area with a thin gold scrollbar. Returns the content the items go in.
        private ScrollRect MakeScrollView(string objectName, Vector2 size, Vector2 position, out RectTransform content)
        {
            Image view = MakeImage(_window, objectName, new Color(0f, 0f, 0f, 0.28f));
            RectTransform viewRect = view.rectTransform;
            viewRect.sizeDelta = size;
            viewRect.anchoredPosition = position;

            RectTransform viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D))
                .GetComponent<RectTransform>();
            viewport.SetParent(viewRect, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-14f, 0f);

            content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;

            Image barBackground = MakeImage(viewRect, "Scrollbar", new Color(1f, 1f, 1f, 0.06f));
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
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        private Button MakeButton(string objectName, string text, Vector2 position, Vector2 size, Color color, out Text label)
        {
            Image background = MakeImage(_window, objectName, color);
            background.rectTransform.sizeDelta = size;
            background.rectTransform.anchoredPosition = position;
            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            button.colors = colors;

            label = MakeLabel(background.transform, "Label", text, Vector2.zero, Vector2.zero, 16, FontStyle.Bold, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            return button;
        }

        // A gold title with a line under it. The position is the left edge of the text.
        private Text MakeHeader(string text, Vector2 leftEdge, float width)
        {
            Text label = MakeLabel(_window, text + " Header", text, new Vector2(leftEdge.x + width * 0.5f, leftEdge.y),
                new Vector2(width, 26f), 15, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);

            Image line = MakeImage(_window, text + " Line", new Color(Gold.r, Gold.g, Gold.b, 0.35f));
            line.rectTransform.sizeDelta = new Vector2(width, 2f);
            line.rectTransform.anchoredPosition = new Vector2(label.rectTransform.anchoredPosition.x, leftEdge.y - 16f);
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

            foreach (InventorySlotView slot in _spellSlots)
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

        // Crafting squares: click adds one, right-click takes one away, Shift+click or dragging out empties the square.
        private void ListenToCraftSlot(InventorySlotView slot, bool isListening)
        {
            if (isListening)
            {
                slot.DragStarted += BeginDrag;
                slot.Dragged += MoveDrag;
                slot.DragEnded += EndDrag;
                slot.Clicked += AddOneToCraftSlot;
                slot.RightClicked += TakeOneFromCraftSlot;
                slot.ShiftClicked += EmptyCraftSlot;
                slot.HoverStarted += HandleHover;
                slot.HoverEnded += HandleHoverEnd;
            }
            else
            {
                slot.DragStarted -= BeginDrag;
                slot.Dragged -= MoveDrag;
                slot.DragEnded -= EndDrag;
                slot.Clicked -= AddOneToCraftSlot;
                slot.RightClicked -= TakeOneFromCraftSlot;
                slot.ShiftClicked -= EmptyCraftSlot;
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

            RefreshSpells();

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

            RefreshCrafting();
            RefreshSplit();
            ShowDetails();
        }

        // The spell slots: the sigil on each, the chosen one lit, and a line about Favor and keys.
        private void RefreshSpells()
        {
            int bound = 0;
            for (int i = 0; i < _spellSlots.Length; i++)
            {
                ItemDefinition sigil = _magic != null ? _magic.GetSigil(i) : null;
                _spellSlots[i].Show(sigil, sigil != null ? 1 : 0, sigil != null && _magic.SelectedSlot == i);
                _spellSlots[i].SetCaption(sigil != null ? SurvivalGame.Magic.SpellBook.Get(sigil.God).Name : "Spell " + (i + 1));
                bound += sigil != null ? 1 : 0;
            }

            if (_magic == null)
            {
                _spellInfo.text = string.Empty;
                return;
            }

            string keys = $"<color=#E6B333>{KeyNames.Of("CycleSpell")}</color> next spell, <color=#E6B333>{KeyNames.Of("CastSpell")}</color> casts";
            _spellInfo.text = bound == 0
                ? "No spells yet.\nShift+Click a sigil, or drag it onto a spell slot."
                : $"Favor <color=#E6B333>{HudLayout.Roman(_magic.Favor)}</color>   Ichor {Mathf.RoundToInt(_magic.IchorMax)}\n{keys}";
        }

        // ---------- Crafting ----------

        // The slots keep their contents between visits, but can never hold more than is carried.
        private void RefreshCrafting()
        {
            for (int i = 0; i < _craftSlots.Length; i++)
            {
                if (_craftItems[i] != null)
                {
                    _craftCounts[i] = Mathf.Min(_craftCounts[i], _inventory.CountForCrafting(_craftItems[i]));
                    if (_craftCounts[i] <= 0)
                    {
                        _craftItems[i] = null;
                        _craftCounts[i] = 0;
                    }
                }

                _craftSlots[i].Show(_craftItems[i], _craftCounts[i], false);
                _craftSlots[i].ShowAlwaysCount(_craftItems[i] != null);
            }

            bool crafting = _crafting != null && _crafting.IsCrafting;
            ItemDefinition result = null;
            int resultCount = 0;
            Recipe match = _crafting != null && _crafting.Book != null
                ? _crafting.Book.Find(_craftItems[0], _craftCounts[0], _craftItems[1], _craftCounts[1], out result, out resultCount)
                : null;

            _resultSlot.Show(match != null ? result : null, resultCount, false);
            _resultSlot.ShowAlwaysCount(match != null);

            int max = match != null ? MaxCrafts() : 0;
            _craftButton.interactable = crafting || match != null;
            _craftButtonLabel.text = crafting ? "Cancel" : "Craft 1";
            _craftMaxButton.interactable = !crafting && max > 1;
            _craftMaxLabel.text = crafting && _queueLeft > 0 ? $"{_queueLeft} more" : max > 1 ? $"Craft Max ({max})" : "Craft Max";
            _clearButton.interactable = !crafting && (_craftItems[0] != null || _craftItems[1] != null);

            if (crafting)
            {
                _craftStatus.text = _queueLeft > 0
                    ? $"Crafting...  {_queueLeft} more after this one. You can walk, but not fight."
                    : "Crafting...  you can walk, but not fight.";
            }
            else if (!string.IsNullOrEmpty(_craftNote))
            {
                _craftStatus.text = $"<color=#E6806B>{_craftNote}</color>";
            }
            else if (match != null)
            {
                _craftStatus.text = $"Makes <color=#E6B333>{result.DisplayName}</color>" + (resultCount > 1 ? $" x{resultCount}" : string.Empty);
            }
            else if (_craftItems[0] == null && _craftItems[1] == null)
            {
                _craftStatus.text = "Make on a recipe crafts one, All as many as you can. Or fill the squares yourself and Craft.";
            }
            else
            {
                _craftStatus.text = "Those slots don't make anything.";
            }

            RefreshRecipeRows();
            UpdateProgressBar();
        }

        // Recipes you can make now are bright; the rest are dim and say what is missing.
        private void RefreshRecipeRows()
        {
            // With something in the slots, only the recipes that use all of it are listed.
            ItemDefinition first = _craftItems[0] ?? _craftItems[1];
            ItemDefinition second = _craftItems[0] != null ? _craftItems[1] : null;
            int shown = 0;
            foreach (RecipeRow row in _recipeRows)
            {
                bool visible = (first == null || Uses(row.Recipe, first)) && (second == null || Uses(row.Recipe, second));
                row.Background.gameObject.SetActive(visible);
                shown += visible ? 1 : 0;
            }

            if (first == null)
            {
                _recipeHeader.text = "RECIPES";
            }
            else
            {
                string names = second != null ? $"{first.DisplayName} + {second.DisplayName}" : first.DisplayName;
                _recipeHeader.text = $"RECIPES WITH {names.ToUpperInvariant()}";
            }

            _recipeNote.SetActive(first != null && shown == 0);
            _recipeNoteText.text = second != null
                ? $"No recipe uses {first.DisplayName} with {second.DisplayName}."
                : first != null ? $"No recipe uses {first.DisplayName}." : string.Empty;

            // Recipes you can make now come first (in book order), the rest after them.
            bool busy = _crafting != null && _crafting.IsCrafting;
            int makeable = 0;
            foreach (RecipeRow row in _recipeRows)
            {
                makeable += CraftableCount(row.Recipe) > 0 ? 1 : 0;
            }

            int nextMakeable = 1, nextOther = 1 + makeable;
            foreach (RecipeRow row in _recipeRows)
            {
                int count = CraftableCount(row.Recipe);
                bool canMake = count > 0;
                row.Background.transform.SetSiblingIndex(canMake ? nextMakeable++ : nextOther++);

                row.Background.color = canMake ? new Color(0.9f, 0.7f, 0.2f, 0.2f) : new Color(1f, 1f, 1f, 0.05f);
                row.Icon.color = canMake ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                row.Name.color = canMake ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                row.Detail.text = DescribeHaveNeed(row.Recipe);
                row.Make.interactable = canMake && !busy;
                row.All.interactable = count > 1 && !busy;
                row.AllLabel.text = count > 1 ? $"All ({count})" : "All";
            }
        }

        // A recipe uses an item when it is one of its inputs, or the weapon a sharpening recipe works on.
        private static bool Uses(Recipe recipe, ItemDefinition item)
        {
            foreach (ItemAmount input in recipe.Inputs)
            {
                if (input.Item == item)
                {
                    return true;
                }
            }

            return recipe.SharpensWeapon && item.SharpenedVersion != null;
        }

        // How many times what is in the slots can be crafted with what you carry.
        private int MaxCrafts()
        {
            int max = int.MaxValue;
            for (int i = 0; i < _craftItems.Length; i++)
            {
                if (_craftItems[i] != null && _craftCounts[i] > 0)
                {
                    max = Mathf.Min(max, _inventory.CountForCrafting(_craftItems[i]) / _craftCounts[i]);
                }
            }

            return max == int.MaxValue ? 0 : max;
        }

        private void UpdateProgressBar()
        {
            if (_craftProgress != null)
            {
                _craftProgress.anchorMax = new Vector2(_crafting != null ? _crafting.Progress : 0f, 1f);
            }
        }

        // Clicking a recipe puts its ingredients in the slots, if they are carried.
        private void FillFromRecipe(Recipe recipe)
        {
            if (_crafting == null || _crafting.IsCrafting)
            {
                return;
            }

            string missing = recipe.DescribeMissing(_inventory);
            if (missing.Length > 0)
            {
                _craftNote = $"Missing: {missing}";
                RefreshCrafting();
                return;
            }

            _craftNote = null;
            ClearSlotData();
            int next = 0;
            foreach (ItemAmount input in recipe.Inputs)
            {
                if (next < _craftItems.Length)
                {
                    _craftItems[next] = input.Item;
                    _craftCounts[next] = input.Count;
                    next++;
                }
            }

            if (recipe.SharpensWeapon && next < _craftItems.Length)
            {
                // The weapon in hand first, then the loadout, then the pouch.
                _craftItems[next] = _inventory.FindSharpenable(_hotbar.SelectedSlot);
                _craftCounts[next] = 1;
            }

            RefreshCrafting();
            ShowDetails();
        }

        // Puts a pouch item in a crafting slot: a new item replaces what was there, the same item adds to it.
        private void PutInCraftSlot(int index, ItemDefinition item, int amount)
        {
            if (_crafting == null || _crafting.IsCrafting || item == null)
            {
                return;
            }

            // The other slot already holds this item: add to that one instead of splitting it over two.
            int other = 1 - index;
            if (_craftItems[other] == item)
            {
                index = other;
            }

            _craftNote = null;
            if (_craftItems[index] == item)
            {
                _craftCounts[index] += amount;
            }
            else
            {
                _craftItems[index] = item;
                _craftCounts[index] = amount;
            }

            RefreshCrafting();
        }

        private void AddOneToCraftSlot(InventorySlotView slot)
        {
            int index = System.Array.IndexOf(_craftSlots, slot);
            if (index < 0 || _crafting == null || _crafting.IsCrafting || _craftItems[index] == null || _dragged != null)
            {
                return;
            }

            _craftNote = null;
            _craftCounts[index] = Mathf.Min(_craftCounts[index] + 1, _inventory.CountForCrafting(_craftItems[index]));
            RefreshCrafting();
        }

        // How many to put in when an item is dragged into an empty slot: what the first recipe using it asks for.
        private int DefaultCraftAmount(ItemDefinition item)
        {
            if (_crafting != null && _crafting.Book != null)
            {
                foreach (Recipe recipe in _crafting.Book.Recipes)
                {
                    if (recipe == null)
                    {
                        continue;
                    }

                    foreach (ItemAmount input in recipe.Inputs)
                    {
                        if (input.Item == item)
                        {
                            return Mathf.Clamp(input.Count, 1, Mathf.Max(1, _inventory.CountForCrafting(item)));
                        }
                    }
                }
            }

            return 1;
        }

        // Anywhere over the crafting squares counts as dropping on them.
        private bool IsOverCraftArea(Vector2 point)
        {
            Vector3[] corners = new Vector3[4];
            Rect area = new Rect();
            bool first = true;
            foreach (RectTransform rect in new[] { (RectTransform)_craftSlots[0].transform, (RectTransform)_craftSlots[1].transform,
                (RectTransform)_resultSlot.transform })
            {
                rect.GetWorldCorners(corners);
                Rect box = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                area = first ? box : Rect.MinMaxRect(Mathf.Min(area.xMin, box.xMin), Mathf.Min(area.yMin, box.yMin),
                    Mathf.Max(area.xMax, box.xMax), Mathf.Max(area.yMax, box.yMax));
                first = false;
            }

            float margin = 30f * WindowScale;
            area = Rect.MinMaxRect(area.xMin - margin, area.yMin - margin, area.xMax + margin, area.yMax + margin);
            return area.Contains(point);
        }

        // Picks the square an item goes to: the one that already holds it, else an empty one.
        private int ChooseCraftSlot(ItemDefinition item, int preferred)
        {
            for (int i = 0; i < _craftItems.Length; i++)
            {
                if (_craftItems[i] == item)
                {
                    return i;
                }
            }

            if (preferred >= 0)
            {
                return preferred;
            }

            return _craftItems[0] == null ? 0 : _craftItems[1] == null ? 1 : 0;
        }

        private void TakeOneFromCraftSlot(InventorySlotView slot)
        {
            int index = System.Array.IndexOf(_craftSlots, slot);
            if (index < 0 || _crafting == null || _crafting.IsCrafting || _craftItems[index] == null)
            {
                return;
            }

            _craftNote = null;
            _craftCounts[index]--;
            if (_craftCounts[index] <= 0)
            {
                _craftItems[index] = null;
                _craftCounts[index] = 0;
            }

            RefreshCrafting();
        }

        private void EmptyCraftSlot(InventorySlotView slot)
        {
            int index = System.Array.IndexOf(_craftSlots, slot);
            if (index < 0 || _crafting == null || _crafting.IsCrafting)
            {
                return;
            }

            _craftNote = null;
            _craftItems[index] = null;
            _craftCounts[index] = 0;
            RefreshCrafting();
        }

        private void ClearCraftSlots()
        {
            if (_crafting == null || _crafting.IsCrafting)
            {
                return;
            }

            _craftNote = null;
            ClearSlotData();
            RefreshCrafting();
        }

        private void ClearSlotData()
        {
            for (int i = 0; i < _craftItems.Length; i++)
            {
                _craftItems[i] = null;
                _craftCounts[i] = 0;
            }
        }

        // One button: starts the craft, or cancels it while it runs.
        private void HandleCraftButton()
        {
            if (_crafting == null)
            {
                return;
            }

            if (_crafting.IsCrafting)
            {
                // Cancel stops the whole run of Craft Max too.
                _queueLeft = 0;
                _crafting.RequestCancel();
            }
            else
            {
                StartCrafting(1);
            }
        }

        // Crafts as many as the materials allow, one after another; Cancel stops the run.
        private void HandleCraftMaxButton()
        {
            if (_crafting != null && !_crafting.IsCrafting)
            {
                StartCrafting(MaxCrafts());
            }
        }

        private void StartCrafting(int times)
        {
            if (times < 1)
            {
                return;
            }

            _craftNote = null;
            for (int i = 0; i < _craftItems.Length; i++)
            {
                _queueItems[i] = _craftItems[i];
                _queueCounts[i] = _craftCounts[i];
            }

            _queueLeft = times - 1;
            _crafting.RequestCraft(_queueItems[0], _queueCounts[0], _queueItems[1], _queueCounts[1]);
            RefreshCrafting();
        }

        // The host says a craft ended: start the next one of a Craft Max run, or stop it.
        private void HandleCraftFinished(bool made)
        {
            if (!made || _queueLeft <= 0 || _crafting == null)
            {
                _queueLeft = 0;
                Refresh();
                return;
            }

            _queueLeft--;
            _crafting.RequestCraft(_queueItems[0], _queueCounts[0], _queueItems[1], _queueCounts[1]);
            Refresh();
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
            int fromSpell = System.Array.IndexOf(_spellSlots, slot);

            if (fromSpell >= 0)
            {
                _magic?.RequestUnequip(fromSpell);
            }
            else if (fromPouch >= 0 && slot.Item.Type == ItemType.Material)
            {
                // Materials go to the crafting squares; everything else keeps the quick equip.
                SendToCrafting(slot.Item);
            }
            else if (fromLoadout >= 0)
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
                else if (item.IsSigil)
                {
                    SurvivalGame.Magic.PlayerMagic.Local?.RequestEquip(fromPouch);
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

        // Shift+click on a pouch material: into the square already holding it (one more), else the first empty
        // square (as many as its first recipe asks for).
        private void SendToCrafting(ItemDefinition item)
        {
            if (_crafting == null || _crafting.IsCrafting)
            {
                return;
            }

            int index = System.Array.IndexOf(_craftItems, item);
            if (index >= 0)
            {
                _craftNote = null;
                _craftCounts[index] = Mathf.Min(_craftCounts[index] + 1, _inventory.CountForCrafting(item));
                RefreshCrafting();
                return;
            }

            index = System.Array.IndexOf(_craftItems, null);
            if (index < 0)
            {
                _craftNote = "Both crafting slots are in use. Shift+Click one to empty it.";
                RefreshCrafting();
                return;
            }

            PutInCraftSlot(index, item, DefaultCraftAmount(item));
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

            if (_split == slot || slot.Item == null || slot.Count < 2 || System.Array.IndexOf(_spellSlots, slot) >= 0)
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
                    "square to equip them, into a crafting slot, or out of the window to drop them.");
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
                    "Weapons and heals go in the loadout, armor goes on your body.\n\n" +
                    "Crafting: press Make on a recipe (All makes as many as you can).";
                return;
            }

            bool isSpellSlot = _hovered != null && System.Array.IndexOf(_spellSlots, _hovered) >= 0;
            bool isEquipped = _hovered != null && (System.Array.IndexOf(_loadoutSlots, _hovered) >= 0 ||
                System.Array.IndexOf(_armorSlots, _hovered) >= 0 || isSpellSlot);
            string body = ItemInfo.Describe(item, _inventory, _bow, isEquipped);

            int carried = _inventory.GetTotal(item);
            if (carried > 1)
            {
                body += $"\n\nYou carry {carried}.";
            }
            bool isCraftSlot = _hovered != null && System.Array.IndexOf(_craftSlots, _hovered) >= 0;
            if (isSpellSlot)
            {
                body += "\n\nShift+Click or drag to the pouch to unbind it. Drag onto another spell slot to reorder, or out of the window to drop it.";
            }
            else if (isEquipped)
            {
                body += "\n\nShift+Click to take it off.";
            }
            else if (isCraftSlot)
            {
                body += "\n\nRight-click takes one out. Shift+Click empties the slot.";
            }
            else if (_hovered != _resultSlot && item.Type == ItemType.Material)
            {
                body += "\n\nShift+Click to put it in a crafting slot.";
            }
            else if (_hovered != _resultSlot && (item.IsArmor || item.CanBeEquipped || item.IsSigil))
            {
                body += item.IsSigil ? "\n\nShift+Click to bind it to a spell slot, or drag it onto one." : "\n\nShift+Click to equip it.";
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
            int toCraft = FindSlotAt(_craftSlots, point);
            bool inWindow = RectTransformUtility.RectangleContainsScreenPoint(_window, point);
            bool inPouch = RectTransformUtility.RectangleContainsScreenPoint(_pouchView, point);
            int fromCraft = System.Array.IndexOf(_craftSlots, _dragged);
            int fromSpell = System.Array.IndexOf(_spellSlots, _dragged);
            int toSpell = FindSlotAt(_spellSlots, point);

            if (fromSpell >= 0)
            {
                // A bound sigil: onto another spell slot reorders, onto the pouch unbinds, outside drops it.
                if (_magic != null)
                {
                    if (!inWindow)
                    {
                        _magic.RequestDrop(fromSpell);
                    }
                    else if (toSpell >= 0 && toSpell != fromSpell)
                    {
                        _magic.RequestMove(fromSpell, toSpell);
                    }
                    else if (inPouch)
                    {
                        _magic.RequestUnequip(fromSpell);
                    }
                }

                StopDragging();
                return;
            }

            if (fromPouch >= 0 && toSpell >= 0)
            {
                if (_dragged.Item != null && _dragged.Item.IsSigil)
                {
                    _magic?.RequestEquip(fromPouch, toSpell);
                }

                FinishSplit();
                StopDragging();
                return;
            }

            if (fromCraft >= 0)
            {
                // Crafting squares only hold a claim on pouch items, so letting go anywhere puts them back,
                // or onto the other square.
                if (toCraft >= 0 && toCraft != fromCraft && _crafting != null && !_crafting.IsCrafting)
                {
                    (_craftItems[fromCraft], _craftItems[toCraft]) = (_craftItems[toCraft], _craftItems[fromCraft]);
                    (_craftCounts[fromCraft], _craftCounts[toCraft]) = (_craftCounts[toCraft], _craftCounts[fromCraft]);
                    RefreshCrafting();
                }
                else if (toCraft != fromCraft)
                {
                    EmptyCraftSlot(_dragged);
                }

                StopDragging();
                return;
            }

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
            else if (fromPouch >= 0 && (toCraft >= 0 || IsOverCraftArea(point)))
            {
                // A split amount goes in as chosen; otherwise a new item brings what its recipe asks for, and
                // an item already in a square adds one.
                ItemDefinition item = _dragged.Item;
                int index = ChooseCraftSlot(item, toCraft);
                int amount = _split == _dragged ? _dragAmount : _craftItems[index] == item ? 1 : DefaultCraftAmount(item);
                PutInCraftSlot(index, item, amount);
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
