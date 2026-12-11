using SurvivalGame.SurvivalStats;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace SurvivalGame.Player
{
    /// <summary>
    /// Walk, sprint, crouch and jump. Only the player who owns this character moves it;
    /// NetworkTransform then copies the position to everyone else. Combat uses the public
    /// methods here to slow, dash, push or freeze the player.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(NetworkTransform))]
    [RequireComponent(typeof(Stamina))]
    [RequireComponent(typeof(PlayerControls))]
    public class PlayerController : NetworkBehaviour
    {
        // Small constant downward push that keeps the player stuck to the ground.
        private const float GroundedVelocity = -2f;

        [Header("References")]
        [Tooltip("The visible capsule. Squashed when crouching.")]
        [SerializeField] private Transform _body;
        [Tooltip("The point the camera follows.")]
        [SerializeField] private Transform _cameraTarget;
        [Tooltip("How long the legs are when standing, in meters. The torso sits on top of them.")]
        [SerializeField, Min(0f)] private float _legLength = 0.82f;
        [Tooltip("Width of the slightly oversized head, in meters. The head is never squashed, so a crouch keeps it round.")]
        [SerializeField, Min(0.1f)] private float _headSize = 0.42f;
        [Tooltip("Where the top of the torso (the neck) is when standing, in meters above the feet. It reaches a little into the head.")]
        [SerializeField, Min(0.5f)] private float _neckHeight = 1.4f;
        [Tooltip("Width of the torso across the chest and shoulders, in meters. It is about 0.62 as deep.")]
        [SerializeField, Min(0.1f)] private float _torsoWidth = 0.46f;

        [Header("Speeds (meters per second)")]
        [SerializeField, Min(0f)] private float _walkSpeed = 4f;
        [Tooltip("Holding Shift. Costs no stamina.")]
        [SerializeField, Min(0f)] private float _runSpeed = 7.5f;
        [Tooltip("Double-tap Shift and hold. Uses stamina: little while travelling, a lot in a fight (see Stamina).")]
        [SerializeField, Min(0f)] private float _sprintSpeed = 11f;
        [Tooltip("Speed share on a road or a main city avenue (walking, running and sprinting alike).")]
        [SerializeField, Min(1f)] private float _roadSpeedMultiplier = 1.2f;
        [Tooltip("How quickly the road boost comes and goes, in seconds.")]
        [SerializeField, Min(0.01f)] private float _roadBlendTime = 0.4f;
        [Tooltip("Longest gap between the two Shift taps that starts a sprint.")]
        [SerializeField, Min(0.05f)] private float _doubleTapWindow = 0.3f;
        [SerializeField, Min(0f)] private float _crouchSpeed = 2f;
        [Tooltip("How quickly the player reaches full speed and stops.")]
        [SerializeField, Min(0f)] private float _acceleration = 40f;
        [Tooltip("How quickly knockback fades. Higher means shorter slides.")]
        [SerializeField, Min(0.1f)] private float _knockbackFriction = 20f;

        [Header("Steps")]
        [Tooltip("Tallest ledge the player walks or runs straight up without jumping, in meters. Temple steps are " +
                 "0.4 to 0.6 m (the builders' marble steps), so this must stay above that.")]
        [SerializeField, Min(0f)] private float _stepHeight = 0.62f;

        [Header("Jumping")]
        [SerializeField, Min(0f)] private float _jumpHeight = 1.2f;
        [SerializeField] private float _gravity = -20f;
        [Tooltip("Grace period for jumping just after leaving the ground, in seconds.")]
        [SerializeField, Min(0f)] private float _coyoteTime = 0.1f;

        [Header("Crouching")]
        [SerializeField, Min(1f)] private float _standingHeight = 1.8f;
        [SerializeField, Min(0.5f)] private float _crouchingHeight = 1.25f;
        [Tooltip("How fast the capsule changes height, in meters per second.")]
        [SerializeField, Min(0.1f)] private float _crouchTransitionSpeed = 8f;
        [Tooltip("Height of the camera point, as a fraction of the player's current height.")]
        [SerializeField, Range(0f, 1f)] private float _cameraHeightFraction = 0.8f;
        [Tooltip("What counts as a ceiling when trying to stand up.")]
        [SerializeField] private LayerMask _ceilingMask = Physics.DefaultRaycastLayers;

        // Written by the owner and copied to everyone, so other players see the crouch too.
        private readonly NetworkVariable<bool> _isCrouching = new NetworkVariable<bool>(
            writePerm: NetworkVariableWritePermission.Owner);

        private CharacterController _controller;
        private NetworkTransform _networkTransform;
        private Stamina _stamina;
        private PlayerLook _look;
        private PlayerControls _controls;
        private Vector3 _horizontalVelocity;
        private Vector3 _pushVelocity;
        private Vector3 _dashVelocity;
        private float _dashTimer;
        private float _freezeTimer;
        private float _verticalVelocity;
        private float _coyoteTimer;
        private bool _autoRun;
        private float _lastShiftTap = -10f;
        private bool _sprintLatched;
        private bool _autoRunPaused;
        private float _roadBoost;
        private float _nextRoadCheck;
        private bool _roadUnderfoot;

        /// <summary>Scales movement speed, for example while attacking.</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>When true the player cannot walk, jump or crouch (staggered or dead).</summary>
        public bool InputLocked { get; set; }

        /// <summary>Walking speed share while channeling a beam. Set by the magic script, 1 otherwise.</summary>
        public float MagicSpeedMultiplier { get; set; } = 1f;

        /// <summary>
        /// Developer tools and automated tests only (noclip and flying): while set, it is asked each frame for this
        /// frame's movement and replaces walking, jumping and gravity on the owner. <see cref="DevNoclip"/> also turns
        /// off collisions so the character passes through walls and ground.
        /// </summary>
        public System.Func<float, Vector3> DevMover { get; set; }

        /// <summary>With <see cref="DevMover"/> set: true passes through everything.</summary>
        public bool DevNoclip { get; set; }

        private bool _devCollisionOff;

        private float _rootedUntil;

        /// <summary>True while vines hold this character in place: no walking, no jumping.</summary>
        public bool IsRooted => Time.time < _rootedUntil;

        /// <summary>Owner only: holds the character in place for this long (zero lets go).</summary>
        public void Root(float seconds)
        {
            _rootedUntil = seconds > 0f ? Time.time + seconds : 0f;
            if (seconds > 0f)
            {
                _horizontalVelocity = Vector3.zero;
            }
        }

        /// <summary>When false the player cannot sprint (attacking or blocking).</summary>
        public bool SprintAllowed { get; set; } = true;

        /// <summary>The movement keys: x is left/right, y is back/forward.</summary>
        public Vector2 MoveInput { get; private set; }

        /// <summary>The move keys turned into the body's own frame (x right, y forward), for dodges and lunges.</summary>
        public Vector2 BodyMoveInput
        {
            get
            {
                Vector3 world = Quaternion.Euler(0f, _look.CameraYaw, 0f) * new Vector3(MoveInput.x, 0f, MoveInput.y);
                Vector3 local = Quaternion.Inverse(transform.rotation) * world;
                return new Vector2(local.x, local.z);
            }
        }

        public bool IsSprinting { get; private set; }

        /// <summary>True only for the stamina-using sprint (double-tap Shift), not the free run.</summary>
        public bool IsFullSprint { get; private set; }

        public bool IsGrounded => _coyoteTimer > 0f;

        /// <summary>Owner only: 0 off the road, 1 with the full road boost (it eases in and out).</summary>
        public float RoadBoost => _roadBoost;

        /// <summary>On the owner's computer, whether the feet are on the ground; elsewhere null (only the owner knows).</summary>
        public bool? IsOwnerGrounded => IsSpawned && IsOwner ? IsGrounded : (bool?)null;

        public bool IsCrouching => _isCrouching.Value;

        /// <summary>
        /// Owner only: true while a mantle, vault or ladder climb moves the body along a set path
        /// (<see cref="PlayerTraversal"/>). Gravity, the keys and collisions are off; the move keys are still read.
        /// </summary>
        public bool IsScriptedMove { get; private set; }

        /// <summary>The ground speed the keys are aiming for right now (owner only), for mantles and vaults.</summary>
        public Vector3 HorizontalVelocity => _horizontalVelocity;

        /// <summary>The camera-relative direction the move keys point, flat and normalized; zero when no key is held.</summary>
        public Vector3 MoveDirection
        {
            get
            {
                if (MoveInput.sqrMagnitude < 0.01f)
                {
                    return Vector3.zero;
                }

                return (Quaternion.Euler(0f, _look.CameraYaw, 0f) * new Vector3(MoveInput.x, 0f, MoveInput.y)).normalized;
            }
        }

        /// <summary>What the collider bumped into on the last move (owner only).</summary>
        public CollisionFlags LastCollisions { get; private set; }

        /// <summary>Height of the ground last stood on (owner only), to judge how high a ledge is from a jump.</summary>
        public float LastGroundHeight { get; private set; }

        /// <summary>Raised on the owner when a teleport cuts a scripted move short.</summary>
        public event System.Action ScriptedMoveCancelled;

        /// <summary>Owner only: hands the body to a scripted move. Speed is dropped; the collider is switched off.</summary>
        public void BeginScriptedMove()
        {
            IsScriptedMove = true;
            _autoRunPaused = _autoRun;
            _horizontalVelocity = Vector3.zero;
            _pushVelocity = Vector3.zero;
            _dashTimer = 0f;
            _verticalVelocity = 0f;
            _controller.enabled = false;
        }

        /// <summary>Owner only: puts the body on the scripted path. Other players see it through the NetworkTransform.</summary>
        public void SetScriptedPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>Owner only: gives the body back to normal movement, moving at this speed.</summary>
        public void EndScriptedMove(Vector3 velocity)
        {
            _controller.enabled = true;
            IsScriptedMove = false;
            _horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
            _verticalVelocity = velocity.y;
            _coyoteTimer = _coyoteTime;
            _autoRun = _autoRunPaused;
        }

        /// <summary>Owner only: how fast the body is actually moving.</summary>
        public Vector3 Velocity => _controller.velocity;

        /// <summary>The body height that weapon poses, holsters and bow grips were drawn for, in meters.</summary>
        public const float ReferenceHeight = 2f;

        /// <summary>Length of the legs when standing, in meters.</summary>
        public float LegLength => _legLength;

        /// <summary>
        /// Current height compared with the 2 m body that weapon poses are drawn for. Poses multiply their
        /// height by this, so they follow the shorter body and shrink further when crouching.
        /// </summary>
        public float HeightFraction => _controller.height / ReferenceHeight;

        /// <summary>1 when standing, smaller when crouched. Squashes the torso, tunic and legs.</summary>
        public float StandingFraction => _controller.height / _standingHeight;

        public float StandingHeight => _standingHeight;

        public float HeadSize => _headSize;

        /// <summary>Width of the chest in meters.</summary>
        public float TorsoWidth => _torsoWidth;

        /// <summary>Where the neck meets the head (the top of the torso), in meters above the feet, following crouches.</summary>
        public float NeckHeight => _neckHeight * StandingFraction;

        /// <summary>Where the middle of the head is, in meters above the feet.</summary>
        public float HeadCenterHeight => _controller.height - _headSize * 0.5f;

        public float Height => _controller.height;

        public float Radius => _controller.radius;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            MeshFilter bodyMesh = _body.GetComponent<MeshFilter>();
            if (bodyMesh != null)
            {
                bodyMesh.sharedMesh = SurvivalGame.Combat.TorsoMesh.Get();
            }

            _networkTransform = GetComponent<NetworkTransform>();
            _stamina = GetComponent<Stamina>();
            _look = GetComponent<PlayerLook>();
            _controls = GetComponent<PlayerControls>();

            // The prefab's own step offset (0.3) was too low for the temple steps; this value always wins.
            _controller.stepOffset = Mathf.Min(_stepHeight, _crouchingHeight - 0.05f);
            ApplyHeight(_standingHeight);
        }

        public override void OnNetworkSpawn()
        {
            // A CharacterController remembers its old position and would snap the player back
            // to it. Switching it off and on makes it accept the spawn point.
            _controller.enabled = false;
            _controller.enabled = true;
        }

        /// <summary>Owner only: moves at a fixed speed for a short time, ignoring the keys.</summary>
        public void Dash(Vector3 velocity, float duration)
        {
            _dashVelocity = velocity;
            _dashTimer = duration;
        }

        /// <summary>Owner only: jumps a fixed distance, ignoring the keys until landing.</summary>
        public void Leap(Vector3 offset, float height)
        {
            float airTime = GetAirTime(height);
            Dash(offset / airTime, airTime);
            _verticalVelocity = GetLaunchSpeed(height);
        }

        /// <summary>Owner only: drives the player downward fast, for a plunge attack.</summary>
        public void Slam(float speed)
        {
            _verticalVelocity = Mathf.Min(_verticalVelocity, -speed);
        }

        /// <summary>How long a jump of this height lasts on flat ground, in seconds.</summary>
        public float GetAirTime(float height)
        {
            return 2f * GetLaunchSpeed(height) / -_gravity;
        }

        /// <summary>Owner only: knockback that fades out.</summary>
        public void Push(Vector3 velocity)
        {
            _dashTimer = 0f;
            _pushVelocity = velocity;
        }

        /// <summary>Owner only: stops all movement for a moment (hit-stop).</summary>
        public void Freeze(float duration)
        {
            _freezeTimer = Mathf.Max(_freezeTimer, duration);
        }

        /// <summary>Owner only: moves instantly, without sliding across the map for other players.</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            Teleport(position, rotation, false);
        }

        /// <summary>
        /// Owner only: moves instantly. With keepMomentum the speed carries over, turned by however much the body
        /// turned, so a seamless swap does not stop the walker.
        /// </summary>
        public void Teleport(Vector3 position, Quaternion rotation, bool keepMomentum)
        {
            // A teleport (respawn, tunnel swap, dev tool) ends any mantle or climb.
            if (IsScriptedMove)
            {
                IsScriptedMove = false;
                ScriptedMoveCancelled?.Invoke();
            }

            if (keepMomentum)
            {
                Quaternion turn = rotation * Quaternion.Inverse(transform.rotation);
                _horizontalVelocity = turn * _horizontalVelocity;
                _pushVelocity = turn * _pushVelocity;
            }
            else
            {
                _horizontalVelocity = Vector3.zero;
                _pushVelocity = Vector3.zero;
                _verticalVelocity = 0f;
                _autoRun = false;
            }

            _dashTimer = 0f;

            _controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _networkTransform.Teleport(position, rotation, transform.localScale);
            _controller.enabled = true;
        }

        /// <summary>Makes this character solid to others, or lets them walk through it.</summary>
        public void SetSolid(bool isSolid)
        {
            // The owner's copy must stay on, because it also does the moving and falling.
            _controller.enabled = isSolid || IsOwner;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsOwner)
            {
                // Stay crouched if there is no room to stand up.
                // Sprinting stands you up, since crouch is a toggle and sprint can't happen crouched.
                if (_controls.Sprint.WasPressedThisFrame)
                {
                    _controls.Crouch.SwitchOff();
                    _sprintLatched = Time.time - _lastShiftTap <= _doubleTapWindow;
                    _lastShiftTap = Time.time;
                }

                if (!_controls.Sprint.IsPressed)
                {
                    _sprintLatched = false;
                }

                bool crouchOn = _controls.Crouch.IsPressed && DevMover == null;
                bool wantsCrouch = !InputLocked && crouchOn;
                _isCrouching.Value = wantsCrouch || (_isCrouching.Value && IsCeilingBlocked());
            }

            UpdateHeight();

            if (IsOwner)
            {
                // Caps Lock: one press keeps you running forward, even with W released.
                // Pressing S or crouching stops it.
                if (_controls.AutoSprint.WasPressedThisFrame)
                {
                    _autoRun = !_autoRun;
                }

                if (_isCrouching.Value || _controls.Move.y < -0.1f)
                {
                    _autoRun = false;
                }

                UpdateMovement();
            }
        }

        private void UpdateHeight()
        {
            float targetHeight = _isCrouching.Value ? _crouchingHeight : _standingHeight;
            if (!Mathf.Approximately(_controller.height, targetHeight))
            {
                ApplyHeight(Mathf.MoveTowards(_controller.height, targetHeight,
                    _crouchTransitionSpeed * Time.deltaTime));
            }
        }

        private void UpdateMovement()
        {
            Vector2 move = _controls.Move;
            if (_autoRun)
            {
                move.y = 1f;
            }

            MoveInput = InputLocked || IsRooted
                ? Vector2.zero
                : Vector2.ClampMagnitude(move, 1f);

            if (IsScriptedMove)
            {
                IsSprinting = false;
                IsFullSprint = false;
                _stamina.SetSprinting(false);
                return;
            }

            if (DevMover != null)
            {
                MoveByDevTool();
                return;
            }

            if (_devCollisionOff)
            {
                // Noclip just ended: collide again and fall from here.
                _devCollisionOff = false;
                _controller.enabled = true;
            }

            if (_freezeTimer > 0f)
            {
                _freezeTimer -= Time.deltaTime;
                return;
            }

            UpdateHorizontalVelocity();
            UpdateVerticalVelocity();

            Vector3 horizontal = _horizontalVelocity;
            if (_dashTimer > 0f)
            {
                _dashTimer -= Time.deltaTime;
                horizontal = _dashVelocity;
            }

            _pushVelocity = Vector3.MoveTowards(_pushVelocity, Vector3.zero,
                _knockbackFriction * Time.deltaTime);

            Vector3 velocity = horizontal + _pushVelocity + Vector3.up * _verticalVelocity;
            CollisionFlags collisions = _controller.Move(velocity * Time.deltaTime);
            LastCollisions = collisions;
            if (_controller.isGrounded)
            {
                LastGroundHeight = transform.position.y;
            }

            // Bumping a ceiling ends the jump instead of hovering against it.
            if ((collisions & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }
        }

        // Flying or noclip from the developer tools: no gravity, no walking, the tool decides the step.
        private void MoveByDevTool()
        {
            // Real seconds, so slow motion or a fast test run does not change flying speed (nothing moves while paused).
            Vector3 step = DevMover(Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f);
            _horizontalVelocity = Vector3.zero;
            _pushVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _dashTimer = 0f;
            IsSprinting = false;
            IsFullSprint = false;
            _stamina.SetSprinting(false);
            if (DevNoclip)
            {
                _devCollisionOff = true;
                _controller.enabled = false;
                transform.position += step;
            }
            else
            {
                if (_devCollisionOff)
                {
                    _devCollisionOff = false;
                    _controller.enabled = true;
                }

                LastCollisions = _controller.Move(step);
            }
        }

        private void UpdateHorizontalVelocity()
        {
            // The character always faces where the camera looks, so A and D strafe.
            Vector3 direction = Quaternion.Euler(0f, _look.CameraYaw, 0f) * new Vector3(MoveInput.x, 0f, MoveInput.y);
            bool isMoving = MoveInput.sqrMagnitude > 0.01f;

            bool canRun = isMoving && SprintAllowed && !_isCrouching.Value;
            IsFullSprint = canRun && !_stamina.IsExhausted && _sprintLatched && _controls.Sprint.IsPressed;
            IsSprinting = canRun && (IsFullSprint || _autoRun || _controls.Sprint.IsPressed);
            _stamina.SetSprinting(IsFullSprint);

            float speed = _isCrouching.Value ? _crouchSpeed : IsFullSprint ? _sprintSpeed : IsSprinting ? _runSpeed : _walkSpeed;

            // Roads are faster. Checked a few times a second (it is a grid lookup); eased so it never jolts.
            if (Time.time >= _nextRoadCheck)
            {
                _nextRoadCheck = Time.time + 0.1f;
                _roadUnderfoot = SurvivalGame.World.RoadMap.IsRoad(transform.position);
            }

            bool onRoad = _roadUnderfoot && IsGrounded && !_isCrouching.Value;
            _roadBoost = Mathf.MoveTowards(_roadBoost, onRoad ? 1f : 0f, Time.deltaTime / _roadBlendTime);
            speed *= Mathf.Lerp(1f, _roadSpeedMultiplier, _roadBoost);

            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, direction * (speed * SpeedMultiplier * MagicSpeedMultiplier),
                _acceleration * Time.deltaTime);
        }

        private void UpdateVerticalVelocity()
        {
            if (_controller.isGrounded)
            {
                _coyoteTimer = _coyoteTime;
                if (_verticalVelocity < 0f)
                {
                    _verticalVelocity = GroundedVelocity;
                }
            }
            else
            {
                _coyoteTimer -= Time.deltaTime;
            }

            bool canJump = IsGrounded && !InputLocked && !IsRooted && !_isCrouching.Value && _dashTimer <= 0f;
            if (canJump && _controls.Jump.WasPressedThisFrame)
            {
                _verticalVelocity = GetLaunchSpeed(_jumpHeight);
                _coyoteTimer = 0f;
            }

            _verticalVelocity += _gravity * Time.deltaTime;
        }

        // Physics formula for the launch speed needed to reach a given height.
        private float GetLaunchSpeed(float height)
        {
            return Mathf.Sqrt(height * -2f * _gravity);
        }

        private bool IsCeilingBlocked()
        {
            float missingHeight = _standingHeight - _controller.height;
            if (missingHeight <= 0f)
            {
                return false;
            }

            // Sweep a sphere from the head up to standing height. It starts inside
            // the player's own collider, which Unity ignores.
            float radius = _controller.radius * 0.9f;
            float margin = _controller.radius - radius;
            Vector3 headCenter = transform.position + Vector3.up * (_controller.height - _controller.radius);
            return Physics.SphereCast(headCenter, radius, Vector3.up, out _, missingHeight + margin,
                _ceilingMask, QueryTriggerInteraction.Ignore);
        }

        // Resizes the collider and the visible torso together, keeping the feet in place.
        // From the ground up: legs (FightStance), a human torso (hips, waist, chest, neck: TorsoMesh), then the
        // slightly oversized round head (CharacterRig), which is never squashed. The torso mesh is 1 m wide and
        // 2 m tall at scale 1, like the capsule it replaced.
        private void ApplyHeight(float height)
        {
            _controller.height = height;
            _controller.center = Vector3.up * (height * 0.5f);

            float fraction = height / _standingHeight;
            float legs = _legLength * fraction;
            float torsoTop = _neckHeight * fraction;
            float torso = Mathf.Max(0.2f, torsoTop - legs);
            _body.localScale = new Vector3(_torsoWidth, torso * 0.5f, _torsoWidth);
            _body.localPosition = Vector3.up * (legs + torso * 0.5f);
            _cameraTarget.localPosition = Vector3.up * (height * _cameraHeightFraction);
        }
    }
}
