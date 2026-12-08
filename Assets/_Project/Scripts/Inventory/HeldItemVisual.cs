using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Puts a consumable's model in the player's hand, so everyone can see it. Weapons have
    /// their own animated models. Looks only.
    /// </summary>
    [RequireComponent(typeof(PlayerHotbar))]
    public class HeldItemVisual : MonoBehaviour
    {
        [Tooltip("Where a held item sits, relative to the player.")]
        [SerializeField] private Transform _hand;

        private PlayerHotbar _hotbar;
        private ItemDefinition _shown;
        private GameObject _model;

        private void Awake()
        {
            _hotbar = GetComponent<PlayerHotbar>();
        }

        private void OnEnable()
        {
            _hotbar.Changed += Refresh;
        }

        private void OnDisable()
        {
            _hotbar.Changed -= Refresh;
        }

        private void Refresh()
        {
            ItemDefinition held = _hotbar.HeldItem;
            if (held != null && held.Type == ItemType.Weapon)
            {
                held = null;
            }

            if (held == _shown)
            {
                return;
            }

            _shown = held;
            if (_model != null)
            {
                Destroy(_model);
            }

            if (held != null && held.Model != null)
            {
                _model = Instantiate(held.Model, _hand);
            }
        }
    }
}
