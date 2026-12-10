using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Loot
{
    /// <summary>
    /// A player who dies drops everything they carried, and can't pick anything up until alive
    /// again.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(PlayerInventory))]
    public class DropInventoryOnDeath : NetworkBehaviour
    {
        [Tooltip("How far from the body the items land, in meters.")]
        [SerializeField, Min(0f)] private float _dropRadius = 1.3f;

        private Health _health;
        private PlayerInventory _inventory;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _inventory = GetComponent<PlayerInventory>();
        }

        public override void OnNetworkSpawn()
        {
            _health.Changed += HandleHealthChanged;
        }

        public override void OnNetworkDespawn()
        {
            _health.Changed -= HandleHealthChanged;
        }

        private void HandleHealthChanged()
        {
            if (!IsServer)
            {
                return;
            }

            if (!_health.IsDead)
            {
                _inventory.IsLocked = false;
            }
            else if (!_inventory.IsLocked)
            {
                _inventory.IsLocked = true;
                // Sigils on the spell slots drop too.
                var dropped = _inventory.TakeEverything();
                SurvivalGame.Magic.PlayerMagic magic = GetComponent<SurvivalGame.Magic.PlayerMagic>();
                if (magic != null)
                {
                    dropped.AddRange(magic.TakeEquipped());
                }

                ItemPickup.Scatter(_inventory.PickupPrefab, dropped, _inventory.Position, transform.forward, _dropRadius, 360f);
            }
        }
    }
}
