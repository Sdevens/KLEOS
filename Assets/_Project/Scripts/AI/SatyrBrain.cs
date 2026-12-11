using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.AI
{
    /// <summary>
    /// A satyr: shy and harmless. It loiters near its Magic Source until a player or bot comes
    /// close or looks straight at it, then runs away fast and disappears once nobody can see it.
    /// It never attacks and cannot be hurt, and once gone it does not come back that match.
    /// It all runs on the host; other computers only receive the position.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class SatyrBrain : NetworkBehaviour
    {
        [Header("What scares it (meters)")]
        [Tooltip("Anyone this close sends it running.")]
        [SerializeField, Min(0f)] private float _fleeRange = 40f;
        [Tooltip("Anyone looking at it from this far sends it running.")]
        [SerializeField, Min(0f)] private float _lookRange = 70f;
        [Tooltip("How far off the line of sight someone can look and still count as looking at it, in degrees.")]
        [SerializeField, Range(1f, 60f)] private float _lookAngle = 14f;
        [SerializeField, Min(0f)] private float _eyeHeight = 1.6f;
        [Tooltip("What blocks sight.")]
        [SerializeField] private LayerMask _sightMask = 1;

        [Header("Moving")]
        [SerializeField, Min(0f)] private float _wanderSpeed = 1.2f;
        [Tooltip("Players sprint at 7, so nobody catches it.")]
        [SerializeField, Min(0f)] private float _fleeSpeed = 14f;
        [Tooltip("How far from its Magic Source it wanders, in meters.")]
        [SerializeField, Min(0f)] private float _wanderRadius = 4f;
        [SerializeField, Min(0f)] private float _wanderPause = 3f;
        [SerializeField, Min(0.05f)] private float _thinkInterval = 0.2f;

        [Header("Disappearing")]
        [Tooltip("It never vanishes before it has run this long, in seconds.")]
        [SerializeField, Min(0f)] private float _minFleeTime = 1.5f;
        [Tooltip("Further than this from everyone counts as out of sight, in meters.")]
        [SerializeField, Min(0f)] private float _outOfSightDistance = 90f;
        [Tooltip("Gives up and vanishes after running this long, in seconds.")]
        [SerializeField, Min(1f)] private float _maxFleeTime = 25f;

        private NavMeshAgent _agent;
        private Vector3 _home;
        private bool _hasHome;
        private bool _isFleeing;
        private float _fleeStart;
        private float _nextThink;
        private float _nextWander;
        private float _nextFleePath;

        public bool IsFleeing => _isFleeing;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            if (GetComponent<MobLook>() == null)
            {
                gameObject.AddComponent<MobLook>();
            }
        }

        /// <summary>Host only, before spawning: the Magic Source it stays near.</summary>
        public void SetHome(Vector3 source)
        {
            _home = source;
            _hasHome = true;
        }

        public override void OnNetworkSpawn()
        {
            // Only the host navigates. Elsewhere the agent would fight the copied position.
            _agent.enabled = IsServer;
            if (!_hasHome)
            {
                _home = transform.position;
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || !_agent.isOnNavMesh)
            {
                return;
            }

            if (Time.time >= _nextThink)
            {
                _nextThink = Time.time + _thinkInterval;
                if (!_isFleeing && FindScarer(out _))
                {
                    _isFleeing = true;
                    _fleeStart = Time.time;
                    _nextFleePath = 0f;
                }
            }

            if (_isFleeing)
            {
                Flee();
            }
            else
            {
                Wander();
            }
        }

        private void Wander()
        {
            _agent.speed = _wanderSpeed;
            if (Time.time < _nextWander || _agent.pathPending || _agent.remainingDistance > 0.2f)
            {
                return;
            }

            _nextWander = Time.time + _wanderPause * Random.Range(0.5f, 1.5f);
            Vector2 offset = Random.insideUnitCircle * _wanderRadius;
            Vector3 point = _home + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
            }
        }

        private void Flee()
        {
            _agent.speed = _fleeSpeed;
            _agent.acceleration = 40f;

            float running = Time.time - _fleeStart;
            if (running >= _maxFleeTime || running >= _minFleeTime && IsUnseen())
            {
                NetworkObject.Despawn();
                return;
            }

            if (Time.time < _nextFleePath && !(_agent.remainingDistance < 2f && !_agent.pathPending))
            {
                return;
            }

            _nextFleePath = Time.time + 1f;
            Vector3 from = transform.position;
            if (FindScarer(out Vector3 scarer))
            {
                from = scarer;
            }

            // Straight away from whoever scared it, with a little wobble so it doesn't run into a corner.
            Vector3 away = transform.position - from;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
            away = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away;
            Vector3 goal = transform.position + away * Random.Range(30f, 45f);
            if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 15f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
            }
        }

        // True if someone is close, or looking right at it.
        private bool FindScarer(out Vector3 position)
        {
            Vector3 chest = transform.position + Vector3.up * 0.8f;
            float best = float.MaxValue;
            bool found = false;
            position = transform.position;

            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.Parts.Health.IsDead)
                {
                    continue;
                }

                Vector3 feet = player.Parts.HitTarget.LatestPosition;
                Vector3 flat = transform.position - feet;
                flat.y = 0f;
                float distance = flat.magnitude;

                bool isClose = distance <= _fleeRange;
                bool isLooking = !isClose && distance <= _lookRange && IsLookingAt(player, flat, feet, chest);
                if ((isClose || isLooking) && distance < best)
                {
                    best = distance;
                    position = feet;
                    found = true;
                }
            }

            return found;
        }

        private bool IsLookingAt(PlayerIdentity player, Vector3 flatToSatyr, Vector3 feet, Vector3 chest)
        {
            Vector3 facing = player.Parts.HitTarget.LatestRotation * Vector3.forward;
            facing.y = 0f;
            return Vector3.Angle(facing, flatToSatyr) <= _lookAngle &&
                !Physics.Linecast(feet + Vector3.up * _eyeHeight, chest, _sightMask, QueryTriggerInteraction.Ignore);
        }

        // Nobody alive has it in view: too far, or something solid in between.
        private bool IsUnseen()
        {
            Vector3 chest = transform.position + Vector3.up * 0.8f;
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.Parts.Health.IsDead)
                {
                    continue;
                }

                Vector3 eyes = player.Parts.HitTarget.LatestPosition + Vector3.up * _eyeHeight;
                if ((eyes - chest).magnitude <= _outOfSightDistance &&
                    !Physics.Linecast(eyes, chest, _sightMask, QueryTriggerInteraction.Ignore))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
