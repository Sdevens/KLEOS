using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// Checks the text visible on screen right now for things a person would call broken: cut off (more lines than its box
    /// shows), partly off screen, too small to read (judged at 1080p), or printed over other visible text. Text under a
    /// near-opaque full-screen backdrop of a higher canvas (a menu over the HUD) counts as hidden.
    /// </summary>
    public static class QaUiAudit
    {
        private const float MinPixelsAt1080 = 12f;
        private const float OverlapShare = 0.2f;
        private const int MaxReported = 14;

        private struct Shown
        {
            public Text Text;
            public Rect Ink;
            public int Order;
        }

        private struct Backdrop
        {
            public Rect Area;
            public int Order;
        }

        public static List<string> Audit()
        {
            List<string> problems = new List<string>();
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            List<Backdrop> backdrops = FindBackdrops(screen);
            List<Shown> shown = new List<Shown>();

            foreach (Text text in Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude))
            {
                if (!IsVisible(text) || !TryInk(text, out Rect ink, out Canvas canvas))
                {
                    continue;
                }

                int order = canvas.rootCanvas.sortingOrder;
                if (IsCovered(ink, order, backdrops))
                {
                    continue;
                }

                string who = Describe(text);
                // The generator shows fewer characters than the text has: the rest did not fit (shrink-to-fit too).
                if (text.cachedTextGenerator.characterCountVisible < text.text.TrimEnd().Length)
                {
                    problems.Add($"cut off: {who}");
                }

                if (ink.xMin < -2f || ink.yMin < -2f || ink.xMax > screen.width + 2f || ink.yMax > screen.height + 2f)
                {
                    problems.Add($"off screen: {who}");
                }

                int size = text.resizeTextForBestFit ? text.cachedTextGenerator.fontSizeUsedForBestFit : text.fontSize;
                float pixels = size * text.transform.lossyScale.y * (canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? 1f : 0f);
                if (pixels > 0f && pixels * 1080f / Mathf.Max(1, Screen.height) < MinPixelsAt1080)
                {
                    problems.Add($"too small ({pixels * 1080f / Screen.height:0} px at 1080p): {who}");
                }

                shown.Add(new Shown { Text = text, Ink = ink, Order = order });
            }

            Dictionary<Transform, int> drawOrder = new Dictionary<Transform, int>();
            CheckUnderButtons(shown, problems);
            for (int i = 0; i < shown.Count; i++)
            {
                for (int j = i + 1; j < shown.Count; j++)
                {
                    Shown a = shown[i];
                    Shown b = shown[j];
                    if (!a.Ink.Overlaps(b.Ink) || a.Text.text == b.Text.text ||
                        a.Text.transform.IsChildOf(b.Text.transform) || b.Text.transform.IsChildOf(a.Text.transform))
                    {
                        continue;
                    }

                    float overlap = Area(Intersect(a.Ink, b.Ink));
                    float smaller = Mathf.Min(Area(a.Ink), Area(b.Ink));
                    if (smaller > 1f && overlap / smaller > OverlapShare &&
                        !PaintsOver(a, b, drawOrder) && !PaintsOver(b, a, drawOrder))
                    {
                        problems.Add($"overlap: {Describe(a.Text)} / {Describe(b.Text)}");
                    }
                }
            }

            if (problems.Count > MaxReported)
            {
                int extra = problems.Count - MaxReported;
                problems.RemoveRange(MaxReported, extra);
                problems.Add($"and {extra} more");
            }

            return problems;
        }

        // Text that a button drawn after it (so on top) covers: words hidden under Make, Buy and the like.
        private static void CheckUnderButtons(List<Shown> shown, List<string> problems)
        {
            Dictionary<Transform, int> order = new Dictionary<Transform, int>();
            foreach (Selectable selectable in Object.FindObjectsByType<Selectable>(FindObjectsInactive.Exclude))
            {
                Graphic face = selectable.targetGraphic;
                if (face == null || !face.enabled || face is Text || face.canvas == null ||
                    face.color.a * face.canvasRenderer.GetInheritedAlpha() < 0.5f)
                {
                    continue;
                }

                Canvas root = face.canvas.rootCanvas;
                Rect area = ScreenRect(face.rectTransform, root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera);
                foreach (Shown text in shown)
                {
                    if (text.Text.transform.IsChildOf(face.transform) || text.Order != root.sortingOrder ||
                        text.Text.canvas.rootCanvas != root || !area.Overlaps(text.Ink))
                    {
                        continue;
                    }

                    float covered = Area(Intersect(area, text.Ink)) / Mathf.Max(1f, Area(text.Ink));
                    if (covered > 0.08f && DrawIndex(face.transform, root, order) > DrawIndex(text.Text.transform, root, order))
                    {
                        problems.Add($"under a button: {Describe(text.Text)}");
                    }
                }
            }
        }

        // True when the top text sits on an opaque panel drawn after the other text, covering where they meet: the
        // panel hides the text underneath (a "more below" strip over a list row scrolled half out of view).
        private static bool PaintsOver(Shown top, Shown under, Dictionary<Transform, int> order)
        {
            Canvas root = top.Text.canvas.rootCanvas;
            if (under.Text.canvas.rootCanvas != root)
            {
                return false;
            }

            for (Transform node = top.Text.transform.parent; node != null && node != root.transform; node = node.parent)
            {
                if (!node.TryGetComponent(out Image panel) || !panel.enabled ||
                    panel.color.a * panel.canvasRenderer.GetInheritedAlpha() < 0.9f)
                {
                    continue;
                }

                if (under.Text.transform.IsChildOf(node))
                {
                    return false;
                }

                Rect area = ScreenRect(panel.rectTransform, root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera);
                Rect meet = Intersect(top.Ink, under.Ink);
                return DrawIndex(node, root, order) > DrawIndex(under.Text.transform, root, order) &&
                       Area(Intersect(area, meet)) >= Area(meet) * 0.9f;
            }

            return false;
        }

        // Position in the canvas's drawing order (later is on top), from a walk of its hierarchy.
        private static int DrawIndex(Transform item, Canvas root, Dictionary<Transform, int> order)
        {
            if (!order.ContainsKey(root.transform))
            {
                int next = 0;
                Number(root.transform, order, ref next);
            }

            return order.TryGetValue(item, out int index) ? index : -1;
        }

        private static void Number(Transform node, Dictionary<Transform, int> order, ref int next)
        {
            order[node] = next++;
            for (int i = 0; i < node.childCount; i++)
            {
                Number(node.GetChild(i), order, ref next);
            }
        }

        private static bool IsVisible(Text text)
        {
            if (!text.enabled || string.IsNullOrWhiteSpace(text.text) || text.canvasRenderer.cull)
            {
                return false;
            }

            Canvas canvas = text.canvas;
            return canvas != null && canvas.enabled && canvas.rootCanvas.renderMode != RenderMode.WorldSpace &&
                   text.color.a * text.canvasRenderer.GetInheritedAlpha() > 0.08f;
        }

        // The screen box around the letters actually drawn (not the layout box), clipped by any RectMask2D above it.
        private static bool TryInk(Text text, out Rect ink, out Canvas canvas)
        {
            ink = Rect.zero;
            canvas = text.canvas;
            IList<UIVertex> verts = text.cachedTextGenerator.verts;
            if (verts == null || verts.Count < 4)
            {
                return false;
            }

            Camera eye = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            float perUnit = 1f / Mathf.Max(0.0001f, text.pixelsPerUnit);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 world = text.transform.TransformPoint(verts[i].position * perUnit);
                Vector2 point = RectTransformUtility.WorldToScreenPoint(eye, world);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            ink = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            RectMask2D mask = text.GetComponentInParent<RectMask2D>();
            if (mask != null)
            {
                ink = Intersect(ink, ScreenRect(mask.rectTransform, eye));
            }

            return ink.width > 1f && ink.height > 1f;
        }

        private static List<Backdrop> FindBackdrops(Rect screen)
        {
            List<Backdrop> found = new List<Backdrop>();
            float half = screen.width * screen.height * 0.45f;
            foreach (Graphic graphic in Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude))
            {
                if (graphic is Text || !graphic.enabled || graphic.canvas == null ||
                    graphic.color.a * graphic.canvasRenderer.GetInheritedAlpha() < 0.6f)
                {
                    continue;
                }

                Canvas root = graphic.canvas.rootCanvas;
                Rect area = ScreenRect(graphic.rectTransform, root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera);
                if (Area(area) >= half)
                {
                    found.Add(new Backdrop { Area = area, Order = root.sortingOrder });
                }
            }

            return found;
        }

        private static bool IsCovered(Rect ink, int order, List<Backdrop> backdrops)
        {
            foreach (Backdrop backdrop in backdrops)
            {
                if (backdrop.Order > order && backdrop.Area.Contains(ink.center))
                {
                    return true;
                }
            }

            return false;
        }

        private static Rect ScreenRect(RectTransform rect, Camera eye)
        {
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(eye, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(eye, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static Rect Intersect(Rect a, Rect b)
        {
            float xMin = Mathf.Max(a.xMin, b.xMin);
            float yMin = Mathf.Max(a.yMin, b.yMin);
            float xMax = Mathf.Min(a.xMax, b.xMax);
            float yMax = Mathf.Min(a.yMax, b.yMax);
            return xMax > xMin && yMax > yMin ? Rect.MinMaxRect(xMin, yMin, xMax, yMax) : Rect.zero;
        }

        private static float Area(Rect rect)
        {
            return rect.width * rect.height;
        }

        private static string Describe(Text text)
        {
            string words = text.text.Replace('\n', ' ');
            words = System.Text.RegularExpressions.Regex.Replace(words, "<.*?>", string.Empty);
            if (words.Length > 32)
            {
                words = words.Substring(0, 32) + "...";
            }

            Transform parent = text.transform.parent;
            return $"{(parent != null ? parent.name + "/" : string.Empty)}{text.name} \"{words}\"";
        }
    }
}
