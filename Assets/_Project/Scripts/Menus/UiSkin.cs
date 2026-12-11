using SurvivalGame.Placeholders;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The house UI look (ART_DIRECTION.md section 5), drawn in code at start-up as 9-slice sprites, so every screen and HUD
    /// panel shares it: a stone panel fill with a faint grain (tinted by the caller's colour), a thin gold frame with
    /// small corner diamonds, a Greek key (meander) band for large windows only, a button face and an inset item slot.
    /// Final art replaces them through the placeholder registry: <c>ui_panel_frame</c> (the frame) and
    /// <c>ui_buttons</c> (the button face), dropped in <c>Resources/Replace/UI/</c> as sliced sprites.
    /// </summary>
    public static class UiSkin
    {
        public static readonly Color FrameGold = new Color(0.86f, 0.68f, 0.26f, 0.9f);

        private static Sprite _fill;
        private static Sprite _frame;
        private static Sprite _meander;
        private static Sprite _button;
        private static Sprite _slot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _fill = _frame = _meander = _button = _slot = null;
        }

        public static Sprite PanelFill => _fill != null ? _fill : _fill = MakeFill();
        public static Sprite Frame => _frame != null ? _frame : _frame = Replaceable.Sprite("ui_panel_frame") ?? MakeFrame();
        public static Sprite Meander => _meander != null ? _meander : _meander = MakeMeander();
        public static Sprite Button => _button != null ? _button : _button = Replaceable.Sprite("ui_buttons") ?? MakeButton();
        public static Sprite Slot => _slot != null ? _slot : _slot = MakeSlot();

        /// <summary>Gives a panel image the stone fill and a gold frame (and meander bands when it is large).</summary>
        public static void Panel(Image panel, bool meander = false, float frameAlpha = 1f)
        {
            if (panel == null)
            {
                return;
            }

            panel.sprite = PanelFill;
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1f;
            AddFrame(panel.rectTransform, frameAlpha);
            if (meander)
            {
                AddMeander(panel.rectTransform, true);
                AddMeander(panel.rectTransform, false);
            }
        }

        public static Image AddFrame(RectTransform parent, float alpha = 1f)
        {
            Image frame = NewImage(parent, "Frame");
            frame.sprite = Frame;
            frame.type = Image.Type.Sliced;
            frame.fillCenter = false;
            frame.color = new Color(1f, 1f, 1f, alpha);
            Stretch(frame.rectTransform);
            return frame;
        }

        /// <summary>A Greek key band along the top or bottom edge, inside the frame (large panels only).</summary>
        public static Image AddMeander(RectTransform parent, bool top)
        {
            Image band = NewImage(parent, top ? "Meander Top" : "Meander Bottom");
            band.sprite = Meander;
            band.type = Image.Type.Tiled;
            band.color = new Color(FrameGold.r, FrameGold.g, FrameGold.b, 0.55f);
            RectTransform rect = band.rectTransform;
            rect.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rect.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rect.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rect.sizeDelta = new Vector2(-24f, 12f);
            rect.anchoredPosition = new Vector2(0f, top ? -7f : 7f);
            return band;
        }

        public static void ButtonFace(Image image)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = Button;
            image.type = Image.Type.Sliced;
            Image frame = AddFrame(image.rectTransform, 0.55f);
            frame.raycastTarget = false;
        }

        public static void SlotFace(Image image)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = Slot;
            image.type = Image.Type.Sliced;
        }

        private static Image NewImage(RectTransform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();
            Image image = go.GetComponent<Image>();
            image.raycastTarget = false;
            // Decoration only: a layout group on the panel must not give it a row.
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // ---------------------------------------------------------------- drawing

        private static Texture2D NewTexture(int width, int height, string name)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            return texture;
        }

        private static Sprite ToSprite(Texture2D texture, int border)
        {
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static float Grain(int x, int y)
        {
            return Mathf.PerlinNoise(x * 0.31f + 17.3f, y * 0.31f + 4.1f) * 0.6f + Mathf.PerlinNoise(x * 1.7f, y * 1.7f) * 0.4f;
        }

        // White stone fill (the caller's colour tints it): faint grain, lighter towards the top, a soft dark rim.
        private static Sprite MakeFill()
        {
            const int size = 64;
            Texture2D t = NewTexture(size, size, "UiPanelFill");
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                    float rim = Mathf.Clamp01(edge / 5f);
                    float v = 0.9f + (Grain(x, y) - 0.5f) * 0.12f + (y / (float)size - 0.5f) * 0.08f;
                    v *= Mathf.Lerp(0.7f, 1f, rim);
                    t.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            }

            return ToSprite(t, 12);
        }

        // Gold hairline 3 px in from the edge, a darker line outside it, and a small diamond in each corner.
        private static Sprite MakeFrame()
        {
            const int size = 48;
            Texture2D t = NewTexture(size, size, "UiPanelFrame");
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color dark = new Color(0.02f, 0.02f, 0.03f, 0.75f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                    Color c = clear;
                    if (edge == 0)
                    {
                        c = dark;
                    }
                    else if (edge == 3)
                    {
                        c = FrameGold;
                    }

                    // Corner diamonds centred on the hairline corners.
                    int cx = x < size / 2 ? 3 : size - 4, cy = y < size / 2 ? 3 : size - 4;
                    int d = Mathf.Abs(x - cx) + Mathf.Abs(y - cy);
                    if (d <= 3)
                    {
                        c = d == 3 ? new Color(FrameGold.r * 0.6f, FrameGold.g * 0.6f, FrameGold.b * 0.6f, 1f) : FrameGold;
                    }

                    t.SetPixel(x, y, c);
                }
            }

            return ToSprite(t, 12);
        }

        // One 12 x 12 tile of a running Greek key (meander), white on clear; tiled along a band.
        private static Sprite MakeMeander()
        {
            string[] rows =
            {
                "############",
                "#..........#",
                "#.########.#",
                "#.#......#.#",
                "#.#.####.#.#",
                "#.#.#..#.#.#",
                "#.#.#..#...#",
                "#.#.#..#####",
                "#...#.......",
                "#####.......",
                "............",
                "............",
            };
            Texture2D t = NewTexture(12, 12, "UiMeander");
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Point;
            for (int y = 0; y < 12; y++)
            {
                for (int x = 0; x < 12; x++)
                {
                    bool on = rows[11 - y][x] == '#';
                    t.SetPixel(x, y, on ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            }

            t.Apply(false, true);
            return Sprite.Create(t, new Rect(0f, 0f, 12f, 12f), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        // Button face: white (tinted by the button colours), lighter top half, a bright top inner line, a dark bottom one.
        private static Sprite MakeButton()
        {
            const int w = 32, h = 32;
            Texture2D t = NewTexture(w, h, "UiButton");
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float v = Mathf.Lerp(0.82f, 1f, y / (float)(h - 1)) + (Grain(x * 2, y * 2) - 0.5f) * 0.05f;
                    if (y == h - 2)
                    {
                        v = 1.15f;
                    }
                    else if (y == 1)
                    {
                        v = 0.6f;
                    }

                    bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                    t.SetPixel(x, y, new Color(v, v, v, corner ? 0f : 1f));
                }
            }

            return ToSprite(t, 8);
        }

        // Item slot: an inset square (darker rim inside, as if carved), white so slot colours still tint it.
        private static Sprite MakeSlot()
        {
            const int size = 48;
            Texture2D t = NewTexture(size, size, "UiSlot");
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                    float v = 0.95f + (Grain(x, y) - 0.5f) * 0.08f;
                    if (edge < 6)
                    {
                        // Top and left rims in shade, bottom and right catch light (an inset).
                        bool shaded = y > size - 7 || x < 6;
                        v *= shaded ? Mathf.Lerp(0.55f, 0.95f, edge / 6f) : Mathf.Lerp(1.2f, 1f, edge / 6f);
                    }

                    if (edge == 0)
                    {
                        v = 0.35f;
                    }

                    t.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            }

            return ToSprite(t, 12);
        }
    }
}
