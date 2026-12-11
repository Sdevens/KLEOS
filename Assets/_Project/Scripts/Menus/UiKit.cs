using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The shared look of every menu: colors, fonts and builders for panels, labels, buttons, sliders
    /// and rows. Screens never style anything themselves, so changing the theme means changing this file.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Gold = new Color(0.92f, 0.72f, 0.22f);
        public static readonly Color GoldDim = new Color(0.92f, 0.72f, 0.22f, 0.55f);
        public static readonly Color Ink = new Color(0.05f, 0.05f, 0.08f, 0.94f);
        public static readonly Color PanelColor = new Color(0.08f, 0.08f, 0.12f, 0.92f);
        public static readonly Color Muted = new Color(0.62f, 0.65f, 0.72f);
        public static readonly Color Good = new Color(0.45f, 0.82f, 0.5f);
        public static readonly Color Bad = new Color(0.9f, 0.4f, 0.35f);
        public static readonly Color ButtonColor = new Color(0.14f, 0.15f, 0.21f, 0.95f);

        /// <summary>Text bigger than this and bold is a title: it gets the carved display face.</summary>
        public const int TitleSize = 34;

        private static Font _font;
        private static Font _titleFont;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFonts()
        {
            _font = null;
            _titleFont = null;
        }

        /// <summary>The body face (placeholder <c>font_body</c>; stand-in Lato, OFL), else Unity's built-in font.</summary>
        public static Font Font
        {
            get
            {
                if (_font == null)
                {
                    _font = Placeholders.Replaceable.Font("font_body") ?? Resources.Load<Font>("Fonts/StandIn/Lato-Regular") ??
                            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }

                return _font;
            }
        }

        /// <summary>The carved-Roman display face for titles (placeholder <c>font_title</c>; stand-in Cinzel, OFL).</summary>
        public static Font TitleFont
        {
            get
            {
                if (_titleFont == null)
                {
                    _titleFont = Placeholders.Replaceable.Font("font_title") ?? Resources.Load<Font>("Fonts/StandIn/Cinzel") ?? Font;
                }

                return _titleFont;
            }
        }

        /// <summary>Big bold text uses the title face, everything else the body face.</summary>
        public static Font FontFor(int size, FontStyle style)
        {
            return size >= TitleSize && (style == FontStyle.Bold || style == FontStyle.BoldAndItalic) ? TitleFont : Font;
        }

        // ---------- Basics ----------

        public static RectTransform Rect(Transform parent, string name)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        public static Image Box(Transform parent, string name, Color color)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static void Stretch(RectTransform rect, float margin = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
        }

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static Text Label(Transform parent, string text, int size = 26, FontStyle style = FontStyle.Normal,
            Color? color = null, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            Text label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = FontFor(size, style);
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color ?? Color.white;
            label.alignment = anchor;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        /// <summary>The house panel look (stone fill and gold frame) on an existing image; see <see cref="UiSkin"/>.</summary>
        public static void Skin(Image panel, bool meander = false)
        {
            UiSkin.Panel(panel, meander);
        }

        /// <summary>A thin border drawn as four strips, so the fill of the panel is left alone.</summary>
        public static void Frame(Image image, Color color, float width = 2f)
        {
            RectTransform holder = Rect(image.transform, "Border");
            Stretch(holder);
            for (int side = 0; side < 4; side++)
            {
                Image strip = Box(holder, "Edge", color);
                RectTransform rect = strip.rectTransform;
                bool horizontal = side < 2;
                rect.anchorMin = new Vector2(horizontal ? 0f : (side == 2 ? 0f : 1f), horizontal ? (side == 0 ? 0f : 1f) : 0f);
                rect.anchorMax = new Vector2(horizontal ? 1f : (side == 2 ? 0f : 1f), horizontal ? (side == 0 ? 0f : 1f) : 1f);
                rect.pivot = new Vector2(horizontal ? 0.5f : (side == 2 ? 0f : 1f), horizontal ? (side == 0 ? 0f : 1f) : 0.5f);
                rect.sizeDelta = horizontal ? new Vector2(0f, width) : new Vector2(width, 0f);
                rect.anchoredPosition = Vector2.zero;
            }
        }

        // ---------- Layout ----------

        /// <summary>A vertical stack. Children set a LayoutElement height (rows and buttons do).</summary>
        public static RectTransform Column(Transform parent, string name, float spacing = 12f, int padding = 0,
            TextAnchor alignment = TextAnchor.UpperCenter)
        {
            RectTransform rect = Rect(parent, name);
            VerticalLayoutGroup group = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            group.spacing = spacing;
            group.padding = new RectOffset(padding, padding, padding, padding);
            group.childAlignment = alignment;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            return rect;
        }

        public static RectTransform Row(Transform parent, string name, float spacing = 12f, float height = 56f,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            RectTransform rect = Rect(parent, name);
            HorizontalLayoutGroup group = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing;
            group.childAlignment = alignment;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            SetSize(rect, -1f, height).flexibleHeight = 0f;
            return rect;
        }

        public static LayoutElement SetSize(Component target, float width, float height, float flexibleWidth = -1f)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null)
            {
                element = target.gameObject.AddComponent<LayoutElement>();
            }

            if (width >= 0f)
            {
                element.preferredWidth = width;
            }

            if (height >= 0f)
            {
                element.preferredHeight = height;
            }

            if (flexibleWidth >= 0f)
            {
                element.flexibleWidth = flexibleWidth;
            }

            return element;
        }

        public static void Spacer(Transform parent, float height)
        {
            RectTransform rect = Rect(parent, "Spacer");
            SetSize(rect, -1f, height);
        }

        // ---------- Panels ----------

        /// <summary>A framed window with a gold title. Returns the content column.</summary>
        public static RectTransform Window(Transform parent, string title, Vector2 size, out Image window)
        {
            window = Box(parent, "Window", PanelColor);
            window.rectTransform.sizeDelta = size;
            window.rectTransform.anchorMin = window.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            window.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            UiSkin.Panel(window, size.x >= 600f && size.y >= 400f);
            window.gameObject.AddComponent<UiMotion>();

            RectTransform content = Column(window.transform, "Content", 14f, 28, TextAnchor.UpperCenter);
            Stretch(content);
            if (!string.IsNullOrEmpty(title))
            {
                Text heading = Label(content, title, 46, FontStyle.Bold, Gold, TextAnchor.MiddleCenter);
                SetSize(heading, -1f, 70f);
            }

            return content;
        }

        // ---------- Buttons ----------

        public static Button MakeButton(Transform parent, string text, UnityAction onClick, float width = -1f,
            float height = 64f, int fontSize = 28, Color? accent = null)
        {
            Image image = Box(parent, text, accent ?? ButtonColor);
            UiSkin.ButtonFace(image);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = ButtonColors(accent ?? ButtonColor);
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }

            Text label = Label(image.transform, text, fontSize, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform, 6f);
            SetSize(button, width, height);
            return button;
        }

        public static ColorBlock ButtonColors(Color baseColor)
        {
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.5f, 1.35f, 0.9f);
            colors.selectedColor = new Color(1.7f, 1.45f, 0.75f);
            colors.pressedColor = new Color(2f, 1.7f, 0.9f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            return colors;
        }

        public static void SetText(Selectable selectable, string text)
        {
            Text label = selectable.GetComponentInChildren<Text>();
            if (label != null && label.text != text)
            {
                label.text = text;
            }
        }

        public static void SetEnabled(Selectable selectable, bool enabled)
        {
            if (selectable.interactable == enabled)
            {
                return;
            }

            selectable.interactable = enabled;
            Text label = selectable.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.color = enabled ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            }
        }

        // ---------- Setting rows ----------

        /// <summary>A row: a label on the left and room for a control on the right.</summary>
        public static RectTransform SettingRow(Transform parent, string label, float controlWidth, out Text text)
        {
            RectTransform row = Row(parent, label, 16f, 54f, TextAnchor.MiddleLeft);
            text = Label(row, label, 26, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
            SetSize(text, -1f, 54f, 1f);
            return row;
        }

        public static Slider MakeSlider(Transform row, float min, float max, float value, UnityAction<float> onChanged,
            float width = 320f, bool wholeNumbers = false)
        {
            RectTransform root = Rect(row, "Slider");
            SetSize(root, width, 40f);

            Image background = Box(root, "Background", new Color(0.18f, 0.19f, 0.26f, 1f));
            background.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            background.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            background.rectTransform.sizeDelta = new Vector2(0f, 14f);

            RectTransform fillArea = Rect(root, "Fill Area");
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(-20f, 14f);
            Image fill = Box(fillArea, "Fill", Gold);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.sizeDelta = new Vector2(10f, 0f);

            RectTransform handleArea = Rect(root, "Handle Slide Area");
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(10f, 0f);
            handleArea.offsetMax = new Vector2(-10f, 0f);
            Image handle = Box(handleArea, "Handle", Color.white);
            handle.rectTransform.sizeDelta = new Vector2(22f, 36f);
            handle.raycastTarget = true;

            Slider slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.SetValueWithoutNotify(value);
            slider.colors = ButtonColors(Color.white);
            if (onChanged != null)
            {
                slider.onValueChanged.AddListener(onChanged);
            }

            return slider;
        }

        /// <summary>A slider with its value written next to it.</summary>
        public static Slider ValueSlider(Transform parent, string label, float min, float max, float value,
            System.Func<float, string> format, UnityAction<float> onChanged)
        {
            RectTransform row = SettingRow(parent, label, 0f, out Text _);
            Text readout = Label(row, string.Empty, 24, FontStyle.Normal, Muted, TextAnchor.MiddleRight);
            Slider slider = MakeSlider(row, min, max, value, null);
            SetSize(readout, 100f, 54f);
            readout.transform.SetAsLastSibling();
            slider.onValueChanged.AddListener(v =>
            {
                readout.text = format(v);
                onChanged(v);
            });
            readout.text = format(value);
            return slider;
        }

        /// <summary>A volume-style slider with a percentage next to it.</summary>
        public static Slider PercentSlider(Transform parent, string label, float value, UnityAction<float> onChanged)
        {
            return ValueSlider(parent, label, 0f, 1f, value, v => Mathf.RoundToInt(v * 100f) + "%", onChanged);
        }

        public static CycleControl CycleRow(Transform parent, string label, System.Func<string[]> options,
            System.Func<int> get, System.Action<int> set)
        {
            RectTransform row = SettingRow(parent, label, 360f, out Text _);
            return CycleControl.Create(row, options, get, set, 360f);
        }

        public static CycleControl ToggleRow(Transform parent, string label, System.Func<bool> get, System.Action<bool> set)
        {
            string[] options = { Loc.T("set.off"), Loc.T("set.on") };
            return CycleRow(parent, label, () => options, () => get() ? 1 : 0, i => set(i == 1));
        }
    }
}
