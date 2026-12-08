using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Loot
{
    /// <summary>
    /// Drops loot from a table when this creature dies. Used by mobs.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class LootOnDeath : NetworkBehaviour
    {
        [SerializeField] private LootTable _table;
        [SerializeField] private ItemDatabase _database;
        [SerializeField] private ItemPickup _pickupPrefab;
        [Tooltip("How far from the body the loot lands, in meters.")]
        [SerializeField, Min(0f)] private float _dropRadius = 1f;

        private Health _health;
        private bool _hasDropped;

        private void Awake()
        {
            _health = GetComponent<Health>();
        }

        public override void OnNetworkSpawn()
        {
            _hasDropped = false;
            _health.Changed += HandleHealthChanged;
        }

        public override void OnNetworkDespawn()
        {
            _health.Changed -= HandleHealthChanged;
        }

        private void HandleHealthChanged()
        {
            if (!IsServer || _hasDropped || !_health.IsDead)
            {
                return;
            }

            _hasDropped = true;
            ItemPickup.Scatter(_pickupPrefab, _table.Roll(_database), transform.position, transform.forward,
                _dropRadius, 360f);
        }
    }
}
