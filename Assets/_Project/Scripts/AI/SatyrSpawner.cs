using System.Collections.Generic;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.AI
{
    /// <summary>
    /// Host only: places the match's satyrs. Each round it puts a Magic Source at a random spot
    /// in the allowed zones (Forest or Fields) with its satyr beside it. A satyr that has run
    /// away is not replaced; the Magic Source stays.
    /// </summary>
    public class SatyrSpawner : MonoBehaviour
    {
        [SerializeField] private SatyrBrain _satyrPrefab;
        [SerializeField] private MagicSource _sourcePrefab;
        [Tooltip("Satyrs (and Magic Sources) per match.")]
        [SerializeField, Min(0)] private int _count = 1;
        [Tooltip("Not closer than this to the starting armories, in meters.")]
        [SerializeField, Min(0f)] private float _minDistanceFromArmories = 45f;
        [SerializeField, Min(0f)] private float _satyrOffset = 2.5f;

        private readonly List<SpawnZone> _zones = new List<SpawnZone>();
        private readonly List<SatyrBrain> _satyrs = new List<SatyrBrain>();
        private readonly List<MagicSource> _sources = new List<MagicSource>();
        private int _pending;
        private bool _wasRunning;

        public static SatyrSpawner Instance { get; private set; }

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

        /// <summary>Host only: removes this match's satyrs and sources and queues fresh ones.</summary>
        public void Restart()
        {
            foreach (SatyrBrain satyr in _satyrs)
            {
                if (satyr != null && satyr.IsSpawned)
                {
                    satyr.NetworkObject.Despawn();
                }
            }

            foreach (MagicSource source in _sources)
            {
                if (source != null)
                {
                    NetworkObject spawned = source.GetComponent<NetworkObject>();
                    if (spawned.IsSpawned)
                    {
                        spawned.Despawn();
                    }
                }
            }

            _satyrs.Clear();
            _sources.Clear();
            _pending = _count;
        }

        /// <summary>Host only: a Magic Source and its satyr at a chosen spot, for the developer tools.</summary>
        public SatyrBrain SpawnAt(Vector3 point)
        {
            MagicSource source = Instantiate(_sourcePrefab, point, Quaternion.identity);
            source.GetComponent<NetworkObject>().Spawn(true);
            _sources.Add(source);

            Vector3 satyrPoint = point + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * _satyrOffset;
            if (NavMesh.SamplePosition(satyrPoint, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                satyrPoint = hit.position;
            }

            SatyrBrain satyr = Instantiate(_satyrPrefab, satyrPoint, Quaternion.identity);
            satyr.SetHome(point);
            satyr.NetworkObject.Spawn(true);
            _satyrs.Add(satyr);
            return satyr;
        }

        private void Update()
        {
            NetworkManager network = NetworkManager.Singleton;
            bool isRunning = network != null && network.IsListening && network.IsServer;
            if (!isRunning)
            {
                if (_wasRunning)
                {
                    _satyrs.Clear();
                    _sources.Clear();
                    _pending = 0;
                    _wasRunning = false;
                }

                return;
            }

            _wasRunning = true;
            if (_pending > 0 && TryFindSpot(out Vector3 point))
            {
                SpawnAt(point);
                _pending--;
            }
        }

        private bool TryFindSpot(out Vector3 point)
        {
            point = default;
            _zones.Clear();
            foreach (SpawnZone zone in SpawnZone.All)
            {
                if (zone.SatyrsAllowed)
                {
                    _zones.Add(zone);
                }
            }

            if (_zones.Count == 0)
            {
                return false;
            }

            for (int attempt = 0; attempt < 12; attempt++)
            {
                SpawnZone zone = PickZone();
                if (zone.TryRandomPoint(out point) && IsAwayFromArmories(point))
                {
                    return true;
                }
            }

            return false;
        }

        // Bigger zones are more likely.
        private SpawnZone PickZone()
        {
            float total = 0f;
            foreach (SpawnZone zone in _zones)
            {
                total += zone.Size.x * zone.Size.y;
            }

            float roll = Random.value * total;
            foreach (SpawnZone zone in _zones)
            {
                roll -= zone.Size.x * zone.Size.y;
                if (roll <= 0f)
                {
                    return zone;
                }
            }

            return _zones[0];
        }

        private bool IsAwayFromArmories(Vector3 point)
        {
            foreach (Armory armory in Armory.All)
            {
                if ((armory.transform.position - point).magnitude < _minDistanceFromArmories)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
