using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SurvivalGame.Economy
{
    /// <summary>
    /// The merchant's trading screen: what is for sale on the left, what you can sell on the right, each row with
    /// its price in a fixed right-hand column. Built in code like the inventory screen and sized to the free space
    /// between the HUD's top status panel and its bottom bars, so it never covers them. It closes with Escape or E,
    /// or when you walk away from the stall; you keep moving while it is open, so a stop at the stall stays quick.
    /// Selling something from your loadout needs a second click.
    /// </summary>
    public class MerchantUi : MonoBehaviour
    {
        // Colours: dark, solid backgrounds and bright text, so every line reads at a glance.
        private static readonly Color WindowFill = new Color(0.07f, 0.065f, 0.06f, 0.97f);
        private static readonly Color ListFill = new Color(0.035f, 0.033f, 0.03f, 1f);
        private static readonly Color RowFill = new Color(0.15f, 0.14f, 0.125f, 1f);
        private static readonly Color RowDim = new Color(0.1f, 0.095f, 0.09f, 1f);
        private static readonly Color Ink = new Color(0.97f, 0.94f, 0.86f);
        private static readonly Color SubText = new Color(0.8f, 0.77f, 0.7f);
        private static readonly Color DimText = new Color(0.55f, 0.53f, 0.5f);
        private static readonly Color Gold = new Color(1f, 0.8f, 0.3f);
        private static readonly Color Green = new Color(0.45f, 0.95f, 0.5f);
        private static readonly Color Red = new Color(1f, 0.45f, 0.4f);
        private static readonly Color Amber = new Color(1f, 0.65f, 0.2f);

        // Layout, in the HUD's 1920 x 1080 frame. The window fills the space between the status panel (top: its box and
        // clock bar end about 147 px down, so the tunnel clock stays readable) and the item prompt above the hotbar
        // (bottom). The objective line under the status panel is hidden while the window is open.
        private static readonly float TopClear = HudLayout.StatusTop + HudLayout.StatusSize.y + 12f;
        private const float BottomClear = 300f;
        private const float WindowWidth = 1120f;
        private const float ColumnWidth = 530f;
        private const float RowHeight = 64f;
        private const float PriceColumn = 130f;
        private const float ConfirmSeconds = 4f;

        private static MerchantUi _instance;

        [SerializeField, Min(2f)] private float _closeDistance = 8f;

        private Font _font;
        private GameObject _root;
        private Text _title;
        private Text _credits;
        private Text _message;
        private RectTransform _buyList;
        private RectTransform _sellList;
        private ScrollRect _buyScroll;
        private ScrollRect _sellScroll;
        private GameObject _buyMore;
        private GameObject _sellMore;
        private Tunnel _tunnel;
        private PlayerCredits _wallet;
        private PlayerInventory _inventory;
        private PlayerLook _look;
        private bool _dirty;
        private int _armedSlot = -1;
        private ushort _armedItem;
        private float _armedUntil;

        /// <summary>True while the trading screen is showing.</summary>
        public static bool IsShown => _instance != null && _instance._root.activeSelf;

        public static void Open(Tunnel tunnel)
        {
            if (_instance != null)
            {
                _instance.Show(tunnel);
            }
        }

        public static void Close()
        {
            if (_instance != null)
            {
                _instance.Hide();
            }
        }

        private void Awake()
        {
            _instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            _root.SetActive(false);
            EnsureEventSystem();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current == null && Object.FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                DontDestroyOnLoad(go);
            }
        }

        private void Show(Tunnel tunnel)
        {
            PlayerCredits wallet = PlayerCredits.Local;
            if (wallet == null)
            {
                return;
            }

            Unhook();
            _tunnel = tunnel;
            _wallet = wallet;
            _inventory = wallet.GetComponent<PlayerInventory>();
            _look = wallet.GetComponent<PlayerLook>();
            _wallet.Changed += HandleChanged;
            _wallet.TradeResult += HandleResult;
            _inventory.Changed += HandleInventory;
            _armedSlot = -1;

            _title.text = tunnel.MarketNumber == 1 ? "BLACK MARKET" : "BLACK MARKET II";
            ShowHelp();
            _root.SetActive(true);
            _look.SetMenuOpen(this, true);

            // The stall's own big world sign would sit right behind the window: hide it while trading.
            WorldLabel.Suppressed = tunnel.transform;
            Refresh();
            _buyScroll.verticalNormalizedPosition = 1f;
            _sellScroll.verticalNormalizedPosition = 1f;
        }

        private void Hide()
        {
            if (_look != null)
            {
                _look.SetMenuOpen(this, false);
            }

            if (_tunnel != null && WorldLabel.Suppressed == _tunnel.transform)
            {
                WorldLabel.Suppressed = null;
            }

            Unhook();
            _root.SetActive(false);
        }

        private void ShowHelp()
        {
            _message.text = "Click a row on the left to buy it, on the right to sell it.";
            _message.color = SubText;
        }

        private void Unhook()
        {
            if (_wallet != null)
            {
                _wallet.Changed -= HandleChanged;
                _wallet.TradeResult -= HandleResult;
            }

            if (_inventory != null)
            {
                _inventory.Changed -= HandleInventory;
            }
        }

        private void HandleChanged(int total, int change)
        {
            _dirty = true;
        }

        private void HandleInventory()
        {
            _dirty = true;
        }

        private void HandleResult(string message, bool ok)
        {
            _message.text = message;
            _message.color = ok ? Green : Red;
        }

        private void Update()
        {
            if (!_root.activeSelf)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            bool leave = keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame);
            if (_tunnel == null || _wallet == null || !_tunnel.MerchantOpen || leave ||
                (_tunnel.StallTransform.position - _wallet.transform.position).sqrMagnitude > _closeDistance * _closeDistance)
            {
                Hide();
                return;
            }

            if (_armedSlot >= 0 && Time.unscaledTime > _armedUntil)
            {
                _armedSlot = -1;
                _dirty = true;
            }

            if (_dirty)
            {
                _dirty = false;
                Refresh();
            }

            UpdateMoreHint(_buyScroll, _buyMore);
            UpdateMoreHint(_sellScroll, _sellMore);
        }

        // "More below" shows while a list has rows hidden under its bottom edge.
        private static void UpdateMoreHint(ScrollRect scroll, GameObject hint)
        {
            float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
            bool more = overflow > 4f && scroll.verticalNormalizedPosition > 0.01f;
            if (hint.activeSelf != more)
            {
                hint.SetActive(more);
            }
        }

        // ---------- Lists ----------

        private void Refresh()
        {
            int credits = _wallet.Credits;
            _credits.text = $"Your credits:  {credits}";

            Clear(_buyList);
            List<ShopCatalog.Offer> offers = _tunnel.GetOffers(_inventory.Database);
            for (int i = 0; i < offers.Count; i++)
            {
                AddBuyRow(offers[i], i, credits);
            }

            // Pouch first (one click sells), then what is in your loadout, apart and behind a second click.
            Clear(_sellList);
            bool anyPouch = false;
            for (int i = 0; i < _inventory.PouchCount; i++)
            {
                if (!anyPouch && Sellable(_inventory.GetPouchStack(i)))
                {
                    AddSection(_sellList, "IN YOUR POUCH", "one click sells one  -  Shift+click sells the stack");
                }

                anyPouch |= AddSellRow(_inventory.GetPouchStack(i), false, i);
            }

            bool anyEquipped = false;
            for (int slot = 0; slot < _inventory.HotbarSize; slot++)
            {
                if (!anyEquipped && Sellable(_inventory.GetSlot(slot)))
                {
                    AddSection(_sellList, "EQUIPPED IN YOUR LOADOUT", "click twice to sell");
                }

                anyEquipped |= AddSellRow(_inventory.GetSlot(slot), true, slot);
            }

            if (!anyPouch && !anyEquipped)
            {
                AddSection(_sellList, "NOTHING TO SELL", "pick things up in the trials and sell them here");
            }
        }

        private bool Sellable(ItemStack stack)
        {
            return !stack.IsEmpty && _inventory.Database.Get(stack.ItemId) != null;
        }

        private static void Clear(RectTransform list)
        {
            for (int i = list.childCount - 1; i >= 0; i--)
            {
                Destroy(list.GetChild(i).gameObject);
            }
        }

        private void AddBuyRow(ShopCatalog.Offer offer, int index, int credits)
        {
            bool affordable = credits >= offer.Price;
            string name = offer.Amount > 1 ? $"{offer.Item.DisplayName}  x{offer.Amount}" : offer.Item.DisplayName;
            string detail = Describe(offer.Item);
            if (offer.Amount > 1)
            {
                detail += $"  -  {Mathf.Max(1, Mathf.RoundToInt(offer.Price / (float)offer.Amount))} each";
            }

            string note = affordable ? "credits" : $"need {offer.Price - credits} more";
            Button button = MakeRow(_buyList, offer.Item, name, detail, offer.Price.ToString(), note,
                Gold, affordable ? Gold : Red, affordable ? SubText : Red, affordable);
            if (affordable)
            {
                button.onClick.AddListener(() => _wallet.RequestBuy(_tunnel, index));
            }
        }

        private bool AddSellRow(ItemStack stack, bool fromSlot, int index)
        {
            ItemDefinition item = _inventory.Database.Get(stack.ItemId);
            if (item == null || stack.IsEmpty)
            {
                return false;
            }

            int each = ShopCatalog.SellPrice(item);
            bool armed = fromSlot && _armedSlot == index && _armedItem == stack.ItemId;
            string name = stack.Count > 1 ? $"{item.DisplayName}  x{stack.Count}" : item.DisplayName;
            string detail = Describe(item) + (fromSlot ? $"  -  loadout slot {index + 1}" : string.Empty);
            string note = armed ? "click again to sell" : fromSlot ? "click twice" : stack.Count > 1 ? "each (Shift: all)" : "you get";
            Button button = MakeRow(_sellList, item, name, detail, $"+{each}", note, armed ? Amber : Green,
                Green, armed ? Amber : SubText, true, armed);
            button.onClick.AddListener(() =>
            {
                bool all = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
                if (fromSlot && !armed)
                {
                    // First click on something you have equipped only asks for a confirm. The confirm belongs to
                    // this slot and this item, so a change elsewhere in the inventory does not cancel it.
                    _armedSlot = index;
                    _armedItem = stack.ItemId;
                    _armedUntil = Time.unscaledTime + ConfirmSeconds;
                    _message.text = $"Sell your equipped {item.DisplayName}? Click it again to confirm.";
                    _message.color = Amber;
                    _dirty = true;
                    return;
                }

                _armedSlot = -1;
                _wallet.RequestSell(_tunnel, fromSlot, index, all ? stack.Count : 1);
            });
            return true;
        }

        // A short line under the item name: what it is and its main number.
        private static string Describe(ItemDefinition item)
        {
            if (item.IsArmor)
            {
                return $"{item.ArmorSlot} armor  -  blocks {Mathf.RoundToInt(item.DamageReduction * 100f)}%";
            }

            if (item.IsSigil)
            {
                return $"{item.God} sigil  -  {item.SigilClass}";
            }

            if (item.HealAmount > 0f)
            {
                return $"Heals {Mathf.RoundToInt(item.HealAmount)}";
            }

            switch (item.Type)
            {
                case ItemType.Weapon:
                    return item.DamageMultiplier > 1f ? $"{item.WeaponType} weapon  -  sharpened" : $"{item.WeaponType} weapon";
                case ItemType.Blessing:
                    return "+1 Favor";
                default:
                    return item.Type.ToString();
            }
        }

        // A small heading inside a list (the sell list's pouch and loadout parts).
        private void AddSection(RectTransform list, string title, string hint)
        {
            GameObject section = new GameObject("Section", typeof(RectTransform), typeof(LayoutElement));
            section.transform.SetParent(list, false);
            section.GetComponent<LayoutElement>().preferredHeight = 34f;
            Text label = MakeText(section.transform, "Title", title, 15, FontStyle.Bold, Green, TextAnchor.LowerLeft);
            Stretch(label.rectTransform, 10f, 10f, 0f, 4f);
            Text sub = MakeText(section.transform, "Hint", hint, 14, FontStyle.Normal, SubText, TextAnchor.LowerRight);
            Stretch(sub.rectTransform, 10f, 10f, 0f, 4f);
        }

        // ---------- Building ----------

        // One row: coloured edge, icon tile, name over a detail line, then the price over a short note in a fixed
        // right-hand column. Everything sits inside the row, so nothing clips at its edges.
        private Button MakeRow(RectTransform parent, ItemDefinition item, string label, string detail, string price,
            string priceNote, Color accent, Color priceColor, Color noteColor, bool enabled, bool highlighted = false)
        {
            GameObject row = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            Image background = row.GetComponent<Image>();
            background.color = highlighted ? new Color(0.28f, 0.2f, 0.08f, 1f) : enabled ? RowFill : RowDim;
            row.GetComponent<LayoutElement>().preferredHeight = RowHeight;
            Button button = row.GetComponent<Button>();
            button.targetGraphic = background;
            button.interactable = enabled;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.35f, 1.3f, 1.2f, 1f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = Color.white;
            colors.colorMultiplier = 1.5f;
            button.colors = colors;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.Vertical;
            button.navigation = navigation;

            Image edge = MakeImage(row.transform, "Edge", enabled ? accent : new Color(accent.r, accent.g, accent.b, 0.3f));
            edge.raycastTarget = false;
            Area(edge.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f));

            // Icon tile: the item's picture, or its colour with the first letter.
            float fade = enabled ? 1f : 0.5f;
            Image tile = MakeImage(row.transform, "Icon", new Color(item.Color.r * 0.55f, item.Color.g * 0.55f, item.Color.b * 0.55f, fade));
            tile.raycastTarget = false;
            Place(tile.rectTransform, new Vector2(0f, 0.5f), new Vector2(15f, 0f), new Vector2(46f, 46f));
            if (item.Icon != null)
            {
                tile.sprite = item.Icon;
                tile.color = new Color(1f, 1f, 1f, fade);
                tile.preserveAspect = true;
            }
            else
            {
                Text letter = MakeText(tile.transform, "Letter", item.DisplayName.Substring(0, 1), 24, FontStyle.Bold,
                    new Color(1f, 1f, 1f, fade), TextAnchor.MiddleCenter);
                Stretch(letter.rectTransform, 0f, 0f, 0f, 0f);
            }

            // Name and detail fill the space between the icon and the price column; long names shrink to fit.
            Text name = MakeText(row.transform, "Name", label, 20, FontStyle.Bold, enabled ? Ink : DimText, TextAnchor.LowerLeft, true);
            Area(name.rectTransform, new Vector2(0f, 0.5f), Vector2.one, new Vector2(72f, 0f), new Vector2(-(PriceColumn + 12f), -6f));
            Text sub = MakeText(row.transform, "Detail", detail, 15, FontStyle.Normal, enabled ? SubText : DimText, TextAnchor.UpperLeft, true);
            Area(sub.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(72f, 6f), new Vector2(-(PriceColumn + 12f), -2f));

            // Price column: a dark well so the number stands out, the price large, a short note under it.
            Image well = MakeImage(row.transform, "Price Well", new Color(0f, 0f, 0f, 0.35f));
            well.raycastTarget = false;
            well.rectTransform.anchorMin = new Vector2(1f, 0f);
            well.rectTransform.anchorMax = new Vector2(1f, 1f);
            well.rectTransform.pivot = new Vector2(1f, 0.5f);
            well.rectTransform.sizeDelta = new Vector2(PriceColumn, 0f);
            well.rectTransform.anchoredPosition = Vector2.zero;
            Text cost = MakeText(well.transform, "Price", price, 27, FontStyle.Bold, priceColor, TextAnchor.LowerRight, true);
            Stretch(cost.rectTransform, 6f, 12f, 24f, 2f);
            Text note = MakeText(well.transform, "Note", priceNote, 13, FontStyle.Bold, noteColor, TextAnchor.UpperRight, true);
            Stretch(note.rectTransform, 4f, 12f, 4f, RowHeight - 26f);
            return button;
        }

        private void Build()
        {
            Canvas canvas = HudLayout.CreateCanvas("Merchant UI", transform, 60, true);
            _root = canvas.gameObject;

            float height = HudLayout.Reference.y - TopClear - BottomClear;
            Image window = MakeImage(canvas.transform, "Window", WindowFill);
            RectTransform windowRect = window.rectTransform;
            windowRect.anchorMin = windowRect.anchorMax = new Vector2(0.5f, 0f);
            windowRect.pivot = new Vector2(0.5f, 0f);
            windowRect.sizeDelta = new Vector2(WindowWidth, height);
            windowRect.anchoredPosition = new Vector2(0f, BottomClear);
            // A thin gold frame. (An Outline effect would copy the whole panel in gold behind it, tinting it tan.)
            Frame(windowRect, new Color(Gold.r, Gold.g, Gold.b, 0.75f), 2f);

            // Title row: the market's name and, once on this screen, your credits.
            _title = MakeText(window.transform, "Title", "BLACK MARKET", 30, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -32f), new Vector2(480f, 44f));
            _credits = MakeText(window.transform, "Credits", "Your credits: 0", 28, FontStyle.Bold, Gold, TextAnchor.MiddleRight);
            Place(_credits.rectTransform, new Vector2(1f, 1f), new Vector2(-26f, -32f), new Vector2(480f, 44f), new Vector2(1f, 0.5f));

            float half = (WindowWidth - ColumnWidth * 2f) / 3f;
            float leftX = half + ColumnWidth * 0.5f - WindowWidth * 0.5f;
            const float headerTop = 64f;
            const float listTop = headerTop + 46f + 28f;
            const float footer = 70f;
            float listHeight = height - listTop - footer;

            MakeColumnHeader(window.transform, "BUY", "what it costs", leftX, headerTop, Gold);
            MakeColumnHeader(window.transform, "SELL", "what you get (40% of the price)", -leftX, headerTop, Green);
            _buyList = MakeList(window.transform, leftX, listTop, listHeight, Gold, out _buyScroll, out _buyMore);
            _sellList = MakeList(window.transform, -leftX, listTop, listHeight, Green, out _sellScroll, out _sellMore);

            // Footer: the result of the last trade (or what to do), and how to leave.
            _message = MakeText(window.transform, "Message", string.Empty, 18, FontStyle.Bold, SubText, TextAnchor.MiddleLeft, true);
            Area(_message.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(26f, 8f), new Vector2(-260f, footer - 14f));
            Text hint = MakeText(window.transform, "Hint", "E or Esc to leave", 17, FontStyle.Bold, SubText, TextAnchor.MiddleRight);
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-26f, (footer - 2f) * 0.5f), new Vector2(220f, 30f), new Vector2(1f, 0.5f));
        }

        // Over each list: a dark band with the list's name in its colour, and a column caption over the prices.
        private void MakeColumnHeader(Transform parent, string title, string subtitle, float x, float top, Color accent)
        {
            Image band = MakeImage(parent, title + " Band", new Color(0.12f, 0.11f, 0.1f, 1f));
            Place(band.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -top), new Vector2(ColumnWidth, 46f), new Vector2(0.5f, 1f));
            Image stripe = MakeImage(band.transform, "Stripe", accent);
            Place(stripe.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(ColumnWidth, 3f), new Vector2(0.5f, 0f));
            Text label = MakeText(band.transform, "Title", title, 26, FontStyle.Bold, accent, TextAnchor.MiddleLeft);
            Stretch(label.rectTransform, 16f, 0f, 3f, 0f);
            Text sub = MakeText(band.transform, "Subtitle", subtitle, 16, FontStyle.Normal, Ink, TextAnchor.MiddleRight);
            Stretch(sub.rectTransform, 120f, 16f, 3f, 0f);

            Text item = MakeText(parent, title + " Item Caption", "ITEM", 13, FontStyle.Bold, SubText, TextAnchor.MiddleLeft);
            Place(item.rectTransform, new Vector2(0.5f, 1f), new Vector2(x - ColumnWidth * 0.5f + 76f, -top - 60f), new Vector2(200f, 20f));
            Text price = MakeText(parent, title + " Price Caption", title == "BUY" ? "PRICE" : "YOU GET", 13, FontStyle.Bold, SubText, TextAnchor.MiddleRight);
            Place(price.rectTransform, new Vector2(0.5f, 1f), new Vector2(x + ColumnWidth * 0.5f - 30f, -top - 60f), new Vector2(160f, 20f), new Vector2(1f, 0.5f));
        }

        private RectTransform MakeList(Transform parent, float x, float top, float height, Color accent,
            out ScrollRect scrollRect, out GameObject moreHint)
        {
            GameObject scroll = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scroll.transform.SetParent(parent, false);
            scroll.GetComponent<Image>().color = ListFill;
            RectTransform rect = (RectTransform)scroll.transform;
            Place(rect, new Vector2(0.5f, 1f), new Vector2(x, -top), new Vector2(ColumnWidth, height), new Vector2(0.5f, 1f));
            Frame(rect, new Color(accent.r, accent.g, accent.b, 0.6f), 1.5f);

            // The viewport leaves a gutter on the right for the scroll bar, so rows never sit under it.
            const float gutter = 14f;
            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scroll.transform, false);
            RectTransform viewRect = (RectTransform)viewport.transform;
            Stretch(viewRect, 0f, gutter, 0f, 0f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRect = (RectTransform)content.transform;
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            // Exactly as wide as the viewport (a new rect is 100 wide by default, which pushed rows past both edges).
            contentRect.sizeDelta = Vector2.zero;
            contentRect.anchoredPosition = Vector2.zero;
            VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 5f;
            layout.padding = new RectOffset(6, 2, 6, 6);
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // A visible scroll bar, shown only when the list is longer than the window.
            GameObject bar = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            bar.transform.SetParent(scroll.transform, false);
            RectTransform barRect = (RectTransform)bar.transform;
            barRect.anchorMin = new Vector2(1f, 0f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(1f, 0.5f);
            barRect.sizeDelta = new Vector2(10f, -8f);
            barRect.anchoredPosition = new Vector2(-2f, 0f);
            bar.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.08f);
            Image handle = MakeImage(bar.transform, "Handle", new Color(accent.r, accent.g, accent.b, 0.85f));
            Stretch(handle.rectTransform, 0f, 0f, 0f, 0f);
            Scrollbar scrollbar = bar.GetComponent<Scrollbar>();
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            scrollRect = scroll.GetComponent<ScrollRect>();
            scrollRect.viewport = viewRect;
            scrollRect.content = contentRect;
            scrollRect.horizontal = false;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scrollRect.scrollSensitivity = 30f;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            // "More below" tag over the bottom edge while there are hidden rows.
            Image fade = MakeImage(scroll.transform, "More", new Color(0.02f, 0.02f, 0.02f, 1f));
            fade.raycastTarget = false;
            Place(fade.rectTransform, new Vector2(0.5f, 0f), new Vector2(-gutter * 0.5f, 0f), new Vector2(ColumnWidth - gutter, 26f), new Vector2(0.5f, 0f));
            Text more = MakeText(fade.transform, "Label", "more below - scroll down", 14, FontStyle.Bold, accent, TextAnchor.MiddleCenter);
            Stretch(more.rectTransform, 0f, 0f, 0f, 0f);
            fade.gameObject.SetActive(false);
            moreHint = fade.gameObject;
            return contentRect;
        }

        // Four thin strips just inside a rect's edges.
        private static void Frame(RectTransform rect, Color color, float width)
        {
            Vector2[] mins = { new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Vector2(1f, 0f) };
            Vector2[] maxs = { Vector2.one, new Vector2(1f, 0f), new Vector2(0f, 1f), Vector2.one };
            Vector2[] offMin = { new Vector2(0f, -width), Vector2.zero, Vector2.zero, new Vector2(-width, 0f) };
            Vector2[] offMax = { Vector2.zero, new Vector2(0f, width), new Vector2(width, 0f), Vector2.zero };
            for (int i = 0; i < 4; i++)
            {
                Image strip = MakeImage(rect, "Frame", color);
                strip.raycastTarget = false;
                Area(strip.rectTransform, mins[i], maxs[i], offMin[i], offMax[i]);
            }
        }

        private static Image MakeImage(Transform parent, string name, Color color)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            return image;
        }

        // Fit: wrap inside the box and shrink the text when it would not fit, so nothing ever runs past an edge.
        private Text MakeText(Transform parent, string name, string text, int size, FontStyle style, Color color,
            TextAnchor anchor, bool fit = false)
        {
            Text label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = _font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = anchor;
            label.raycastTarget = false;
            if (fit)
            {
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = Mathf.Max(10, size - 8);
                label.resizeTextMaxSize = size;
            }
            else
            {
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Overflow;
            }

            return label;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot ?? new Vector2(0f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static void Area(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        // Fills the parent, inset by the given margins.
        private static void Stretch(RectTransform rect, float left, float right, float bottom, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
