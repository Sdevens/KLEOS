using SurvivalGame.Menus;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The one place that decides where every piece of the in-game HUD sits, so nothing overlaps.
    /// Every number here is in a 1920 x 1080 frame. Code-built HUD canvases use that frame directly; the
    /// hand-made scene canvas (1280 x 720) is converted when <see cref="ArrangeSceneHud"/> moves its pieces.
    ///
    /// The screen is split into zones that never share space:
    ///   top edge      : the compass strip (heading, N/E/S/W, markers)
    ///   top centre    : trial status panel (phase, clock, alive), then the objective line, then the boss bar
    ///   upper middle  : the big banner (announcements and countdowns, one at a time)
    ///   top left      : minimap, with credits and arrows in a column under it, then the kill feed
    ///   top right     : the goals tracker (open objectives from the journal, compact)
    ///   left middle   : short notices (toasts)
    ///   right middle  : pickup feed
    ///   bottom centre : health, a thin bar under the stamina bar
    ///   bottom centre : hotbar, stamina under it, the held-item hint and the E prompt above it
    ///   bottom right of the hotbar : the spell bar and ichor
    ///   lower third   : the Fates' subtitles, above the E prompt
        /// </summary>
    public static class HudLayout
    {
        public static readonly Vector2 Reference = new Vector2(1920f, 1080f);

        // ---------- Theme ----------

        public static readonly Color Panel = new Color(0.06f, 0.055f, 0.05f, 0.84f); // UI blends in linear light: lower alpha washes out over bright scenes
        public static readonly Color PanelSoft = new Color(0.06f, 0.055f, 0.05f, 0.66f);
        public static readonly Color Gold = UiKit.Gold;
        public static readonly Color GoldLine = new Color(0.92f, 0.72f, 0.22f, 0.8f);
        public static readonly Color Parchment = new Color(0.96f, 0.92f, 0.82f);
        public static readonly Color Muted = new Color(0.74f, 0.7f, 0.62f);
        public static readonly Color Crimson = new Color(0.86f, 0.3f, 0.24f);
        public static readonly Color Urgent = new Color(1f, 0.62f, 0.25f);
        public static readonly Color Calm = new Color(0.55f, 0.78f, 0.95f);
        public static readonly Color Good = UiKit.Good;
        public static readonly Color HealthGreen = new Color(0.3f, 0.76f, 0.28f);

        // ---------- Zones (1920 x 1080, anchored as noted) ----------

        // The compass strip along the very top, anchored to the top edge.
        public const float CompassTop = 6f;
        public static readonly Vector2 CompassSize = new Vector2(760f, 42f);

        // Top centre, under the compass, anchored to the top edge.
        public const float StatusTop = 56f;
        public static readonly Vector2 StatusSize = new Vector2(620f, 84f);
        public const float ObjectiveY = -160f;
        public const float BossNameY = -208f;
        public const float BossBarY = -244f;
        public const float BossStatusY = -280f;

        // Upper middle banner, anchored to the top edge. 840 wide (x 540 to 1380) keeps it clear of the toast column on
        // the left (ends at x 528), which it shares rows with, and of the minimap column on the right (starts at x 1646);
        // its title and subtitle shrink to fit.
        public const float BannerY = -396f;
        public static readonly Vector2 BannerSize = new Vector2(840f, 176f);

        // Top right column, anchored to the top right corner.
        public const float RightMargin = 24f;
        public const float MinimapSize = 250f;
        public static readonly Vector2 ChipSize = new Vector2(MinimapSize, 38f);
        public static readonly Vector2 CreditsChip = new Vector2(RightMargin, -(RightMargin + MinimapSize + 10f));
        public static readonly Vector2 ArrowsChip = new Vector2(RightMargin, -(RightMargin + MinimapSize + 10f + 44f));

        /// <summary>How far the column under the minimap moves up when the player has the minimap switched off.</summary>
        public static Vector2 ColumnShift => GameSettings.ShowMinimap ? Vector2.zero : new Vector2(0f, MinimapSize + 10f);

        // Top left goals tracker, anchored to the top left corner; it grows downwards and stops above the toasts.
        public static readonly Vector2 TrackerPosition = new Vector2(-24f, -24f);
        public const float TrackerWidth = 430f;

        // Left middle toasts, anchored to the left edge's middle; they stack downwards.
        public static readonly Vector2 ToastStart = new Vector2(28f, -20f);
        public static readonly Vector2 ToastSize = new Vector2(500f, 54f);
        public const int ToastRows = 4;

        // Bottom left health, anchored to the bottom left corner.
        public static readonly Vector2 HealthPosition = new Vector2(0f, 22f);
        public static readonly Vector2 HealthSize = new Vector2(480f, 13f);

        // Bottom centre, anchored to the bottom edge.
        public const float HotbarY = 120f;
        /// <summary>A hotbar square's side, and the distance between square centres (an 8 px gap).</summary>
        public const float HotbarSlot = 108f;
        public const float HotbarStep = 116f;
        /// <summary>The wood axe square sits left of slot 1, a little further off than the others.</summary>
        public const float HotbarAxeX = -2f * HotbarStep - 140f;
        public const float HotbarRight = 2f * HotbarStep + HotbarSlot * 0.5f;
        /// <summary>The gold DUAL WIELD mark under slots 1 and 2.</summary>
        public const float DualMarkY = 56f;
        /// <summary>Smallest and largest name size on a hotbar square, in 1080p pixels (shrinks to fit, never below).</summary>
        public const float HotbarNameMin = 13.5f;
        public const float HotbarNameMax = 18f;
        public const float StaminaY = 42f;
        public const float HintY = 196f;
        public const float HintWidth = 520f;
        public const float PromptY = 268f;

        // The Fates' subtitles: lower third, centred, above the E prompt.
        public const float SubtitleY = 330f;
        public const float SubtitleWidth = 1000f;

        // The kill feed: under the credits and arrows column at the top right (moves up with it without a minimap).
        public static readonly Vector2 KillFeedTop = new Vector2(RightMargin, -(RightMargin + MinimapSize + 10f + 44f + 44f + 12f));
        public static readonly Vector2 KillFeedRow = new Vector2(MinimapSize + 110f, 30f);
        public const int KillFeedRows = 5;

        // The spell bar, to the right of the hotbar, anchored to the bottom edge.
        public const float SpellLeft = HotbarRight + 36f;
        public const float SpellSlot = 78f;
        public const float SpellGap = 8f;

        // ---------- Canvases ----------

        private static Transform _root;

        /// <summary>A screen-space canvas in the HUD frame, for HUD pieces built in code.</summary>
        public static Canvas CreateCanvas(string name, Transform parent, int sortingOrder, bool clickable = false)
        {
            GameObject canvasObject = clickable
                ? new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))
                : new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(parent, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            ConfigureScaler(canvasObject.GetComponent<CanvasScaler>());
            return canvas;
        }

        /// <summary>Every HUD canvas scales the same way, so the zones line up on any screen.</summary>
        public static void ConfigureScaler(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        /// <summary>A persistent parent for HUD objects built in code (survives scene loads).</summary>
        public static Transform Root
        {
            get
            {
                if (_root == null)
                {
                    GameObject root = new GameObject("HUD (code)");
                    Object.DontDestroyOnLoad(root);
                    _root = root.transform;
                }

                return _root;
            }
        }

        // ---------- Builders ----------

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static Image Box(Transform parent, string name, Color color)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static void Fill(RectTransform rect, float margin = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
        }

        public static Text Text(Transform parent, string name, int size, Color color, TextAnchor alignment,
            FontStyle style = FontStyle.Bold)
        {
            Text text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = UiKit.FontFor(size, style);
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        /// <summary>The house style for a HUD panel: dark see-through stone with a thin gold rule top and bottom.</summary>
        public static Image ThemedPanel(Transform parent, string name, Color? fill = null)
        {
            Image panel = Box(parent, name, fill ?? Panel);
            UiKit.Skin(panel);
            return panel;
        }

        /// <summary>A thin gold line along the top or bottom edge of a panel.</summary>
        public static Image Rule(RectTransform panel, bool top, float thickness = 2f)
        {
            Image line = Box(panel, top ? "Rule Top" : "Rule Bottom", GoldLine);
            RectTransform rect = line.rectTransform;
            rect.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rect.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rect.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rect.sizeDelta = new Vector2(0f, thickness);
            rect.anchoredPosition = Vector2.zero;
            return line;
        }

        /// <summary>A small key cap ("F", "R", "E") in the house style.</summary>
        public static Text KeyCap(Transform parent, string key, float size = 24f)
        {
            Image cap = Box(parent, "Key " + key, new Color(0.95f, 0.88f, 0.7f, 0.95f));
            cap.rectTransform.sizeDelta = new Vector2(Mathf.Max(size, 12f + key.Length * size * 0.42f), size);
            Text label = Text(cap.transform, "Letter", Mathf.RoundToInt(size * 0.62f), new Color(0.1f, 0.08f, 0.05f),
                TextAnchor.MiddleCenter);
            Object.Destroy(label.GetComponent<Shadow>());
            Fill(label.rectTransform);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.text = key;
            return label;
        }

        /// <summary>
        /// A readout row for the column under the minimap: a coloured edge, a caption on the left and a value on the right.
        /// </summary>
        public static Text Chip(Transform parent, string name, string caption, Color accent, Vector2 position, out Text value)
        {
            Image back = ThemedPanel(parent, name, PanelSoft);
            Place(back.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), position, ChipSize);
            Image edge = Box(back.transform, "Edge", accent);
            Place(edge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(5f, ChipSize.y));

            Text label = Text(back.transform, "Caption", 17, Muted, TextAnchor.MiddleLeft);
            Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f),
                new Vector2(ChipSize.x * 0.55f, ChipSize.y));
            label.text = caption;

            value = Text(back.transform, "Value", 22, accent, TextAnchor.MiddleRight);
            Place(value.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f),
                new Vector2(ChipSize.x * 0.6f, ChipSize.y));
            return label;
        }

        /// <summary>Roman numerals for small numbers (trial and Favor levels).</summary>
        public static string Roman(int number)
        {
            switch (number)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                case 5: return "V";
                case 6: return "VI";
                default: return number.ToString();
            }
        }

        // ---------- The hand-made scene canvas ----------

        /// <summary>
        /// Moves the pieces of the scene's own HUD canvas (built by hand at 1280 x 720) into their zones. Called once
        /// per loaded scene by <see cref="HudBootstrap"/>; safe to call again.
        /// </summary>
        public static void ArrangeSceneHud(Canvas canvas)
        {
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            float k = scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                ? scaler.referenceResolution.x / Reference.x : 1f;
            if (scaler != null)
            {
                scaler.matchWidthOrHeight = 0.5f;
            }

            Transform root = canvas.transform;

            // Health: bottom left, a real bar with a caption.
            RectTransform health = Find(root, "Health Bar/Bar");
            if (health != null)
            {
                Place(health, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), HealthPosition * k, HealthSize * k);
                Style(health, k);
            }

            // Minimap: top right.
            RectTransform map = Find(root, "Minimap/Panel");
            if (map != null)
            {
                Place(map, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(RightMargin, -RightMargin) * k,
                    new Vector2(MinimapSize, MinimapSize) * k);
                RectTransform view = Find(map, "View");
                if (view != null)
                {
                    Fill(view, 4f * k);
                }

                Outline(map, k);
            }

            // Hotbar squares: bigger than the scene draws them, so item names stay readable.
            for (int i = 1; i <= 5; i++)
            {
                SizeHotbarSlot(Find(root, $"Hotbar HUD/Panel/Slot {i}"), new Vector2((i - 3) * HotbarStep, HotbarY), k);
            }

            SizeHotbarSlot(Find(root, "Hotbar HUD/Panel/Axe Slot"), new Vector2(HotbarAxeX, HotbarY), k);

            // Stamina under the hotbar.
            RectTransform stamina = Find(root, "Stamina Bar/Bar");
            if (stamina != null)
            {
                Place(stamina, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, StaminaY) * k,
                    new Vector2(480f, 8f) * k);
            }

            // The held-item hint, narrower so it never reaches the spell bar.
            RectTransform hint = Find(root, "Hotbar HUD/Panel/Hint");
            if (hint != null)
            {
                Place(hint, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, HintY) * k,
                    new Vector2(HintWidth, 36f) * k);
            }

            // The E prompt above it.
            RectTransform prompt = Find(root, "Interaction Prompt/Box");
            if (prompt != null)
            {
                Place(prompt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, PromptY) * k,
                    prompt.sizeDelta);
                Outline(prompt, k);
            }

            // The match words are drawn by the message system now.
            RectTransform matchHud = Find(root, "Match HUD");
            if (matchHud != null)
            {
                foreach (Transform child in matchHud)
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Moves a scene-made hotbar square to its place and grows it (and everything in it) to <see cref="HotbarSlot"/>.
        /// Safe to run twice: it scales from the square's current size.
        /// </summary>
        private static void SizeHotbarSlot(RectTransform slot, Vector2 position, float k)
        {
            if (slot == null)
            {
                return;
            }

            float size = HotbarSlot * k;
            float scale = slot.sizeDelta.x > 0f ? size / slot.sizeDelta.x : 1f;
            Place(slot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), position * k, new Vector2(size, size));
            if (Mathf.Approximately(scale, 1f))
            {
                return;
            }

            foreach (Transform child in slot)
            {
                RectTransform rect = child as RectTransform;
                if (rect == null)
                {
                    continue;
                }

                rect.anchoredPosition *= scale;
                rect.sizeDelta *= scale;
                Text text = child.GetComponent<Text>();
                if (text == null)
                {
                    continue;
                }

                if (text.resizeTextForBestFit)
                {
                    // The item name: shrinks to fit a long name, but never below a comfortable size.
                    text.resizeTextMinSize = Mathf.RoundToInt(HotbarNameMin * k);
                    text.resizeTextMaxSize = Mathf.RoundToInt(HotbarNameMax * k);
                    text.fontSize = text.resizeTextMaxSize;
                    text.horizontalOverflow = HorizontalWrapMode.Wrap;
                    rect.sizeDelta = new Vector2(rect.sizeDelta.x, Mathf.Max(rect.sizeDelta.y, (HotbarNameMax + 3f) * k));
                }
                else
                {
                    text.fontSize = Mathf.RoundToInt(text.fontSize * scale);
                }
            }
        }

        private static RectTransform Find(Transform root, string path)
        {
            return root.Find(path) as RectTransform;
        }

        private static void Outline(RectTransform rect, float k)
        {
            Outline outline = rect.GetComponent<Outline>();
            if (outline == null)
            {
                outline = rect.gameObject.AddComponent<Outline>();
            }

            outline.effectColor = GoldLine;
            outline.effectDistance = new Vector2(2f, -2f) * k;
        }

        // The health bar gets a gold frame and a dark backing; the fill keeps its own colour.
        private static void Style(RectTransform bar, float k)
        {
            Outline(bar, k);
            Image back = bar.GetComponent<Image>();
            if (back != null)
            {
                back.color = new Color(0.05f, 0.04f, 0.04f, 0.78f);
            }

            Image fill = bar.Find("Fill") != null ? bar.Find("Fill").GetComponent<Image>() : null;
            if (fill != null)
            {
                fill.color = HealthGreen;
            }

            Text label = bar.Find("Label") != null ? bar.Find("Label").GetComponent<Text>() : null;
            if (label != null)
            {
                label.fontSize = Mathf.RoundToInt(11f * k);
                label.resizeTextForBestFit = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.fontStyle = FontStyle.Bold;
                label.alignment = TextAnchor.MiddleCenter;
            }
        }
    }
}
