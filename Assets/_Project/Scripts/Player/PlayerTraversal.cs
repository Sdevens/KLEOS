using SurvivalGame.Combat;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Player
{
    /// <summary>
    /// Mantling, vaulting and ladders. Mantling and vaulting are automatic (Fortnite style): moving into a ledge up to
    /// about chest height pulls the character up onto it; running at a low, thin obstacle hurdles it. Jumping at a
    /// ledge reaches a little higher. Walking into a <see cref="Ladder"/> grabs it (or walking off the top edge onto
    /// it); W and S climb, Jump pushes off, Crouch lets go, a hit knocks you off, and the top steps out onto the roof.
    /// <para>
    /// Run by the owner, like all movement (bots too: they press the same move keys). The move itself is a short set
    /// path with the collider off (<see cref="PlayerController.BeginScriptedMove"/>), checked for room before it
    /// starts, so it never ends inside a wall. What kind of move is playing and how long it lasts are shared, so
    /// everyone sees the same body pose (<see cref="SurvivalGame.Characters.BeanAnimator.SetTraversal"/>). No attacking, blocking or casting
    /// during a move (<see cref="IActionLock"/>).
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-5)] // After PlayerLook, before PlayerController: a jump into a ledge becomes a mantle.
    [RequireComponent(typeof(PlayerController))]
    public class PlayerTraversal : NetworkBehaviour, IActionLock
    {
        private struct Ledge
        {
            public TraversalKind Kind;
            public Vector3 End;
            public float TopY;
            public Vector3 Facing;
            public float WallDistance;
        }

        [Header("Mantle")]
        [Tooltip("Highest ledge pulled up onto from the ground, in meters above the feet (chest height is about 1.3).")]
        [SerializeField, Min(0.5f)] private float _mantleHeight = 1.45f;
        [Tooltip("Highest ledge reached from a jump, in meters above the ground jumped from.")]
        [SerializeField, Min(0.5f)] private float _jumpMantleHeight = 2.1f;
        [Tooltip("Pushing into a ledge this long starts a mantle, in seconds (a jump at it starts one at once).")]
        [SerializeField, Min(0f)] private float _pushTime = 0.12f;
        [Tooltip("How long a mantle takes: this, plus the next value per meter of height, in seconds.")]
        [SerializeField, Min(0.05f)] private float _mantleTime = 0.24f;
        [SerializeField, Min(0f)] private float _mantleTimePerMeter = 0.12f;
        [Tooltip("Speed kept after a mantle, in meters per second (at least).")]
        [SerializeField, Min(0f)] private float _mantleExitSpeed = 3f;

        [Header("Vault")]
        [Tooltip("Highest obstacle hurdled at a run, in meters.")]
        [SerializeField, Min(0.3f)] private float _vaultHeight = 1.2f;
        [Tooltip("Thickest obstacle hurdled, in meters.")]
        [SerializeField, Min(0.1f)] private float _vaultThickness = 1.1f;
        [Tooltip("At least this ground speed hurdles low obstacles without stopping, in meters per second.")]
        [SerializeField, Min(0f)] private float _vaultSpeed = 5f;
        [Tooltip("How far ahead a running vault starts, in meters from the body's edge.")]
        [SerializeField, Min(0.1f)] private float _vaultReach = 0.9f;
        [Tooltip("Lowest drop on the far side of a vault, in meters below the ground it started from.")]
        [SerializeField, Min(0f)] private float _vaultMaxDrop = 2.5f;

        [Header("Ladders")]
        [Tooltip("Climbing speed, in meters per second.")]
        [SerializeField, Min(0.5f)] private float _climbSpeed = 5.5f;
        [Tooltip("How far from the ladder a climber grabs it, in meters from the body's edge.")]
        [SerializeField, Min(0.1f)] private float _grabReach = 0.45f;
        [Tooltip("Speed of the push away from the wall when jumping off, in meters per second.")]
        [SerializeField, Min(0f)] private float _pushOffSpeed = 3.5f;

        [Header("Detection")]
        [Tooltip("What can be climbed. Characters are always left out.")]
        [SerializeField] private LayerMask _climbMask = Physics.DefaultRaycastLayers;
        [Tooltip("The move keys must point within this angle of straight into the ledge, in degrees.")]
        [SerializeField, Range(10f, 90f)] private float _facingAngle = 50f;

        // Shared so everyone draws the move: which one, and how long it lasts.
        private readonly NetworkVariable<byte> _shownKind = new NetworkVariable<byte>(
            writePerm: NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> _shownDuration = new NetworkVariable<float>(0.4f,
            writePerm: NetworkVariableWritePermission.Owner);

        private PlayerController _controller;
        private PlayerControls _controls;
        private PlayerLook _look;
        private SurvivalGame.Characters.BeanAnimator _locomotion;
        private int _mask;

        private bool _moving;
        private TraversalKind _kind;
        private Vector3 _start;
        private Vector3 _end;
        private Quaternion _facing;
        private float _arc;
        private float _duration;
        private float _time;
        private Vector3 _exitVelocity;
        private float _push;
        private float _shownSince;
        private Ladder _ladder;
        private float _climbHeight;
        private float _grabBlend;
        private float _nextGrab;

        /// <summary>The move playing now, as everyone sees it.</summary>
        public TraversalKind Current => (TraversalKind)_shownKind.Value;

        /// <summary>Owner only: true while a mantle, vault or climb is moving the body.</summary>
        public bool IsBusy => _moving;

        /// <summary>Owner only: the ladder being climbed, or null.</summary>
        public Ladder CurrentLadder => _moving && _kind == TraversalKind.Climb ? _ladder : null;

        public bool LocksActions => _moving || Current != TraversalKind.None;

        public float MoveMultiplier => 1f;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _controls = GetComponent<PlayerControls>();
            _look = GetComponent<PlayerLook>();
            int characters = LayerMask.NameToLayer("Character");
            _mask = _climbMask.value & ~(characters >= 0 ? 1 << characters : 0) &
                    ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
        }

        public override void OnNetworkSpawn()
        {
            _shownKind.OnValueChanged += OnShownChanged;
            _controller.ScriptedMoveCancelled += OnCancelled;
        }

        public override void OnNetworkDespawn()
        {
            _shownKind.OnValueChanged -= OnShownChanged;
            _controller.ScriptedMoveCancelled -= OnCancelled;
        }

        private void OnShownChanged(byte previous, byte current)
        {
            _shownSince = Time.time;
        }

        // A teleport took the body away mid-move.
        private void OnCancelled()
        {
            _moving = false;
            _ladder = null;
            _shownKind.Value = (byte)TraversalKind.None;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsOwner)
            {
                if (_moving && _kind == TraversalKind.Climb)
                {
                    StepClimb();
                }
                else if (_moving)
                {
                    StepMove();
                }
                else
                {
                    TryStart();
                }
            }

            ShowPose();
        }

        private void ShowPose()
        {
            if (_locomotion == null)
            {
                _locomotion = GetComponent<SurvivalGame.Characters.BeanAnimator>();
                if (_locomotion == null)
                {
                    return;
                }
            }

            float progress = IsOwner && _moving
                ? _time / _duration
                : (Time.time - _shownSince) / Mathf.Max(0.05f, _shownDuration.Value);
            _locomotion.SetTraversal(Current, progress);
        }

        private void TryStart()
        {
            Vector3 direction = _controller.MoveDirection;
            if (direction == Vector3.zero || _controller.InputLocked || _controller.IsRooted || !_controller.SprintAllowed ||
                _controller.IsScriptedMove)
            {
                _push = 0f;
                return;
            }

            // Ladders even when crouched (creeping to a roof edge to climb down is natural); mantles and vaults not.
            if (Time.time >= _nextGrab && TryGrabLadder(direction))
            {
                return;
            }

            if (_controller.IsCrouching)
            {
                _push = 0f;
                return;
            }

            bool grounded = _controller.IsGrounded;
            bool jump = _controls.Jump.WasPressedThisFrame;
            float speed = _controller.HorizontalVelocity.magnitude;
            bool running = speed >= _vaultSpeed;
            float reach = running ? _vaultReach : 0.3f;

            if (!FindLedge(direction, reach, grounded, running, out Ledge ledge))
            {
                _push = 0f;
                return;
            }

            bool touching = ledge.WallDistance <= 0.12f;
            _push = touching ? _push + Time.deltaTime : 0f;
            bool pressing = touching && (_push >= _pushTime || jump || !grounded);

            if (ledge.Kind == TraversalKind.Vault && (running || pressing))
            {
                Begin(ledge, Mathf.Max(speed, _vaultSpeed), direction);
            }
            else if (ledge.Kind == TraversalKind.Mantle && pressing)
            {
                Begin(ledge, speed, direction);
            }
        }

        // Looks for something to climb in the move direction: a wall face, its top, and room to stand (a mantle) or
        // a far side to land on (a vault).
        private bool FindLedge(Vector3 direction, float reach, bool grounded, bool running, out Ledge ledge)
        {
            ledge = default;
            Vector3 feet = transform.position;
            float radius = _controller.Radius;
            float step = Mathf.Min(0.62f, _controller.StandingHeight * 0.4f);
            float highest = grounded
                ? feet.y + _mantleHeight
                : Mathf.Max(feet.y + _mantleHeight, _controller.LastGroundHeight + _jumpMantleHeight);

            // 1. A wall face somewhere between knee height and the highest ledge (the band starts below step height, so
            // low fences are found too; anything the collider steps up anyway is skipped by the top check below).
            float probeRadius = radius * 0.7f;
            Vector3 low = feet + Vector3.up * (step * 0.5f + probeRadius);
            Vector3 high = new Vector3(feet.x, Mathf.Max(low.y, highest - probeRadius), feet.z);
            float probeDistance = radius - probeRadius + reach;
            if (!Physics.CapsuleCast(low, high, probeRadius, direction, out RaycastHit wall, probeDistance,
                    _mask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            // A capsule that touches a top edge reports a tilted normal: a straight ray just under the contact finds
            // the real face.
            float rayY = Mathf.Max(feet.y + step * 0.4f, wall.point.y - 0.08f);
            if (Physics.Raycast(new Vector3(feet.x, rayY, feet.z), direction, out RaycastHit face, radius + reach + 0.2f,
                    _mask, QueryTriggerInteraction.Ignore) && face.collider == wall.collider)
            {
                wall.normal = face.normal;
                wall.point = face.point;
                wall.distance = Mathf.Max(0f, face.distance - radius + (radius - probeRadius));
            }

            Vector3 normal = new Vector3(wall.normal.x, 0f, wall.normal.z);
            if (wall.normal.y > 0.4f || normal.sqrMagnitude < 0.01f || IsForbidden(wall.collider))
            {
                return false;
            }

            normal.Normalize();
            if (Vector3.Angle(direction, -normal) > _facingAngle)
            {
                return false;
            }

            // 2. The top of it, just past the edge.
            Vector3 edge = new Vector3(wall.point.x, 0f, wall.point.z) - normal * 0.15f;
            float castFrom = highest + 0.5f;
            Vector3 above = new Vector3(edge.x, castFrom, edge.z);
            if (Physics.CheckSphere(above, 0.12f, _mask, QueryTriggerInteraction.Ignore) ||
                !Physics.SphereCast(above, 0.12f, Vector3.down, out RaycastHit top, castFrom - (feet.y + step * 0.8f),
                    _mask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            float topY = top.point.y;
            if (top.normal.y < 0.7f || topY > highest || topY < feet.y + step * 0.8f || IsForbidden(top.collider))
            {
                return false;
            }

            ledge.TopY = topY;
            ledge.Facing = -normal;
            ledge.WallDistance = Mathf.Max(0f, wall.distance - (radius - probeRadius));
            Vector3 wallFlat = new Vector3(wall.point.x, 0f, wall.point.z);

            // 3. A vault: low enough, and the far side drops away within the thickness limit.
            if (topY - feet.y <= _vaultHeight && (running || !HasRoomOnTop(wallFlat, normal, radius, topY, out _)) &&
                FindVaultLanding(wallFlat, normal, radius, topY, feet.y, out Vector3 landing))
            {
                ledge.Kind = TraversalKind.Vault;
                ledge.End = landing;
                return true;
            }

            // 4. A mantle: room to stand on top, and a clear way up and over the edge.
            if (HasRoomOnTop(wallFlat, normal, radius, topY, out Vector3 stand) && IsWayClear(feet, stand, radius, topY))
            {
                ledge.Kind = TraversalKind.Mantle;
                ledge.End = stand;
                return true;
            }

            return false;
        }

        private bool HasRoomOnTop(Vector3 wallFlat, Vector3 normal, float radius, float topY, out Vector3 stand)
        {
            Vector3 spot = wallFlat - normal * (radius + 0.2f);
            stand = new Vector3(spot.x, topY, spot.z);
            if (!Physics.Raycast(new Vector3(spot.x, topY + 0.5f, spot.z), Vector3.down, out RaycastHit floor, 0.9f, _mask,
                    QueryTriggerInteraction.Ignore) || floor.normal.y < 0.7f || Mathf.Abs(floor.point.y - topY) > 0.25f)
            {
                return false;
            }

            stand.y = floor.point.y + 0.02f;
            return IsRoomToStand(stand, radius);
        }

        private bool FindVaultLanding(Vector3 wallFlat, Vector3 normal, float radius, float topY, float startY, out Vector3 landing)
        {
            landing = default;
            float thickness = -1f;
            for (float d = 0.15f; d <= _vaultThickness + 0.01f; d += 0.15f)
            {
                Vector3 probe = wallFlat - normal * d;
                if (!Physics.Raycast(new Vector3(probe.x, topY + 0.3f, probe.z), Vector3.down, out RaycastHit hit, 0.65f, _mask,
                        QueryTriggerInteraction.Ignore))
                {
                    thickness = d;
                    break;
                }
            }

            if (thickness < 0f)
            {
                return false;
            }

            Vector3 far = wallFlat - normal * (thickness + radius + 0.35f);
            float bottom = startY - _vaultMaxDrop;
            if (!Physics.Raycast(new Vector3(far.x, topY + 0.3f, far.z), Vector3.down, out RaycastHit ground,
                    topY + 0.3f - bottom, _mask, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.65f ||
                ground.point.y > topY - 0.3f)
            {
                return false;
            }

            landing = ground.point + Vector3.up * 0.02f;
            return IsRoomToStand(landing, radius) && IsWayClear(new Vector3(wallFlat.x, startY, wallFlat.z) + normal * radius,
                landing, radius * 0.8f, topY);
        }

        private bool IsRoomToStand(Vector3 feet, float radius)
        {
            float height = _controller.StandingHeight;
            return !Physics.CheckCapsule(feet + Vector3.up * (radius + 0.05f), feet + Vector3.up * (height - radius),
                radius * 0.95f, _mask, QueryTriggerInteraction.Ignore);
        }

        // The body rises at its own spot to just above the top, then crosses to the end: both must be free.
        private bool IsWayClear(Vector3 from, Vector3 to, float radius, float topY)
        {
            float height = _controller.StandingHeight * 0.85f;
            Vector3 riseBottom = new Vector3(from.x, topY + 0.1f + radius, from.z);
            Vector3 riseTop = new Vector3(from.x, topY + height - radius, from.z);
            if (Physics.CheckCapsule(riseBottom, riseTop, radius * 0.9f, _mask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            Vector3 across = new Vector3(to.x - from.x, 0f, to.z - from.z);
            return !Physics.CapsuleCast(riseBottom, riseTop, radius * 0.9f, across.normalized, across.magnitude, _mask,
                QueryTriggerInteraction.Ignore);
        }

        private static bool IsForbidden(Collider collider)
        {
            return collider == null || collider.isTrigger || collider.GetComponentInParent<NoMantle>() != null;
        }

        private void Begin(Ledge ledge, float speed, Vector3 direction)
        {
            _moving = true;
            _kind = ledge.Kind;
            _start = transform.position;
            _end = ledge.End;
            _time = 0f;
            _push = 0f;

            float height = Mathf.Max(0f, ledge.TopY - _start.y);
            if (_kind == TraversalKind.Vault)
            {
                // Keep the run going: the hurdle takes as long as covering the ground at running speed.
                Vector3 flat = _end - _start;
                flat.y = 0f;
                _duration = Mathf.Clamp(flat.magnitude / Mathf.Max(speed, 1f), 0.34f, 0.6f);
                _facing = Quaternion.LookRotation(flat.sqrMagnitude > 0.01f ? flat : ledge.Facing);
                float clear = ledge.TopY + 0.12f - Mathf.Lerp(_start.y, _end.y, 0.5f);
                _arc = Mathf.Max(0.15f, clear);
                _exitVelocity = _facing * Vector3.forward * Mathf.Max(speed * 0.95f, _vaultSpeed);
            }
            else
            {
                _duration = _mantleTime + _mantleTimePerMeter * height;
                _facing = Quaternion.LookRotation(ledge.Facing);
                _exitVelocity = direction * Mathf.Max(_mantleExitSpeed, speed * 0.6f);
            }

            _controller.BeginScriptedMove();
            _shownDuration.Value = _duration;
            _shownKind.Value = (byte)_kind;
        }

        // Walking into the foot of a ladder (or jumping at it), or walking off the top edge onto it.
        private bool TryGrabLadder(Vector3 direction)
        {
            Vector3 feet = transform.position;
            float radius = _controller.Radius;
            foreach (Ladder ladder in Ladder.All)
            {
                Vector3 facing = ladder.Facing;
                Vector3 offset = feet - ladder.Foot;
                Vector3 side = Vector3.Cross(Vector3.up, facing);
                if (Mathf.Abs(Vector3.Dot(offset, side)) > ladder.Width * 0.5f + 0.25f)
                {
                    continue;
                }

                // How far in front of the wall the body is (negative = on the roof past the wall).
                float front = -Vector3.Dot(offset, facing);
                float height = offset.y;

                bool fromBelow = height > -0.6f && height < ladder.Height - 1.2f && front > 0f &&
                                 front < radius + _grabReach + 0.15f && Vector3.Dot(direction, facing) > 0.55f;
                bool fromAbove = Mathf.Abs(height - ladder.Height) < 0.6f && front < 0.2f &&
                                 front > -(ladder.ExitDistance + 0.7f) && Vector3.Dot(direction, -facing) > 0.6f &&
                                 _controller.IsGrounded;
                if (!fromBelow && !fromAbove)
                {
                    continue;
                }

                _ladder = ladder;
                _climbHeight = fromAbove ? ladder.Height - 1.3f : Mathf.Clamp(height, 0f, ladder.Height - 1.2f);
                _grabBlend = 0f;
                _kind = TraversalKind.Climb;
                _moving = true;
                _push = 0f;
                _controls.Crouch.SwitchOff();
                _controller.BeginScriptedMove();
                _shownKind.Value = (byte)TraversalKind.Climb;
                return true;
            }

            return false;
        }

        private void StepClimb()
        {
            Ladder ladder = _ladder;
            if (ladder == null)
            {
                LetGo(Vector3.zero);
                return;
            }

            Vector3 facing = ladder.Facing;

            // Knocked off by a hit or a stagger, or dying.
            if (_controller.InputLocked)
            {
                LetGo(-facing * 1.5f);
                return;
            }

            if (_controls.Jump.WasPressedThisFrame)
            {
                LetGo(-facing * _pushOffSpeed + Vector3.up * 2.5f);
                return;
            }

            if (_controls.Crouch.WasPressedThisFrame)
            {
                _controls.Crouch.SwitchOff();
                LetGo(-facing * 0.8f);
                return;
            }

            // W climbs toward where the camera looks: up when facing the wall, down when looking away from it (as when
            // stepping off the top onto the ladder).
            Vector3 view = Quaternion.Euler(0f, _look.CameraYaw, 0f) * Vector3.forward;
            float input = _controller.MoveInput.y * (Vector3.Dot(view, facing) < -0.3f ? -1f : 1f);
            _climbHeight += input * _climbSpeed * Time.deltaTime;

            // Off the bottom: step back onto the ground.
            if (_climbHeight <= 0f && input < 0f)
            {
                _climbHeight = 0f;
                SetClimbPose(ladder, 1f);
                LetGo(Vector3.zero);
                return;
            }

            // Hands at the top: pull up and step out onto the roof (a mantle onto the landing).
            if (_climbHeight >= ladder.Height - 1.1f && input > 0f)
            {
                Vector3 exit = ladder.Top + facing * ladder.ExitDistance;
                if (Physics.Raycast(exit + Vector3.up * 1.2f, Vector3.down, out RaycastHit floor, 2f, _mask,
                        QueryTriggerInteraction.Ignore))
                {
                    exit.y = floor.point.y + 0.02f;
                }

                _ladder = null;
                Begin(new Ledge
                {
                    Kind = TraversalKind.Mantle,
                    End = exit,
                    TopY = ladder.Top.y,
                    Facing = facing,
                }, 0f, facing);
                return;
            }

            _climbHeight = Mathf.Clamp(_climbHeight, 0f, ladder.Height - 1.1f);
            _grabBlend = Mathf.MoveTowards(_grabBlend, 1f, Time.deltaTime / 0.22f);
            SetClimbPose(ladder, _grabBlend);
        }

        // On the ladder: body just off the rungs, facing the wall. Blend eases the body onto it after a grab.
        private void SetClimbPose(Ladder ladder, float blend)
        {
            Vector3 facing = ladder.Facing;
            Vector3 target = ladder.Foot + Vector3.up * _climbHeight - facing * (_controller.Radius + 0.16f);
            Quaternion rotation = Quaternion.LookRotation(facing);
            float ease = blend >= 1f ? 1f : 1f - Mathf.Exp(-18f * Time.deltaTime);
            _controller.SetScriptedPose(Vector3.Lerp(transform.position, target, ease),
                Quaternion.Slerp(transform.rotation, rotation, ease));
        }

        private void LetGo(Vector3 velocity)
        {
            _moving = false;
            _ladder = null;
            _nextGrab = Time.time + 0.4f;
            _shownKind.Value = (byte)TraversalKind.None;
            _controller.EndScriptedMove(velocity);
        }

        private void StepMove()
        {
            _time += Time.deltaTime;
            float t = Mathf.Clamp01(_time / _duration);
            Vector3 position;
            if (_kind == TraversalKind.Vault)
            {
                // Straight across at an even speed, over an arc that clears the top.
                position = Vector3.Lerp(_start, _end, t);
                position.y += 4f * _arc * t * (1f - t);
            }
            else
            {
                // Up first (fast, easing out), then forward over the edge.
                float up = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.62f), 2f);
                float across = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.3f) / 0.7f));
                position = new Vector3(
                    Mathf.Lerp(_start.x, _end.x, across),
                    Mathf.Lerp(_start.y, _end.y, up),
                    Mathf.Lerp(_start.z, _end.z, across));
            }

            Quaternion rotation = Quaternion.Slerp(transform.rotation, _facing, 1f - Mathf.Exp(-25f * Time.deltaTime));
            _controller.SetScriptedPose(position, rotation);

            if (t >= 1f)
            {
                _moving = false;
                _shownKind.Value = (byte)TraversalKind.None;
                _controller.EndScriptedMove(_exitVelocity);
            }
        }
    }
}
