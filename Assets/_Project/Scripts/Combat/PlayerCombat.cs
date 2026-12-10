using System;
using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Runs a player's attacks, blocks and dodges. Your own actions start on your screen
    /// straight away so they feel instant, but the host checks every one, refuses cheats,
    /// and is the only one who decides what gets hit.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(Stamina))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(SwordSweep))]
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(WeaponSwitcher))]
    [DefaultExecutionOrder(-5)] // After looking, before moving.
    public class PlayerCombat : NetworkBehaviour, IWeaponSwitchBlocker
    {
        [Tooltip("Used when the weapon in hand has no moveset of its own (a safety net). Every weapon item now carries its own.")]
        [SerializeField] private MeleeWeapon _weapon;
        [Tooltip("Blunt strikes with the bow itself, used when an enemy is too close to draw it.")]
        [SerializeField] private MeleeWeapon _bashWeapon;
        [Tooltip("Used for the axe if the axe item has no moveset of its own (a safety net).")]
        [SerializeField] private MeleeWeapon _axeWeapon;

        [Header("Block")]
        [Tooltip("Stamina to raise a block. Stops players tapping block to fish for parries.")]
        [SerializeField, Min(0f)] private float _blockStartCost = 5f;
        [Tooltip("Walking speed while blocking. 1 is normal.")]
        [SerializeField, Range(0f, 1f)] private float _blockMoveMultiplier = 0.5f;

        [Header("Dodge")]
        [Tooltip("The normal dodge: a short hop.")]
        [SerializeField] private DodgeDefinition _hop = new DodgeDefinition();
        [Tooltip("The dodge while sprinting: a front, side or back flip.")]
        [SerializeField] private DodgeDefinition _flip = new DodgeDefinition();

        [Header("Hit feel")]
        [Tooltip("A hit counts this long after the sword is seen to get there, in seconds. " +
            "Raise it if damage feels early, lower it if it feels late.")]
        [SerializeField, Range(0f, 0.15f)] private float _hitDelay = 0.05f;
        [Tooltip("How long attacker and target freeze when a hit lands, in seconds.")]
        [SerializeField, Min(0f)] private float _hitStop = 0.05f;

        [Header("Hit reactions (how long each one takes away control, in seconds)")]
        [SerializeField, Min(0f)] private float _flinchTime = 0.18f;
        [SerializeField, Min(0f)] private float _staggerTime = 0.7f;
        [SerializeField, Min(0f)] private float _knockdownTime = 1.6f;
        [Tooltip("After a stagger or knockdown ends, no new reaction can start for this long, so nobody is chain-stunned for ever.")]
        [SerializeField, Min(0f)] private float _recoveryImmunity = 0.4f;

        [Header("Feint")]
        [Tooltip("Fraction of the swing's stamina given back when it is feinted.")]
        [SerializeField, Range(0f, 1f)] private float _feintRefund = 0.5f;

        [Header("Parry")]
        [Tooltip("How long an attacker is stunned after being parried, in seconds.")]
        [SerializeField, Min(0f)] private float _parriedStagger = 1f;

        [Header("Network")]
        [Tooltip("How early an action may arrive at the host and still count, to absorb uneven lag, in seconds.")]
        [SerializeField, Min(0f)] private float _timingTolerance = 0.12f;
        [Tooltip("A running charge counts if the host saw the player sprinting this recently, in seconds.")]
        [SerializeField, Min(0f)] private float _sprintGrace = 0.3f;

        private readonly HashSet<HitTarget> _hitThisSwing = new HashSet<HitTarget>();
        private readonly List<HitTarget> _newHits = new List<HitTarget>();
        private readonly Dictionary<HitTarget, HitOutcome> _guessedHits = new Dictionary<HitTarget, HitOutcome>();

        private PlayerController _controller;
        private Stamina _stamina;
        private Health _health;
        private SwordSweep _sweep;
        private PlayerHotbar _hotbar;
        private IActionLock[] _actionLocks;
        private IHitModifier _modifier;
        private CombatActionData _current;
        private float _elapsed;
        private float _freezeTimer;
        private float _lastLightEndTime = float.NegativeInfinity;
        private int _nextLight;
        private byte _sequence;
        private MeleeWeapon _activeWeapon;
        private PlayerBow _playerBow;
        private WeaponSwitcher _switcher;
        private DaggerThrow _daggerThrow;
        private float _reactionImmuneUntil;
        private bool _throwReleased;
        private float _lastAirborneTime = float.NegativeInfinity;

        /// <summary>Raised on every computer when this fighter starts a new action.</summary>
        public event Action ActionStarted;

        /// <summary>Host only: raised when a throwing motion lets go of the weapon.</summary>
        public event Action ThrowReleased;

        /// <summary>Raised on every computer when this fighter's blade touches something.</summary>
        public event Action<HitOutcome, Vector3> BladeConnected;

        /// <summary>
        /// The numbers of the melee weapon in use: the one held while idle, and the one the
        /// current action started with, so a swing is never changed halfway through.
        /// </summary>
        public MeleeWeapon Weapon => Action != CombatAction.Idle && _activeWeapon != null ? _activeWeapon : HeldWeapon;

        /// <summary>The bow is held and an enemy is too close to draw it, so clicks bash with it.</summary>
        public bool IsBashing => IsSpawned && _hotbar.Current == WeaponType.Bow && _bashWeapon != null &&
            _playerBow.IsEnemyTooClose;

        private MeleeWeapon HeldWeapon
        {
            get
            {
                if (!IsSpawned)
                {
                    return _weapon;
                }

                if (IsBashing)
                {
                    return _bashWeapon;
                }

                MeleeWeapon held = _hotbar.CurrentMelee;
                if (held != null)
                {
                    return held;
                }

                return _axeWeapon != null && _hotbar.Current == WeaponType.Axe ? _axeWeapon : _weapon;
            }
        }

        /// <summary>How hard the hit that is staggering this fighter was. None when not staggered.</summary>
        public HitReaction Reaction => Action == CombatAction.Staggered ? _current.Reaction : HitReaction.None;

        /// <summary>How far through the current stagger, from 0 to 1.</summary>
        public float ReactionProgress => Action == CombatAction.Staggered && _current.Duration > 0f
            ? Mathf.Clamp01(_elapsed / _current.Duration)
            : 0f;

        private bool HoldsMelee => _hotbar.Current.IsMelee() || IsBashing;

        /// <summary>True while a weapon is being stowed or drawn. Getting hit does not stop it.</summary>
        public bool IsSwitchingWeapons => _switcher.IsSwitching;

        /// <summary>Walking speed left by whatever is locking actions, such as crafting. 1 when nothing is.</summary>
        private float ActionLockSpeed
        {
            get
            {
                float speed = 1f;
                foreach (IActionLock actionLock in _actionLocks)
                {
                    if (actionLock.LocksActions)
                    {
                        speed = Mathf.Min(speed, actionLock.MoveMultiplier);
                    }
                }

                return speed;
            }
        }

        /// <summary>True while something such as crafting stops attacking, blocking and dodging.</summary>
        public bool IsActionLocked
        {
            get
            {
                foreach (IActionLock actionLock in _actionLocks)
                {
                    if (actionLock.LocksActions)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public CombatAction Action => _current.Action;

        /// <summary>The attack in progress. Only meaningful while attacking.</summary>
        public AttackDefinition CurrentAttack => Weapon.GetAttack(_current.AttackId);

        /// <summary>Seconds since the current action started.</summary>
        public float Elapsed => _elapsed;

        /// <summary>Direction of the current dodge, in degrees relative to facing.</summary>
        public float DodgeAngle => _current.Angle;

        /// <summary>True for a flip, false for a hop. Only meaningful while dodging.</summary>
        public bool IsFlip => _current.Flip;

        /// <summary>True when hopping straight up. Only meaningful while dodging.</summary>
        public bool IsDodgeInPlace => _current.InPlace;

        public float DodgeDuration => _controller.GetAirTime(GetDodge(_current).Height);

        public float HitStop => _hitStop;

        /// <summary>How far hit checks run behind the swing on screen, in seconds.</summary>
        public float HitDelay => _hitDelay;

        public bool CanParry => _current.CanParry;

        public bool IsInvulnerable => Action == CombatAction.Dodging && _elapsed <= GetDodge(_current).Invulnerability;

        /// <summary>How charged the heavy attack is, from 0 to 1.</summary>
        public float Charge => Action == CombatAction.Charging
            ? Mathf.Clamp01(_elapsed / Weapon.FullChargeTime)
            : 0f;

        /// <summary>Where the current attack's blade is, from 0 (start of swing) to 1 (end).</summary>
        public void GetBlade(float t, out Vector3 hand, out Vector3 tip)
        {
            _sweep.GetBlade(Weapon, CurrentAttack, t, transform.position, transform.rotation, out hand, out tip);
        }

        /// <summary>Same, for one of the attack's blades (1 is the off hand in a two-handed dual-wield attack).</summary>
        public void GetBlade(float t, int blade, out Vector3 hand, out Vector3 tip)
        {
            _sweep.GetBlade(Weapon, CurrentAttack, t, transform.position, transform.rotation, blade, out hand,
                out tip);
        }

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _stamina = GetComponent<Stamina>();
            _health = GetComponent<Health>();
            _sweep = GetComponent<SwordSweep>();
            _hotbar = GetComponent<PlayerHotbar>();
            _playerBow = GetComponent<PlayerBow>();
            _switcher = GetComponent<WeaponSwitcher>();
            _daggerThrow = GetComponent<DaggerThrow>();
            _actionLocks = GetComponents<IActionLock>();
            _modifier = GetComponent<IHitModifier>();
        }

        private void OnEnable()
        {
            _hotbar.Changed += HandleWeaponChanged;
        }

        private void OnDisable()
        {
            _hotbar.Changed -= HandleWeaponChanged;
        }

        /// <summary>No switching in the middle of a swing, a dodge, a stun or while dead.</summary>
        public bool BlocksWeaponSwitch(float tolerance)
        {
            if (_health.IsDead)
            {
                return true;
            }

            return Action switch
            {
                CombatAction.Attacking => _elapsed < CurrentAttack.Duration - tolerance,
                CombatAction.Dodging => _elapsed < DodgeDuration - tolerance,
                CombatAction.Staggered => _elapsed < _current.Duration - tolerance,
                _ => false,
            };
        }

        // Putting the sword away lowers a block or drops a charge.
        private void HandleWeaponChanged()
        {
            // A different weapon has its own combo, so start it from the beginning.
            if (HeldWeapon != _activeWeapon && Action == CombatAction.Idle)
            {
                _nextLight = 0;
                _activeWeapon = HeldWeapon;
            }

            if ((!HoldsMelee || HeldWeapon != _activeWeapon) &&
                (Action == CombatAction.Blocking || Action == CombatAction.Charging))
            {
                Begin(default);
            }
        }

        // ---------- Called by the owner's input ----------

        public bool TryLightAttack()
        {
            CombatActionData request = new CombatActionData { Action = CombatAction.Attacking };

            if (IsBashing)
            {
                request.AttackId = 0;
            }
            else if (_controller.IsSprinting)
            {
                request.AttackId = (byte)Weapon.RunningChargeId;
            }
            else if (Weapon.CanChop && IsTreeInFront())
            {
                request.AttackId = (byte)Weapon.ChopId;
            }
            else if (!_controller.IsGrounded)
            {
                // Attacking in the air is a plunge.
                request.AttackId = (byte)Weapon.PlungeId;
            }
            else if (_controller.IsCrouching)
            {
                // Attacking while crouched is a low sweep at the legs.
                request.AttackId = (byte)Weapon.LowSweepId;
            }
            else
            {
                bool continuesCombo = Time.time - _lastLightEndTime <= Weapon.ComboWindow;
                request.AttackId = (byte)(continuesCombo ? _nextLight : 0);
                request.Lunge = _controller.BodyMoveInput.y > 0.5f;
            }

            return TryStart(request);
        }

        // Client side: is there a standing tree right in front, so the swing should be a chop?
        private bool IsTreeInFront()
        {
            Vector3 feet = transform.position;
            float range = Weapon.ChopRange;
            foreach (HitTarget target in HitTarget.All)
            {
                if (!(target is IChoppable tree) || !tree.CanBeChopped)
                {
                    continue;
                }

                Vector3 offset = target.LatestPosition - feet;
                offset.y = 0f;
                if (offset.magnitude - target.Radius <= range &&
                    Vector3.Angle(transform.forward, offset) <= 70f)
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryStartCharging()
        {
            // Charging itself is free, but there is no point if the swing can't be paid for.
            return _stamina.CanAfford(Weapon.GetAttack(Weapon.HeavyId).StaminaCost) &&
                TryStart(new CombatActionData { Action = CombatAction.Charging });
        }

        public bool TryHeavyAttack()
        {
            return TryStart(new CombatActionData
            {
                Action = CombatAction.Attacking,
                AttackId = (byte)Weapon.HeavyId,
            });
        }

        public bool TryBlock(bool canParry)
        {
            return TryStart(new CombatActionData { Action = CombatAction.Blocking, CanParry = canParry });
        }

        /// <summary>F: a kick. Works with any weapon, or none.</summary>
        public bool TryKick()
        {
            return TryStart(new CombatActionData { Action = CombatAction.Attacking, AttackId = (byte)Weapon.KickId });
        }

        /// <summary>V: cancels a swing that is still winding up, or a charge.</summary>
        public bool TryFeint()
        {
            return TryStart(new CombatActionData { Action = CombatAction.Idle, Feint = true });
        }

        /// <summary>Middle mouse: starts the throwing motion. The weapon must be throwable.</summary>
        public bool TryThrow()
        {
            return Weapon.CanThrow && HoldsMelee && _daggerThrow != null && _daggerThrow.HasThrowable &&
                TryStart(new CombatActionData
            {
                Action = CombatAction.Attacking,
                AttackId = (byte)Weapon.ThrowId,
            });
        }

        public bool TryDodge()
        {
            if (!_controller.IsGrounded)
            {
                return false;
            }

            // Sprinting turns the hop into a flip. Both go the way the player is moving.
            Vector2 input = _controller.BodyMoveInput;
            return TryStart(new CombatActionData
            {
                Action = CombatAction.Dodging,
                Angle = Mathf.Atan2(input.x, input.y) * Mathf.Rad2Deg,
                Flip = _controller.IsSprinting,
                InPlace = input.sqrMagnitude <= 0.01f,
            });
        }

        /// <summary>Lowers a block or cancels a charge.</summary>
        public void StopHolding()
        {
            TryStart(new CombatActionData { Action = CombatAction.Idle });
        }

        // ---------- Called by the host ----------

        /// <summary>Host only: stuns this fighter.</summary>
        public void Stagger(float duration)
        {
            if (IsServer && !_health.IsDead)
            {
                CombatActionData data = new CombatActionData
                {
                    Action = CombatAction.Staggered,
                    Duration = duration,
                    Reaction = HitReaction.Stagger,
                };
                Begin(data);
                ForceActionRpc(data);
            }
        }

        /// <summary>
        /// Host only: a hit throws this fighter off balance. A flinch is a tiny interrupt, a
        /// stagger a stumble, a knockdown a fall. A small reaction never replaces a bigger one
        /// already under way.
        /// </summary>
        public void React(HitReaction reaction)
        {
            if (!IsServer || _health.IsDead || reaction == HitReaction.None)
            {
                return;
            }

            // A war cry shrugs off flinches and staggers; only a knockdown still lands.
            if (_modifier != null && _modifier.ResistsReactions && reaction < HitReaction.Knockdown)
            {
                return;
            }

            bool isStaggered = Action == CombatAction.Staggered;
            if (isStaggered ? _current.Reaction >= reaction : Time.time < _reactionImmuneUntil)
            {
                return;
            }

            float duration = reaction == HitReaction.Knockdown ? _knockdownTime
                : reaction == HitReaction.Stagger ? _staggerTime : _flinchTime;
            CombatActionData data = new CombatActionData
            {
                Action = CombatAction.Staggered,
                Duration = duration,
                Reaction = reaction,
            };
            Begin(data);
            ForceActionRpc(data);

            if (reaction >= HitReaction.Stagger)
            {
                _reactionImmuneUntil = Time.time + duration + _recoveryImmunity;
            }
        }

        /// <summary>Host only: drops whatever this fighter was doing, for a new round.</summary>
        public void ResetAction()
        {
            if (IsServer)
            {
                _nextLight = 0;
                Begin(default);
                ForceActionRpc(default);
            }
        }

        // ---------- Called on every computer ----------

        /// <summary>Freezes this fighter for a moment so a hit feels solid.</summary>
        public void Freeze(float duration)
        {
            _freezeTimer = duration;
            if (IsOwner)
            {
                _controller.Freeze(duration);
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (_health.IsDead)
            {
                if (Action != CombatAction.Idle)
                {
                    Begin(default);
                }
            }
            else
            {
                Advance();
            }

            if (IsServer)
            {
                _stamina.RegenPaused = Action == CombatAction.Blocking;
                if (!IsOwner && !IsGroundedOnHost())
                {
                    _lastAirborneTime = Time.time;
                }
            }

            if (IsOwner)
            {
                LimitMovement();
            }
        }

        private bool TryStart(CombatActionData request)
        {
            if (!IsOwner || _health.IsDead || !CanStart(request, 0f) || !_stamina.CanAfford(GetCost(request)))
            {
                return false;
            }

            // 0 is kept for actions the host forces, so refusals never match those.
            _sequence = _sequence == byte.MaxValue ? (byte)1 : (byte)(_sequence + 1);
            request.Sequence = _sequence;

            // Start right away on our own screen. The host's own player starts inside the request.
            if (!IsServer)
            {
                Begin(request);
            }

            RequestActionRpc(request);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestActionRpc(CombatActionData request)
        {
            if (_health.IsDead || !IsValid(request) || !CanStart(request, _timingTolerance) ||
                !_stamina.TrySpend(GetCost(request)))
            {
                RefuseActionRpc(request.Sequence);
                return;
            }

            // A feint gives back part of what the cancelled swing cost.
            if (request.Feint && Action == CombatAction.Attacking)
            {
                _stamina.Refund(CurrentAttack.StaminaCost * _stamina.CostMultiplier * _feintRefund);
            }

            // The host measures the charge itself instead of trusting the player.
            request.Charge = Charge;
            request.Duration = 0f;
            Begin(request);
            ShowActionRpc(request);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void RefuseActionRpc(byte sequence)
        {
            if (_current.Sequence == sequence)
            {
                Begin(default);
            }
        }

        // The owner already started this action, so only the other players need it.
        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void ShowActionRpc(CombatActionData data)
        {
            if (!IsOwner)
            {
                Begin(data);
            }
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void ForceActionRpc(CombatActionData data)
        {
            Begin(data);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShowHitRpc(NetworkBehaviourReference targetReference, HitOutcome outcome, float damage,
            Vector3 direction)
        {
            if (!targetReference.TryGet(out HitTarget target))
            {
                return;
            }

            target.ShowHit(outcome, damage, direction);

            // Skip effects the attacker already saw when their own computer guessed this hit.
            bool wasGuessed = _guessedHits.Remove(target, out HitOutcome guess) && guess == outcome;
            if (!wasGuessed)
            {
                ShowBladeConnected(target, outcome);
            }
        }

        private void ShowBladeConnected(HitTarget target, HitOutcome outcome)
        {
            Freeze(_hitStop);
            BladeConnected?.Invoke(outcome, target.transform.position + Vector3.up * (target.Height * 0.6f));
        }

        // Host only: rejects requests that make no sense, such as a running charge while standing still.
        private bool IsValid(CombatActionData request)
        {
            switch (request.Action)
            {
                case CombatAction.Attacking:
                    if (request.AttackId == Weapon.ChopId)
                    {
                        return Weapon.CanChop;
                    }

                    if (request.AttackId == Weapon.RunningChargeId)
                    {
                        return _stamina.WasSprintingWithin(_sprintGrace);
                    }

                    if (request.AttackId == Weapon.PlungeId)
                    {
                        return IsOwner ? !_controller.IsGrounded : Time.time - _lastAirborneTime <= 0.3f;
                    }

                    if (request.AttackId == Weapon.LowSweepId)
                    {
                        return _controller.IsCrouching;
                    }

                    if (request.AttackId == Weapon.KickId)
                    {
                        return true;
                    }

                    if (request.AttackId == Weapon.ThrowId)
                    {
                        return Weapon.CanThrow && _daggerThrow != null && _daggerThrow.HasThrowable;
                    }

                    return request.AttackId == Weapon.HeavyId || request.AttackId == 0 ||
                        (request.AttackId == _nextLight && request.AttackId < Weapon.LightCount);
                case CombatAction.Dodging:
                    return float.IsFinite(request.Angle);
                case CombatAction.Idle:
                case CombatAction.Charging:
                case CombatAction.Blocking:
                    return true;
                default:
                    return false;
            }
        }

        private bool CanStart(CombatActionData request, float tolerance)
        {
            // A feint cancels a swing that has not started to hurt anyone, or a charge.
            if (request.Action == CombatAction.Idle && request.Feint)
            {
                return Action == CombatAction.Charging ||
                    (Action == CombatAction.Attacking && _elapsed < CurrentAttack.Windup + tolerance);
            }

            // Crafting keeps the hands busy: no new swing, block or dodge (walking is fine).
            if (request.Action != CombatAction.Idle && IsActionLocked)
            {
                return false;
            }

            // Lowering a block only makes sense while holding one, and so on.
            if (request.Action == CombatAction.Idle)
            {
                return Action == CombatAction.Blocking || Action == CombatAction.Charging;
            }

            // A weapon being drawn or stowed can't swing or block yet. Dodging is always allowed.
            if (request.Action != CombatAction.Dodging && _switcher.BlocksUse(tolerance))
            {
                return false;
            }

            // Swinging and blocking need a weapon in hand. Dodging and kicking work with anything.
            bool isKick = request.Action == CombatAction.Attacking && request.AttackId == Weapon.KickId;
            if (request.Action != CombatAction.Dodging && !isKick && !HoldsMelee)
            {
                return false;
            }

            // A heavy attack has to be charged first.
            if (request.Action == CombatAction.Attacking && request.AttackId == Weapon.HeavyId)
            {
                return Action == CombatAction.Charging;
            }

            switch (Action)
            {
                case CombatAction.Attacking:
                    // A dodge can cut the recovery short.
                    float freeTime = request.Action == CombatAction.Dodging
                        ? CurrentAttack.ActiveEnd + _hitDelay
                        : CurrentAttack.Duration;
                    return _elapsed >= freeTime - tolerance;
                case CombatAction.Dodging:
                    return _elapsed >= DodgeDuration - tolerance;
                case CombatAction.Staggered:
                    return _elapsed >= _current.Duration - tolerance;
                default:
                    return true;
            }
        }

        private float GetCost(CombatActionData request)
        {
            switch (request.Action)
            {
                case CombatAction.Attacking:
                    return Weapon.GetAttack(request.AttackId).StaminaCost;
                case CombatAction.Blocking:
                    return _blockStartCost;
                case CombatAction.Dodging:
                    return GetDodge(request).StaminaCost;
                default:
                    return 0f;
            }
        }

        private DodgeDefinition GetDodge(CombatActionData data)
        {
            return data.Flip ? _flip : _hop;
        }

        private void Begin(CombatActionData data)
        {
            _current = data;
            _activeWeapon = HeldWeapon;
            _elapsed = 0f;
            _throwReleased = false;
            _hitThisSwing.Clear();
            if (data.Action == CombatAction.Attacking)
            {
                _guessedHits.Clear();
            }

            if (data.Action == CombatAction.Attacking && data.AttackId < Weapon.LightCount)
            {
                _nextLight = (data.AttackId + 1) % Weapon.LightCount;
                _lastLightEndTime = Time.time + CurrentAttack.Duration;
            }
            else if (data.Action != CombatAction.Idle && data.Action != CombatAction.Blocking)
            {
                _nextLight = 0;
            }

            if (IsOwner)
            {
                StartDash(data);
            }

            ActionStarted?.Invoke();
        }

        private void StartDash(CombatActionData data)
        {
            if (data.Action == CombatAction.Dodging)
            {
                Vector3 direction = transform.rotation * Quaternion.Euler(0f, data.Angle, 0f) * Vector3.forward;
                DodgeDefinition dodge = GetDodge(data);
                _controller.Leap(data.InPlace ? Vector3.zero : direction * dodge.Distance, dodge.Height);
            }
            else if (data.Action == CombatAction.Attacking && CurrentAttack.DashSpeed > 0f)
            {
                _controller.Dash(transform.forward * CurrentAttack.DashSpeed, CurrentAttack.DashDuration);
            }
            else if (data.Action == CombatAction.Attacking && CurrentAttack.SlamSpeed > 0f)
            {
                _controller.Slam(CurrentAttack.SlamSpeed);
            }
            else if (data.Action == CombatAction.Attacking && data.Lunge)
            {
                _controller.Dash(transform.forward * Weapon.LungeSpeed, Weapon.LungeDuration);
            }
        }

        private void Advance()
        {
            if (_freezeTimer > 0f)
            {
                _freezeTimer -= Time.deltaTime;
                return;
            }

            float previous = _elapsed;
            _elapsed += Time.deltaTime;

            bool isThrow = Action == CombatAction.Attacking && _current.AttackId == Weapon.ThrowId;
            if (isThrow)
            {
                // The throw has no blade: the weapon leaves the hand when the windup ends.
                if (IsServer && !_throwReleased && _elapsed >= CurrentAttack.Windup)
                {
                    _throwReleased = true;
                    ThrowReleased?.Invoke();
                }
            }
            else if (Action == CombatAction.Attacking && (IsServer || IsOwner))
            {
                SweepBlade(previous - _hitDelay, _elapsed - _hitDelay);
            }

            // Checked after the sweep, because a parry may have just changed the action.
            bool isFinished = Action switch
            {
                CombatAction.Attacking => _elapsed >= CurrentAttack.Duration,
                CombatAction.Dodging => _elapsed >= DodgeDuration,
                CombatAction.Staggered => _elapsed >= _current.Duration,
                _ => false,
            };

            if (isFinished)
            {
                Begin(default);
            }
        }

        // Checks the slice of the swing that happened since the last frame.
        private void SweepBlade(float previous, float current)
        {
            AttackDefinition attack = CurrentAttack;
            if (current < attack.Windup || previous >= attack.ActiveEnd)
            {
                return;
            }

            float from = Mathf.Clamp01((previous - attack.Windup) / attack.Active);
            float to = Mathf.Clamp01((current - attack.Windup) / attack.Active);
            _newHits.Clear();
            _sweep.Sweep(Weapon, attack, from, to, _hitThisSwing, _newHits);

            if (IsServer)
            {
                ApplyHits();
            }
            else
            {
                GuessHits();
            }
        }

        // Waiting for the host's answer would make hits feel mushy, so the attacker's computer
        // plays the impact right away. No damage happens here; that is always up to the host.
        private void GuessHits()
        {
            foreach (HitTarget target in _newHits)
            {
                HitOutcome guess = target.GuessOutcome(CreateHit(target));
                if (guess != HitOutcome.Ignored)
                {
                    _guessedHits[target] = guess;
                    ShowBladeConnected(target, guess);
                }
            }
        }

        // Host only.
        private void ApplyHits()
        {
            foreach (HitTarget target in _newHits)
            {
                HitInfo hit = CreateHit(target);
                HitOutcome outcome = target.ReceiveHit(hit, out float damageDealt);
                if (outcome == HitOutcome.Ignored)
                {
                    continue;
                }

                SurvivalGame.Economy.CreditRewards.RecordHit(target, GetComponent<SurvivalGame.Player.PlayerIdentity>());
                SurvivalGame.Stats.MatchStats.RecordDamage(GetComponent<SurvivalGame.Player.PlayerIdentity>(), target,
                    damageDealt, DamageSource());
                ShowHitRpc(target, outcome, damageDealt, hit.Direction);

                // A parry stops the swing dead.
                if (outcome == HitOutcome.Parried)
                {
                    Stagger(_parriedStagger);
                    return;
                }
            }
        }

        // What to call this swing in the match statistics: the weapon, or "Kick", or "Bow bash".
        private string DamageSource()
        {
            if (CurrentAttack.IsBodyAttack)
            {
                return "Kick";
            }

            if (IsBashing)
            {
                return "Bow bash";
            }

            ItemDefinition wielded = CurrentAttack.Hand == AttackHand.Off ? _hotbar.OffHandItem : _hotbar.MainHandItem;
            return wielded != null ? wielded.DisplayName : Weapon.name;
        }

        private HitInfo CreateHit(HitTarget target)
        {
            Vector3 direction = target.LatestPosition - transform.position;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;

            float damage = Weapon.GetDamage(_current.AttackId, _current.Charge);

            // A sharpened weapon hits harder. The off hand's own weapon counts for its swings.
            ItemDefinition wielded = CurrentAttack.Hand == AttackHand.Off ? _hotbar.OffHandItem : _hotbar.MainHandItem;
            if (wielded != null)
            {
                damage *= wielded.DamageMultiplier;
            }

            // Kicks are body blows, so the weapon's own damage rules don't apply to them.
            if (!CurrentAttack.IsBodyAttack)
            {
                Vector3 flat = target.LatestPosition - transform.position;
                flat.y = 0f;

                // A spear's point does little to someone too close, and most at the tip.
                if (Weapon.CloseRange > 0f && flat.magnitude < Weapon.CloseRange)
                {
                    damage *= Weapon.CloseRangeDamage;
                }
                else if (Weapon.SweetSpotDistance > 0f && flat.magnitude >= Weapon.SweetSpotDistance)
                {
                    damage *= Weapon.SweetSpotDamage;
                }

                // Daggers hurt more from behind: the attacker is behind the target when the line
                // from attacker to target runs the way the target faces.
                if (Weapon.BackstabMultiplier > 1f && Vector3.Angle(target.LatestRotation * Vector3.forward,
                        direction) <= Weapon.BackstabAngle * 0.5f)
                {
                    damage *= Weapon.BackstabMultiplier;
                }
            }

            // Spells and blessings (a war cry, Heracles' strength).
            if (_modifier != null)
            {
                damage *= _modifier.OutgoingWeaponMultiplier;
            }

            float guardDamage = CurrentAttack.IsBodyAttack ? 0f : Weapon.GuardDamage;
            return new HitInfo(damage, direction, CurrentAttack.Knockback, CurrentAttack.BreaksBlock,
                Weapon.TreeDamage, CurrentAttack.GetReaction(_current.Charge), false, guardDamage);
        }

        // Host only, for players it does not move itself: is there ground just under the feet?
        private bool IsGroundedOnHost()
        {
            return Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, 0.45f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void LimitMovement()
        {
            _controller.InputLocked = _health.IsDead || Action == CombatAction.Staggered;
            _controller.SprintAllowed = Action == CombatAction.Idle && !IsActionLocked;
            // Light weapons keep you nimble, heavy ones slow you a little (the weapon in hand, the bow's bash included).
            MeleeWeapon held = HeldWeapon;
            float weaponSpeed = held != null ? held.MoveSpeed : 1f;
            _controller.SpeedMultiplier = ActionLockSpeed * weaponSpeed * Action switch
            {
                CombatAction.Attacking => CurrentAttack.MoveMultiplier,
                CombatAction.Charging => Weapon.ChargingMoveMultiplier,
                CombatAction.Blocking => _blockMoveMultiplier,
                _ => 1f,
            };
        }
    }
}
