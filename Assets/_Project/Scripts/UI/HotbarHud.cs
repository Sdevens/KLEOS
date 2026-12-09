using SurvivalGame.Inventory;
using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The local player's hotbar at the bottom of the screen, the arrow count by the crosshair,
    /// and the name of the item just picked up into the hand.
    /// </summary>
    public class HotbarHud : MonoBehaviour
    {
        [Tooltip("The visible panel. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _panel;
        [Tooltip("One square per hotbar slot, left to right.")]
        [SerializeField] private InventorySlotView[] _slots;
        [Tooltip("The small square for the wood axe, switched to with Q.")]
        [SerializeField] private InventorySlotView _axeSlot;
        [SerializeField] private Text _arrowText;
        [SerializeField] private Text _hintText;
        [SerializeField] private Color _arrowColor = Color.white;
        [SerializeField] private Color _emptyColor = new Color(1f, 0.35f, 0.3f);
        [Tooltip("How long an item's name stays up after switching to it, in seconds.")]
        [SerializeField, Min(0f)] private float _nameTime = 1.6f;

        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private Quiver _quiver;
        private PlayerConsumables _consumables;
        private ItemDefinition _held;
        private float _nameUntil;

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

        // Both melee slots light up while a dual-wield pair is in hand.
        private bool IsHeld(int slot)
        {
            return slot == _hotbar.SelectedSlot ||
                (_hotbar.IsDualWielding && (slot == _hotbar.MainSlot || slot == _hotbar.OffSlot));
        }

        private void Refresh()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Show(_inventory.GetItem(i), _inventory.GetSlot(i).Count, IsHeld(i));
            }

            if (_axeSlot != null)
            {
                _axeSlot.Show(_inventory.AxeItem, 1, _hotbar.IsAxeSelected);
            }

            _arrowText.text = _quiver.IsInfinite ? "Arrows: \u221e" : $"Arrows: {_quiver.Count}";
            _arrowText.color = _quiver.HasArrows ? _arrowColor : _emptyColor;

            if (_hotbar.HeldItem != _held)
            {
                _held = _hotbar.HeldItem;
                _nameUntil = Time.time + _nameTime;
            }
        }

        private void Update()
        {
            if (_inventory == null)
            {
                return;
            }

            string hint = string.Empty;
            if (_consumables.IsHealing)
            {
                hint = "Healing...";
            }
            else if (_held != null && _held.Type == ItemType.Consumable)
            {
                hint = $"{_held.DisplayName}  -  left click to use";
            }
            else if (_held != null && Time.time < _nameUntil)
            {
                hint = _held.DisplayName;
            }

            if (_hintText.text != hint)
            {
                _hintText.text = hint;
            }
        }
    }
}
