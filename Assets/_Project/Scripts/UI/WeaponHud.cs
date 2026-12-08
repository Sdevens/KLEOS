using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Shows which weapon the local player holds and how many arrows are left.
    /// </summary>
    public class WeaponHud : MonoBehaviour
    {
        [Tooltip("The visible panel. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _panel;
        [Tooltip("One label per weapon, in hotbar order.")]
        [SerializeField] private Text[] _slots;
        [SerializeField] private Text _arrowText;
        [SerializeField] private Color _selectedColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] private Color _otherColor = new Color(1f, 1f, 1f, 0.5f);
        [SerializeField] private Color _emptyColor = new Color(1f, 0.35f, 0.3f);

        private PlayerWeapons _weapons;
        private Quiver _quiver;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            _panel.SetActive(_weapons != null);
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
            Unsubscribe();
        }

        private void Attach(LocalPlayer player)
        {
            _weapons = player.Weapons;
            _quiver = player.Quiver;
            _weapons.Changed += Refresh;
            _quiver.Changed += Refresh;
            _panel.SetActive(true);
            Refresh();
        }

        private void Detach()
        {
            Unsubscribe();

            // The panel may already be gone if the whole scene is closing.
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void Unsubscribe()
        {
            if (_weapons != null)
            {
                _weapons.Changed -= Refresh;
                _quiver.Changed -= Refresh;
                _weapons = null;
                _quiver = null;
            }
        }

        private void Refresh()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].color = i == (int)_weapons.Current ? _selectedColor : _otherColor;
            }

            _arrowText.text = _quiver.IsInfinite ? "Arrows: \u221e" : $"Arrows: {_quiver.Count}";
            _arrowText.color = _quiver.HasArrows ? Color.white : _emptyColor;
        }
    }
}
