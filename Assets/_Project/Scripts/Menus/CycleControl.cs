using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// A "< value >" choice. A click or Enter goes to the next value, left and right (arrow keys, stick or
    /// d-pad) go back and forward, so it works the same with mouse, keyboard and controller. Also used
    /// as the on/off switch.
    /// </summary>
    public class CycleControl : Selectable, IPointerClickHandler, ISubmitHandler
    {
        private Func<string[]> _options;
        private Func<int> _get;
        private Action<int> _set;
        private Text _label;

        public static CycleControl Create(Transform parent, Func<string[]> options, Func<int> get, Action<int> set,
            float width)
        {
            Image image = UiKit.Box(parent, "Cycle", UiKit.ButtonColor);
            image.raycastTarget = true;
            CycleControl control = image.gameObject.AddComponent<CycleControl>();
            control.targetGraphic = image;
            control.colors = UiKit.ButtonColors(UiKit.ButtonColor);
            control._options = options;
            control._get = get;
            control._set = set;
            control._label = UiKit.Label(image.transform, string.Empty, 26, FontStyle.Bold, Color.white,
                TextAnchor.MiddleCenter);
            UiKit.Stretch(control._label.rectTransform, 6f);
            UiKit.SetSize(control, width, 52f);
            control.Refresh();
            return control;
        }

        /// <summary>Shows the value the setting currently has.</summary>
        public void Refresh()
        {
            string[] options = _options();
            int index = Mathf.Clamp(_get(), 0, Mathf.Max(0, options.Length - 1));
            _label.text = options.Length == 0 ? string.Empty : "<   " + options[index] + "   >";
        }

        private void Step(int direction)
        {
            string[] options = _options();
            if (options.Length == 0)
            {
                return;
            }

            int next = (_get() + direction + options.Length) % options.Length;
            _set(next);
            Refresh();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsInteractable())
            {
                return;
            }

            // Left half of the control goes back, the rest goes forward.
            RectTransform rect = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera,
                out Vector2 local);
            Step(local.x < rect.rect.center.x - rect.rect.width * 0.25f ? -1 : 1);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            Step(1);
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left)
            {
                Step(-1);
                eventData.Use();
            }
            else if (eventData.moveDir == MoveDirection.Right)
            {
                Step(1);
                eventData.Use();
            }
            else
            {
                base.OnMove(eventData);
            }
        }
    }
}
