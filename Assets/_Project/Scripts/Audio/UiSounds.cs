using System.Collections.Generic;
using SurvivalGame.Economy;
using SurvivalGame.Menus;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// Interface sounds for every screen without wiring each button (on the Game Audio object): a soft tick when the
    /// pointer moves onto something clickable or the keyboard/controller selection moves, a click when it is pressed,
    /// open and back sounds as menus are pushed and popped, the book for the journal, and open/close for the inventory
    /// and the merchant.
    /// </summary>
    public class UiSounds : MonoBehaviour
    {
        private readonly List<RaycastResult> _hits = new List<RaycastResult>();
        private readonly List<MenuScreen> _seen = new List<MenuScreen>();
        private readonly Dictionary<GameObject, Selectable> _selectables = new Dictionary<GameObject, Selectable>();
        private Vector2 _lastPosition;
        private PointerEventData _pointer;
        private GameObject _hovered;
        private GameObject _selected;
        private MenuScreen _top;
        private bool _inventory;
        private bool _merchant;

        private void Update()
        {
            EventSystem events = EventSystem.current;
            if (events != null)
            {
                Pointer(events);
                Selection(events);
            }

            Menus();
            Toggle(InventoryPanel.IsShown, ref _inventory, "sfx_ui_open", "sfx_ui_close");
            Toggle(MerchantUi.IsShown, ref _merchant, "sfx_merchant_trade", "sfx_ui_close");
        }

        private void Pointer(EventSystem events)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            _pointer ??= new PointerEventData(events);
            Vector2 position = mouse.position.ReadValue();
            bool pressed = mouse.leftButton.wasPressedThisFrame;
            if (position == _lastPosition && !pressed)
            {
                return;
            }

            _lastPosition = position;
            _pointer.position = position;
            _hits.Clear();
            events.RaycastAll(_pointer, _hits);
            Selectable target = null;
            foreach (RaycastResult hit in _hits)
            {
                if (!_selectables.TryGetValue(hit.gameObject, out target))
                {
                    if (_selectables.Count > 2000)
                    {
                        _selectables.Clear();
                    }

                    // Looked up once per object, then cached (not every frame).
                    target = hit.gameObject.GetComponentInParent<Selectable>();
                    _selectables[hit.gameObject] = target;
                }

                if (target != null)
                {
                    break;
                }
            }

            GameObject now = target != null && target.IsInteractable() ? target.gameObject : null;
            if (now != null && now != _hovered)
            {
                Sfx.Play2D("sfx_ui_hover");
            }

            _hovered = now;
            if (now != null && pressed)
            {
                Sfx.Play2D(target is Toggle ? "sfx_ui_toggle" : "sfx_ui_click");
            }
        }

        private void Selection(EventSystem events)
        {
            GameObject selected = events.currentSelectedGameObject;
            if (selected != _selected && selected != null && selected != _hovered && Mouse.current != null && !Mouse.current.leftButton.isPressed)
            {
                Sfx.Play2D("sfx_ui_hover");
            }

            _selected = selected;
            Keyboard keyboard = Keyboard.current;
            if (selected != null && keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
            {
                Sfx.Play2D("sfx_ui_confirm");
            }
        }

        private void Menus()
        {
            MenuManager menus = MenuManager.Instance;
            MenuScreen top = menus != null ? menus.Top : null;
            if (top == _top)
            {
                return;
            }

            bool goingBack = top != null && _seen.Contains(top);
            string closing = _top != null && _top.GetType().Name == "JournalScreen" ? "sfx_book_close" : null;
            string opening = top != null && top.GetType().Name == "JournalScreen" ? "sfx_book_open" : null;
            if (opening != null)
            {
                Sfx.Play2D(opening);
            }
            else if (closing != null)
            {
                Sfx.Play2D(closing);
            }
            else if (top == null || goingBack)
            {
                Sfx.Play2D("sfx_ui_back");
            }
            else
            {
                Sfx.Play2D("sfx_ui_open");
            }

            if (top == null)
            {
                _seen.Clear();
            }
            else if (!goingBack)
            {
                _seen.Add(top);
            }
            else
            {
                _seen.RemoveRange(_seen.IndexOf(top) + 1, _seen.Count - _seen.IndexOf(top) - 1);
            }

            _top = top;
        }

        private static void Toggle(bool now, ref bool was, string open, string close)
        {
            if (now != was)
            {
                Sfx.Play2D(now ? open : close);
                was = now;
            }
        }
    }
}
