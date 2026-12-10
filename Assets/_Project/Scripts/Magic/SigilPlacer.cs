using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Host only: leaves sigils lying in the world. At the start of Trial 1 a few Common sigils are scattered over the
    /// open ground (chests also roll them); at the start of Trial 2 the one Unique sigil (Zeus) is left on a god's
    /// altar in one of the city's temples. Only the host calls this.
    /// </summary>
    public static class SigilPlacer
    {
        private static bool _uniquePlaced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _uniquePlaced = false;
        }

        /// <summary>A new round: the Unique may be placed again.</summary>
        public static void Reset()
        {
            _uniquePlaced = false;
        }

        public static void OnTrialStart(int trial)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                return;
            }

            if (trial == 1)
            {
                ScatterCommons();
            }
            else if (trial == 2 && !_uniquePlaced)
            {
                PlaceUnique(God.Zeus);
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

        private static void ScatterCommons()
        {
            if (!TryGetContext(out ItemPickup prefab, out ItemDatabase database))
            {
                return;
            }

            List<ItemDefinition> commons = new List<ItemDefinition>();
            foreach (ItemDefinition item in database.Items)
            {
                if (item != null && item.IsSigil && item.SigilClass == SigilClass.Common)
                {
                    commons.Add(item);
                }
            }

            List<SpawnZone> zones = new List<SpawnZone>();
            foreach (SpawnZone zone in SpawnZone.All)
            {
                if (zone != null && zone.IsOpen)
                {
                    zones.Add(zone);
                }
            }

            if (commons.Count == 0 || zones.Count == 0)
            {
                return;
            }

            int count = Mathf.Max(6, PlayerIdentity.All.Count * 2);
            for (int i = 0; i < count; i++)
            {
                SpawnZone zone = zones[Random.Range(0, zones.Count)];
                if (zone.TryRandomPoint(out Vector3 point))
                {
                    ItemDefinition item = commons[i % commons.Count];
                    ItemPickup.Place(prefab, new ItemStack(database.GetId(item), 1), point + Vector3.up * 0.3f, false);
                }
            }
        }

        /// <summary>Host only: leaves the Unique sigil of a god on a temple altar in the city (or a random open spot).</summary>
        public static bool PlaceUnique(God god)
        {
            if (!TryGetContext(out ItemPickup prefab, out ItemDatabase database))
            {
                return false;
            }

            ItemDefinition sigil = null;
            foreach (ItemDefinition item in database.Items)
            {
                if (item != null && item.IsSigil && item.God == god)
                {
                    sigil = item;
                }
            }

            if (sigil == null)
            {
                return false;
            }

            Vector3 point = FindAltar();
            ItemPickup.Place(prefab, new ItemStack(database.GetId(sigil), 1), point, false);
            _uniquePlaced = true;
            return true;
        }

        // The base of a temple statue: a notable place that is easy to find once you know to look.
        private static Vector3 FindAltar()
        {
            List<Transform> altars = new List<Transform>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || scene.name != "City")
                {
                    continue;
                }

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (child.name == "Statue Base")
                        {
                            altars.Add(child);
                        }
                    }
                }
            }

            if (altars.Count > 0)
            {
                Transform altar = altars[Random.Range(0, altars.Count)];
                return altar.position + altar.right * 1.15f + Vector3.up * (altar.lossyScale.y * 0.5f + 0.6f);
            }

            foreach (SpawnZone zone in SpawnZone.All)
            {
                if (zone != null && zone.IsOpen && zone.TryRandomPoint(out Vector3 point))
                {
                    return point + Vector3.up * 0.3f;
                }
            }

            return Vector3.up;
        }
    }
}
