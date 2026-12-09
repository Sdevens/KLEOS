using System.Collections.Generic;
using SurvivalGame.Combat;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.AI
{
    /// <summary>
    /// Keeps a number of mobs alive around itself. Place it in the scene; only the host spawns.
    /// </summary>
    public class MobSpawner : MonoBehaviour
    {
        private const int SpawnTries = 12;

        [SerializeField] private MobBrain _mobPrefab;
        [Tooltip("Mobs kept alive at difficulty 1.")]
        [SerializeField, Min(0)] private int _maxAlive = 3;
        [SerializeField, Min(0f)] private float _radius = 8f;
        [Tooltip("Time after a death before its replacement appears, in seconds.")]
        [SerializeField, Min(0f)] private float _respawnDelay = 15f;
        [Tooltip("Mobs never appear closer than this to a player, in meters.")]
        [SerializeField, Min(0f)] private float _minPlayerDistance = 10f;

        [Header("Difficulty")]
        [Tooltip("Multiplies mob health, mob damage and how many are kept alive.")]
        [SerializeField, Min(0.1f)] private float _difficulty = 1f;

        private readonly List<MobHitTarget> _alive = new List<MobHitTarget>();

        // When each missing mob may come back.
        private readonly List<float> _waiting = new List<float>();

        private static readonly List<MobSpawner> ActiveSpawners = new List<MobSpawner>();

        private bool _wasRunning;

        public static IReadOnlyList<MobSpawner> All => ActiveSpawners;

        /// <summary>Host only: while true no spawner makes new mobs, for example between rounds.</summary>
        public static bool Paused { get; set; }

        /// <summary>Applies to mobs spawned from now on. Solo mode and later stages can raise it.</summary>
        public float Difficulty
        {
            get => _difficulty;
            set => _difficulty = Mathf.Max(0.1f, value);
        }

        private int TargetCount => Mathf.RoundToInt(_maxAlive * _difficulty);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Paused = false;
        }

        private void OnEnable()
        {
            ActiveSpawners.Add(this);
        }

        private void OnDisable()
        {
            ActiveSpawners.Remove(this);
        }

        /// <summary>Host only: forgets its mobs, so a fresh set appears.</summary>
        public void Restart()
        {
            _alive.Clear();
            _waiting.Clear();
        }

        /// <summary>Host only: creates one of this spawner's mobs at a point.</summary>
        public MobBrain SpawnMob(Vector3 position, Quaternion facing)
        {
            MobBrain mob = Instantiate(_mobPrefab, position, facing);
            mob.GetComponent<Health>().ScaleMax(_difficulty);
            mob.GetComponent<MobMelee>().SetDamageScale(_difficulty);
            mob.NetworkObject.Spawn(true);
            return mob;
        }

        private void Update()
        {
            NetworkManager network = NetworkManager.Singleton;
            bool isRunning = network != null && network.IsListening && network.IsServer;
            if (!isRunning)
            {
                if (_wasRunning)
                {
                    _alive.Clear();
                    _waiting.Clear();
                    _wasRunning = false;
                }

                return;
            }

            _wasRunning = true;
            if (Paused)
            {
                return;
            }

            RemoveTheDead();
            Refill();
        }

        private void RemoveTheDead()
        {
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                if (_alive[i] == null || _alive[i].Health.IsDead)
                {
                    _alive.RemoveAt(i);
                    _waiting.Add(Time.time + _respawnDelay);
                }
            }
        }

        private void Refill()
        {
            // At the start there is nobody to wait for, so everyone appears at once.
            for (int missing = TargetCount - _alive.Count - _waiting.Count; missing > 0; missing--)
            {
                _waiting.Add(Time.time);
            }

            for (int i = _waiting.Count - 1; i >= 0 && _alive.Count < TargetCount; i--)
            {
                if (Time.time >= _waiting[i] && TrySpawn())
                {
                    _waiting.RemoveAt(i);
                }
            }
        }

        private bool TrySpawn()
        {
            for (int attempt = 0; attempt < SpawnTries; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * _radius;
                Vector3 point = transform.position + new Vector3(offset.x, 0f, offset.y);
                if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 1f, NavMesh.AllAreas) || IsNearPlayer(hit.position))
                {
                    continue;
                }

                Quaternion facing = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                _alive.Add(SpawnMob(hit.position, facing).GetComponent<MobHitTarget>());
                return true;
            }

            return false;
        }

        private bool IsNearPlayer(Vector3 point)
        {
            foreach (HitTarget target in HitTarget.All)
            {
                if (target is PlayerHitTarget &&
                    (target.LatestPosition - point).sqrMagnitude < _minPlayerDistance * _minPlayerDistance)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, _radius);
        }
    }
}
