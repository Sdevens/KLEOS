using SurvivalGame.Combat;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Shows the local player's health as a bar with a number. Hidden until that player has spawned.
    /// </summary>
    public class HealthBar : MonoBehaviour
    {
        [Tooltip("The visible bar. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _bar;
        [SerializeField] private Image _fill;
        [SerializeField] private Text _label;

        private Health _health;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            _bar.SetActive(_health != null);
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;

            if (_health != null)
            {
                _health.Changed -= Refresh;
            }
        }

        private void Attach(LocalPlayer player)
        {
            _health = player.Health;
            _health.Changed += Refresh;
            _bar.SetActive(true);
            Refresh();
        }

        private void Detach()
        {
            _health.Changed -= Refresh;
            _health = null;

            // The bar may already be gone if the whole scene is closing.
            if (_bar != null)
            {
                _bar.SetActive(false);
            }
        }

        private void Refresh()
        {
            _fill.rectTransform.anchorMax = new Vector2(_health.Normalized, 1f);

            // Rounded up, so it only reads 0 when you are actually dead.
            _label.text = $"{Mathf.CeilToInt(_health.Current)}/{Mathf.CeilToInt(_health.Max)}";
        }
    }
}
