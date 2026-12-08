using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Shows the local player's stamina as a bar. Hidden until that player has spawned.
    /// </summary>
    public class StaminaBar : MonoBehaviour
    {
        [Tooltip("The visible bar. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _bar;
        [SerializeField] private Image _fill;
        [SerializeField] private Color _normalColor = new Color(0.35f, 0.85f, 0.35f);
        [Tooltip("Shown after stamina hits zero, until sprinting is possible again.")]
        [SerializeField] private Color _exhaustedColor = new Color(0.9f, 0.3f, 0.25f);

        private Stamina _stamina;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            _bar.SetActive(_stamina != null);
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;

            if (_stamina != null)
            {
                _stamina.Changed -= Refresh;
            }
        }

        private void Attach(LocalPlayer player)
        {
            _stamina = player.Stamina;
            _stamina.Changed += Refresh;
            _bar.SetActive(true);
            Refresh();
        }

        private void Detach()
        {
            _stamina.Changed -= Refresh;
            _stamina = null;

            // The bar may already be gone if the whole scene is closing.
            if (_bar != null)
            {
                _bar.SetActive(false);
            }
        }

        private void Refresh()
        {
            _fill.rectTransform.anchorMax = new Vector2(_stamina.Normalized, 1f);
            _fill.color = _stamina.IsExhausted ? _exhaustedColor : _normalColor;
        }
    }
}
