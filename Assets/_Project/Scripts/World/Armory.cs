using System.Collections.Generic;
using SurvivalGame.Inventory;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// A small ruined stone armory in a corner of the map. Players and bots start inside one.
    /// It holds a chest (the chest object does its own loot), a bow on the wall with a quiver of
    /// arrows beside it, and basic armor on the floor. The host stocks it again each round.
    /// </summary>
    public class Armory : MonoBehaviour
    {
        private static readonly List<Armory> ActiveArmories = new List<Armory>();

        [Tooltip("Where characters start. Their forward direction is the way they face.")]
        [SerializeField] private Transform[] _spawnPoints;

        [Header("Stock")]
        [SerializeField] private ItemPickup _pickupPrefab;
        [SerializeField] private ItemDatabase _database;
        [SerializeField] private ItemDefinition _bow;
        [SerializeField] private Transform _bowPoint;
        [SerializeField] private ItemDefinition _arrow;
        [SerializeField, Min(1)] private int _arrowCount = 15;
        [Tooltip("Chance that each shelf item (bow, quiver, each armor piece) is there. Ruined armories are half empty.")]
        [SerializeField, Range(0f, 1f)] private float _stockChance = 0.4f;
        [SerializeField] private Transform _quiverPoint;
        [SerializeField] private ItemDefinition[] _armor;
        [SerializeField] private Transform[] _armorPoints;

        public static IReadOnlyList<Armory> All => ActiveArmories;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveArmories.Clear();
        }

        private void OnEnable()
        {
            ActiveArmories.Add(this);

            // A steady order, so seat numbers always map to the same armories on every computer.
            ActiveArmories.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        private void OnDisable()
        {
            ActiveArmories.Remove(this);
        }

        /// <summary>
        /// The start spot for the nth character: armories are used in turn, and once each has one
        /// character the next spot in each is used. False if the map has no armories.
        /// </summary>
        public static bool TryGetSpawn(int index, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (ActiveArmories.Count == 0)
            {
                return false;
            }

            Armory armory = ActiveArmories[index % ActiveArmories.Count];
            if (armory._spawnPoints == null || armory._spawnPoints.Length == 0)
            {
                return false;
            }

            Transform point = armory._spawnPoints[index / ActiveArmories.Count % armory._spawnPoints.Length];
            position = point.position;
            rotation = point.rotation;
            return true;
        }

        /// <summary>Host only: puts the bow, arrows and armor back in every armory.</summary>
        public static void RestockAll()
        {
            foreach (Armory armory in ActiveArmories)
            {
                armory.Restock();
            }
        }

        /// <summary>Host only. Old pickups are removed by the match first.</summary>
        public void Restock()
        {
            if (!NetworkManager.Singleton.IsServer)
            {
                return;
            }

            // An armory in a closed map section stays empty: nobody can reach it this round.
            if (!MapSections.IsOpen(transform.position))
            {
                return;
            }

            if (Random.value < _stockChance)
            {
                Place(_bow, 1, _bowPoint, true);
            }

            if (Random.value < _stockChance)
            {
                Place(_arrow, _arrowCount, _quiverPoint, true);
            }

            for (int i = 0; i < _armor.Length && i < _armorPoints.Length; i++)
            {
                if (Random.value < _stockChance)
                {
                    Place(_armor[i], 1, _armorPoints[i], false);
                }
            }
        }

        private void Place(ItemDefinition item, int count, Transform point, bool interactOnly)
        {
            ushort id = _database.GetId(item);
            if (id != 0)
            {
                // The bow and quiver are taken with E, so a character walking by doesn't scoop up the wall.
                ItemPickup.Place(_pickupPrefab, new ItemStack(id, count), point.position, interactOnly);
            }
        }
    }
}
