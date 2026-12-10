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

        // Loose blessings keep this far from any challenge's place and from each other.
        private const float ClearOfChallenges = 40f;
        private const float ClearOfEachOther = 25f;

        private static readonly List<Vector3> Placed = new List<Vector3>();
        private static int _passiveTurn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _passiveTurn = 0;
            Placed.Clear();
        }

        /// <summary>True when a loose blessing was placed within `radius` of the point this round.</summary>
        public static bool IsNearPlaced(Vector3 point, float radius)
        {
            foreach (Vector3 spot in Placed)
            {
                Vector3 d = spot - point;
                d.y = 0f;
                if (d.sqrMagnitude < radius * radius)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A new round.</summary>
        public static void Reset()
        {
            _passiveTurn = Random.Range(0, Passives.Length);
            Placed.Clear();
        }

        public static void OnTrialStart(int trial)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                return;
            }

            // Challenges claim their places first (the owl's perch included); blessings then keep clear of them.
            if (ChallengeManager.Instance != null)
            {
                ChallengeManager.Instance.ServerOpenForTrial();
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
            int given = 0;
            for (int i = 0; given < count && i < spots.Count; i++)
            {
                if (IsNearPlaced(spots[i], ClearOfEachOther))
                {
                    continue;
                }

                given++;
                Placed.Add(spots[i]);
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
                        NavMesh.SamplePosition(chest.transform.position + chest.transform.forward * 1.2f, out NavMeshHit near, 3f, NavMesh.AllAreas) &&
                        IsClear(near.position))
                    {
                        spot = near.position;
                        return true;
                    }
                }
            }

            // The middle first, then a ring round it: districts and sights hold challenges, so the blessing moves aside.
            for (int i = 0; i <= 8; i++)
            {
                Vector3 guess = landmark.transform.position;
                if (i > 0)
                {
                    guess += Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * Mathf.Max(landmark.Radius * 0.7f, ClearOfChallenges);
                }

                if (NavMesh.SamplePosition(guess, out NavMeshHit hit, 14f, NavMesh.AllAreas) && IsClear(hit.position))
                {
                    spot = hit.position;
                    return true;
                }
            }

            spot = Vector3.zero;
            return false;
        }

        private static bool IsClear(Vector3 point)
        {
            return !ChallengeManager.IsNearChallenge(point, ClearOfChallenges) && !IsNearPlaced(point, ClearOfEachOther);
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
