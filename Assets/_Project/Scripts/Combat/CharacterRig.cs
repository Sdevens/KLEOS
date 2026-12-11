using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// The gray-box character: a slightly oversized round head with a simple face, and two human-length
    /// arms. Together with the human torso (PlayerController, TorsoMesh) and the legs (FightStance) this
    /// is the whole proxy character, built from cubes, spheres and capsules so it can be swapped for
    /// a real model later. The stride itself (bob, weight shift, lean, shoulder twist, arm swing and elbow bend) comes
    /// from <see cref="Locomotion"/>; on top of it this adds a lean with momentum (a springy tilt into the direction of
    /// travel that wobbles a little when starting, stopping and turning). Arms hold the weapons by
    /// reaching for wherever each weapon's hand is, so swings drag the arms along; when empty they
    /// swing with the stride (elbows tucking in at a run), reach up a ladder or onto a ledge, and in a fight the free
    /// arm is raised in a guard.
    /// Looks only: weapon reach is a weapon stat, not arm length, and hits never use the arms.
    /// Everything here is built under the body pivot of <see cref="FightStance"/>, so it turns with the
    /// stance, and it works for other players and bots on every computer.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CharacterRig : MonoBehaviour
    {
        private const int Left = 0;
        private const int Right = 1;

        [Header("Face")]
        [SerializeField] private Color _eyeWhite = new Color(0.97f, 0.97f, 0.97f);
        [SerializeField] private Color _pupil = new Color(0.08f, 0.07f, 0.07f);
        [SerializeField] private Color _hair = new Color(0.25f, 0.15f, 0.08f);

        [Header("Arms")]
        [Tooltip("How thick the arms are, in meters.")]
        [SerializeField, Min(0.05f)] private float _armThickness = 0.13f;
        [Tooltip("How long an arm is when it hangs free, in meters.")]
        [SerializeField, Min(0.1f)] private float _armRest = 0.62f;
        [Tooltip("The longest an arm stretches to reach a weapon, in meters.")]
        [SerializeField, Min(0.1f)] private float _armReach = 1.1f;
        [Tooltip("How far a free arm swings with the walk, in degrees.")]
        [SerializeField, Range(0f, 80f)] private float _armSwing = 40f;
        [Tooltip("How quickly an arm moves between holding something and hanging free, in seconds.")]
        [SerializeField, Min(0.01f)] private float _gripTime = 0.12f;

        [Header("Lean with momentum")]
        [Tooltip("How far the body tips into a change of speed, in degrees per (m/s per second).")]
        [SerializeField, Range(0f, 3f)] private float _accelerationLean = 0.9f;
        [Tooltip("Most the body tips from speeding up or slowing down, in degrees.")]
        [SerializeField, Range(0f, 30f)] private float _maxAccelerationLean = 10f;
        [Tooltip("How far the body leans into a turn or a sidestep at full speed, in degrees.")]
        [SerializeField, Range(0f, 30f)] private float _leanSideways = 8f;
        [Tooltip("Spring stiffness. Higher snaps to the lean faster.")]
        [SerializeField, Min(1f)] private float _springStiffness = 160f;
        [Tooltip("Spring damping. Lower wobbles more when starting and stopping.")]
        [SerializeField, Min(0f)] private float _springDamping = 16f;
        [Tooltip("Speed that counts as full speed for the sideways lean, in meters per second.")]
        [SerializeField, Min(0.1f)] private float _fullSpeed = 10f;

        private readonly Transform[] _shoulders = new Transform[2];
        private readonly Transform[] _armMeshes = new Transform[2];
        private readonly Transform[] _fists = new Transform[2];
        private readonly float[] _grip = new float[2];
        private readonly Vector3[] _freeHand = new Vector3[2];

        private PlayerController _controller;
        private FightStance _stance;
        private WeaponVisuals _weapons;
        private Locomotion _locomotion;
        private Vector3 _lastVelocity;
        private Transform _pivot;
        private Transform _head;
        private Vector3 _lastPosition;
        private float _pitch;
        private float _pitchSpeed;
        private float _roll;
        private float _rollSpeed;
        private bool _built;

        /// <summary>The head. Helmets are fitted to it. Its middle is the middle of the skull.</summary>
        public Transform Head => _head;

        /// <summary>The shoulder joint of one arm (0 left, 1 right); the arm points along its forward axis.</summary>
        public Transform GetShoulder(int side) => _shoulders[side];

        /// <summary>The fist of one arm (0 left, 1 right): where that hand is this frame (it holds the weapon).</summary>
        public Transform GetFist(int side) => _fists[side];

        /// <summary>Shows or hides the gray-box arms and fists (a skinned body draws them instead; they still move).</summary>
        public void SetArmsVisible(bool visible)
        {
            for (int side = 0; side < 2; side++)
            {
                if (_armMeshes[side] != null)
                {
                    _armMeshes[side].GetComponent<Renderer>().enabled = visible;
                }

                if (_fists[side] != null)
                {
                    _fists[side].GetComponent<Renderer>().enabled = visible;
                }
            }
        }

        /// <summary>Forward tilt of the torso in degrees (stride lean plus momentum), for the pivot.</summary>
        public float Pitch => _pitch + (_locomotion != null ? _locomotion.Lean : 0f);

        /// <summary>Sideways tilt of the torso in degrees (momentum plus weight shift), for the pivot.</summary>
        public float Roll => _roll + (_locomotion != null ? _locomotion.Roll : 0f);

        /// <summary>Shoulders turning against the hips with the stride, in degrees.</summary>
        public float Twist => _locomotion != null ? _locomotion.Twist : 0f;

        /// <summary>How far the torso is lifted by the stride, in meters.</summary>
        public float Bounce => _locomotion != null ? _locomotion.Bounce : 0f;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _stance = GetComponent<FightStance>();
            _weapons = GetComponent<WeaponVisuals>();
            _locomotion = GetComponent<Locomotion>();
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
        }

        /// <summary>Builds the head and arms under the body pivot. Called once by <see cref="FightStance"/>.</summary>
        public void Build(Transform pivot, Color skin)
        {
            if (_built)
            {
                return;
            }

            _built = true;
            _pivot = pivot;
            _controller = GetComponent<PlayerController>();

            // The old flat visor is replaced by a real face on the head.
            Transform visor = pivot.Find("Body/Visor");
            if (visor != null)
            {
                visor.gameObject.SetActive(false);
            }

            BuildHead(skin);
            for (int side = 0; side < 2; side++)
            {
                BuildArm(side, skin);
            }
        }

        private void BuildHead(Color skin)
        {
            float size = _controller.HeadSize;
            _head = new GameObject("Head").transform;
            _head.SetParent(_pivot, false);
            _head.localPosition = Vector3.up * _controller.HeadCenterHeight;

            float r = size * 0.5f;
            float k = size / 0.72f;
            Part(PrimitiveType.Sphere, Vector3.zero, Vector3.one * size, skin);

            // A face: two big eyes with pupils, a little nose, and round ears.
            for (int side = -1; side <= 1; side += 2)
            {
                Part(PrimitiveType.Sphere, new Vector3(side * r * 0.36f, r * 0.12f, r * 0.82f),
                    new Vector3(0.15f, 0.17f, 0.08f) * k, _eyeWhite);
                Part(PrimitiveType.Sphere, new Vector3(side * r * 0.36f, r * 0.1f, r * 0.9f),
                    new Vector3(0.075f, 0.09f, 0.05f) * k, _pupil);
                Part(PrimitiveType.Sphere, new Vector3(side * r * 0.98f, 0f, 0f),
                    new Vector3(0.1f, 0.2f, 0.2f) * k, skin * 0.92f);
            }

            Part(PrimitiveType.Sphere, new Vector3(0f, -r * 0.1f, r * 0.97f), new Vector3(0.1f, 0.08f, 0.08f) * k,
                skin * 0.85f);

            // A tuft of hair on top so you can tell the head from the front and the back.
            Part(PrimitiveType.Sphere, new Vector3(0f, r * 0.82f, -r * 0.15f), new Vector3(0.5f, 0.2f, 0.5f) * k, _hair);
        }

        private void BuildArm(int side, Color skin)
        {
            _shoulders[side] = new GameObject(side == Right ? "Right Arm" : "Left Arm").transform;
            _shoulders[side].SetParent(_pivot, false);

            // The arm is a capsule lying along the shoulder's forward direction, stretched to its length.
            _armMeshes[side] = WeaponModelBuilder.CreatePart(PrimitiveType.Capsule, _shoulders[side], Vector3.zero,
                Quaternion.Euler(90f, 0f, 0f), Vector3.one, skin).transform;
            _fists[side] = WeaponModelBuilder.CreatePart(PrimitiveType.Sphere, _shoulders[side], Vector3.zero,
                Quaternion.identity, Vector3.one * (_armThickness * 1.35f), skin * 0.95f).transform;
        }

        private void Part(PrimitiveType shape, Vector3 position, Vector3 scale, Color color)
        {
            WeaponModelBuilder.CreatePart(shape, _head, position, Quaternion.identity, scale, color);
        }

        private void Update()
        {
            if (!_built || Time.deltaTime <= 0f)
            {
                return;
            }

            float dt = Time.deltaTime;
            Vector3 moved = transform.position - _lastPosition;
            _lastPosition = transform.position;
            moved.y = 0f;

            if (_locomotion == null)
            {
                _locomotion = GetComponent<Locomotion>();
            }

            // A teleport is not a very fast run.
            Vector3 velocity = Vector3.ClampMagnitude(moved / dt, _fullSpeed * 1.4f);
            Vector3 local = transform.InverseTransformDirection(velocity);
            Vector3 change = (velocity - _lastVelocity) / dt;
            _lastVelocity = Vector3.Lerp(_lastVelocity, velocity, 1f - Mathf.Exp(-12f * dt));
            Vector3 localChange = transform.InverseTransformDirection(change);

            // Weight: speeding up tips the body forward, braking throws it back, and strafing or turning leans it into
            // the curve. The spring overshoots a little, so the body settles with a small wobble.
            float pitchTarget = Mathf.Clamp(localChange.z * _accelerationLean * 0.1f, -_maxAccelerationLean, _maxAccelerationLean);
            float rollTarget = -Mathf.Clamp(local.x / _fullSpeed, -1f, 1f) * _leanSideways -
                               Mathf.Clamp(localChange.x * 0.05f, -1f, 1f) * _leanSideways * 0.5f;
            Spring(ref _pitch, ref _pitchSpeed, pitchTarget, dt);
            Spring(ref _roll, ref _rollSpeed, rollTarget, dt);
        }

        private void Spring(ref float value, ref float speed, float target, float dt)
        {
            // Smaller steps keep the spring steady when the frame rate dips.
            int steps = Mathf.CeilToInt(dt / 0.01f);
            float step = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                speed += (_springStiffness * (target - value) - _springDamping * speed) * step;
                value += speed * step;
            }
        }

        private void LateUpdate()
        {
            if (!_built)
            {
                return;
            }

            // The head is never squashed, so it stays round while crouching.
            _head.localPosition = Vector3.up * _controller.HeadCenterHeight;
            for (int side = 0; side < 2; side++)
            {
                UpdateArm(side);
            }
        }

        private void UpdateArm(int side)
        {
            float frac = _controller.StandingFraction;
            float sign = side == Right ? 1f : -1f;
            // The arm hangs from the edge of the shoulder, just under the top of the torso.
            float shoulderX = _controller.TorsoWidth * 0.5f + _armThickness * 0.3f;
            Transform shoulder = _shoulders[side];
            shoulder.localPosition = new Vector3(sign * shoulderX, _controller.NeckHeight - 0.1f * frac, 0f);
            Vector3 origin = shoulder.position;

            // Where the hand would be if nothing is held: swinging with the stride (elbows tucked in at a run), reaching
            // up a ladder or onto a ledge, or raised in a guard.
            bool right = side == Right;
            float swing = _locomotion != null ? _locomotion.ArmPitch(right) * (_armSwing / 40f) : 0f;
            float bend = _locomotion != null ? _locomotion.ArmBend : 0f;
            float raise = _locomotion != null ? _locomotion.ArmRaise(right) : 0f;
            Vector3 hang = Quaternion.Euler(-swing, 0f, 0f) *
                           new Vector3(sign * (0.12f + bend * 0.05f), -1f, 0.08f + bend * 0.55f).normalized;
            Vector3 up = new Vector3(sign * 0.2f, 1f, 0.4f).normalized;
            hang = Vector3.Slerp(hang, up, raise);
            float length = _armRest * (1f - 0.4f * bend * (1f - raise)) * (1f + 0.25f * raise);
            Vector3 freeTarget = origin + _pivot.TransformDirection(hang) * length;
            if (_stance.IsInStance && side == Left)
            {
                freeTarget = origin + _pivot.TransformDirection(new Vector3(-0.15f, -0.25f, 0.9f).normalized) * _armRest;
            }

            _freeHand[side] = _grip[side] <= 0f && _freeHand[side] == Vector3.zero
                ? freeTarget
                : Vector3.Lerp(_freeHand[side], freeTarget, 1f - Mathf.Exp(-25f * Time.deltaTime));

            bool holds = TryGetHeldPoint(side, out Vector3 held);
            _grip[side] = Mathf.MoveTowards(_grip[side], holds ? 1f : 0f, Time.deltaTime / _gripTime);
            Vector3 hand = holds || _grip[side] > 0f
                ? Vector3.Lerp(_freeHand[side], holds ? held : _freeHand[side], Mathf.SmoothStep(0f, 1f, _grip[side]))
                : _freeHand[side];

            Vector3 offset = hand - origin;
            float distance = Mathf.Clamp(offset.magnitude, _armRest * 0.55f, _armReach);
            if (offset.sqrMagnitude > 0.0001f)
            {
                shoulder.rotation = Quaternion.LookRotation(offset.normalized, _pivot.up);
            }

            // The capsule's long axis runs along the arm; the fist sits on the end.
            _armMeshes[side].localPosition = new Vector3(0f, 0f, distance * 0.5f);
            _armMeshes[side].localScale = new Vector3(_armThickness, distance * 0.5f, _armThickness);
            _fists[side].localPosition = new Vector3(0f, 0f, distance);
        }

        // Where this arm should reach to: the weapon in the hand, the bow, or the string being drawn.
        private bool TryGetHeldPoint(int side, out Vector3 point)
        {
            point = default;
            if (_weapons == null)
            {
                return false;
            }

            if (_weapons.IsBowShown)
            {
                if (side == Right)
                {
                    point = _weapons.Bow.position;
                    return true;
                }

                if (_weapons.NockedArrow.gameObject.activeInHierarchy)
                {
                    point = _weapons.NockedArrow.position;
                    return true;
                }

                return false;
            }

            Transform hand = side == Right ? _weapons.MainHand : _weapons.OffHand;
            if (hand == null || !hand.gameObject.activeInHierarchy)
            {
                return false;
            }

            point = hand.position;
            return true;
        }
    }
}
