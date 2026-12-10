using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// Keeps hostile mobs in the map's zones. The host decides how many there should be (a
    /// number per player in the match), shares them between the zones by density, and brings a
    /// mob back only when its slot has been empty long enough and nobody is close to it.
    /// Satyrs are not handled here; see SatyrSpawner.
    /// </summary>
    public class MobSpawnManager : MonoBehaviour
    {
        private class Slot
        {
            public SpawnZone Zone;
            public Vector3 Point;
            public MobBrain Mob;
            public Health Health;
            public float DiedAt = -1f;
            public bool Retired;
            public bool HadMob;
        }

        [Header("How many")]
        [Tooltip("Hostile mobs kept alive for each player or bot in the match.")]
        [SerializeField, Min(0f)] private float _mobsPerPlayer = 3f;
        [Tooltip("At least this many hostile mobs, however few players there are.")]
        [SerializeField, Min(0)] private int _minTotal = 2;

        [Header("Coming back")]
        [Tooltip("A slot can only refill this long after its mob died, in seconds.")]
        [SerializeField, Min(0f)] private float _respawnDelay = 90f;
        [Tooltip("...and only when no player or bot is closer than this to the spawn point, in meters.")]
        [SerializeField, Min(0f)] private float _playerClearance = 50f;

        [Header("Difficulty")]
        [Tooltip("Multiplies mob health and damage.")]
        [SerializeField, Min(0.1f)] private float _difficulty = 1f;
        [Tooltip("How often the counts are checked, in seconds.")]
        [SerializeField, Min(0.1f)] private float _checkInterval = 1f;

        private readonly List<Slot> _slots = new List<Slot>();
        private float _nextCheck;
        private bool _wasRunning;

        public static MobSpawnManager Instance { get; private set; }

        public float Difficulty
        {
            get => _difficulty;
            set => _difficulty = Mathf.Max(0.1f, value);
        }

        /// <summary>Hostile mobs wanted right now.</summary>
        public int TargetTotal
        {
            get
            {
                // A solo run's last trial is the boss alone.
                if (SoloDirector.BossFightOnly)
                {
                    return 0;
                }

                int players = Mathf.Max(1, PlayerIdentity.All.Count);
                return Mathf.Max(_minTotal, Mathf.RoundToInt(_mobsPerPlayer * players * _difficulty * SoloDirector.MobCountScale));
            }
        }

        public int SlotCount => _slots.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void OnEnable()
        {
            Instance = this;
        }

        private void OnDisable()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>Host only: forgets every slot, so a fresh set fills in. Mobs themselves are removed by the match.</summary>
        public void Restart()
        {
            _slots.Clear();
            _nextCheck = 0f;
        }

        /// <summary>Host only: creates one mob at a point.</summary>
        public MobBrain SpawnMob(MobBrain prefab, Vector3 position, Quaternion facing, float toughness = 1f)
        {
            MobBrain mob = Instantiate(prefab, position, facing);
            mob.GetComponent<Health>().ScaleMax(_difficulty * toughness);
            mob.GetComponent<MobMelee>().SetDamageScale(_difficulty * toughness);
            mob.NetworkObject.Spawn(true);
            return mob;
        }

        /// <summary>A prefab for the developer tools: the first hostile mob any zone allows.</summary>
        public MobBrain AnyMobPrefab()
        {
            foreach (SpawnZone zone in SpawnZone.All)
            {
                MobBrain prefab = zone.IsOpen ? zone.PickMob() : null;
                if (prefab != null)
                {
                    return prefab;
                }
            }

            return null;
        }

        private void Update()
        {
            NetworkManager network = NetworkManager.Singleton;
            bool isRunning = network != null && network.IsListening && network.IsServer;
            if (!isRunning)
            {
                if (_wasRunning)
                {
                    _slots.Clear();
                    _wasRunning = false;
                }

                return;
            }

            _wasRunning = true;
            if (MobSpawner.Paused || Time.time < _nextCheck)
            {
                return;
            }

            _nextCheck = Time.time + _checkInterval;
            Rebalance();
            foreach (Slot slot in _slots.ToArray())
            {
                UpdateSlot(slot);
            }
        }

        // Adds or retires slots so each zone has its share of the total.
        private void Rebalance()
        {
            List<SpawnZone> zones = new List<SpawnZone>();
            float totalDensity = 0f;
            foreach (SpawnZone zone in SpawnZone.All)
            {
                if (zone.HasMobs && zone.Density > 0f && zone.IsOpen && zone.TouchesOpenArea())
                {
                    zones.Add(zone);
                    totalDensity += zone.Density;
                }
            }

            if (zones.Count == 0)
            {
                return;
            }

            // Largest remainder: whole shares first, then the biggest leftovers get the spare ones.
            int total = TargetTotal;
            int[] wanted = new int[zones.Count];
            float[] remainder = new float[zones.Count];
            int given = 0;
            for (int i = 0; i < zones.Count; i++)
            {
                float exact = total * zones[i].Density / totalDensity;
                wanted[i] = Mathf.FloorToInt(exact);
                remainder[i] = exact - wanted[i];
                given += wanted[i];
            }

            for (; given < total; given++)
            {
                int best = 0;
                for (int i = 1; i < zones.Count; i++)
                {
                    if (remainder[i] > remainder[best])
                    {
                        best = i;
                    }
                }

                wanted[best]++;
                remainder[best] = -1f;
            }

            for (int i = 0; i < zones.Count; i++)
            {
                int have = 0;
                foreach (Slot slot in _slots)
                {
                    if (slot.Zone == zones[i] && !slot.Retired)
                    {
                        have++;
                    }
                }

                for (; have < wanted[i]; have++)
                {
                    if (zones[i].TryRandomPoint(out Vector3 point))
                    {
                        _slots.Add(new Slot { Zone = zones[i], Point = point });
                    }
                }

                for (; have > wanted[i]; have--)
                {
                    RetireOne(zones[i]);
                }
            }
        }

        // Prefers an empty slot; otherwise the mob living there simply isn't replaced when it dies.
        private void RetireOne(SpawnZone zone)
        {
            Slot choice = null;
            foreach (Slot slot in _slots)
            {
                if (slot.Zone == zone && !slot.Retired && (choice == null || slot.Mob == null))
                {
                    choice = slot;
                }
            }

            if (choice != null)
            {
                choice.Retired = true;
            }
        }

        private void UpdateSlot(Slot slot)
        {
            // Its zone was unloaded with its scene.
            if (slot.Zone == null)
            {
                _slots.Remove(slot);
                return;
            }

            if (slot.Mob != null && !slot.Health.IsDead)
            {
                return;
            }

            // The mob is gone or dead: the delay counts from the moment it was first noticed.
            if (slot.HadMob && slot.DiedAt < 0f)
            {
                slot.DiedAt = Time.time;
            }

            if (slot.Retired)
            {
                _slots.Remove(slot);
                return;
            }

            // A slot that never held a mob has nothing to wait for.
            bool waited = !slot.HadMob || Time.time - slot.DiedAt >= _respawnDelay;
            if (!waited || IsAnyoneNear(slot.Point))
            {
                return;
            }

            MobBrain prefab = slot.Zone.PickMob();
            if (prefab == null)
            {
                return;
            }

            // Solo runs swap in the harder kinds and scale toughness with the trial.
            prefab = SoloDirector.PickMob(prefab);
            slot.Mob = SpawnMob(prefab, slot.Point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                slot.Zone.Toughness * SoloDirector.MobToughnessScale);
            slot.Health = slot.Mob.GetComponent<Health>();
            slot.HadMob = true;
            slot.DiedAt = -1f;
        }

        private bool IsAnyoneNear(Vector3 point)
        {
            float limit = _playerClearance * _playerClearance;
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.Parts.Health.IsDead)
                {
                    continue;
                }

                Vector3 offset = player.Parts.HitTarget.LatestPosition - point;
                if (offset.sqrMagnitude < limit)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
