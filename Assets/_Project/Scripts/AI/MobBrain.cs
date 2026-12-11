using System;
using SurvivalGame.Combat;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.AI
{
    /// <summary>
    /// A melee mob's decisions: wander, spot a player, chase, attack, get staggered, die.
    /// It all runs on the host. Other computers only receive the position and which state the
    /// mob is in.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(MobMelee))]
    public class MobBrain : NetworkBehaviour
    {
        [Header("Senses (meters)")]
        [SerializeField, Min(0f)] private float _detectionRange = 20f;
        [Tooltip("A chase is abandoned when the target gets this far away.")]
        [SerializeField, Min(0f)] private float _giveUpRange = 35f;
        [Tooltip("While chasing, another player must be this much closer to steal its attention.")]
        [SerializeField, Min(0f)] private float _retargetMargin = 3f;
        [SerializeField, Min(0f)] private float _eyeHeight = 1.6f;
        [Tooltip("What blocks its sight.")]
        [SerializeField] private LayerMask _sightMask = 1;
        [Tooltip("How often it looks around, in seconds.")]
        [SerializeField, Min(0.02f)] private float _thinkInterval = 0.2f;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float _wanderSpeed = 1.5f;
        [Tooltip("Players walk at 4 and sprint at 7, so a sprint gets away.")]
        [SerializeField, Min(0f)] private float _chaseSpeed = 5f;
        [Tooltip("Speed share while standing in Poseidon's puddle (1 = not slowed).")]
        [SerializeField, Range(0.1f, 1f)] private float _puddleSlow = 0.4f;
        [SerializeField, Min(0f)] private float _turnSpeed = 420f;
        [SerializeField, Min(0f)] private float _wanderRadius = 6f;
        [Tooltip("Average rest between wanders, in seconds.")]
        [SerializeField, Min(0f)] private float _wanderPause = 3f;
        [Tooltip("How quickly knockback fades. Higher means shorter slides.")]
        [SerializeField, Min(0.1f)] private float _knockbackFriction = 25f;

        [Header("Fighting")]
        [Tooltip("Starts an attack when the target is this close, in meters.")]
        [SerializeField, Min(0f)] private float _attackStartRange = 2f;
        [SerializeField, Min(0f)] private float _attackCooldown = 0.8f;
        [SerializeField, Min(0f)] private float _heavyStagger = 0.9f;
        [SerializeField, Min(0f)] private float _parryStagger = 1.2f;
        [Tooltip("It stops turning to follow you this far through the wind-up, so a late sidestep works.")]
        [SerializeField, Range(0f, 1f)] private float _aimLockPoint = 0.7f;

        [Header("Hit and run (Harpy)")]
        [Tooltip("After a swing it backs away for this long before coming again. 0: it stays and fights.")]
        [SerializeField, Min(0f)] private float _retreatSeconds;

        [Header("Death")]
        [Tooltip("How long the body stays, in seconds.")]
        [SerializeField, Min(0f)] private float _corpseTime = 5f;

        private readonly NetworkVariable<MobState> _state = new NetworkVariable<MobState>();

        private NavMeshAgent _agent;
        private CapsuleCollider _collider;
        private Health _health;
        private MobMelee _melee;
        private HitTarget _target;
        private Vector3 _home;
        private Vector3 _push;
        private float _stateStart;
        private float _elapsed;
        private float _staggerDuration;
        private float _nextThink;
        private float _nextWander;
        private float _nextAttack;
        private float _retreatUntil;
        private bool _external;

        /// <summary>Raised on every computer when the state changes.</summary>
        public event Action StateChanged;

        public MobState State => _state.Value;

        /// <summary>
        /// Host only: something else (the Minotaur) does the thinking. The brain keeps the state, death and
        /// corpse handling, and ignores everything else.
        /// </summary>
        public bool ExternalControl
        {
            get => _external;
            set => _external = value;
        }

        /// <summary>Host only: who it is chasing or attacking, or null.</summary>
        public HitTarget Target => _target;

        /// <summary>Seconds since this computer saw the current state begin.</summary>
        public float StateTime => Time.time - _stateStart;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _collider = GetComponent<CapsuleCollider>();
            _health = GetComponent<Health>();
            _melee = GetComponent<MobMelee>();
        }

        public override void OnNetworkSpawn()
        {
            // Only the host navigates. Elsewhere the agent would fight the copied position.
            _agent.enabled = IsServer;
            _home = transform.position;
            _state.OnValueChanged += HandleStateChanged;
            HandleStateChanged(_state.Value, _state.Value);
        }

        public override void OnNetworkDespawn()
        {
            _state.OnValueChanged -= HandleStateChanged;
        }

        private void HandleStateChanged(MobState previous, MobState current)
        {
            _stateStart = Time.time;

            // Others can walk over a body.
            _collider.enabled = current != MobState.Dead;
            StateChanged?.Invoke();
        }

        private float _slowedUntil;

        private float SlowShare => Time.time < _slowedUntil ? _puddleSlow : 1f;

        /// <summary>Host only: wading through Poseidon's puddle. Call every tick while inside; it lets go a moment after.</summary>
        public void Wade(float seconds)
        {
            _slowedUntil = Mathf.Max(_slowedUntil, Time.time + seconds);
        }

        /// <summary>Host only: interrupts whatever it was doing.</summary>
        public void Stagger(float duration)
        {
            if (!IsServer || _health.IsDead)
            {
                return;
            }

            if (_external)
            {
                MinotaurBoss boss = GetComponent<MinotaurBoss>();
                if (boss != null)
                {
                    boss.OnExternalStagger();
                }

                return;
            }

            _staggerDuration = duration;
            Enter(MobState.Stagger);

            // Being staggered again restarts the wobble's timer.
            _elapsed = 0f;
        }

        /// <summary>Host only: staggered by a heavy attack.</summary>
        public void StaggerFromHeavy()
        {
            Stagger(_heavyStagger);
        }

        /// <summary>Host only: knockback that fades out.</summary>
        public void Push(Vector3 velocity)
        {
            if (_external)
            {
                return;
            }

            _push = velocity;
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            if (_health.IsDead)
            {
                UpdateDead();
                return;
            }

            if (_external)
            {
                return;
            }

            // Spawned somewhere with no navigation mesh.
            if (!_agent.isOnNavMesh)
            {
                return;
            }

            if (_push != Vector3.zero)
            {
                _agent.Move(_push * Time.deltaTime);
                _push = Vector3.MoveTowards(_push, Vector3.zero, _knockbackFriction * Time.deltaTime);
            }

            float previous = _elapsed;
            _elapsed += Time.deltaTime;

            switch (State)
            {
                case MobState.Idle:
                    UpdateIdle();
                    break;
                case MobState.Chase:
                    UpdateChase();
                    break;
                case MobState.Attack:
                    UpdateAttack(previous);
                    break;
                case MobState.Stagger:
                    if (_elapsed >= _staggerDuration)
                    {
                        Enter(_target != null ? MobState.Chase : MobState.Idle);
                    }

                    break;
            }
        }

        private void Enter(MobState state)
        {
            _elapsed = 0f;
            _state.Value = state;

            bool canMove = state == MobState.Idle || state == MobState.Chase;
            if (_agent.isOnNavMesh)
            {
                _agent.isStopped = !canMove;
                if (!canMove)
                {
                    _agent.velocity = Vector3.zero;
                }
            }
        }

        private void UpdateIdle()
        {
            if (ShouldThink())
            {
                _target = FindTarget(_detectionRange);
                if (_target != null)
                {
                    Enter(MobState.Chase);
                    return;
                }
            }

            _agent.speed = _wanderSpeed * SlowShare;
            _agent.stoppingDistance = 0f;
            if (Time.time < _nextWander || _agent.pathPending || _agent.remainingDistance > 0.2f)
            {
                return;
            }

            _nextWander = Time.time + _wanderPause * UnityEngine.Random.Range(0.5f, 1.5f);
            Vector2 offset = UnityEngine.Random.insideUnitCircle * _wanderRadius;
            Vector3 point = _home + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
            }
        }

        private void UpdateChase()
        {
            bool retreating = Time.time < _retreatUntil;
            if (ShouldThink())
            {
                Retarget();
                if (_target == null)
                {
                    _agent.stoppingDistance = 0f;
                    _agent.SetDestination(_home);
                    Enter(MobState.Idle);
                    return;
                }

                if (retreating)
                {
                    BackAway();
                }
                else
                {
                    _agent.SetDestination(_target.LatestPosition);
                }
            }

            if (retreating)
            {
                _agent.speed = _chaseSpeed * SlowShare;
                _agent.stoppingDistance = 0f;
                return;
            }

            if (_target == null)
            {
                return;
            }

            _agent.speed = _chaseSpeed * SlowShare;
            _agent.stoppingDistance = _attackStartRange * 0.8f;

            Vector3 toTarget = _target.LatestPosition - transform.position;
            if (!IsInAttackRange(toTarget))
            {
                return;
            }

            float angle = TurnTowards(toTarget);
            if (angle < 30f && Time.time >= _nextAttack && Health.DamageEnabled)
            {
                Enter(MobState.Attack);
                _melee.BeginSwing();
            }
        }

        private void UpdateAttack(float previous)
        {
            if (_target != null && _elapsed < _melee.Windup * _aimLockPoint)
            {
                TurnTowards(_target.LatestPosition - transform.position);
            }

            if (_melee.Swing(previous, _elapsed))
            {
                _nextAttack = Time.time + _parryStagger + _attackCooldown;
                Stagger(_parryStagger);
                return;
            }

            if (_elapsed >= _melee.Duration)
            {
                _nextAttack = Time.time + _attackCooldown;
                _retreatUntil = _retreatSeconds > 0f ? Time.time + _retreatSeconds : 0f;
                Enter(MobState.Chase);
            }
        }

        // Runs away from the target for a moment, a little off to one side.
        private void BackAway()
        {
            Vector3 away = transform.position - _target.LatestPosition;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
            Vector3 spot = transform.position + away * 10f + Vector3.Cross(Vector3.up, away) * UnityEngine.Random.Range(-5f, 5f);
            if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
            }
        }

        private void UpdateDead()
        {
            if (State != MobState.Dead)
            {
                Enter(MobState.Dead);
                _agent.enabled = false;
            }

            _elapsed += Time.deltaTime;
            if (_elapsed >= _corpseTime)
            {
                NetworkObject.Despawn();
            }
        }

        private bool ShouldThink()
        {
            if (Time.time < _nextThink)
            {
                return false;
            }

            _nextThink = Time.time + _thinkInterval;
            return true;
        }

        // Keeps the current target unless it is gone, or someone else is clearly closer.
        private void Retarget()
        {
            HitTarget nearest = FindTarget(_detectionRange);
            bool isLost = _target == null || !_target.IsSpawned || _target.Health.IsDead ||
                Distance(_target) > _giveUpRange;

            if (isLost)
            {
                _target = nearest;
            }
            else if (nearest != null && nearest != _target &&
                Distance(nearest) < Distance(_target) - _retargetMargin)
            {
                _target = nearest;
            }
        }

        // The closest living player within range that it can actually see.
        private HitTarget FindTarget(float range)
        {
            HitTarget best = null;
            float bestDistance = range;

            foreach (HitTarget candidate in HitTarget.All)
            {
                if (!(candidate is PlayerHitTarget) || candidate.Health.IsDead)
                {
                    continue;
                }

                float distance = Distance(candidate);
                if (distance <= bestDistance && CanSee(candidate))
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private float Distance(HitTarget target)
        {
            return Vector3.Distance(transform.position, target.LatestPosition);
        }

        private bool CanSee(HitTarget target)
        {
            Vector3 eyes = transform.position + Vector3.up * _eyeHeight;
            Vector3 head = target.LatestPosition + Vector3.up * (target.Height * 0.8f);
            return !Physics.Linecast(eyes, head, _sightMask, QueryTriggerInteraction.Ignore);
        }

        private bool IsInAttackRange(Vector3 toTarget)
        {
            float height = Mathf.Abs(toTarget.y);
            toTarget.y = 0f;
            return height < 1.5f && toTarget.magnitude <= _attackStartRange;
        }

        // Returns how many degrees are still left to turn.
        private float TurnTowards(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                return 0f;
            }

            Quaternion wanted = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, _turnSpeed * Time.deltaTime);
            return Quaternion.Angle(transform.rotation, wanted);
        }
    }
}
