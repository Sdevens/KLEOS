using System;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// The bow's view of the inventory: how many arrows are carried, and a way for the host to
    /// use one up. The arrows themselves live in the inventory's pouch.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    public class Quiver : MonoBehaviour
    {
        [SerializeField] private ItemDefinition _arrowItem;
        [Tooltip("TESTING: shooting never uses up arrows.")]
        [SerializeField] private bool _infiniteArrows;

        private PlayerInventory _inventory;

        /// <summary>Raised whenever the number of arrows may have changed.</summary>
        public event Action Changed;

        public int Count => _inventory.GetCount(_arrowItem);

        public bool IsInfinite => _infiniteArrows;

        public bool HasArrows => _infiniteArrows || Count > 0;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
        }

        private void OnEnable()
        {
            _inventory.Changed += HandleInventoryChanged;
        }

        private void OnDisable()
        {
            _inventory.Changed -= HandleInventoryChanged;
        }

        /// <summary>Host only: takes one arrow out, or returns false if there are none.</summary>
        public bool TryTakeArrow()
        {
            return _infiniteArrows ? _inventory.IsServer : _inventory.TryRemove(_arrowItem, 1);
        }

        private void HandleInventoryChanged()
        {
            Changed?.Invoke();
        }
    }
}
