using SurvivalGame.Inventory;
using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The local player's hotbar at the bottom of the screen, the name of the item just taken into the hand, the
    /// arrow count (a readout under the minimap, <see cref="HudLayout.ArrowsChip"/>) and a gold "DUAL WIELD" mark under
    /// melee slots 1 and 2 while they hold a pair that is wielded together.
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
        private GameObject _arrowChip;
        private Text _arrowValue;
        private GameObject _dualMark;
        private GameObject _extras;
        private bool _showArrows;

        private void Awake()
        {
            // The scene's own arrow text by the crosshair is replaced by a readout under the minimap.
            if (_arrowText != null)
            {
                _arrowText.gameObject.SetActive(false);
            }

            // Its own root canvas (not inside the scene canvas, whose scaler uses another frame).
            Canvas canvas = HudLayout.CreateCanvas("Hotbar Extras", HudLayout.Root, 34);
            _extras = canvas.gameObject;
            HudLayout.Chip(canvas.transform, "Arrows", "Arrows", _arrowColor, HudLayout.ArrowsChip, out _arrowValue);
            _arrowChip = _arrowValue.transform.parent.gameObject;
            _arrowChip.SetActive(false);

            // Under hotbar slots 1 and 2 (their centres and size come from the HUD layout).
            float markX = -1.5f * HudLayout.HotbarStep;
            float markWidth = HudLayout.HotbarStep + HudLayout.HotbarSlot;
            RectTransform mark = new GameObject("Dual Wield Mark", typeof(RectTransform)).GetComponent<RectTransform>();
            mark.SetParent(canvas.transform, false);
            HudLayout.Place(mark, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(markX, HudLayout.DualMarkY), new Vector2(markWidth, 18f));
            Image line = HudLayout.Box(mark, "Line", HudLayout.Gold);
            HudLayout.Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(markWidth, 3f));
            Text label = HudLayout.Text(mark, "Label", 12, HudLayout.Gold, TextAnchor.LowerCenter);
            HudLayout.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(markWidth, 15f));
            label.text = "DUAL WIELD";
            _dualMark = mark.gameObject;
            _dualMark.SetActive(false);
        }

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

        private void OnDestroy()
        {
            if (_extras != null)
            {
                Destroy(_extras);
            }
        }

        private void Attach(LocalPlayer player)
        {
            _inventory = player.Inventory;
            _hotbar = player.Hotbar;
            _quiver = player.Quiver;
            _consumables = player.Consumables;
            _hotbar.Changed += Refresh;
            _inventory.Changed += Refresh;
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

            if (_arrowChip != null)
            {
                _arrowChip.SetActive(false);
                _dualMark.SetActive(false);
            }
        }

        private void Unsubscribe()
        {
            if (_inventory != null)
            {
                _hotbar.Changed -= Refresh;
                _inventory.Changed -= Refresh;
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

            // Arrows matter once you carry a bow or any arrows.
            bool hasBow = _inventory.GetItem(LoadoutSlots.Ranged) != null;
            bool showArrows = hasBow || _quiver.Count > 0 || _quiver.IsInfinite;
            _showArrows = showArrows;
            _arrowValue.text = _quiver.IsInfinite ? "\u221e" : _quiver.Count.ToString();
            _arrowValue.color = _quiver.HasArrows ? _arrowColor : _emptyColor;

            ItemDefinition first = _inventory.GetItem(LoadoutSlots.MeleeA);
            ItemDefinition second = _inventory.GetItem(LoadoutSlots.MeleeB);
            _dualMark.SetActive(first != null && second != null &&
                WeaponTypeRules.IsValidPair(first.WeaponType, second.WeaponType));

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

            // The column under the minimap moves up when the minimap is switched off; menus hide it.
            bool menuOpen = SurvivalGame.Menus.MenuManager.Instance != null && SurvivalGame.Menus.MenuManager.Instance.IsOpen;
            _extras.SetActive(!menuOpen);

            // The inventory window covers the column under the minimap, so the readout steps aside while it is open.
            bool arrowsShown = _showArrows && !InventoryPanel.IsShown;
            if (_arrowChip.activeSelf != arrowsShown)
            {
                _arrowChip.SetActive(arrowsShown);
            }
            ((RectTransform)_arrowChip.transform).anchoredPosition = HudLayout.ArrowsChip + HudLayout.ColumnShift;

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
