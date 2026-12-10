using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Loot;
using SurvivalGame.Player;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Host only: puts sigils into the world. Spell sigils are earned at the god challenges (<see cref="GodChallenge"/>
    /// calls <see cref="Give"/>) or bought from merchants; nothing is scattered at random any more. The passive
    /// blessings (Heracles, Atalanta, Asclepius, Hecate) wait in the hidden grottos and at landmarks: at the start of
    /// Trial 1 a few lie in grottos and at sights in the open sections, and at the start of Trial 2 a few more at the
    /// city's districts.
    /// </summary>
    public static class SigilPlacer
    {
        private static readonly God[] Passives = { God.Heracles, God.Atalanta, God.Asclepius, God.Hecate };

        // Passive sigils left in the Outskirts at Trial 1: at least this many, or one per character.
        private const int OutskirtsMinimum = 4;
        private const int CityCount = 2;

        private static int _passiveTurn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _passiveTurn = 0;
        }

        /// <summary>A new round.</summary>
        public static void Reset()
        {
            _passiveTurn = Random.Range(0, Passives.Length);
        }

        public static void OnTrialStart(int trial)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                return;
            }

            if (trial == 1)
            {
                PlacePassives(Mathf.Max(OutskirtsMinimum, PlayerIdentity.All.Count), LandmarkKind.Secret, LandmarkKind.Sight);
            }
            else if (trial == 2)
            {
                PlacePassives(CityCount, LandmarkKind.District, LandmarkKind.District);
            }
        }

        private static bool TryGetContext(out ItemPickup prefab, out ItemDatabase database)
        {
            prefab = null;
            database = null;
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                if (inventory != null && inventory.PickupPrefab != null)
                {
                    prefab = inventory.PickupPrefab;
                    database = inventory.Database;
                    return true;
                }
            }

            return false;
        }

        /// <summary>The sigil item of a god, or null.</summary>
        public static ItemDefinition FindSigil(God god)
        {
            if (!TryGetContext(out _, out ItemDatabase database))
            {
                return null;
            }

            foreach (ItemDefinition item in database.Items)
            {
                if (item != null && item.IsSigil && item.God == god)
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>Host only: leaves a god's sigil lying at a point (a challenge's reward). False if it is unknown.</summary>
        public static bool Give(God god, Vector3 point)
        {
            ItemDefinition sigil = FindSigil(god);
            if (sigil == null || !TryGetContext(out ItemPickup prefab, out ItemDatabase database))
            {
                return false;
            }

            ItemPickup.Place(prefab, new ItemStack(database.GetId(sigil), 1), point, false);
            return true;
        }

        // Grottos (by their chest, deep inside) first, then the other kind of landmark; open sections only.
        private static void PlacePassives(int count, LandmarkKind first, LandmarkKind second)
        {
            List<Vector3> spots = new List<Vector3>();
            List<Vector3> extra = new List<Vector3>();
            foreach (Landmark landmark in Landmark.All)
            {
                if (landmark == null || (landmark.Kind != first && landmark.Kind != second) ||
                    !MapSections.IsOpen(landmark.transform.position) || !TryFindSpot(landmark, out Vector3 spot))
                {
                    continue;
                }

                (landmark.Kind == first ? spots : extra).Add(spot);
            }

            Shuffle(spots);
            Shuffle(extra);
            spots.AddRange(extra);
            for (int i = 0; i < count && i < spots.Count; i++)
            {
                God god = Passives[_passiveTurn % Passives.Length];
                _passiveTurn++;
                Give(god, spots[i] + Vector3.up * 0.3f);
            }
        }

        private static bool TryFindSpot(Landmark landmark, out Vector3 spot)
        {
            // A grotto keeps its treasure beside its chest.
            if (landmark.Kind == LandmarkKind.Secret)
            {
                foreach (LootChest chest in LootChest.All)
                {
                    if (chest != null && landmark.Contains(chest.transform.position) &&
                        NavMesh.SamplePosition(chest.transform.position + chest.transform.forward * 1.2f, out NavMeshHit near, 3f, NavMesh.AllAreas))
                    {
                        spot = near.position;
                        return true;
                    }
                }
            }

            if (NavMesh.SamplePosition(landmark.transform.position, out NavMeshHit hit, 14f, NavMesh.AllAreas))
            {
                spot = hit.position;
                return true;
            }

            spot = Vector3.zero;
            return false;
        }

        private static void Shuffle(List<Vector3> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
