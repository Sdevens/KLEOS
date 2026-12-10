using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// A scrolling column of rows: mouse wheel, drag, and a controller moving down the list keeps the
    /// selected row in view.
    /// </summary>
    public class ScrollList : MonoBehaviour
    {
        private ScrollRect _scroll;
        private RectTransform _content;
        private GameObject _lastSelected;

        public RectTransform Content => _content;

        public static ScrollList Create(Transform parent, float height, float spacing = 10f)
        {
            Image frame = UiKit.Box(parent, "Scroll", new Color(0f, 0f, 0f, 0.18f));
            frame.raycastTarget = true;
            UiKit.SetSize(frame, -1f, height);
            ScrollList list = frame.gameObject.AddComponent<ScrollList>();

            RectTransform viewport = UiKit.Rect(frame.transform, "Viewport");
            UiKit.Stretch(viewport, 4f);
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = UiKit.Column(viewport, "Content", spacing, 8, TextAnchor.UpperCenter);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = new Vector2(0f, 0f);
            content.offsetMax = new Vector2(-16f, 0f);
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = frame.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            list._scroll = scroll;
            list._content = content;
            return list;
        }

        private void LateUpdate()
        {
            EventSystem system = EventSystem.current;
            GameObject selected = system != null ? system.currentSelectedGameObject : null;
            if (selected == _lastSelected)
            {
                return;
            }

            _lastSelected = selected;
            if (selected == null || !selected.transform.IsChildOf(_content))
            {
                return;
            }

            // Find the selected row (the direct child of the content) and scroll it into view.
            Transform row = selected.transform;
            while (row.parent != null && row.parent != _content)
            {
                row = row.parent;
            }

            RectTransform rowRect = row as RectTransform;
            if (rowRect == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            float contentHeight = _content.rect.height;
            float viewHeight = ((RectTransform)_scroll.viewport).rect.height;
            if (contentHeight <= viewHeight)
            {
                return;
            }

            float rowTop = -rowRect.anchoredPosition.y;
            float rowBottom = rowTop + rowRect.rect.height;
            float offset = (1f - _scroll.verticalNormalizedPosition) * (contentHeight - viewHeight);
            if (rowTop < offset)
            {
                offset = rowTop;
            }
            else if (rowBottom > offset + viewHeight)
            {
                offset = rowBottom - viewHeight;
            }

            _scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(offset / (contentHeight - viewHeight));
        }
    }
}
