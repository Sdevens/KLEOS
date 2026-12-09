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

        private static readonly List<MaterialSpawner> ActiveSpawners = new List<MaterialSpawner>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveSpawners.Clear();
        }

        private void OnEnable()
        {
            ActiveSpawners.Add(this);
        }

        private void OnDisable()
        {
            ActiveSpawners.Remove(this);
        }

        /// <summary>Host only: puts a fresh set of materials on the map (every loaded scene).</summary>
        public static void RestockAll()
        {
            RestockScene(null);
        }

        /// <summary>Host only: restocks the spawners of one scene, or of every scene if the name is null.</summary>
        public static void RestockScene(string sceneName)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                return;
            }

            foreach (MaterialSpawner spawner in ActiveSpawners.ToArray())
            {
                if (sceneName == null || spawner.gameObject.scene.name == sceneName)
                {
                    spawner.Restock();
                }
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
