using SurvivalGame.Combat;
using SurvivalGame.Trials;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.AI
{
    /// <summary>What the Minotaur is showing right now. Every computer animates and draws warnings from this.</summary>
    public enum BossAction : byte
    {
        None,
        Awaken,
        Cleave,
        CleaveSwing,
        Slam,
        SlamSwing,
        Charge,
        Charging,
        Stunned,
        Roar
    }

    /// <summary>
    /// The Minotaur, boss of a solo run's colosseum. The host decides everything; the rest only see
    /// <see cref="Action"/> and its timing. It has three phases (by health) and a small set of attacks, each with
    /// a long, readable warning (a shape drawn on the floor that fills up) and a long recovery that is the opening
    /// to punish:
    ///   Cleave  a wide arm swing. Block it, parry it (a parry stuns the Minotaur), or step back.
    ///   Slam    an overhead smash on a circle in front of it. Cannot be blocked: leave the circle or dodge.
    ///   Charge  a run along a line fixed during the warning. Sidestep or dodge; if it hits a wall it is stunned.
    /// Phase 2 (66%) adds speed and more slams; phase 3 (33%) roars, calls two Spartoi and chains attacks.
    /// Its body is made by the Spartoi prefab with MobBrain's thinking switched off (<see cref="MobBrain.ExternalControl"/>).
    /// </summary>
    [RequireComponent(typeof(MobBrain))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(NavMeshAgent))]
    public class MinotaurBoss : NetworkBehaviour
    {
        private enum Mode { Waiting, Awaken, Chase, Telegraph, Charging, Recover, Stunned, Roar }

        [Header("Phases")]
        [SerializeField, Range(0.1f, 0.95f)] private float _phase2At = 0.66f;
        [SerializeField, Range(0.05f, 0.9f)] private float _phase3At = 0.33f;
        [SerializeField, Min(0f)] private float _awakenSeconds = 3f;
        [SerializeField, Min(0.5f)] private float _roarSeconds = 2.2f;
        [Tooltip("Damage taken while stunned or recovering from a big attack is multiplied by this.")]
        [SerializeField, Min(1f)] private float _openingMultiplier = 1.5f;

        [Header("Moving")]
        [SerializeField, Min(0.5f)] private float _walkSpeed = 4.4f;
        [Tooltip("Speed multiplier in phase 2 and phase 3.")]
        [SerializeField, Min(1f)] private float _phase2Speed = 1.12f;
        [SerializeField, Min(1f)] private float _phase3Speed = 1.28f;
        [SerializeField, Min(10f)] private float _turnSpeed = 200f;

        [Header("Cleave")]
        [SerializeField, Min(0f)] private float _cleaveDamage = 24f;
        [SerializeField, Min(0.1f)] private float _cleaveWindup = 0.9f;
        [SerializeField, Min(0.1f)] private float _cleaveRecover = 0.9f;
        [SerializeField, Min(1f)] private float _cleaveReach = 4.6f;
        [SerializeField, Range(30f, 360f)] private float _cleaveArc = 140f;

        [Header("Slam")]
        [SerializeField, Min(0f)] private float _slamDamage = 38f;
        [SerializeField, Min(0.1f)] private float _slamWindup = 1.25f;
        [SerializeField, Min(0.1f)] private float _slamRecover = 1.8f;
        [SerializeField, Min(1f)] private float _slamRadius = 4.8f;
        [Tooltip("The circle is centred this far in front of the Minotaur.")]
        [SerializeField, Min(0f)] private float _slamOffset = 3.2f;

        [Header("Charge")]
        [SerializeField, Min(0f)] private float _chargeDamage = 32f;
        [SerializeField, Min(0.1f)] private float _chargeWindup = 1.2f;
        [Tooltip("The line stops following you at this share of the warning, leaving a moment to sidestep.")]
        [SerializeField, Range(0.2f, 0.95f)] private float _chargeLockPoint = 0.6f;
        [SerializeField, Min(1f)] private float _chargeSpeed = 20f;
        [SerializeField, Min(5f)] private float _chargeLength = 45f;
        [SerializeField, Min(0.5f)] private float _chargeWidth = 3.2f;
        [SerializeField, Min(0.1f)] private float _chargeRecover = 1.4f;
        [Tooltip("Stun after running into a wall: the big opening.")]
        [SerializeField, Min(0.1f)] private float _crashStun = 3.4f;
        [Tooltip("It charges only from at least this far away (phase 1 and phase 2+).")]
        [SerializeField, Min(2f)] private float _chargeMinDistance = 10f;
        [SerializeField, Min(2f)] private float _chargeMinDistancePhase2 = 7f;
        [SerializeField, Min(1f)] private float _chargeCooldown = 9f;

        [Header("Breaking its poise")]
        [Tooltip("This many heavy hits (guard-breaking, or staggering) in a short time stun it.")]
        [SerializeField, Min(1f)] private float _poiseLimit = 3f;
        [SerializeField, Min(0.1f)] private float _poiseStun = 2.4f;
        [Tooltip("After a stun it can't be stunned this way again for this long.")]
        [SerializeField, Min(0f)] private float _poiseImmunity = 8f;
        [Tooltip("A parried cleave stuns it this long.")]
        [SerializeField, Min(0.1f)] private float _parryStun = 2.6f;

        [Header("Phase 3")]
        [Tooltip("Spartoi called when it roars at the start of phase 3.")]
        [SerializeField, Min(0)] private int _summons = 2;

        private readonly NetworkVariable<byte> _action = new NetworkVariable<byte>();
        private readonly NetworkVariable<double> _actionStart = new NetworkVariable<double>();
        private readonly NetworkVariable<float> _actionLength = new NetworkVariable<float>(1f);
        private readonly NetworkVariable<Vector3> _aim = new NetworkVariable<Vector3>(Vector3.forward);
        private readonly NetworkVariable<byte> _phase = new NetworkVariable<byte>(1);
        private readonly NetworkVariable<bool> _opening = new NetworkVariable<bool>();

        private MobBrain _brain;
        private Health _health;
        private NavMeshAgent _agent;
        private Mode _mode = Mode.Waiting;
        private BossAction _pending;
        private HitTarget _target;
        private float _elapsed;
        private float _length;
        private float _nextThink;
        private float _nextAttack;
        private float _nextCharge;
        private float _poise;
        private float _poiseImmuneUntil;
        private bool _devEngaged;
        private bool _announcedDeath;
        private bool _chainedAlready;
        private Vector3 _chargeDirection;
        private bool _chargeHit;

        public static MinotaurBoss Active { get; private set; }

        public BossAction Action => (BossAction)_action.Value;

        public int Phase => _phase.Value;

        /// <summary>Host only: the Minotaur wakes (the narrator speaks).</summary>
        public static event System.Action<MinotaurBoss> ServerAwakened;

        /// <summary>Host only: the Minotaur reached a new phase (2 or 3) and roars.</summary>
        public static event System.Action<MinotaurBoss, int> ServerPhaseChanged;

        /// <summary>The Minotaur is in an opening: stunned, or recovering from a big attack. It takes extra damage.</summary>
        public bool IsOpening => _opening.Value;

        public bool IsDead => _health != null && _health.IsDead;

        public float HealthNormalized => _health != null && _health.IsSpawned ? _health.Normalized : 1f;

        public float HealthCurrent => _health.Current;

        public float HealthMax => _health.Max;

        public float Phase2Threshold => _phase2At;

        public float Phase3Threshold => _phase3At;

        public float CleaveReach => _cleaveReach;

        public float CleaveArc => _cleaveArc;

        public float SlamRadius => _slamRadius * (Phase >= 3 ? 1.25f : 1f);

        public float SlamOffset => _slamOffset;

        public float ChargeLength => _chargeLength;

        public float ChargeWidth => _chargeWidth;

        public float ChargeLockPoint => _chargeLockPoint;

        /// <summary>Where the charge line points (world direction, flat).</summary>
        public Vector3 Aim => _aim.Value;

        /// <summary>0 to 1: how far through the current action's length the clock is.</summary>
        public float ActionProgress
        {
            get
            {
                if (NetworkManager == null)
                {
                    return 0f;
                }

                return Mathf.Clamp01((float)(NetworkManager.ServerTime.Time - _actionStart.Value) / Mathf.Max(0.01f, _actionLength.Value));
            }
        }

        /// <summary>Host only: it is untouchable now (waking up, or roaring between phases).</summary>
        public bool CanBeHurt => _mode != Mode.Waiting && _mode != Mode.Awaken && _mode != Mode.Roar;

        /// <summary>The host is not letting it act (the trial is not in its fight yet).</summary>
        private bool Engaged
        {
            get
            {
                if (_devEngaged)
                {
                    return true;
                }

                TrialManager trials = TrialManager.Instance;
                return trials == null || trials.Phase == TrialPhase.Trial3;
            }
        }

        private void Awake()
        {
            _brain = GetComponent<MobBrain>();
            _health = GetComponent<Health>();
            _agent = GetComponent<NavMeshAgent>();
        }

        public override void OnNetworkSpawn()
        {
            Active = this;
            if (IsServer)
            {
                _brain.ExternalControl = true;
                _nextCharge = Time.time + 4f;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Active == this)
            {
                Active = null;
            }
        }

        // ---------- Called by the hit target and brain (host) ----------

        /// <summary>Host only: damage after the openings bonus.</summary>
        public float AdjustDamage(float damage)
        {
            return _opening.Value ? damage * _openingMultiplier : damage;
        }

        /// <summary>Host only: a hit landed. Heavy ones wear down its poise.</summary>
        public void OnHit(in HitInfo hit)
        {
            if (hit.BreaksBlock || hit.Reaction >= HitReaction.Stagger)
            {
                AddPoise(1f);
            }
        }

        /// <summary>Host only: something tried to stagger it (vines, a flinch). It counts as a heavy hit.</summary>
        public void OnExternalStagger()
        {
            AddPoise(1f);
        }

        private void AddPoise(float amount)
        {
            _poise += amount;
            if (_poise >= _poiseLimit && Time.time >= _poiseImmuneUntil && (_mode == Mode.Chase || _mode == Mode.Telegraph))
            {
                BeginStun(_poiseStun);
            }
        }

        // ---------- The loop ----------

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            // A paused solo game: the attack being wound up waits too.
            float paused = SurvivalGame.Match.GamePause.PausedDelta;
            if (paused > 0f)
            {
                _actionStart.Value += paused;
                return;
            }

            if (_health.IsDead)
            {
                if (!_announcedDeath)
                {
                    _announcedDeath = true;
                    _opening.Value = false;
                    SetAction(BossAction.None, 1f);
                    BossFight.NotifyDefeated(this);
                }

                return;
            }

            _poise = Mathf.Max(0f, _poise - Time.deltaTime * 0.3f);
            if (!Engaged || !_agent.isOnNavMesh)
            {
                return;
            }

            if (_mode == Mode.Waiting)
            {
                BeginMode(Mode.Awaken, BossAction.Awaken, _awakenSeconds);
                ServerAwakened?.Invoke(this);
            }

            _elapsed += Time.deltaTime;
            CheckPhase();
            switch (_mode)
            {
                case Mode.Awaken:
                    if (_elapsed >= _length)
                    {
                        EnterChase();
                    }

                    break;
                case Mode.Chase:
                    UpdateChase();
                    break;
                case Mode.Telegraph:
                    UpdateTelegraph();
                    break;
                case Mode.Charging:
                    UpdateCharge();
                    break;
                case Mode.Recover:
                case Mode.Stunned:
                    if (_elapsed >= _length)
                    {
                        EnterChase();
                    }

                    break;
                case Mode.Roar:
                    if (_elapsed >= _length)
                    {
                        EnterChase();
                    }

                    break;
            }
        }

        private float SpeedScale => Phase >= 3 ? _phase3Speed : Phase == 2 ? _phase2Speed : 1f;

        private void BeginMode(Mode mode, BossAction shown, float seconds)
        {
            _mode = mode;
            _elapsed = 0f;
            _length = seconds;
            SetAction(shown, seconds);
            bool moves = mode == Mode.Chase;
            _agent.isStopped = !moves;
            if (!moves)
            {
                _agent.velocity = Vector3.zero;
            }
        }

        private void SetAction(BossAction action, float seconds)
        {
            _actionStart.Value = NetworkManager.ServerTime.Time;
            _actionLength.Value = seconds;
            _action.Value = (byte)action;
        }

        private void SetOpening(bool value)
        {
            if (_opening.Value != value)
            {
                _opening.Value = value;
            }
        }

        private void EnterChase()
        {
            SetOpening(false);
            _chainedAlready = false;
            BeginMode(Mode.Chase, BossAction.None, 0f);
            float gap = Phase >= 3 ? 0.25f : Phase == 2 ? 0.45f : 0.7f;
            _nextAttack = Time.time + gap;
        }

        private void CheckPhase()
        {
            if (_mode == Mode.Awaken || _mode == Mode.Charging)
            {
                return;
            }

            float health = _health.Normalized;
            int wanted = health <= _phase3At ? 3 : health <= _phase2At ? 2 : 1;
            if (wanted > Phase)
            {
                _phase.Value = (byte)(Phase + 1);
                BeginRoar();
                ServerPhaseChanged?.Invoke(this, Phase);
            }
        }

        private void BeginRoar()
        {
            SetOpening(false);
            BeginMode(Mode.Roar, BossAction.Roar, _roarSeconds);

            // The roar shoves anyone close away, without hurting much.
            StrikeCircle(transform.position, 9f, 6f, false, HitReaction.Stagger, 9f);
            if (Phase >= 3)
            {
                Summon();
            }
        }

        private void Summon()
        {
            MobBrain prefab = MobSpawnManager.Instance != null ? MobSpawnManager.Instance.AnyMobPrefab() : null;
            if (prefab == null)
            {
                return;
            }

            for (int i = 0; i < _summons; i++)
            {
                float angle = (i + 0.5f) / Mathf.Max(1, _summons) * Mathf.PI * 2f + 0.8f;
                Vector3 spot = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 7f;
                if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 6f, NavMesh.AllAreas))
                {
                    MobSpawnManager.Instance.SpawnMob(prefab, hit.position, Quaternion.LookRotation(transform.position - hit.position));
                }
            }
        }

        // ---------- Choosing and walking ----------

        private void UpdateChase()
        {
            if (Time.time >= _nextThink)
            {
                _nextThink = Time.time + 0.2f;
                _target = NearestPlayer();
                if (_target != null)
                {
                    _agent.SetDestination(_target.LatestPosition);
                }
            }

            if (_target == null || _target.Health.IsDead)
            {
                _agent.isStopped = true;
                return;
            }

            _agent.isStopped = false;
            _agent.speed = _walkSpeed * SpeedScale;
            _agent.stoppingDistance = 2.6f;

            Vector3 to = _target.LatestPosition - transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance < _agent.stoppingDistance + 0.6f)
            {
                Turn(to);
            }

            if (Time.time < _nextAttack || !Health.DamageEnabled)
            {
                return;
            }

            float minCharge = Phase >= 2 ? _chargeMinDistancePhase2 : _chargeMinDistance;
            if (distance >= minCharge && Time.time >= _nextCharge)
            {
                BeginCharge(to);
                return;
            }

            if (distance <= _cleaveReach + 0.8f)
            {
                float slamChance = Phase >= 3 ? 0.5f : Phase == 2 ? 0.4f : 0.3f;
                BeginTelegraph(UnityEngine.Random.value < slamChance ? BossAction.Slam : BossAction.Cleave);
            }
        }

        private HitTarget NearestPlayer()
        {
            HitTarget best = null;
            float bestDistance = float.MaxValue;
            foreach (HitTarget candidate in HitTarget.All)
            {
                if (!(candidate is PlayerHitTarget) || candidate.Health == null || candidate.Health.IsDead)
                {
                    continue;
                }

                float distance = (candidate.LatestPosition - transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private void Turn(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                return;
            }

            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                _turnSpeed * SpeedScale * Time.deltaTime);
        }

        // ---------- Warnings and strikes ----------

        private void BeginTelegraph(BossAction kind)
        {
            _pending = kind;
            float windup = kind == BossAction.Slam ? _slamWindup : _cleaveWindup;
            windup /= SpeedScale;
            BeginMode(Mode.Telegraph, kind, windup);
        }

        private void BeginCharge(Vector3 toTarget)
        {
            _pending = BossAction.Charge;
            _chargeHit = false;
            _chargeDirection = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : transform.forward;
            _aim.Value = _chargeDirection;
            BeginMode(Mode.Telegraph, BossAction.Charge, _chargeWindup / SpeedScale);
        }

        private void UpdateTelegraph()
        {
            if (_target != null && !_target.Health.IsDead)
            {
                Vector3 to = _target.LatestPosition - transform.position;
                to.y = 0f;
                float progress = _length > 0f ? _elapsed / _length : 1f;
                if (_pending == BossAction.Charge)
                {
                    // Follows you until the lock point, then the line is fixed: that is the moment to move.
                    if (progress < _chargeLockPoint && to.sqrMagnitude > 0.01f)
                    {
                        _chargeDirection = Vector3.RotateTowards(_chargeDirection, to.normalized, 4f * Time.deltaTime, 0f);
                        _aim.Value = _chargeDirection;
                    }

                    Turn(_chargeDirection);
                }
                else if (progress < (_pending == BossAction.Slam ? 0.55f : 0.7f))
                {
                    Turn(to);
                }
            }

            if (_elapsed < _length)
            {
                return;
            }

            switch (_pending)
            {
                case BossAction.Cleave:
                    StrikeCleave();
                    break;
                case BossAction.Slam:
                    StrikeSlam();
                    break;
                default:
                    StartRunning();
                    break;
            }
        }

        private void StrikeCleave()
        {
            bool parried = StrikeArc(_cleaveDamage, _cleaveReach, _cleaveArc, false, HitReaction.Stagger, 6f);
            if (parried)
            {
                BeginStun(_parryStun);
                return;
            }

            // The combo in phase 3: a second swing right behind the first.
            if (Phase >= 3 && !_chainedAlready && UnityEngine.Random.value < 0.5f)
            {
                _chainedAlready = true;
                BeginTelegraph(BossAction.Cleave);
                return;
            }

            float recover = _cleaveRecover / SpeedScale;
            BeginMode(Mode.Recover, BossAction.CleaveSwing, recover);
            SetOpening(true);
        }

        private void StrikeSlam()
        {
            Vector3 center = transform.position + transform.forward * _slamOffset;
            StrikeCircle(center, SlamRadius, _slamDamage, true, HitReaction.Knockdown, 8f);
            SlamImpactRpc(center, SlamRadius);
            BeginMode(Mode.Recover, BossAction.SlamSwing, _slamRecover / SpeedScale);
            SetOpening(true);
        }

        private void StartRunning()
        {
            _nextCharge = Time.time + _chargeCooldown / SpeedScale;
            _chargeRanFor = 0f;
            BeginMode(Mode.Charging, BossAction.Charging, _chargeLength / _chargeSpeed + 0.5f);
        }

        private float _chargeRanFor;

        private void UpdateCharge()
        {
            float step = _chargeSpeed * Time.deltaTime;
            Vector3 start = transform.position;

            // A wall (or pillar) ahead: it crashes, and that is the biggest opening there is.
            if (HitsWallAhead(step + 1.6f))
            {
                CrashIntoWall();
                return;
            }

            transform.rotation = Quaternion.LookRotation(_chargeDirection);
            _agent.Move(_chargeDirection * step);
            _chargeRanFor += (transform.position - start).magnitude;

            if (!_chargeHit)
            {
                foreach (HitTarget candidate in HitTarget.All)
                {
                    if (!(candidate is PlayerHitTarget) || candidate.Health.IsDead)
                    {
                        continue;
                    }

                    Vector3 offset = candidate.LatestPosition - transform.position;
                    if (Mathf.Abs(offset.y) < 2f && offset.sqrMagnitude < (_chargeWidth * 0.5f + candidate.Radius) * (_chargeWidth * 0.5f + candidate.Radius))
                    {
                        _chargeHit = true;
                        ApplyHit(candidate, _chargeDamage, true, HitReaction.Knockdown, 9f);
                    }
                }
            }

            bool stuck = (transform.position - start).magnitude < step * 0.3f;
            if (stuck)
            {
                CrashIntoWall();
            }
            else if (_chargeRanFor >= _chargeLength)
            {
                // Ran out of room without hitting anything: it overshoots and pauses.
                BeginMode(Mode.Recover, BossAction.CleaveSwing, _chargeRecover / SpeedScale);
                SetOpening(true);
            }
        }

        private bool HitsWallAhead(float distance)
        {
            Vector3 origin = transform.position + Vector3.up * 1.2f;
            RaycastHit[] hits = Physics.RaycastAll(origin, _chargeDirection, distance, 1, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<HitTarget>() != null)
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private void CrashIntoWall()
        {
            SlamImpactRpc(transform.position + _chargeDirection * 1.5f, 5f);
            BeginStun(_crashStun);
        }

        private void BeginStun(float seconds)
        {
            _poise = 0f;
            _poiseImmuneUntil = Time.time + _poiseImmunity;
            BeginMode(Mode.Stunned, BossAction.Stunned, seconds);
            SetOpening(true);
        }

        // ---------- Hitting ----------

        // Returns true if someone parried it.
        private bool StrikeArc(float damage, float reach, float arc, bool breaksBlock, HitReaction reaction, float knockback)
        {
            bool parried = false;
            foreach (HitTarget candidate in HitTarget.All.ToArrayCopy())
            {
                if (!(candidate is PlayerHitTarget) || candidate.Health.IsDead)
                {
                    continue;
                }

                Vector3 offset = candidate.LatestPosition - transform.position;
                if (Mathf.Abs(offset.y) > 1.8f)
                {
                    continue;
                }

                offset.y = 0f;
                if (offset.magnitude > reach + candidate.Radius || Vector3.Angle(transform.forward, offset) > arc * 0.5f)
                {
                    continue;
                }

                parried |= ApplyHit(candidate, damage, breaksBlock, reaction, knockback) == HitOutcome.Parried;
            }

            return parried;
        }

        private void StrikeCircle(Vector3 center, float radius, float damage, bool breaksBlock, HitReaction reaction, float knockback)
        {
            foreach (HitTarget candidate in HitTarget.All.ToArrayCopy())
            {
                if (!(candidate is PlayerHitTarget) || candidate.Health.IsDead)
                {
                    continue;
                }

                Vector3 offset = candidate.LatestPosition - center;
                if (Mathf.Abs(offset.y) > 2f)
                {
                    continue;
                }

                offset.y = 0f;
                if (offset.magnitude <= radius + candidate.Radius)
                {
                    ApplyHit(candidate, damage, breaksBlock, reaction, knockback, center);
                }
            }
        }

        private HitOutcome ApplyHit(HitTarget target, float damage, bool breaksBlock, HitReaction reaction, float knockback,
            Vector3? from = null)
        {
            Vector3 direction = target.LatestPosition - (from ?? transform.position);
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;

            float dealt = MobLethality.Adjust(target.Health, damage);
            HitInfo hit = new HitInfo(dealt, direction, knockback, breaksBlock, 0f, reaction);
            HitOutcome outcome = target.ReceiveHit(hit, out float damageDealt);
            if (outcome != HitOutcome.Ignored)
            {
                SurvivalGame.Stats.MatchStats.RecordMobDamage(gameObject, target, damageDealt);
                ShowHitRpc(target, outcome, damageDealt, direction);
            }

            return outcome;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShowHitRpc(NetworkBehaviourReference targetReference, HitOutcome outcome, float damage, Vector3 direction)
        {
            if (targetReference.TryGet(out HitTarget target))
            {
                target.ShowHit(outcome, damage, direction);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SlamImpactRpc(Vector3 center, float radius)
        {
            BossVisuals visuals = GetComponent<BossVisuals>();
            if (visuals != null)
            {
                visuals.PlayImpact(center, radius);
            }
        }

        // ---------- Developer tools (host) ----------

        /// <summary>Lets it fight even outside Trial 3 (a boss spawned from the developer panel).</summary>
        public void DevEngage()
        {
            _devEngaged = true;
        }

        /// <summary>Takes it straight to the start of its next phase (or kills it, in phase 3).</summary>
        public void DevSkipPhase()
        {
            if (!IsServer || _health.IsDead)
            {
                return;
            }

            float nextThreshold = Phase == 1 ? _phase2At : Phase == 2 ? _phase3At : 0f;
            float target = nextThreshold * _health.Max - 1f;
            if (Phase >= 3)
            {
                _health.Kill();
                return;
            }

            float damage = _health.Current - Mathf.Max(1f, target);
            if (damage > 0f)
            {
                _health.ApplyDamage(damage);
            }
        }
    }

    internal static class HitTargetListExtensions
    {
        /// <summary>A copy of the list, so a hit that kills someone can't change it mid-loop.</summary>
        public static HitTarget[] ToArrayCopy(this System.Collections.Generic.IReadOnlyList<HitTarget> list)
        {
            HitTarget[] copy = new HitTarget[list.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = list[i];
            }

            return copy;
        }
    }
}
