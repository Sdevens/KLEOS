using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// What the body is doing while it moves: the gait (idle, walk, run, sprint), where in its stride it is, and the
    /// joint angles and body offsets that follow from that. Looks only, worked out on every computer from how the
    /// character actually moves (so other players and bots look right too).
    /// <para>
    /// This is the one place to swap for real animations later: an Animator can read <see cref="Speed"/>,
    /// <see cref="Gait"/>, <see cref="Phase"/>, <see cref="Airborne"/> and <see cref="Traversal"/> as its parameters,
    /// and <see cref="FightStance"/> (legs) and <see cref="CharacterRig"/> (torso and arms) stop reading the poses below.
    /// </para>
    /// The step phase moves with the distance travelled (one full cycle is two steps). Hip and knee angles come from
    /// <see cref="StrideCurves"/> (measured human walking, running and sprinting): the foot lands just ahead of the
    /// hip, pushes back under it and swings forward with the knee folded, so the legs stay under the body. Bounce,
    /// lean, arm swing and shoulder twist blend with the gait.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class Locomotion : MonoBehaviour
    {
        private const int Left = 0;
        private const int Right = 1;

        [Header("Gait speeds (match the Player Controller), m/s")]
        [SerializeField, Min(0.1f)] private float _walkSpeed = 4f;
        [SerializeField, Min(0.1f)] private float _runSpeed = 7.5f;
        [SerializeField, Min(0.1f)] private float _sprintSpeed = 11f;
        [Tooltip("How quickly the measured speed follows the real one, in seconds. Smooths gait changes.")]
        [SerializeField, Min(0.01f)] private float _speedSmoothing = 0.1f;

        [Header("Stride (walk, run, sprint)")]
        [Tooltip("Meters covered by one full cycle (two steps).")]
        [SerializeField] private Vector3 _cycleLength = new Vector3(2.0f, 3.1f, 3.9f);
        [Tooltip("Scales the stride curves (hip and knee angles). 1 is the measured human gait.")]
        [SerializeField] private Vector3 _strideScale = new Vector3(1f, 1f, 1f);

        [Header("Body (walk, run, sprint)")]
        [Tooltip("Forward lean of the torso from the hips, in degrees. Real runners: about 5 jogging, 7 running, 10 sprinting.")]
        [SerializeField] private Vector3 _lean = new Vector3(2f, 6f, 10f);
        [Tooltip("Rise of the body at the top of each step (walk) or in the air between steps (run), in meters.")]
        [SerializeField] private Vector3 _bounce = new Vector3(0.02f, 0.045f, 0.055f);
        [Tooltip("Sideways weight shift over the foot that is down, in degrees.")]
        [SerializeField] private Vector3 _weightShift = new Vector3(4f, 2.5f, 2f);
        [Tooltip("Shoulders turning against the hips, in degrees.")]
        [SerializeField] private Vector3 _twist = new Vector3(5f, 8f, 10f);

        [Header("Arms (walk, run, sprint)")]
        [Tooltip("How far a free arm swings forward and back, in degrees.")]
        [SerializeField] private Vector3 _armSwing = new Vector3(26f, 48f, 62f);
        [Tooltip("How bent the elbows look (0 straight, 1 fully tucked).")]
        [SerializeField] private Vector3 _armBend = new Vector3(0.1f, 0.55f, 0.7f);

        [Header("Air and landing")]
        [SerializeField, Range(0f, 90f)] private float _airHip = 28f;
        [SerializeField, Range(0f, 140f)] private float _airKnee = 60f;
        [Tooltip("Landing faster than this (m/s down) bends the knees.")]
        [SerializeField, Min(0f)] private float _landSpeed = 3.5f;
        [Tooltip("Deepest landing dip, in meters.")]
        [SerializeField, Min(0f)] private float _landDip = 0.12f;
        [SerializeField, Min(0.05f)] private float _landRecover = 0.28f;

        [Header("Idle")]
        [Tooltip("Breathing: how far the chest rises, in meters.")]
        [SerializeField, Min(0f)] private float _breath = 0.008f;

        private readonly float[] _hip = new float[2];
        private readonly float[] _knee = new float[2];
        private readonly float[] _armPitch = new float[2];
        private readonly float[] _armRaise = new float[2];
        private readonly float[] _gaitHip = new float[2];

        private PlayerController _controller;
        private Vector3 _lastPosition;
        private float _speedChange;
        private float _direction = 1f;
        private float _vertical;
        private float _air;
        private bool _wasGrounded = true;
        private float _land;
        private float _climbPhase;
        private int _groundMask;

        /// <summary>Ground speed in meters per second (smoothed).</summary>
        public float Speed { get; private set; }

        /// <summary>0 idle, 1 walk, 2 run, 3 sprint, in between while changing.</summary>
        public float Gait { get; private set; }

        /// <summary>0 standing still, 1 once walking.</summary>
        public float Moving => Mathf.Clamp01(Gait);

        /// <summary>Where in the stride cycle the left leg is, in radians. The right leg is half a cycle on.</summary>
        public float Phase { get; private set; }

        /// <summary>0 on the ground, 1 in the air (eased).</summary>
        public float Airborne => _air;

        /// <summary>What the body is doing besides walking: climbing a ladder, mantling or vaulting.</summary>
        public TraversalKind Traversal { get; private set; }

        /// <summary>How far through the mantle or vault (0 to 1).</summary>
        public float TraversalProgress { get; private set; }

        /// <summary>Forward lean of the torso, in degrees (positive tips forward).</summary>
        public float Lean { get; private set; }

        /// <summary>Sideways weight shift, in degrees.</summary>
        public float Roll { get; private set; }

        /// <summary>Shoulders turning against the hips, in degrees.</summary>
        public float Twist { get; private set; }

        /// <summary>Rise of the torso from the stride, in meters (on top of the leg geometry).</summary>
        public float Bounce { get; private set; }

        /// <summary>How bent the elbows look, 0 to 1.</summary>
        public float ArmBend { get; private set; }

        /// <summary>Extra knee bend on both legs from landing, in degrees.</summary>
        public float LandBend => _land * 70f;

        /// <summary>Hip angle of a leg in degrees: positive swings the leg forward.</summary>
        public float HipAngle(bool isRight) => _hip[isRight ? Right : Left];

        /// <summary>Knee bend of a leg in degrees: positive folds the shin back.</summary>
        public float KneeAngle(bool isRight) => _knee[isRight ? Right : Left];

        /// <summary>How far a free arm swings forward, in degrees.</summary>
        public float ArmPitch(bool isRight) => _armPitch[isRight ? Right : Left];

        /// <summary>0 hanging, 1 reaching up (climbing) or forward onto a ledge (mantling).</summary>
        public float ArmRaise(bool isRight) => _armRaise[isRight ? Right : Left];

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            int characters = LayerMask.NameToLayer("Character");
            _groundMask = characters >= 0 ? ~(1 << characters) : Physics.DefaultRaycastLayers;
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
        }

        /// <summary>Set by <see cref="SurvivalGame.Player.PlayerTraversal"/> on every computer: the special move shown now.</summary>
        public void SetTraversal(TraversalKind kind, float progress)
        {
            Traversal = kind;
            TraversalProgress = Mathf.Clamp01(progress);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Vector3 moved = transform.position - _lastPosition;
            _lastPosition = transform.position;

            // A teleport or tunnel swap is not a very fast run.
            if (moved.sqrMagnitude > 25f)
            {
                moved = Vector3.zero;
            }

            float verticalSpeed = moved.y / dt;
            _vertical = Mathf.Lerp(_vertical, verticalSpeed, 1f - Mathf.Exp(-20f * dt));
            moved.y = 0f;

            float measured = Mathf.Min(moved.magnitude / dt, _sprintSpeed * 1.4f);
            Speed = Mathf.SmoothDamp(Speed, measured, ref _speedChange, _speedSmoothing);
            Gait = ToGait(Speed);

            // Walking backwards steps backwards (the cycle runs the other way).
            Vector3 local = transform.InverseTransformDirection(moved);
            if (measured > 0.3f)
            {
                _direction = Mathf.MoveTowards(_direction, local.z < -0.2f * moved.magnitude ? -1f : 1f, dt * 6f);
            }

            UpdateAir(verticalSpeed, dt);

            if (Traversal == TraversalKind.Climb)
            {
                PoseClimb(verticalSpeed, dt);
                return;
            }

            if (Traversal == TraversalKind.Mantle || Traversal == TraversalKind.Vault)
            {
                PoseMantle();
                return;
            }

            PoseStride(dt);
        }

        private void UpdateAir(float verticalSpeed, float dt)
        {
            bool grounded = _controller.IsOwnerGrounded ?? IsNearGround();
            if (Traversal != TraversalKind.None)
            {
                grounded = true;
            }

            if (grounded && !_wasGrounded && _vertical < -_landSpeed)
            {
                _land = Mathf.Clamp01((-_vertical - _landSpeed) / 8f + 0.35f);
            }

            _wasGrounded = grounded;
            _air = Mathf.MoveTowards(_air, grounded ? 0f : 1f, dt / 0.12f);
            _land = Mathf.MoveTowards(_land, 0f, dt / _landRecover);
        }

        // Other computers do not know the owner's ground check: a short ray down from just above the feet.
        private bool IsNearGround()
        {
            return Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, 0.5f, _groundMask,
                QueryTriggerInteraction.Ignore);
        }

        private void PoseStride(float dt)
        {
            float cycle = Blend(_cycleLength);
            Phase = Mathf.Repeat(Phase + Mathf.PI * 2f * Speed * dt / cycle * _direction, Mathf.PI * 2f);

            float moving = Moving;
            float run = Mathf.Clamp01(Gait - 1f);
            float ground = 1f - _air;

            float scale = Blend(_strideScale) * moving;
            for (int side = 0; side < 2; side++)
            {
                // 0 is the foot touching down, then the stance, toe-off and the swing forward.
                float u = (Phase + (side == Right ? Mathf.PI : 0f)) / (Mathf.PI * 2f);
                StrideCurves.Sample(u, Gait, out float hip, out float knee);
                _gaitHip[side] = hip;
                hip *= scale;
                knee *= scale;

                _hip[side] = Mathf.Lerp(hip, _airHip * (side == Left ? 1f : 0.55f), _air);
                _knee[side] = Mathf.Lerp(knee, _airKnee * (side == Left ? 1f : 0.8f), _air) + LandBend * ground;
            }

            for (int side = 0; side < 2; side++)
            {
                // Arms swing against the legs: each arm is furthest forward when the other leg's thigh is.
                float swing = Blend(_armSwing) * moving * StrideCurves.SwingShare(_gaitHip[1 - side], Gait);
                _armPitch[side] = Mathf.Lerp(swing, 25f, _air);
                _armRaise[side] = _air * 0.25f;
            }

            float left = Mathf.Sin(Phase);
            float shift = -Mathf.Cos(Phase) * _direction;
            float walkBob = (1f - left * left) * Blend(_bounce);
            float runBob = Mathf.Abs(left) * Blend(_bounce);
            float breath = (Mathf.Sin(Time.time * 1.6f) * 0.5f + 0.5f) * _breath * (1f - moving);

            Bounce = (Mathf.Lerp(walkBob, runBob, run) * moving + breath) * ground;
            Lean = Blend(_lean) * moving * _direction;
            Roll = shift * Blend(_weightShift) * moving * ground;
            Twist = -left * Blend(_twist) * moving * _direction * ground;
            ArmBend = Mathf.Lerp(Blend(_armBend) * moving, 0.35f, _air);
        }

        // Hand over hand: arms reach up in turn, knees step up in turn, following the climb.
        private void PoseClimb(float verticalSpeed, float dt)
        {
            _climbPhase += verticalSpeed * dt / 0.55f * Mathf.PI;
            float s = Mathf.Sin(_climbPhase);
            for (int side = 0; side < 2; side++)
            {
                float w = side == Left ? s : -s;
                _hip[side] = 32f + 26f * w;
                _knee[side] = 62f + 30f * w;
                _armPitch[side] = 0f;
                _armRaise[side] = 0.75f + 0.25f * w;
            }

            Bounce = 0f;
            Lean = 4f;
            Roll = 0f;
            Twist = 0f;
            ArmBend = 0.3f;
        }

        // Hands go onto the ledge first, then the legs tuck and swing up (a vault turns them to one side).
        private void PoseMantle()
        {
            float p = TraversalProgress;
            float reach = Mathf.Clamp01(1f - Mathf.Abs(p - 0.35f) * 2.2f);
            float tuck = Mathf.Sin(Mathf.Clamp01(p * 1.15f) * Mathf.PI);
            bool vault = Traversal == TraversalKind.Vault;

            for (int side = 0; side < 2; side++)
            {
                _hip[side] = tuck * (vault ? (side == Left ? 75f : 45f) : 62f);
                _knee[side] = tuck * (vault ? (side == Left ? 70f : 110f) : 105f);
                // Hands forward onto the ledge; a vault plants the right hand and throws the left out.
                _armPitch[side] = vault ? (side == Right ? 70f * reach : 35f * tuck) : 85f * reach;
                _armRaise[side] = 0f;
            }

            Bounce = 0f;
            Lean = 18f * tuck;
            Roll = vault ? 22f * tuck : 0f;
            Twist = 0f;
            ArmBend = 0.4f;
        }

        // 0 idle, 1 walk, 2 run, 3 sprint.
        private float ToGait(float speed)
        {
            if (speed <= _walkSpeed)
            {
                return speed / _walkSpeed;
            }

            if (speed <= _runSpeed)
            {
                return 1f + (speed - _walkSpeed) / (_runSpeed - _walkSpeed);
            }

            return Mathf.Min(3f, 2f + (speed - _runSpeed) / Mathf.Max(0.1f, _sprintSpeed - _runSpeed));
        }

        // A value for walk (x), run (y) and sprint (z), blended by the gait.
        private float Blend(Vector3 values)
        {
            float g = Mathf.Max(1f, Gait);
            return g <= 2f ? Mathf.Lerp(values.x, values.y, g - 1f) : Mathf.Lerp(values.y, values.z, g - 2f);
        }
    }
}
