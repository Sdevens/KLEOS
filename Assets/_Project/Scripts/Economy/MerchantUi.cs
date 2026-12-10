using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SurvivalGame.Economy
{
    /// <summary>
    /// The merchant's trading screen: what is for sale on the left (dim when you can't afford it), what you can
    /// sell on the right. Built in code like the inventory screen. It closes with Escape or E, or when you walk
    /// away from the stall; you keep moving while it is open, so a stop at the stall stays quick.
    /// </summary>
    public class MerchantUi : MonoBehaviour
    {
        private static readonly Color Gold = new Color(0.9f, 0.7f, 0.2f);
        private static readonly Color Muted = new Color(0.62f, 0.65f, 0.72f);
        private static readonly Color Panel = new Color(0.06f, 0.06f, 0.09f, 0.94f);
        private static readonly Color BuyAccent = new Color(0.95f, 0.75f, 0.25f);
        private static readonly Color SellAccent = new Color(0.45f, 0.85f, 0.5f);
        private static readonly Color Short = new Color(1f, 0.42f, 0.36f);
        private static readonly Color Row = new Color(1f, 1f, 1f, 0.06f);

        private static MerchantUi _instance;

        [SerializeField, Min(2f)] private float _closeDistance = 8f;

        private Font _font;
        private GameObject _root;
        private Text _title;
        private Text _credits;
        private Text _message;
        private RectTransform _buyList;
        private RectTransform _sellList;
        private Tunnel _tunnel;
        private PlayerCredits _wallet;
        private PlayerInventory _inventory;
        private PlayerLook _look;
        private bool _dirty;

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

            _title.text = tunnel.MarketNumber == 1 ? "BLACK MARKET" : "BLACK MARKET II";
            _message.text = "Click an item on the LEFT to buy it. Click one on the RIGHT to sell it (Shift: the whole stack).";
            _message.color = Muted;
            _root.SetActive(true);
            _look.SetMenuOpen(this, true);
            Refresh();
        }

        private void Hide()
        {
            if (_look != null)
            {
                _look.SetMenuOpen(this, false);
            }

            Unhook();
            _root.SetActive(false);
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
            _message.color = ok ? new Color(0.6f, 0.9f, 0.6f) : new Color(1f, 0.5f, 0.45f);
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

            if (_dirty)
            {
                _dirty = false;
                Refresh();
            }
        }

        // ---------- Lists ----------

        private void Refresh()
        {
            int credits = _wallet.Credits;
            _credits.text = $"Your credits: {credits}";

            Clear(_buyList);
            List<ShopCatalog.Offer> offers = _tunnel.GetOffers(_inventory.Database);
            for (int i = 0; i < offers.Count; i++)
            {
                AddBuyRow(offers[i], i, credits);
            }

            Clear(_sellList);
            bool any = false;
            for (int slot = 0; slot < _inventory.HotbarSize; slot++)
            {
                any |= AddSellRow(_inventory.GetSlot(slot), true, slot);
            }

            for (int i = 0; i < _inventory.PouchCount; i++)
            {
                any |= AddSellRow(_inventory.GetPouchStack(i), false, i);
            }

            if (!any)
            {
                AddNote(_sellList, "Nothing to sell.");
            }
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

            string priceNote = affordable ? string.Empty : $"need {offer.Price - credits} more";
            Button button = MakeRow(_buyList, offer.Item, name, detail, $"{offer.Price}", priceNote,
                BuyAccent, affordable ? Gold : Short, affordable, "BUY");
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
            string name = stack.Count > 1 ? $"{item.DisplayName}  x{stack.Count}" : item.DisplayName;
            string detail = Describe(item) + (fromSlot ? "  -  in your loadout" : string.Empty);
            string note = stack.Count > 1 ? "each (Shift: all)" : string.Empty;
            Button button = MakeRow(_sellList, item, name, detail, $"+{each}", note, SellAccent, SellAccent, true, "SELL");
            button.onClick.AddListener(() =>
            {
                bool all = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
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

        private void AddNote(RectTransform list, string text)
        {
            Text note = MakeText(list, "Note", text, 15, FontStyle.Italic, Muted, TextAnchor.MiddleCenter);
            note.rectTransform.sizeDelta = new Vector2(0f, 40f);
        }

        // ---------- Building ----------

        // One row: icon tile, name and detail on the left; on the right a tag (BUY or SELL), the price and a note.
        private Button MakeRow(RectTransform parent, ItemDefinition item, string label, string detail, string price,
            string priceNote, Color accent, Color priceColor, bool enabled, string tag)
        {
            GameObject row = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            Image background = row.GetComponent<Image>();
            background.color = enabled ? Row : new Color(1f, 1f, 1f, 0.02f);
            row.GetComponent<LayoutElement>().preferredHeight = 60f;
            Button button = row.GetComponent<Button>();
            button.targetGraphic = background;
            button.interactable = enabled;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.7f, 1.6f, 1.3f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = Color.white;
            button.colors = colors;

            float fade = enabled ? 1f : 0.45f;

            // Coloured edge: gold for things you buy, green for things you sell.
            Image edge = MakeImage(row.transform, "Edge", new Color(accent.r, accent.g, accent.b, enabled ? 1f : 0.35f));
            edge.raycastTarget = false;
            Place(edge.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(5f, 60f), new Vector2(0f, 0.5f));

            // Icon tile: the item's picture, or its colour with the first letter.
            Image tile = MakeImage(row.transform, "Icon", new Color(item.Color.r * 0.6f, item.Color.g * 0.6f, item.Color.b * 0.6f, fade));
            tile.raycastTarget = false;
            Place(tile.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(44f, 44f), new Vector2(0f, 0.5f));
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
                Stretch(letter.rectTransform, 0f, 0f);
            }

            Text name = MakeText(row.transform, "Name", label, 20, FontStyle.Bold, new Color(1f, 1f, 1f, fade), TextAnchor.MiddleLeft);
            Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, 10f), new Vector2(230f, 28f));
            Text sub = MakeText(row.transform, "Detail", detail, 14, FontStyle.Normal, new Color(Muted.r, Muted.g, Muted.b, fade), TextAnchor.MiddleLeft);
            Place(sub.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, -14f), new Vector2(260f, 22f));

            // Right side, in a fixed column so prices line up and compare at a glance.
            Text cost = MakeText(row.transform, "Price", price, 26, FontStyle.Bold, priceColor, TextAnchor.MiddleRight);
            Place(cost.rectTransform, new Vector2(1f, 0.5f), new Vector2(-14f, 8f), new Vector2(110f, 34f), new Vector2(1f, 0.5f));
            Text note = MakeText(row.transform, "Note", priceNote, 13, FontStyle.Bold,
                enabled ? Muted : Short, TextAnchor.MiddleRight);
            Place(note.rectTransform, new Vector2(1f, 0.5f), new Vector2(-14f, -16f), new Vector2(140f, 20f), new Vector2(1f, 0.5f));
            Text chip = MakeText(row.transform, "Tag", tag, 12, FontStyle.Bold,
                new Color(accent.r, accent.g, accent.b, enabled ? 1f : 0.4f), TextAnchor.MiddleRight);
            Place(chip.rectTransform, new Vector2(1f, 0.5f), new Vector2(-132f, 8f), new Vector2(50f, 20f), new Vector2(1f, 0.5f));
            return button;
        }

        private void Build()
        {
            GameObject canvasObject = new GameObject("Merchant UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            _root = canvasObject;
            Image window = MakeImage(canvasObject.transform, "Window", Panel);
            window.rectTransform.sizeDelta = new Vector2(1180f, 780f);
            Outline outline = window.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
            outline.effectDistance = new Vector2(2f, -2f);

            _title = MakeText(window.transform, "Title", "BLACK MARKET", 30, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(0f, 1f), new Vector2(30f, -40f), new Vector2(500f, 50f));
            _credits = MakeText(window.transform, "Credits", "0 credits", 28, FontStyle.Bold, Gold, TextAnchor.MiddleRight);
            Place(_credits.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -40f), new Vector2(400f, 50f), new Vector2(1f, 0.5f));

            MakePanelHeader(window.transform, "BUY", "spend your credits", -300f, BuyAccent);
            MakePanelHeader(window.transform, "SELL", "you get 40% of the price", 300f, SellAccent);
            _buyList = MakeList(window.transform, new Vector2(-300f, -30f), new Vector2(560f, 560f), BuyAccent);
            _sellList = MakeList(window.transform, new Vector2(300f, -30f), new Vector2(560f, 560f), SellAccent);

            _message = MakeText(window.transform, "Message", string.Empty, 18, FontStyle.Bold, Muted, TextAnchor.MiddleCenter);
            Place(_message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(980f, 30f));
            Text hint = MakeText(window.transform, "Hint", "E or Esc to leave", 14, FontStyle.Normal, Muted, TextAnchor.MiddleRight);
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-24f, 12f), new Vector2(300f, 20f), new Vector2(1f, 0.5f));
        }

        // A coloured band over each list: gold BUY on the left, green SELL on the right.
        private void MakePanelHeader(Transform parent, string title, string subtitle, float x, Color accent)
        {
            Image band = MakeImage(parent, title + " Band", new Color(accent.r * 0.3f, accent.g * 0.3f, accent.b * 0.3f, 0.95f));
            Place(band.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -100f), new Vector2(560f, 44f), new Vector2(0.5f, 0.5f));
            Text label = MakeText(band.transform, "Title", title, 24, FontStyle.Bold, accent, TextAnchor.MiddleLeft);
            Stretch(label.rectTransform, 16f, 0f);
            Text sub = MakeText(band.transform, "Subtitle", subtitle, 15, FontStyle.Normal, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleRight);
            Stretch(sub.rectTransform, 0f, 16f);
        }

        private RectTransform MakeList(Transform parent, Vector2 center, Vector2 size, Color accent)
        {
            GameObject scroll = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(Mask));
            scroll.transform.SetParent(parent, false);
            Image image = scroll.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.25f);
            scroll.GetComponent<Mask>().showMaskGraphic = true;
            RectTransform rect = (RectTransform)scroll.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = center + new Vector2(0f, -20f);
            Outline edge = scroll.AddComponent<Outline>();
            edge.effectColor = new Color(accent.r, accent.g, accent.b, 0.5f);
            edge.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scroll.transform, false);
            RectTransform contentRect = (RectTransform)content.transform;
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 5f;
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scrollRect = scroll.GetComponent<ScrollRect>();
            scrollRect.content = contentRect;
            scrollRect.horizontal = false;
            scrollRect.scrollSensitivity = 30f;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            return contentRect;
        }

        private static Image MakeImage(Transform parent, string name, Color color)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            return image;
        }

        private Text MakeText(Transform parent, string name, string text, int size, FontStyle style, Color color, TextAnchor anchor)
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
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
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

        private static void Stretch(RectTransform rect, float left, float right)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, 0f);
            rect.offsetMax = new Vector2(-right, 0f);
        }
    }
}
