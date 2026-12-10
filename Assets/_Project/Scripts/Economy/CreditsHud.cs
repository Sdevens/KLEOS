using SurvivalGame.Menus;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Economy
{
    /// <summary>
    /// The player's credits, as a readout in the column under the minimap (<see cref="HudLayout.CreditsChip"/>),
    /// with a short "+15" beside it when they change.
    /// </summary>
    public class CreditsHud : MonoBehaviour
    {
        private static readonly Color Gold = new Color(0.95f, 0.75f, 0.25f);

        private GameObject _chip;
        private Text _total;
        private Text _change;
        private float _changeUntil;
        private PlayerCredits _watching;

        private void Awake()
        {
            Canvas canvas = HudLayout.CreateCanvas("Credits HUD", transform, 35);
            HudLayout.Chip(canvas.transform, "Credits", "Credits", Gold, HudLayout.CreditsChip, out _total);
            _chip = _total.transform.parent.gameObject;

            // The change floats just left of the readout, outside the column, so it never covers the arrows.
            _change = HudLayout.Text(_chip.transform, "Change", 20, Gold, TextAnchor.MiddleRight);
            HudLayout.Place(_change.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f),
                new Vector2(90f, HudLayout.ChipSize.y));
            _change.text = string.Empty;
            _chip.SetActive(false);
        }

        private void Update()
        {
            PlayerCredits local = PlayerCredits.Local;
            if (local != _watching)
            {
                if (_watching != null)
                {
                    _watching.Changed -= HandleChanged;
                }

                _watching = local;
                if (_watching != null)
                {
                    _watching.Changed += HandleChanged;
                }
            }

            bool menuOpen = MenuManager.Instance != null && MenuManager.Instance.IsOpen;
            bool isShown = local != null && !menuOpen && !InventoryPanel.IsShown && !MerchantUi.IsShown; // the merchant screen shows them itself
            if (_chip.activeSelf != isShown)
            {
                _chip.SetActive(isShown);
            }

            if (!isShown)
            {
                return;
            }

            ((RectTransform)_chip.transform).anchoredPosition = HudLayout.CreditsChip + HudLayout.ColumnShift;
            string total = local.Credits.ToString();
            if (_total.text != total)
            {
                _total.text = total;
            }

            if (Time.unscaledTime > _changeUntil)
            {
                _change.text = string.Empty;
            }
            else
            {
                // Floats a little to the left as it fades.
                float left = Mathf.Clamp01((_changeUntil - Time.unscaledTime) / 2f);
                Color color = _change.color;
                _change.color = new Color(color.r, color.g, color.b, left);
                _change.rectTransform.anchoredPosition = new Vector2(-8f - (1f - left) * 20f, 0f);
            }
        }

        private void HandleChanged(int total, int change)
        {
            if (change == 0)
            {
                return;
            }

            _change.text = change > 0 ? $"+{change}" : change.ToString();
            _change.color = change > 0 ? new Color(0.6f, 0.95f, 0.6f) : new Color(1f, 0.55f, 0.45f);
            _changeUntil = Time.unscaledTime + 2f;
        }
    }
}
