using SurvivalGame.Inventory;
using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The local player's hotbar at the bottom of the screen, the arrow count by the crosshair,
    /// and a hint when holding a consumable.
    /// </summary>
    public class HotbarHud : MonoBehaviour
    {
        [Tooltip("The visible panel. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _panel;
        [Tooltip("One square per hotbar slot, left to right.")]
        [SerializeField] private InventorySlotView[] _slots;
        [SerializeField] private Text _arrowText;
        [SerializeField] private Text _hintText;
        [SerializeField] private Color _arrowColor = Color.white;
        [SerializeField] private Color _emptyColor = new Color(1f, 0.35f, 0.3f);

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private Quiver _quiver;
        private PlayerConsumables _consumables;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            _panel.SetActive(_inventory != null);
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
            Unsubscribe();
        }

        private void Attach(LocalPlayer player)
        {
            _inventory = player.Inventory;
            _hotbar = player.Hotbar;
            _quiver = player.Quiver;
            _consumables = player.Consumables;
            _hotbar.Changed += Refresh;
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
            if (_inventory != null)
            {
                _hotbar.Changed -= Refresh;
                _quiver.Changed -= Refresh;
                _inventory = null;
            }
        }

        private void Refresh()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Show(_inventory.GetItem(i), _inventory.GetSlot(i).Count, i == _hotbar.SelectedSlot);
            }

            _arrowText.text = _quiver.IsInfinite ? "Arrows: \u221e" : $"Arrows: {_quiver.Count}";
            _arrowText.color = _quiver.HasArrows ? _arrowColor : _emptyColor;
        }

        private void Update()
        {
            if (_inventory == null)
            {
                return;
            }

            ItemDefinition held = _hotbar.HeldItem;
            if (_consumables.IsHealing)
            {
                _hintText.text = "Healing...";
            }
            else if (held != null && held.Type == ItemType.Consumable)
            {
                _hintText.text = $"Left click: use {held.DisplayName}";
            }
            else
            {
                _hintText.text = string.Empty;
            }
        }
    }
}
