using System;
using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Networking;
using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Drawing, aiming and shooting. Your own shot appears on your screen straight away, but
    /// the host times the draw, takes the arrow out of your quiver and decides what it hits.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(PlayerLook))]
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(Quiver))]
    [RequireComponent(typeof(AimSway))]
    [RequireComponent(typeof(LagCompensation))]
    [DefaultExecutionOrder(-4)] // After PlayerCombat has set the movement limits, before moving.
    public class PlayerBow : NetworkBehaviour
    {
        [SerializeField] private BowWeapon _bow;
        [SerializeField] private Arrow _arrowPrefab;

        [Header("Where arrows start")]
        [Tooltip("Where the raised bow is held, relative to the feet: x right, y up, z forward, in meters.")]
        [SerializeField] private Vector3 _gripOffset = new Vector3(0.78f, 1.3f, 0.45f);
        [Tooltip("How far in front of the grip the arrow's tip is, along the aim.")]
        [SerializeField, Min(0f)] private float _tipDistance = 0.4f;

        [Header("Close range")]
        [Tooltip("An enemy (player, bot or mob) closer than this stops the bow being drawn and turns left click " +
            "into a blunt strike with the bow, in meters.")]
        [SerializeField, Min(0f)] private float _closeRange = 1.5f;
        [Tooltip("The enemy only counts when you are facing it, within this angle either side of where you " +
            "look, in degrees. Someone beside or behind you doesn't stop you drawing at something else.")]
        [SerializeField, Range(10f, 180f)] private float _closeAimAngle = 55f;

        [Header("Aiming")]
        [Tooltip("What the crosshair can land on.")]
        [SerializeField] private LayerMask _aimMask = 1 | (1 << 6);
        [Tooltip("What stops an arrow, apart from characters.")]
        [SerializeField] private LayerMask _wallMask = 1;
        [SerializeField, Min(10f)] private float _aimRange = 150f;
        [Tooltip("Mouse sensitivity while aiming. 1 is normal.")]
        [SerializeField, Range(0.1f, 1f)] private float _aimSensitivity = 0.5f;

        [Header("Aiming arc")]
        [Tooltip("Time between points on the predicted path, in seconds. Smaller is smoother.")]
        [SerializeField, Range(0.01f, 0.1f)] private float _arcTimeStep = 0.03f;

        [Header("Network")]
        [Tooltip("How early a draw may arrive at the host and still count, to absorb uneven lag, in seconds.")]
        [SerializeField, Min(0f)] private float _timingTolerance = 0.1f;
        [Tooltip("How far a player's reported arrow start may be from where the host sees them, in meters.")]
        [SerializeField, Min(0f)] private float _originTolerance = 1.5f;

        // The host's word on whether this player's string is pulled back, for everyone else to see.
        private readonly NetworkVariable<bool> _drawingShared = new NetworkVariable<bool>();

        private readonly NetworkVariable<bool> _aimingShared = new NetworkVariable<bool>(
            writePerm: NetworkVariableWritePermission.Owner);

        private readonly NetworkVariable<float> _pitchShared = new NetworkVariable<float>(
            writePerm: NetworkVariableWritePermission.Owner);

        private readonly Dictionary<byte, Arrow> _arrows = new Dictionary<byte, Arrow>();

        // Host only: what each arrow in the air will do to a body.
        private readonly Dictionary<byte, float> _shotDamage = new Dictionary<byte, float>();

        private readonly RaycastHit[] _aimHits = new RaycastHit[16];

        private PlayerController _controller;
        private PlayerLook _look;
        private PlayerCombat _combat;
        private PlayerHotbar _hotbar;
        private Quiver _quiver;
        private AimSway _sway;
        private LagCompensation _lag;
        private Stamina _stamina;
        private Health _health;
        private HitTarget _self;
        private PlayerIdentity _identity;
        private Camera _camera;
        private float _heldTime;
        private float _tiredTime;
        private float _readyTime;
        private bool _aimHeld;
        private bool _reachedFullDraw;
        private byte _shotId;
        private int _closeCheckedFrame = -1;
        private bool _enemyClose;

        /// <summary>Raised on every computer when this player looses an arrow.</summary>
        public event Action Fired;

        /// <summary>Raised on every computer when this player's arrow strikes a character.</summary>
        public event Action<HitOutcome, Vector3, bool> ArrowHit;

        public bool IsDrawing { get; private set; }

        /// <summary>Draw strength from 0 to 1.</summary>
        public float Draw => IsDrawing ? _bow.GetDraw(_heldTime, _tiredTime) : 0f;

        /// <summary>True once the arms have given out and the draw is sagging.</summary>
        public bool IsTired => IsDrawing && _tiredTime > 0f;

        /// <summary>True from the start of a draw until it first reaches full strength.</summary>
        public bool IsBuildingDraw => IsDrawing && !_reachedFullDraw;

        /// <summary>Zoomed in over the shoulder.</summary>
        public bool IsAiming => IsOwner ? _aimHeld && CanUseBow : _aimingShared.Value;

        /// <summary>How far up or down this player is aiming, in degrees. Positive is down.</summary>
        public float AimPitch => IsOwner ? _look.Pitch : _pitchShared.Value;

        /// <summary>Where an arrow let go now would start.</summary>
        public Vector3 LaunchPoint => GetLaunchPoint(transform.position, transform.rotation);

        /// <summary>The part of a body, from the top, that counts as a headshot.</summary>
        public float HeadFraction => _bow.HeadFraction;

        /// <summary>The bow's numbers, for the inventory's item card.</summary>
        public BowWeapon Bow => _bow;

        public float ArrowGravity => _bow.ArrowGravity;

        /// <summary>How fast an arrow leaves at a draw strength from 0 to 1.</summary>
        public float GetArrowSpeed(float draw)
        {
            return _bow.GetArrowSpeed(draw);
        }

        private bool CanUseBow => _hotbar.Current == WeaponType.Bow && !_health.IsDead &&
            _combat.Action == CombatAction.Idle && !IsEnemyTooClose && !_combat.IsSwitchingWeapons &&
            !_combat.IsActionLocked;

        /// <summary>
        /// A living enemy is within the close range and in front of you, so the bow can't be drawn.
        /// Enemies beside or behind you don't count. Looked up at most once a frame, from where
        /// this computer last saw everyone.
        /// </summary>
        public bool IsEnemyTooClose
        {
            get
            {
                if (_closeCheckedFrame != Time.frameCount)
                {
                    _closeCheckedFrame = Time.frameCount;
                    _enemyClose = IsSpawned && FindEnemyWithin(_closeRange);
                }

                return _enemyClose;
            }
        }

        private bool FindEnemyWithin(float range)
        {
            Vector3 feet = transform.position;
            foreach (HitTarget target in HitTarget.All)
            {
                // Training dummies, trees and targets have no health, so they never count.
                if (target == _self || target.Health == null || target.Health.IsDead)
                {
                    continue;
                }

                if (target.TryGetComponent(out PlayerIdentity other) && !_identity.IsEnemyOf(other))
                {
                    continue;
                }

                Vector3 offset = target.LatestPosition - feet;
                Vector3 flat = new Vector3(offset.x, 0f, offset.z);
                if (Mathf.Abs(offset.y) < 2f && flat.magnitude <= range &&
                    (flat.magnitude < 0.2f || Vector3.Angle(transform.forward, flat) <= _closeAimAngle))
                {
                    return true;
                }
            }

            return false;
        }

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _look = GetComponent<PlayerLook>();
            _combat = GetComponent<PlayerCombat>();
            _hotbar = GetComponent<PlayerHotbar>();
            _quiver = GetComponent<Quiver>();
            _sway = GetComponent<AimSway>();
            _lag = GetComponent<LagCompensation>();
            _stamina = GetComponent<Stamina>();
            _health = GetComponent<Health>();
            _self = GetComponent<HitTarget>();
            _identity = GetComponent<PlayerIdentity>();
        }

        public override void OnNetworkSpawn()
        {
            _drawingShared.OnValueChanged += HandleDrawingShared;
            if (_identity.IsLocalHuman)
            {
                _camera = Camera.main;
            }
            else if (!IsOwner && _drawingShared.Value)
            {
                StartLocalDraw();
            }
        }

        public override void OnNetworkDespawn()
        {
            _drawingShared.OnValueChanged -= HandleDrawingShared;
            StopLocalDraw();
        }

        // ---------- Called by the owner's input ----------

        public void SetAimHeld(bool isHeld)
        {
            _aimHeld = isHeld;
        }

        public bool TryStartDraw()
        {
            if (!IsOwner || IsDrawing || !CanUseBow || !_quiver.HasArrows || Time.time < _readyTime)
            {
                return false;
            }

            if (!IsServer)
            {
                StartLocalDraw();
            }

            RequestDrawRpc();
            return true;
        }

        /// <summary>Lets go of the string: shoots, or just lowers the bow if barely drawn.</summary>
        public void Release()
        {
            if (!IsOwner || !IsDrawing)
            {
                return;
            }

            float draw = Draw;
            if (draw < _bow.MinDraw)
            {
                CancelDraw();
                return;
            }

            Vector3 origin = GetLaunchPoint(transform.position, transform.rotation);

            // Bloom: the arrow strays by a random amount inside the reticle's circle.
            Vector2 stray = UnityEngine.Random.insideUnitCircle * _sway.Bloom;
            Vector3 direction = GetShotDirection(origin, GetAimDirection(_sway.Offset + stray));
            _shotId++;

            if (!IsServer)
            {
                // Show it right away. This copy can't hurt anyone.
                StopLocalDraw();
                _readyTime = Time.time + _bow.ShotCooldown;
                SpawnArrow(_shotId, origin, direction * _bow.GetArrowSpeed(draw));
                Fired?.Invoke();
            }

            RequestShotRpc(_shotId, origin, direction);
        }

        public void CancelDraw()
        {
            if (IsOwner && IsDrawing)
            {
                StopLocalDraw();
                CancelDrawRpc();
            }
        }

        /// <summary>Owner only: the direction from the camera through the swaying crosshair.</summary>
        public Vector3 GetCrosshairDirection()
        {
            return GetAimDirection(_sway.Offset);
        }

        /// <summary>Owner only: the path an arrow let go now would take, ignoring bloom.</summary>
        public void PredictPath(List<Vector3> points)
        {
            Vector3 origin = GetLaunchPoint(transform.position, transform.rotation);
            Vector3 velocity = GetShotDirection(origin, GetCrosshairDirection()) * _bow.GetArrowSpeed(Draw);
            Vector3 gravity = Vector3.down * _bow.ArrowGravity;

            points.Clear();
            points.Add(origin);
            Vector3 previous = origin;
            for (float time = _arcTimeStep; time <= _bow.MaxFlightTime; time += _arcTimeStep)
            {
                Vector3 next = Arrow.PositionAt(origin, velocity, gravity, time);
                Vector3 step = next - previous;
                float length = step.magnitude;
                float distance = GetClosestHit(previous, step / length, length);
                if (distance < length)
                {
                    points.Add(previous + step * (distance / length));
                    return;
                }

                points.Add(next);
                previous = next;

                // Nothing past aiming range is worth showing.
                if ((next - origin).sqrMagnitude > _aimRange * _aimRange)
                {
                    return;
                }
            }
        }

        // ---------- Called by the host's arrows ----------

        /// <summary>Host only: applies an arrow hit. Returns false if the arrow should fly on.</summary>
        public bool ResolveHit(byte shotId, HitTarget target, Vector3 targetFeet, Vector3 point, Vector3 direction)
        {
            bool isHeadshot = point.y >= targetFeet.y + target.GetHeadZoneBottom(_bow.HeadFraction);
            float damage = _shotDamage[shotId] * (isHeadshot ? _bow.HeadshotMultiplier : 1f);
            SurvivalGame.Combat.IHitModifier modifier = GetComponent<SurvivalGame.Combat.IHitModifier>();
            if (modifier != null)
            {
                damage *= modifier.OutgoingWeaponMultiplier;
            }

            Vector3 flat = new Vector3(direction.x, 0f, direction.z).normalized;
            HitInfo hit = new HitInfo(damage, flat, _bow.Knockback, false, 0f, HitReaction.None, false, 0f, true);
            HitOutcome outcome = target.ReceiveHit(hit, out float damageDealt);
            if (outcome == HitOutcome.Ignored)
            {
                return false;
            }

            SurvivalGame.Economy.CreditRewards.RecordHit(target, GetComponent<SurvivalGame.Player.PlayerIdentity>());
            SurvivalGame.Stats.MatchStats.RecordDamage(GetComponent<SurvivalGame.Player.PlayerIdentity>(), target,
                damageDealt, isHeadshot ? "Arrow (headshot)" : "Arrow");

            // Sent relative to the target, so the arrow lands on the same spot of the body on
            // every screen, even though each sees the target in a slightly different place.
            Quaternion inverse = Quaternion.Inverse(target.LatestRotation);
            ShowCharacterHitRpc(shotId, target, outcome, damageDealt, isHeadshot,
                inverse * (point - targetFeet), inverse * direction);
            return true;
        }

        /// <summary>Host only.</summary>
        public void ReportWallHit(byte shotId, Vector3 point, Vector3 direction)
        {
            ShowWallHitRpc(shotId, point, direction);
        }

        // ---------- Messages ----------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestDrawRpc()
        {
            if (!CanUseBow || !_quiver.HasArrows || Time.time < _readyTime - _timingTolerance)
            {
                RefuseDrawRpc();
                return;
            }

            StartLocalDraw();
            _drawingShared.Value = true;
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void RefuseDrawRpc()
        {
            StopLocalDraw();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CancelDrawRpc()
        {
            StopLocalDraw();
            _drawingShared.Value = false;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestShotRpc(byte shotId, Vector3 origin, Vector3 direction)
        {
            // The host measures the draw itself instead of trusting the player.
            float draw = IsDrawing ? _bow.GetDraw(_heldTime + _timingTolerance, _tiredTime) : 0f;
            bool isValid = IsDrawing && CanUseBow && draw >= _bow.MinDraw && IsFinite(origin) &&
                IsFinite(direction) && direction.sqrMagnitude > 0.5f;

            StopLocalDraw();
            _drawingShared.Value = false;

            if (!isValid || !_quiver.TryTakeArrow())
            {
                RefuseShotRpc(shotId);
                return;
            }

            _readyTime = Time.time + _bow.ShotCooldown;
            origin = CheckOrigin(origin);
            Vector3 velocity = direction.normalized * _bow.GetArrowSpeed(draw);

            _shotDamage[shotId] = _bow.GetDamage(draw);
            Arrow arrow = SpawnArrow(shotId, origin, velocity);
            arrow.MakeAuthoritative(this, shotId, _self, IsOwnedByServer, _lag.GetRewind());

            Fired?.Invoke();
            ShowShotRpc(shotId, origin, velocity);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void RefuseShotRpc(byte shotId)
        {
            if (!IsServer && _arrows.Remove(shotId, out Arrow arrow) && arrow != null)
            {
                Destroy(arrow.gameObject);
            }
        }

        // The shooter already has their own copy, so only the other players need this one.
        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void ShowShotRpc(byte shotId, Vector3 origin, Vector3 velocity)
        {
            if (!IsOwner)
            {
                SpawnArrow(shotId, origin, velocity);
                Fired?.Invoke();
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShowWallHitRpc(byte shotId, Vector3 point, Vector3 direction)
        {
            if (_arrows.TryGetValue(shotId, out Arrow arrow) && arrow != null)
            {
                arrow.Stick(point, direction, null, null);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShowCharacterHitRpc(byte shotId, NetworkBehaviourReference targetReference, HitOutcome outcome,
            float damage, bool isHeadshot, Vector3 localPoint, Vector3 localDirection)
        {
            if (!targetReference.TryGet(out HitTarget target))
            {
                return;
            }

            Transform targetTransform = target.transform;
            Vector3 point = targetTransform.position + targetTransform.rotation * localPoint;
            Vector3 direction = targetTransform.rotation * localDirection;

            if (_arrows.TryGetValue(shotId, out Arrow arrow) && arrow != null)
            {
                // A parried arrow is knocked out of the air.
                if (outcome == HitOutcome.Parried)
                {
                    Destroy(arrow.gameObject);
                }
                else
                {
                    arrow.Stick(point, direction, target.ArrowAnchor, target.Health);
                }
            }

            target.ShowHit(outcome, damage, new Vector3(direction.x, 0f, direction.z).normalized, isHeadshot);
            ArrowHit?.Invoke(outcome, point, isHeadshot);
        }

        // ---------- Every frame ----------

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            // Dodging, getting staggered, dying or switching weapon lowers the bow.
            if (IsDrawing && (IsOwner || IsServer) && !CanUseBow)
            {
                StopLocalDraw();
                if (IsServer)
                {
                    _drawingShared.Value = false;
                }
            }

            if (IsDrawing)
            {
                AdvanceDraw();
            }

            if (IsOwner)
            {
                _pitchShared.Value = _look.Pitch;
                _aimingShared.Value = IsAiming;
                _sway.Tick(IsAiming, IsDrawing ? Draw : 1f, _bow.BloomMultiplier);
                _look.SensitivityMultiplier = IsAiming ? Menus.GameSettings.AimSensitivity : 1f;
                LimitMovement();
            }
        }

        private void AdvanceDraw()
        {
            _heldTime += Time.deltaTime;
            _reachedFullDraw |= _heldTime >= _bow.DrawTime;

            // Only the owner and the host know this player's stamina.
            if ((!IsOwner && !IsServer) || _heldTime < _bow.DrawTime + _bow.FreeHoldTime)
            {
                return;
            }

            if (IsServer)
            {
                _stamina.Drain(_bow.HoldStaminaDrain * Time.deltaTime);
            }

            if (_tiredTime > 0f || _stamina.Normalized <= 0f)
            {
                _tiredTime += Time.deltaTime;
            }
        }

        private void LimitMovement()
        {
            if (IsDrawing || IsAiming)
            {
                _controller.SprintAllowed = false;
                _controller.SpeedMultiplier *= IsDrawing ? _bow.DrawingMoveMultiplier : _bow.AimingMoveMultiplier;
            }
        }

        private void StartLocalDraw()
        {
            IsDrawing = true;
            _heldTime = 0f;
            _tiredTime = 0f;
            _reachedFullDraw = false;
        }

        private void StopLocalDraw()
        {
            IsDrawing = false;
        }

        private void HandleDrawingShared(bool previous, bool current)
        {
            // The owner and the host already track this themselves.
            if (IsOwner || IsServer)
            {
                return;
            }

            if (current)
            {
                StartLocalDraw();
            }
            else
            {
                StopLocalDraw();
            }
        }

        private Arrow SpawnArrow(byte shotId, Vector3 origin, Vector3 velocity)
        {
            Arrow arrow = Instantiate(_arrowPrefab);
            arrow.Launch(origin, velocity, _bow, _wallMask);
            _arrows[shotId] = arrow;
            return arrow;
        }

        private Vector3 GetLaunchPoint(Vector3 feet, Quaternion facing)
        {
            Vector3 grip = _gripOffset;
            grip.y *= _controller.HeightFraction;
            return feet + facing * (grip + Quaternion.Euler(AimPitch, 0f, 0f) * Vector3.forward * _tipDistance);
        }

        // Host only: stops arrows starting far from the player or on the other side of a wall.
        private Vector3 CheckOrigin(Vector3 reported)
        {
            Vector3 expected = GetLaunchPoint(_self.LatestPosition, _self.LatestRotation);
            Vector3 origin = (reported - expected).sqrMagnitude <= _originTolerance * _originTolerance
                ? reported
                : expected;

            Vector3 chest = _self.LatestPosition + Vector3.up * (_controller.Height * 0.6f);
            return Physics.Linecast(chest, origin, _wallMask, QueryTriggerInteraction.Ignore) ? chest : origin;
        }

        // A direction from the eyes, turned by some degrees (x right, y down). A person looks
        // through the camera; a bot looks where its body and head point.
        private Vector3 GetAimDirection(Vector2 degrees)
        {
            Quaternion view = _camera != null
                ? _camera.transform.rotation
                : transform.rotation * Quaternion.Euler(AimPitch, 0f, 0f);
            return view * Quaternion.Euler(degrees.y, degrees.x, 0f) * Vector3.forward;
        }

        // The camera looks from over the shoulder, so first find what is under the crosshair,
        // then point the arrow from the bow to that spot. Gravity still pulls it down after.
        private Vector3 GetShotDirection(Vector3 origin, Vector3 aim)
        {
            // A bot has no over-the-shoulder camera, so it sights straight along the arrow.
            Vector3 eye = _camera != null ? _camera.transform.position : origin;

            // Start level with the player, so nothing behind them is picked.
            Vector3 start = eye + aim * Mathf.Max(0f, Vector3.Dot(origin - eye, aim));
            Vector3 point = start + aim * GetClosestHit(start, aim, _aimRange);
            Vector3 direction = (point - origin).normalized;

            // Something right against the face would send the arrow sideways.
            return Vector3.Dot(direction, aim) > 0.7f ? direction : aim;
        }

        // Distance to the first solid thing that isn't this player, or the range if there is none.
        private float GetClosestHit(Vector3 start, Vector3 direction, float range)
        {
            int count = Physics.RaycastNonAlloc(start, direction, _aimHits, range, _aimMask,
                QueryTriggerInteraction.Ignore);

            float distance = range;
            for (int i = 0; i < count; i++)
            {
                if (_aimHits[i].distance < distance && !_aimHits[i].transform.IsChildOf(transform))
                {
                    distance = _aimHits[i].distance;
                }
            }

            return distance;
        }

        private static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }
    }
}
