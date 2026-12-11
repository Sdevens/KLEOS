using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Magic;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Characters
{
    /// <summary>
    /// The one thing that moves the bean. Every frame, after the weapons have been placed, it works out the whole pose from
    /// the character's state and writes it to the rig (and to the "Model" transform for falls and flips) in one place:
    /// <list type="number">
    /// <item><b>Read</b>: real movement (speed, direction, in the air), crouch, combat action and timing, hit reaction, death,
    /// ladder/mantle/vault, casting, hits taken. Computed on every computer from replicated state, so other players and bots
    /// look the same as you do.</item>
    /// <item><b>Body</b>: one hip joint carries bounce, lean, waddle and turn; the bean squashes and stretches on springs
    /// (landing, takeoff, each step, hits); legs swing and shorten so the foot that is down stays on the ground.</item>
    /// <item><b>Arms</b>: each arm is a rubber tube from its shoulder to its hand. A hand holding a weapon is placed exactly
    /// on the weapon's grip; a free hand swings with the stride, guards, climbs, pushes onto a ledge or reaches to cast.</item>
    /// <item><b>Face and cape</b>: blinks, pupils, mouth; the cape swings.</item>
    /// </list>
    /// Squash and stretch is looks only: hit checks use the capsule and the weapon paths, which this never touches.
    /// Goofy but gentle, in the spirit of Fall Guys: a waddle, a bounce, a wobble, nothing frantic.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class BeanAnimator : MonoBehaviour
    {
        private const int Left = BeanRig.Left;
        private const int Right = BeanRig.Right;

        [Header("Gait speeds (match the Player Controller), m/s")]
        [SerializeField, Min(0.1f)] private float _walkSpeed = 4f;
        [SerializeField, Min(0.1f)] private float _runSpeed = 7.5f;
        [SerializeField, Min(0.1f)] private float _sprintSpeed = 11f;
        [SerializeField, Min(0.01f)] private float _speedSmoothing = 0.08f;

        [Header("Stride (walk, run, sprint)")]
        [Tooltip("Meters covered by one full cycle (two steps).")]
        [SerializeField] private Vector3 _cycleLength = new Vector3(1.35f, 2.0f, 2.5f);
        [Tooltip("How far each leg swings forward and back, in degrees.")]
        [SerializeField] private Vector3 _legSwing = new Vector3(28f, 42f, 52f);
        [Tooltip("How far a free arm swings, in degrees.")]
        [SerializeField] private Vector3 _armSwing = new Vector3(28f, 52f, 64f);
        [Tooltip("Forward lean of the body from the hips, in degrees.")]
        [SerializeField] private Vector3 _lean = new Vector3(2f, 7f, 12f);
        [Tooltip("The waddle: how far the body rolls over the foot that is down, in degrees.")]
        [SerializeField] private Vector3 _waddle = new Vector3(5f, 3.5f, 2.5f);
        [Tooltip("Shoulders turning against the hips, in degrees.")]
        [SerializeField] private Vector3 _twist = new Vector3(6f, 5f, 4f);
        [Tooltip("Rise of the body at each step, in meters.")]
        [SerializeField] private Vector3 _bounce = new Vector3(0.02f, 0.045f, 0.055f);
        [Tooltip("Squash and stretch of each step (share of height).")]
        [SerializeField] private Vector3 _stepSquash = new Vector3(0.012f, 0.03f, 0.036f);

        [Header("Squash and stretch springs")]
        [SerializeField, Min(1f)] private float _squashStiffness = 230f;
        [SerializeField, Min(0f)] private float _squashDamping = 15f;
        [SerializeField, Min(1f)] private float _leanStiffness = 150f;
        [SerializeField, Min(0f)] private float _leanDamping = 15f;
        [Tooltip("Landing faster than this (m/s down) squashes the bean.")]
        [SerializeField, Min(0f)] private float _landSpeed = 3.5f;

        [Header("Hands")]
        [Tooltip("How quickly a hand moves between swinging free and holding a weapon, in seconds.")]
        [SerializeField, Min(0.01f)] private float _gripTime = 0.1f;
        [Tooltip("How long a free arm is when it hangs, in meters.")]
        [SerializeField, Min(0.1f)] private float _armRest = 0.34f;

        [Header("A fight")]
        [Tooltip("An enemy (player, bot or mob) this close puts the character on its toes, in meters.")]
        [SerializeField, Min(0f)] private float _enemyRange = 10f;
        [SerializeField, Min(0f)] private float _holdTime = 2.5f;

        [Header("Falling over")]
        [SerializeField, Min(0.05f)] private float _fallTime = 0.4f;
        [SerializeField] private float _staggerLean = 22f;
        [SerializeField] private float _flinchLean = 9f;
        [SerializeField] private float _hopLean = 15f;

        private static readonly Vector3 KickHip = new Vector3(0.2f, 0.9f, 0f);

        private CharacterVisuals _visuals;
        private BeanRig _rig;
        private BeanOutfit _outfit;
        private Transform _model;
        private PlayerController _controller;
        private PlayerCombat _combat;
        private Health _health;
        private PlayerIdentity _identity;
        private WeaponVisuals _weapons;
        private PlayerHitTarget _hitTarget;
        private PlayerMagic _magic;
        private bool _ready;

        // Motion read from the real movement.
        private Vector3 _lastPosition;
        private Vector3 _lastVelocity;
        private Vector3 _localVelocity;
        private float _speedChange;
        private float _direction = 1f;
        private float _vertical;
        private float _air;
        private bool _wasGrounded = true;
        private int _groundMask;

        // Springs.
        private SoftSpring _squash;
        private SoftSpring _pitch;
        private SoftSpring _roll;
        private SoftSpring _jiggle;

        // Moods and timers.
        private float _fight;
        private float _fightScan;
        private bool _enemyNear;
        private float _lastActive = float.NegativeInfinity;
        private float _grip0;
        private float _grip1;
        private Vector3 _free0;
        private Vector3 _free1;
        private Vector3 _held0;
        private Vector3 _held1;
        private bool _freeSet;
        private float _fall;
        private float _deathBounceStart = float.NegativeInfinity;
        private float _hitShock;
        private float _castPulse = float.NegativeInfinity;
        private bool _beaming;
        private float _castHold;
        private float _workStart = float.NegativeInfinity;
        private float _workTime = 0.5f;
        private float _nextBlink;
        private float _blinkStart = float.NegativeInfinity;
        private float _nextFidget;
        private float _mouth;
        private float _climbPhase;
        private float _capeAngle;
        private float _capeVelocity;
        private float _wasDead;
        private TraversalKind _traversal;
        private float _traversalProgress;
        private TraversalKind _testKind;
        private float _testProgress;
        private float _testClimb;

        /// <summary>Ground speed in meters per second (smoothed).</summary>
        public float Speed { get; private set; }

        /// <summary>0 idle, 1 walk, 2 run, 3 sprint, in between while changing.</summary>
        public float Gait { get; private set; }

        /// <summary>
        /// Where in the stride the left leg is, in radians. A foot comes down each time this passes a multiple of pi
        /// (left at even ones, right at odd ones). Moves with distance travelled; runs backward when walking backward.
        /// </summary>
        public float Phase { get; private set; }

        /// <summary>0 on the ground, 1 in the air (eased).</summary>
        public float Airborne => _air;

        /// <summary>What the body is doing besides walking: climbing a ladder, mantling or vaulting.</summary>
        public TraversalKind Traversal => _traversal;

        /// <summary>How far through the mantle or vault (0 to 1).</summary>
        public float TraversalProgress => _traversalProgress;

        /// <summary>Set by <see cref="PlayerTraversal"/> on every computer: the special move shown now.</summary>
        public void SetTraversal(TraversalKind kind, float progress)
        {
            _traversal = kind;
            _traversalProgress = Mathf.Clamp01(progress);
        }

        /// <summary>
        /// Automated tests only: holds this move on screen whatever the character is really doing (<see cref="TraversalKind.None"/>
        /// ends it). <paramref name="climbSpeed"/> is how fast a ladder is climbed, in meters per second.
        /// </summary>
        public void TestTraversal(TraversalKind kind, float progress, float climbSpeed)
        {
            _testKind = kind;
            _testProgress = progress;
            _testClimb = climbSpeed;
        }

        /// <summary>A short bow over the work (crafting).</summary>
        public void PlayWork(float seconds)
        {
            _workStart = Time.time;
            _workTime = Mathf.Max(0.1f, seconds);
        }

        public void Init(CharacterVisuals visuals, BeanRig rig, BeanOutfit outfit, Transform model)
        {
            _visuals = visuals;
            _rig = rig;
            _outfit = outfit;
            _model = model;
            _controller = GetComponent<PlayerController>();
            _combat = GetComponent<PlayerCombat>();
            _health = GetComponent<Health>();
            _identity = GetComponent<PlayerIdentity>();
            _weapons = GetComponent<WeaponVisuals>();
            _hitTarget = GetComponent<PlayerHitTarget>();
            _magic = GetComponent<PlayerMagic>();
            int characters = LayerMask.NameToLayer("Character");
            _groundMask = characters >= 0 ? ~(1 << characters) : Physics.DefaultRaycastLayers;
            _lastPosition = transform.position;
            _nextBlink = Time.time + Random.Range(1.5f, 4f);
            _nextFidget = Time.time + Random.Range(6f, 11f);
            _ready = true;
            Subscribe();
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            if (_ready)
            {
                Subscribe();
            }
        }

        private void OnDisable()
        {
            if (_hitTarget != null)
            {
                _hitTarget.WasHit -= HandleHit;
            }

            if (_magic != null)
            {
                _magic.CastPose -= HandleCast;
            }
        }

        private void Subscribe()
        {
            if (_hitTarget != null)
            {
                _hitTarget.WasHit -= HandleHit;
                _hitTarget.WasHit += HandleHit;
            }

            if (_magic != null)
            {
                _magic.CastPose -= HandleCast;
                _magic.CastPose += HandleCast;
            }
        }

        // A hit, a block or a parry: the bean jolts back and jiggles. Looks only.
        private void HandleHit(HitOutcome outcome)
        {
            if (outcome == HitOutcome.Ignored)
            {
                return;
            }

            float strength = outcome == HitOutcome.Hit ? 1f : outcome == HitOutcome.GuardBroken ? 1.3f : 0.55f;
            _hitShock = Time.time;
            _squash.Kick(-3.2f * strength);
            _pitch.Kick(-90f * strength);
            _roll.Kick((Random.value < 0.5f ? -1f : 1f) * 60f * strength);
            _jiggle.Kick(8f * strength);
            _mouth = outcome == HitOutcome.Hit || outcome == HitOutcome.GuardBroken ? 1f : 0.35f;
        }

        // Magic: 0 a one-off cast, 1 a beam starts, 2 a beam ends.
        private void HandleCast(int kind)
        {
            if (kind == 1)
            {
                _beaming = true;
            }
            else if (kind == 2)
            {
                _beaming = false;
            }
            else
            {
                _castPulse = Time.time;
            }

            if (kind != 2)
            {
                _squash.Kick(1.8f);
            }
        }

        // ---------- Reading the real movement ----------

        private void Update()
        {
            if (!_ready)
            {
                return;
            }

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
                _lastVelocity = Vector3.zero;
            }

            float verticalSpeed = moved.y / dt;
            _vertical = Mathf.Lerp(_vertical, verticalSpeed, 1f - Mathf.Exp(-20f * dt));
            moved.y = 0f;

            float measured = Mathf.Min(moved.magnitude / dt, _sprintSpeed * 1.4f);
            Speed = Mathf.SmoothDamp(Speed, measured, ref _speedChange, _speedSmoothing);
            Gait = ToGait(Speed);

            Vector3 velocity = moved / dt;
            _localVelocity = Vector3.Lerp(_localVelocity, transform.InverseTransformDirection(velocity),
                1f - Mathf.Exp(-14f * dt));

            // Walking backwards steps backwards (the cycle runs the other way).
            Vector3 local = transform.InverseTransformDirection(moved);
            if (measured > 0.3f)
            {
                _direction = Mathf.MoveTowards(_direction, local.z < -0.2f * moved.magnitude ? -1f : 1f, dt * 6f);
            }

            UpdateAir(dt);

            // Weight: speeding up tips the body forward, braking throws it back.
            Vector3 change = transform.InverseTransformDirection((velocity - _lastVelocity) / dt);
            _lastVelocity = velocity;
            float pitchPush = Mathf.Clamp(change.z * 0.35f, -9f, 9f);
            float rollPush = -Mathf.Clamp(change.x * 0.25f, -7f, 7f);
            _pitch.Step(pitchPush, _leanStiffness, _leanDamping, dt);
            _roll.Step(rollPush, _leanStiffness, _leanDamping, dt);
            _jiggle.Step(0f, 120f, 7f, dt);

            if (_fightScan <= Time.time)
            {
                _fightScan = Time.time + 0.25f;
                _enemyNear = !_health.IsDead && _identity != null && EnemyProximity.IsEnemyWithin(_identity, transform.position, _enemyRange);
            }

            if (_combat.Action != CombatAction.Idle)
            {
                _lastActive = Time.time;
            }

            bool inFight = !_health.IsDead && (_enemyNear || Time.time - _lastActive < _holdTime);
            _fight = Mathf.MoveTowards(_fight, inFight ? 1f : 0f, dt / 0.2f);
        }

        private void UpdateAir(float dt)
        {
            bool grounded = _controller.IsOwnerGrounded ?? IsNearGround();
            if (_traversal != TraversalKind.None)
            {
                grounded = true;
            }

            if (grounded && !_wasGrounded && _vertical < -_landSpeed)
            {
                float impact = Mathf.Clamp01((-_vertical - _landSpeed) / 9f);
                _squash.Value = Mathf.Min(_squash.Value, -(0.07f + 0.2f * impact));
                _squash.Velocity = 0f;
                _mouth = Mathf.Max(_mouth, 0.25f + 0.4f * impact);
            }
            else if (!grounded && _wasGrounded && _vertical > 1.5f)
            {
                _squash.Kick(2.6f);
            }

            _wasGrounded = grounded;
            _air = Mathf.MoveTowards(_air, grounded ? 0f : 1f, dt / 0.1f);
        }

        // Other computers do not know the owner's ground check: a short ray down from just above the feet.
        private bool IsNearGround()
        {
            return Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, 0.5f, _groundMask,
                QueryTriggerInteraction.Ignore);
        }

        // ---------- Posing ----------

        private void LateUpdate()
        {
            if (!_ready)
            {
                return;
            }

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            if (_testKind != TraversalKind.None)
            {
                _traversal = _testKind;
                _traversalProgress = _testProgress;
            }

            bool dead = _health.IsDead;
            _fall = Mathf.MoveTowards(_fall, dead ? 1f : 0f, dt / _fallTime);
            if (dead && _wasDead < 0.5f)
            {
                _deathBounceStart = Time.time;
            }

            _wasDead = dead ? 1f : 0f;

            PoseContext c = new PoseContext();
            c.Dt = dt;
            c.Frac = _controller.StandingFraction;
            c.Moving = Mathf.Clamp01(Gait) * (1f - _air);
            c.Ground = 1f - _air;
            c.Down = dead || (_combat.Action == CombatAction.Staggered && _combat.Reaction == HitReaction.Knockdown);

            // The stride phase moves with the distance covered, so the feet never skate.
            float cycle = Blend(_cycleLength);
            if (_traversal == TraversalKind.None)
            {
                Phase = Mathf.Repeat(Phase + Mathf.PI * 2f * Speed * dt / cycle * _direction, Mathf.PI * 2f);
            }

            c.Phase = Phase;
            c.Time = Time.time;

            ComposeBody(ref c);
            ApplyModel(ref c);
            ApplyBody(ref c);
            PoseLegs(ref c);
            PoseArms(ref c);
            PoseFace(ref c);
            PoseCape(ref c);
        }

        // Everything one frame needs, filled in by the steps below.
        private struct PoseContext
        {
            public float Dt, Frac, Moving, Ground, Phase, Time;
            public bool Down;
            public float Lean, Roll, Yaw;          // body rotation about the hips, degrees
            public float SquashTarget;             // wanted squash/stretch (share of height) before the spring
            public float Bounce, Sway;             // meters up, meters sideways
            public float LegScale;                 // crouch and landing: how short the legs are
            public float Spread;                   // how far apart the feet are, meters
            public float Crouch01;                 // 0 standing, 1 crouched
            public float LegFwdL, LegFwdR, LegRollL, LegRollR; // forward swing and sideways splay, degrees
            public float LegLiftL, LegLiftR;       // 0..1 foot is off the ground
            public bool Kicking;
            public Vector3 KickTarget;             // kick foot in model space
            public float Guard;                    // free arm raised in guard (0 to 1)
            public float Reach;                    // free arms reaching forward (cast, push)
            public float Flail;                    // arms thrown up and out (hit, fall)
            public float Climb;                    // 0 no, 1 ladder
            public float Hang;                     // arms hanging free length scale
            public float Mouth;                    // 0 closed smile, 1 wide open
            public float Squint;                   // 0 eyes open, 1 shut
        }

        private void ComposeBody(ref PoseContext c)
        {
            float t = c.Time;
            float moving = c.Moving;

            // Crouch: legs and body fold; 0 standing, 1 fully crouched.
            float crouchRange = 1f - 1.15f / PlayerController_StandingHeight;
            c.Crouch01 = Mathf.Clamp01((1f - c.Frac) / crouchRange);
            c.LegScale = Mathf.Lerp(1f, 0.7f, c.Crouch01);
            c.Spread = BeanRig.HipSpread;

            // ----- Walking, running: the waddle and the bounce -----
            float s = Mathf.Sin(c.Phase);
            float cs = Mathf.Cos(c.Phase);
            float swing = Blend(_legSwing) * moving;
            float legL = swing * Mathf.Cos(c.Phase);
            float legR = swing * Mathf.Cos(c.Phase + Mathf.PI);
            c.LegFwdL = legL;
            c.LegFwdR = legR;
            c.LegLiftL = moving * Mathf.Clamp01(-Mathf.Sin(c.Phase) * 1.4f);
            c.LegLiftR = moving * Mathf.Clamp01(Mathf.Sin(c.Phase) * 1.4f);

            c.Roll += s * Blend(_waddle) * moving;
            c.Yaw += -s * Blend(_twist) * moving * _direction;
            c.Lean += Blend(_lean) * moving * _direction;
            c.Bounce += Mathf.Abs(s) * Blend(_bounce) * moving;
            c.Sway += cs * 0.012f * moving;
            c.SquashTarget += (Mathf.Abs(s) * 2f - 1f) * Blend(_stepSquash) * moving;

            // Strafing leans into the sideways run.
            c.Roll += -Mathf.Clamp(_localVelocity.x / 8f, -1f, 1f) * 6f * moving;

            // ----- Idle: breathing, a lazy sway, a fidget now and then -----
            float idle = 1f - Mathf.Clamp01(Speed / 0.6f);
            c.SquashTarget += Mathf.Sin(t * 1.9f) * 0.011f * idle;
            c.Roll += Mathf.Sin(t * 0.8f) * 1.3f * idle;
            c.Yaw += Mathf.Sin(t * 0.5f) * 3f * idle;
            if (idle > 0.9f && t >= _nextFidget && !c.Down)
            {
                _nextFidget = t + Random.Range(7f, 13f);
                _roll.Kick((Random.value < 0.5f ? -1f : 1f) * 55f);
                _squash.Kick(1.4f);
                _jiggle.Kick(6f);
            }

            // ----- On its toes in a fight -----
            float fight = _fight * (1f - c.Crouch01);
            c.Lean += 3f * fight;
            c.Bounce += (Mathf.Sin(t * 8f) * 0.5f + 0.5f) * 0.014f * fight * idle;
            c.Spread += 0.025f * fight;
            c.LegScale *= 1f - 0.04f * fight;
            c.Guard = fight;

            // ----- In the air -----
            float air = _air;
            if (air > 0.01f)
            {
                float rise = Mathf.Clamp(_vertical * 0.012f, -0.05f, 0.1f);
                c.SquashTarget += Mathf.Abs(rise) * air;
                c.LegFwdL = Mathf.Lerp(c.LegFwdL, 26f, air);
                c.LegFwdR = Mathf.Lerp(c.LegFwdR, 6f, air);
                c.LegLiftL = Mathf.Lerp(c.LegLiftL, 0.5f, air);
                c.LegLiftR = Mathf.Lerp(c.LegLiftR, 0.2f, air);
                c.LegRollL += -9f * air;
                c.LegRollR += 9f * air;
                c.Flail = Mathf.Max(c.Flail, air * (_vertical < -5f ? 0.8f : 0.4f));
                c.Lean += Mathf.Lerp(0f, 5f, air) - Mathf.Clamp(_vertical * 0.2f, -4f, 4f) * air;
                c.Mouth = Mathf.Max(c.Mouth, 0.3f * air);
            }

            // ----- Combat -----
            CombatAction action = _combat.Action;
            switch (action)
            {
                case CombatAction.Attacking:
                    ComposeAttack(ref c);
                    break;
                case CombatAction.Charging:
                    float charge = _combat.Charge;
                    c.SquashTarget += -0.07f * charge;
                    c.Lean += -4f * charge;
                    c.Roll += Mathf.Sin(t * 44f) * 1.4f * charge;
                    c.Mouth = Mathf.Max(c.Mouth, 0.25f * charge);
                    break;
                case CombatAction.Blocking:
                    c.SquashTarget += -0.04f;
                    c.Lean += -3f;
                    c.LegScale *= 0.96f;
                    break;
                case CombatAction.Dodging:
                    c.SquashTarget += 0.08f;
                    c.LegFwdL = Mathf.Max(c.LegFwdL, 38f);
                    c.LegFwdR = Mathf.Max(c.LegFwdR, 30f);
                    c.Flail = Mathf.Max(c.Flail, 0.3f);
                    break;
                case CombatAction.Staggered:
                    ComposeReaction(ref c);
                    break;
            }

            // ----- Ladders, mantles, vaults -----
            if (_traversal == TraversalKind.Climb)
            {
                ComposeClimb(ref c);
            }
            else if (_traversal == TraversalKind.Mantle || _traversal == TraversalKind.Vault)
            {
                ComposeMantle(ref c);
            }

            // ----- Work and casting -----
            float work = Mathf.Clamp01((t - _workStart) / _workTime);
            if (work < 1f)
            {
                float w = Mathf.Sin(work * Mathf.PI);
                c.Lean += 15f * w;
                c.SquashTarget += -0.05f * w + Mathf.Sin(work * Mathf.PI * 6f) * 0.015f;
                c.Reach = Mathf.Max(c.Reach, 0.7f * w);
            }

            float pulse = Mathf.Clamp01(1f - (t - _castPulse) / 0.4f);
            _castHold = Mathf.MoveTowards(_castHold, _beaming ? 1f : 0f, c.Dt / 0.12f);
            float cast = Mathf.Max(pulse, _castHold);
            if (cast > 0.01f)
            {
                c.Reach = Mathf.Max(c.Reach, cast);
                c.Lean += -3f * cast;
                c.Mouth = Mathf.Max(c.Mouth, 0.4f * cast);
                if (_castHold > 0.5f)
                {
                    c.Roll += Mathf.Sin(t * 38f) * 0.9f;
                }
            }

            // ----- Dying and knocked down: limbs go limp -----
            if (_fall > 0f || (c.Down && action == CombatAction.Staggered))
            {
                float limp = Mathf.Max(_fall, action == CombatAction.Staggered && _combat.Reaction == HitReaction.Knockdown ? 1f : 0f);
                c.Flail = Mathf.Max(c.Flail, limp * 0.9f);
                c.LegRollL += -22f * limp;
                c.LegRollR += 22f * limp;
                c.LegFwdL = Mathf.Lerp(c.LegFwdL, 14f, limp);
                c.LegFwdR = Mathf.Lerp(c.LegFwdR, -8f, limp);
                c.Mouth = Mathf.Max(c.Mouth, 0.5f * limp);
                c.Squint = Mathf.Max(c.Squint, limp);
            }

            // ----- Crouch: lower, rounder, a hunch -----
            c.Lean += 8f * c.Crouch01;

            // The mouth drains away after a shock.
            _mouth = Mathf.MoveTowards(_mouth, 0f, c.Dt / 0.35f);
            c.Mouth = Mathf.Max(c.Mouth, _mouth);
        }

        private void ComposeAttack(ref PoseContext c)
        {
            AttackDefinition attack = _combat.CurrentAttack;
            if (attack == null)
            {
                return;
            }

            float e = _combat.Elapsed;
            float windup = Mathf.Max(0.01f, attack.Windup);
            float active = Mathf.Max(0.01f, attack.Active);
            float recovery = Mathf.Max(0.01f, attack.Recovery);

            // Which way the swing goes, so the body turns with it.
            float side = Mathf.Sign(attack.SwingEnd.HandPosition.x - attack.SwingStart.HandPosition.x);
            if (side == 0f)
            {
                side = 1f;
            }

            float coil, strike;
            if (e < windup)
            {
                coil = Mathf.SmoothStep(0f, 1f, e / windup);
                strike = 0f;
            }
            else if (e < attack.ActiveEnd)
            {
                coil = 1f - (e - windup) / active;
                strike = (e - windup) / active;
            }
            else
            {
                float r = Mathf.SmoothStep(0f, 1f, (e - attack.ActiveEnd) / recovery);
                coil = 0f;
                strike = 1f - r;
            }

            if (attack.IsBodyAttack)
            {
                ComposeKick(ref c, attack, e, windup, active, recovery);
                return;
            }

            c.Yaw += side * (-14f * coil + 12f * strike);
            c.Lean += -3f * coil + 9f * strike;
            c.SquashTarget += -0.05f * coil + 0.07f * strike;
            c.Mouth = Mathf.Max(c.Mouth, 0.45f * strike);
            c.LegFwdL = Mathf.Max(c.LegFwdL, 10f * strike);
            c.LegFwdR = Mathf.Min(c.LegFwdR, -6f * strike);
        }

        // The kick uses the real leg: it is aimed at the foot poses of the attack, and stretches to reach them.
        private void ComposeKick(ref PoseContext c, AttackDefinition attack, float e, float windup, float active, float recovery)
        {
            SwordPose foot;
            Vector3 hip = KickHip;
            if (e < windup)
            {
                foot = SwordPose.Lerp(new SwordPose(hip, Vector3.zero), attack.SwingStart, Mathf.SmoothStep(0f, 1f, e / windup));
            }
            else if (e < attack.ActiveEnd)
            {
                foot = SwordPose.Lerp(attack.SwingStart, attack.SwingEnd, (e - windup) / active);
            }
            else
            {
                foot = SwordPose.Lerp(attack.SwingEnd, new SwordPose(hip, Vector3.zero),
                    Mathf.SmoothStep(0f, 1f, (e - attack.ActiveEnd) / recovery));
            }

            Vector3 toe = foot.HandPosition;
            toe.y *= _controller.HeightFraction;
            c.Kicking = true;
            c.KickTarget = toe;
            float strike = e >= windup && e < attack.ActiveEnd ? 1f : 0f;
            c.Lean += -9f * strike;
            c.SquashTarget += 0.03f * strike;
            c.Mouth = Mathf.Max(c.Mouth, 0.5f * strike);
        }

        private void ComposeReaction(ref PoseContext c)
        {
            float t = _combat.ReactionProgress;
            float time = c.Time;
            switch (_combat.Reaction)
            {
                case HitReaction.Flinch:
                    c.Flail = Mathf.Max(c.Flail, 0.35f);
                    c.Mouth = Mathf.Max(c.Mouth, 0.7f);
                    c.Squint = Mathf.Max(c.Squint, 0.6f);
                    break;
                case HitReaction.Knockdown:
                    c.Squint = Mathf.Max(c.Squint, 0.9f);
                    c.Mouth = Mathf.Max(c.Mouth, 0.8f);
                    // Pops back up with a stretch at the end.
                    c.SquashTarget += t > 0.8f ? 0.08f : 0f;
                    break;
                default:
                    // Wobbling about, legs doing their own thing.
                    float wobble = Mathf.Sin(time * 16f);
                    c.Roll += wobble * 7f;
                    c.LegFwdL += wobble * 18f;
                    c.LegFwdR -= wobble * 18f;
                    c.Flail = Mathf.Max(c.Flail, 0.55f);
                    c.Mouth = Mathf.Max(c.Mouth, 0.6f);
                    c.Squint = Mathf.Max(c.Squint, 0.5f);
                    c.SquashTarget += wobble * 0.03f;
                    break;
            }
        }

        // Hand over hand up the ladder, a foot on each rung in turn.
        private void ComposeClimb(ref PoseContext c)
        {
            _climbPhase += (_testKind != TraversalKind.None ? _testClimb : _vertical) * c.Dt / 0.55f * Mathf.PI;
            float w = Mathf.Sin(_climbPhase);
            c.Climb = 1f;
            c.Lean = 4f;
            c.Roll = w * 3f;
            c.Yaw = 0f;
            c.Bounce = 0f;
            c.LegFwdL = 34f + 22f * w;
            c.LegFwdR = 34f - 22f * w;
            c.LegLiftL = 0.4f;
            c.LegLiftR = 0.4f;
            c.LegRollL = -6f;
            c.LegRollR = 6f;
            c.LegScale *= 0.9f;
            c.Flail = 0f;
            c.Guard = 0f;
        }

        // Hands onto the ledge first, then the legs tuck and swing up (a vault turns the body to one side).
        private void ComposeMantle(ref PoseContext c)
        {
            float p = _traversalProgress;
            float tuck = Mathf.Sin(Mathf.Clamp01(p * 1.15f) * Mathf.PI);
            bool vault = _traversal == TraversalKind.Vault;
            c.Climb = 0f;
            c.Reach = Mathf.Max(c.Reach, Mathf.Clamp01(1f - Mathf.Abs(p - 0.35f) * 2.2f));
            c.Lean = 16f * tuck;
            c.Roll = vault ? 22f * tuck : 0f;
            c.Bounce = 0f;
            c.LegFwdL = (vault ? 75f : 62f) * tuck;
            c.LegFwdR = (vault ? 45f : 62f) * tuck;
            c.LegLiftL = tuck;
            c.LegLiftR = tuck;
            c.LegScale *= 1f - 0.2f * tuck;
            c.SquashTarget += 0.04f * tuck;
            c.Guard = 0f;
        }

        // ---------- Writing the pose ----------

        private const float PlayerController_StandingHeight = 1.66f;

        // Falls, knockdowns, flips and hops tip the whole Model (the weapons ride along). The rest is the rig.
        private void ApplyModel(ref PoseContext c)
        {
            Vector3 position = Vector3.up * _visuals.IntroLift;
            Quaternion rotation = Quaternion.identity;

            if (_fall > 0f)
            {
                // Tip over backward, speeding up like a falling tree; a small bounce when it lands.
                float amount = _fall * _fall;
                float since = Time.time - _deathBounceStart - _fallTime;
                float bounce = _fall >= 1f && since > 0f ? Mathf.Abs(Mathf.Sin(since * 13f)) * Mathf.Exp(-since * 5.5f) * 7f : 0f;
                position += Vector3.up * (_controller.Radius * amount);
                rotation = Quaternion.Euler(-90f * amount + bounce, 0f, 0f);
            }
            else if (_combat.Action == CombatAction.Dodging)
            {
                float progress = Mathf.Clamp01(_combat.Elapsed / _combat.DodgeDuration);
                float tilt = 0f;
                if (_combat.IsFlip)
                {
                    tilt = Mathf.SmoothStep(0f, 360f, progress);
                }
                else if (!_combat.IsDodgeInPlace)
                {
                    tilt = _hopLean * Mathf.Sin(progress * Mathf.PI);
                }

                Vector3 direction = Quaternion.Euler(0f, _combat.DodgeAngle, 0f) * Vector3.forward;
                rotation = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up, direction));
                Vector3 middle = Vector3.up * (_controller.Height * 0.5f);
                position += middle - rotation * middle;
            }
            else if (_combat.Action == CombatAction.Staggered)
            {
                float t = _combat.ReactionProgress;
                switch (_combat.Reaction)
                {
                    case HitReaction.Flinch:
                        float jolt = Mathf.Sin(t * Mathf.PI) * _flinchLean;
                        position += Vector3.back * (0.04f * jolt / _flinchLean);
                        rotation = Quaternion.Euler(-jolt, 0f, 0f);
                        break;
                    case HitReaction.Knockdown:
                        float down = Mathf.SmoothStep(0f, 1f, Mathf.Min(t / 0.2f, (1f - t) / 0.25f));
                        position += Vector3.up * (_controller.Radius * down);
                        rotation = Quaternion.Euler(-90f * down, 0f, 0f);
                        break;
                    default:
                        float sway = Mathf.Sin(_combat.Elapsed * 14f) * _staggerLean * 0.4f;
                        rotation = Quaternion.Euler(-_staggerLean, 0f, sway);
                        break;
                }
            }

            _model.SetLocalPositionAndRotation(position, rotation);
        }

        private void ApplyBody(ref PoseContext c)
        {
            // Squash and stretch: the spring chases what the pose wants and wobbles a little past it.
            _squash.Step(c.SquashTarget, _squashStiffness, _squashDamping, c.Dt);
            float q = Mathf.Clamp(_squash.Value, -0.32f, 0.3f);

            float legScale = c.LegScale * Mathf.Clamp(1f + q * 0.6f, 0.6f, 1.3f);
            float hipY = BeanShape.LegLength * legScale + c.Bounce;
            float controllerTop = _controller.Height;

            // The top of the head follows the real height (crouch), then the springs add their wobble on top.
            float bodyHeight = Mathf.Max(0.5f, controllerTop - BeanShape.LegLength * c.LegScale);
            float sy = (bodyHeight / BeanShape.Height) * (1f + q);
            float sx = Mathf.Clamp(1f / Mathf.Sqrt(1f + q), 0.9f, 1.2f) * (1f + 0.12f * c.Crouch01);

            float lean = c.Lean + _pitch.Value;
            float roll = c.Roll + _roll.Value + _jiggle.Value * 0.35f;
            float yaw = c.Yaw;

            Transform hips = _rig.Hips;
            hips.localPosition = new Vector3(c.Sway, hipY, 0f);
            hips.localRotation = Quaternion.Euler(lean, yaw, roll);
            _rig.Body.localScale = new Vector3(sx, sy, sx);
            _legScaleApplied = legScale;
        }

        private float _legScaleApplied = 1f;

        private void PoseLegs(ref PoseContext c)
        {
            float hipY = _rig.Hips.localPosition.y;
            for (int side = 0; side < 2; side++)
            {
                bool right = side == Right;
                float forward = right ? c.LegFwdR : c.LegFwdL;
                float splay = right ? c.LegRollR : c.LegRollL;
                float lift = right ? c.LegLiftR : c.LegLiftL;
                Transform leg = _rig.Legs[side];
                float sign = right ? 1f : -1f;
                leg.localPosition = new Vector3(sign * c.Spread, 0f, 0f);

                if (c.Kicking && right)
                {
                    PoseKickLeg(leg, c.KickTarget);
                    _rig.Ankles[side].localRotation = Quaternion.identity;
                    continue;
                }

                // A leg is as long as it must be to stand on the ground at this swing; one that is lifted comes up.
                float cos = Mathf.Max(0.35f, Mathf.Cos(forward * Mathf.Deg2Rad));
                float needed = hipY / (BeanShape.LegLength * cos);
                float length = Mathf.Lerp(Mathf.Clamp(needed, 0.55f, 1.35f), _legScaleApplied * 0.78f, lift);
                leg.localRotation = Quaternion.Euler(-forward, 0f, splay);
                leg.localScale = new Vector3(1f, length, 1f);

                // The foot stays roughly flat; the leg's squash would stretch it, so the ankle undoes that.
                _rig.Ankles[side].localRotation = Quaternion.Euler(forward * 0.85f, 0f, -splay * 0.5f);
                _rig.Ankles[side].localScale = new Vector3(1f, 1f / length, 1f);
            }
        }

        // Aims the whole leg at the kick's foot position (model space) and stretches it to reach.
        private void PoseKickLeg(Transform leg, Vector3 target)
        {
            Vector3 local = _rig.Hips.InverseTransformPoint(_model.TransformPoint(target));
            Vector3 offset = local - leg.localPosition;
            float distance = Mathf.Max(0.1f, offset.magnitude);
            leg.localRotation = Quaternion.FromToRotation(Vector3.down, offset / distance);
            leg.localScale = new Vector3(1f, Mathf.Clamp(distance / (BeanShape.LegLength - 0.02f), 0.6f, 3f), 1f);
        }

        private void PoseArms(ref PoseContext c)
        {
            float dt = c.Dt;
            Transform hips = _rig.Hips;
            Quaternion frame = hips.rotation;
            Vector3 up = hips.up;
            float run = Blend(_armSwing);
            float moving = c.Moving;
            float air = _air;

            for (int side = 0; side < 2; side++)
            {
                bool right = side == Right;
                float sign = right ? 1f : -1f;
                Vector3 shoulder = _rig.Body.TransformPoint(BeanRig.ShoulderOffset(side));

                // Where a free hand would be: swinging with the stride (against the leg on its side).
                float swing = -(right ? c.LegFwdR : c.LegFwdL) * (run / Mathf.Max(1f, Blend(_legSwing)));
                swing *= moving;
                Vector3 hang = Quaternion.Euler(-swing, 0f, 0f) * new Vector3(sign * 0.2f, -1f, 0.05f).normalized;
                float length = _armRest * (1f - 0.2f * Mathf.Clamp01(Gait - 1f) * moving);

                // Raised and out: flailing in the air, a hit or a fall.
                Vector3 flail = new Vector3(sign * 0.75f, 0.85f + 0.3f * Mathf.Sin(c.Time * 21f + sign), 0.2f).normalized;
                hang = Vector3.Slerp(hang, flail, Mathf.Clamp01(c.Flail));

                // Guard: the free arm comes up in front.
                if (!right && c.Guard > 0f)
                {
                    hang = Vector3.Slerp(hang, new Vector3(-0.15f, -0.15f, 0.95f).normalized, c.Guard);
                }

                // Reaching forward: casting, working, pushing onto a ledge.
                Vector3 reach = new Vector3(sign * 0.12f, 0.1f, 1f).normalized;
                hang = Vector3.Slerp(hang, reach, Mathf.Clamp01(c.Reach));
                length = Mathf.Lerp(length, 0.4f, Mathf.Clamp01(c.Reach));

                // Climbing: reaching up the rungs, one hand then the other.
                if (c.Climb > 0f)
                {
                    float w = Mathf.Sin(_climbPhase) * (right ? 1f : -1f);
                    hang = Vector3.Slerp(hang, new Vector3(sign * 0.18f, 0.55f + 0.3f * w, 0.8f).normalized, c.Climb);
                    length = Mathf.Lerp(length, 0.42f + 0.1f * w, c.Climb);
                }

                Vector3 free = shoulder + frame * hang * length;
                if (!_freeSet)
                {
                    _free0 = free;
                    _free1 = free;
                }

                Vector3 smooth = Vector3.Lerp(right ? _free1 : _free0, free, 1f - Mathf.Exp(-28f * dt));
                if (right)
                {
                    _free1 = smooth;
                }
                else
                {
                    _free0 = smooth;
                }

                // Holding a weapon: the hand sits on its grip (and lets go smoothly when the weapon goes).
                bool holds = TryGetHeldPoint(side, out Vector3 held);
                float grip = right ? _grip1 : _grip0;
                grip = Mathf.MoveTowards(grip, holds ? 1f : 0f, dt / _gripTime);
                if (holds)
                {
                    if (right)
                    {
                        _held1 = held;
                    }
                    else
                    {
                        _held0 = held;
                    }
                }

                if (right)
                {
                    _grip1 = grip;
                }
                else
                {
                    _grip0 = grip;
                }

                Vector3 hand = Vector3.Lerp(smooth, right ? _held1 : _held0, Mathf.SmoothStep(0f, 1f, grip));
                _rig.ReachArm(side, shoulder, hand, up);
            }

            _freeSet = true;
        }

        // Where this hand should be: the weapon in the hand, the bow, or the string being drawn.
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

        private void PoseFace(ref PoseContext c)
        {
            float t = c.Time;

            // Blinks every few seconds.
            if (t >= _nextBlink)
            {
                _blinkStart = t;
                _nextBlink = t + Random.Range(2.2f, 5f);
            }

            float blink = 1f - Mathf.Clamp01(1f - Mathf.Abs((t - _blinkStart) - 0.07f) / 0.07f);
            float shut = Mathf.Max(c.Squint, 1f - blink);
            Vector2 look = new Vector2(Mathf.Clamp(_localVelocity.x / 8f, -1f, 1f) * 0.2f,
                Mathf.Clamp(_vertical / 10f, -1f, 1f) * 0.18f);
            for (int side = 0; side < 2; side++)
            {
                _rig.Eyes[side].localScale = new Vector3(0.115f, Mathf.Lerp(0.15f, 0.014f, shut), 0.05f);
                _rig.Pupils[side].localPosition = new Vector3(look.x, look.y, 0.38f);
            }

            // A small smile that opens when the bean is surprised, hurt or putting in effort.
            float open = Mathf.Clamp01(c.Mouth);
            _rig.Mouth.localScale = new Vector3(Mathf.Lerp(0.085f, 0.058f, open), Mathf.Lerp(0.026f, 0.07f, open), 0.03f);
        }

        private void PoseCape(ref PoseContext c)
        {
            float run = Mathf.Clamp01(Speed / _runSpeed);
            float target = 5f + 20f * run + (_air > 0.5f ? Mathf.Clamp(-_vertical * 2f, -20f, 25f) : 0f) +
                           _pitch.Value * 1.5f;
            _capeAngle = Mathf.SmoothDamp(_capeAngle, target, ref _capeVelocity, 0.14f);
            _outfit.SetCape(_capeAngle, Mathf.Sin(c.Time * 7f) * 2f * run + _roll.Value * 0.4f);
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
