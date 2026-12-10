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
            _message.text = "Click an item to buy it. Hold Shift to sell a whole stack.";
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
            _credits.text = $"{credits} credits";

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
            Button button = MakeRow(_buyList, name, offer.Item.Color, $"{offer.Price}",
                affordable ? Gold : new Color(1f, 0.4f, 0.35f), affordable);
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
            string name = (stack.Count > 1 ? $"{item.DisplayName}  x{stack.Count}" : item.DisplayName) +
                (fromSlot ? "  (loadout)" : string.Empty);
            Button button = MakeRow(_sellList, name, item.Color, $"+{each}", new Color(0.6f, 0.9f, 0.6f), true);
            button.onClick.AddListener(() =>
            {
                bool all = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
                _wallet.RequestSell(_tunnel, fromSlot, index, all ? stack.Count : 1);
            });
            return true;
        }

        private void AddNote(RectTransform list, string text)
        {
            Text note = MakeText(list, "Note", text, 15, FontStyle.Italic, Muted, TextAnchor.MiddleCenter);
            note.rectTransform.sizeDelta = new Vector2(0f, 40f);
        }

        // ---------- Building ----------

        private Button MakeRow(RectTransform parent, string label, Color labelColor, string price, Color priceColor, bool enabled)
        {
            GameObject row = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            Image background = row.GetComponent<Image>();
            background.color = enabled ? Row : new Color(1f, 1f, 1f, 0.025f);
            row.GetComponent<LayoutElement>().preferredHeight = 36f;
            Button button = row.GetComponent<Button>();
            button.targetGraphic = background;
            button.interactable = enabled;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.6f, 1.5f, 1.2f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = Color.white;
            button.colors = colors;

            Color dim = enabled ? labelColor : labelColor * 0.55f;
            dim.a = 1f;
            Text name = MakeText(row.transform, "Name", label, 17, FontStyle.Bold, dim, TextAnchor.MiddleLeft);
            Stretch(name.rectTransform, 12f, 90f);
            Text cost = MakeText(row.transform, "Price", price, 18, FontStyle.Bold, priceColor, TextAnchor.MiddleRight);
            Stretch(cost.rectTransform, 0f, 12f);
            cost.rectTransform.anchorMin = new Vector2(1f, 0f);
            cost.rectTransform.anchorMax = new Vector2(1f, 1f);
            cost.rectTransform.pivot = new Vector2(1f, 0.5f);
            cost.rectTransform.sizeDelta = new Vector2(80f, 0f);
            cost.rectTransform.anchoredPosition = new Vector2(-12f, 0f);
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
            window.rectTransform.sizeDelta = new Vector2(1060f, 700f);
            Outline outline = window.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
            outline.effectDistance = new Vector2(2f, -2f);

            _title = MakeText(window.transform, "Title", "BLACK MARKET", 30, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(0f, 1f), new Vector2(30f, -40f), new Vector2(500f, 50f));
            _credits = MakeText(window.transform, "Credits", "0 credits", 28, FontStyle.Bold, Gold, TextAnchor.MiddleRight);
            Place(_credits.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -40f), new Vector2(400f, 50f), new Vector2(1f, 0.5f));

            MakeHeader(window.transform, "BUY", -250f);
            MakeHeader(window.transform, "SELL (pays 40%)", 270f);
            _buyList = MakeList(window.transform, new Vector2(-270f, -30f), new Vector2(480f, 520f));
            _sellList = MakeList(window.transform, new Vector2(270f, -30f), new Vector2(480f, 520f));

            _message = MakeText(window.transform, "Message", string.Empty, 18, FontStyle.Bold, Muted, TextAnchor.MiddleCenter);
            Place(_message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(980f, 30f));
            Text hint = MakeText(window.transform, "Hint", "E or Esc to leave", 14, FontStyle.Normal, Muted, TextAnchor.MiddleRight);
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-24f, 12f), new Vector2(300f, 20f), new Vector2(1f, 0.5f));
        }

        private void MakeHeader(Transform parent, string text, float x)
        {
            Text label = MakeText(parent, text + " Header", text, 17, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
            Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -88f), new Vector2(480f, 26f));
            label.rectTransform.anchoredPosition = new Vector2(x + (x < 0f ? 0f : 0f), -88f);
            Image line = MakeImage(parent, text + " Line", new Color(Gold.r, Gold.g, Gold.b, 0.35f));
            Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -104f), new Vector2(480f, 2f));
        }

        private RectTransform MakeList(Transform parent, Vector2 center, Vector2 size)
        {
            GameObject scroll = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(Mask));
            scroll.transform.SetParent(parent, false);
            Image image = scroll.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.25f);
            scroll.GetComponent<Mask>().showMaskGraphic = true;
            RectTransform rect = (RectTransform)scroll.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = center + new Vector2(0f, -20f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scroll.transform, false);
            RectTransform contentRect = (RectTransform)content.transform;
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 4f;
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
