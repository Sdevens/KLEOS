using System;
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Inventory;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>One batch of crafting material lying around a zone.</summary>
    [Serializable]
    public class MaterialSpot
    {
        [SerializeField] private ItemDefinition _item;
        [Tooltip("Where the piles are scattered.")]
        [SerializeField] private SpawnZone _zone;
        [Tooltip("How many piles to put down.")]
        [SerializeField, Min(0)] private int _piles = 6;
        [SerializeField, Min(1)] private int _minCount = 1;
        [SerializeField, Min(1)] private int _maxCount = 3;

        public ItemDefinition Item => _item;
        public SpawnZone Zone => _zone;
        public int Piles => _piles;
        public int RollCount() => UnityEngine.Random.Range(_minCount, Mathf.Max(_minCount, _maxCount) + 1);
    }

    /// <summary>
    /// Scatters crafting materials (Feather, Herb, String, Metal Scrap) around the map as ordinary
    /// pickups, so a player can find everything the recipes need without killing mobs. Trees give the
    /// Wood. The host fills the map at the start and again each round, after the match manager has
    /// cleared the old pickups.
    /// </summary>
    public class MaterialSpawner : MonoBehaviour
    {
        [SerializeField] private ItemDatabase _database;
        [SerializeField] private ItemPickup _pickupPrefab;
        [SerializeField] private MaterialSpot[] _spots;

        private static MaterialSpawner _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        private void OnEnable()
        {
            _instance = this;
        }

        private void OnDisable()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>Host only: puts a fresh set of materials on the map.</summary>
        public static void RestockAll()
        {
            if (_instance != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                _instance.Restock();
            }
        }

        private void Restock()
        {
            foreach (MaterialSpot spot in _spots)
            {
                if (spot.Item == null || spot.Zone == null)
                {
                    continue;
                }

                for (int i = 0; i < spot.Piles; i++)
                {
                    if (spot.Zone.TryRandomPoint(out Vector3 point))
                    {
                        ItemStack stack = new ItemStack(_database.GetId(spot.Item), spot.RollCount());
                        ItemPickup.Place(_pickupPrefab, stack, point + Vector3.up * 0.3f, false);
                    }
                }
            }
        }
    }
}
