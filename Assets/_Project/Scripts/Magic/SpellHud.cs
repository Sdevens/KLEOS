using SurvivalGame.Inventory;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// The spell hotbar (three slots, the chosen one outlined), the ichor bar and Favor, bottom centre. Built in code.
    /// While the inventory is open, clicking a slot puts its sigil back in the pouch.
    /// </summary>
    public class SpellHud : MonoBehaviour
    {
        private const float SlotSize = 76f;

        private sealed class SlotView
        {
            public Image Frame;
            public Image Fill;
            public Image Cooldown;
            public Text Label;
            public Text Key;
        }

        private readonly SlotView[] _slots = new SlotView[PlayerMagic.SlotCount];
        private RectTransform _root;
        private Image _ichorFill;
        private Text _ichorText;
        private Text _favorText;
        private Text _hint;
        private Text _noticeText;

        private void Awake()
        {
            GameObject canvasObject = new GameObject("Spell HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 36;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(canvasObject.transform, false);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0f);
            _root.pivot = new Vector2(0.5f, 0f);
            _root.anchoredPosition = new Vector2(0f, 150f);
            _root.sizeDelta = new Vector2(300f, 130f);

            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = BuildSlot(i, font);
            }

            Image barBack = MakeImage("Ichor Back", _root, new Color(0f, 0f, 0f, 0.55f));
            barBack.rectTransform.anchorMin = barBack.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            barBack.rectTransform.pivot = new Vector2(0.5f, 0f);
            barBack.rectTransform.sizeDelta = new Vector2(264f, 16f);
            barBack.rectTransform.anchoredPosition = new Vector2(0f, 0f);

            _ichorFill = MakeImage("Ichor Fill", barBack.transform, new Color(0.95f, 0.8f, 0.3f));
            _ichorFill.rectTransform.anchorMin = new Vector2(0f, 0f);
            _ichorFill.rectTransform.anchorMax = new Vector2(1f, 1f);
            _ichorFill.rectTransform.offsetMin = new Vector2(2f, 2f);
            _ichorFill.rectTransform.offsetMax = new Vector2(-2f, -2f);
            _ichorFill.type = Image.Type.Filled;
            _ichorFill.fillMethod = Image.FillMethod.Horizontal;

            _ichorText = MakeText("Ichor Text", _root, font, 15, TextAnchor.MiddleCenter, new Vector2(0f, 26f), new Vector2(264f, 22f));
            _favorText = MakeText("Favor", _root, font, 16, TextAnchor.MiddleCenter, new Vector2(0f, 120f), new Vector2(264f, 22f));
            _favorText.color = new Color(1f, 0.85f, 0.4f);
            _hint = MakeText("Hint", _root, font, 14, TextAnchor.MiddleCenter, new Vector2(0f, 142f), new Vector2(360f, 20f));
            _hint.color = new Color(0.85f, 0.85f, 0.85f);
            _root.gameObject.SetActive(false);

            _noticeText = MakeText("Notice", canvasObject.transform, font, 24, TextAnchor.MiddleCenter, new Vector2(0f, 330f), new Vector2(800f, 36f));
            _noticeText.color = new Color(1f, 0.9f, 0.5f);
        }

        private SlotView BuildSlot(int index, Font font)
        {
            SlotView view = new SlotView();
            view.Frame = MakeImage("Slot " + (index + 1), _root, new Color(0.9f, 0.9f, 0.9f, 0.3f));
            RectTransform rect = view.Frame.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(SlotSize, SlotSize);
            rect.anchoredPosition = new Vector2((index - 1) * (SlotSize + 10f), 48f);

            Image inner = MakeImage("Inner", rect, new Color(0.1f, 0.1f, 0.12f, 0.8f));
            inner.rectTransform.anchorMin = Vector2.zero;
            inner.rectTransform.anchorMax = Vector2.one;
            inner.rectTransform.offsetMin = new Vector2(3f, 3f);
            inner.rectTransform.offsetMax = new Vector2(-3f, -3f);
            inner.raycastTarget = false;

            view.Fill = MakeImage("Rune", rect, Color.clear);
            view.Fill.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            view.Fill.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            view.Fill.rectTransform.sizeDelta = new Vector2(SlotSize * 0.5f, SlotSize * 0.5f);
            view.Fill.raycastTarget = false;

            view.Cooldown = MakeImage("Cooldown", rect, new Color(0f, 0f, 0f, 0.6f));
            view.Cooldown.rectTransform.anchorMin = Vector2.zero;
            view.Cooldown.rectTransform.anchorMax = Vector2.one;
            view.Cooldown.rectTransform.offsetMin = new Vector2(3f, 3f);
            view.Cooldown.rectTransform.offsetMax = new Vector2(-3f, -3f);
            view.Cooldown.type = Image.Type.Filled;
            view.Cooldown.fillMethod = Image.FillMethod.Vertical;
            view.Cooldown.fillOrigin = 0;
            view.Cooldown.raycastTarget = false;

            view.Label = MakeText("Name", rect, font, 13, TextAnchor.LowerCenter, new Vector2(0f, 3f), new Vector2(SlotSize, 20f));
            view.Label.rectTransform.anchorMin = view.Label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            view.Label.rectTransform.pivot = new Vector2(0.5f, 0f);
            view.Key = MakeText("Key", rect, font, 14, TextAnchor.UpperLeft, new Vector2(5f, -3f), new Vector2(30f, 20f));
            view.Key.rectTransform.anchorMin = view.Key.rectTransform.anchorMax = new Vector2(0f, 1f);
            view.Key.rectTransform.pivot = new Vector2(0f, 1f);
            view.Key.text = (index + 1).ToString();

            Button button = view.Frame.gameObject.AddComponent<Button>();
            int slot = index;
            button.onClick.AddListener(() => ClickSlot(slot));
            return view;
        }

        private static void ClickSlot(int slot)
        {
            PlayerMagic magic = PlayerMagic.Local;
            if (magic == null)
            {
                return;
            }

            if (InventoryPanel.IsShown)
            {
                magic.RequestUnequip(slot);
            }
            else if (magic.GetSigil(slot) != null)
            {
                magic.Select(slot);
            }
        }

        private static Image MakeImage(string name, Transform parent, Color color)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            return image;
        }

        private static Text MakeText(string name, Transform parent, Font font, int size, TextAnchor anchor, Vector2 position, Vector2 box)
        {
            Text text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = box;
            rect.anchoredPosition = position;
            text.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return text;
        }

        private static string _notice;
        private static float _noticeUntil;

        /// <summary>A short message in the middle of the lower screen, for Favor changes.</summary>
        public static void Notice(string text)
        {
            _notice = text;
            _noticeUntil = Time.unscaledTime + 4f;
        }

        private void Update()
        {
            _noticeText.text = Time.unscaledTime < _noticeUntil ? _notice : string.Empty;
            PlayerMagic magic = PlayerMagic.Local;
            bool any = false;
            if (magic != null)
            {
                for (int i = 0; i < PlayerMagic.SlotCount; i++)
                {
                    any |= magic.GetSigil(i) != null;
                }
            }

            // Hidden until the first sigil is equipped, so players without magic see nothing new.
            _root.gameObject.SetActive(magic != null && (any || magic.Favor > 1));
            if (magic == null || !_root.gameObject.activeSelf)
            {
                return;
            }

            for (int i = 0; i < _slots.Length; i++)
            {
                SlotView view = _slots[i];
                ItemDefinition sigil = magic.GetSigil(i);
                bool selected = i == magic.SelectedSlot && sigil != null;
                view.Frame.color = selected ? new Color(1f, 0.9f, 0.5f, 1f) : new Color(0.9f, 0.9f, 0.9f, 0.3f);
                if (sigil == null)
                {
                    view.Fill.color = Color.clear;
                    view.Label.text = string.Empty;
                    view.Cooldown.fillAmount = 0f;
                    continue;
                }

                SpellBook.Spell spell = SpellBook.Get(sigil.God);
                view.Fill.color = spell.Color;
                view.Label.text = spell.Name;
                float left = magic.GetCooldownLeft(i);
                view.Cooldown.fillAmount = spell.Cooldown > 0f ? Mathf.Clamp01(left / spell.Cooldown) : 0f;
            }

            float max = magic.IchorMax;
            _ichorFill.fillAmount = max > 0f ? Mathf.Clamp01(magic.Ichor / max) : 0f;
            _ichorText.text = $"Ichor {magic.Ichor:0} / {max:0}";
            _favorText.text = $"Favor {magic.Favor}";
            ItemDefinition current = magic.GetSigil(magic.SelectedSlot);
            _hint.text = current == null ? string.Empty : SpellBook.Get(current.God).Kind == SpellKind.Beam
                ? "Hold R to channel   -   T changes spell" : "Tap R to cast   -   T changes spell";
        }
    }
}
