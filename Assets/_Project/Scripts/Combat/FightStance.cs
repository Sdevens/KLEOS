using SurvivalGame.AI;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// The character's legs and fighting stance. Holds the "body pivot" (torso, visor, tunic and
    /// armor) and two gray-box legs with knees and feet, posed from <see cref="Locomotion"/> (stride, knee lift,
    /// crouch, jumps and landings). The hips drop as far as the knees bend, so the foot that is down stays on the
    /// ground. While a character is in a fight (swinging, blocking,
    /// or an enemy is close, and for a moment afterwards) the legs step into a stance, left foot
    /// forward and right foot back, and the torso turns sideways, which also keeps the weapons and
    /// swings in clear view. Weapons stay straight ahead because the host checks hits along the
    /// same paths, so only the body moves. Looks only; works for people and bots, on every computer.
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(PlayerIdentity))]
    [RequireComponent(typeof(WeaponMotion))]
    public class FightStance : MonoBehaviour
    {
        private const int Left = 0;
        private const int Right = 1;

        [Header("When it is a fight")]
        [Tooltip("An enemy (player, bot or mob) this close puts the character in a stance, in meters.")]
        [SerializeField, Min(0f)] private float _enemyRange = 10f;
        [Tooltip("The stance is held this long after the last swing or block, in seconds.")]
        [SerializeField, Min(0f)] private float _holdTime = 2.5f;
        [SerializeField, Min(0.05f)] private float _scanInterval = 0.25f;
        [SerializeField, Min(0.01f)] private float _blendTime = 0.18f;

        [Header("The stance")]
        [Tooltip("How far the torso turns to the right, so the left shoulder leads, in degrees.")]
        [SerializeField, Range(0f, 80f)] private float _bodyTurn = 38f;
        [Tooltip("How far the left foot steps forward and the right foot back, in meters.")]
        [SerializeField, Min(0f)] private float _footStride = 0.3f;
        [Tooltip("Half the distance between the feet side to side, standing and in a stance, in meters.")]
        [SerializeField, Min(0f)] private float _footSpread = 0.2f;
        [SerializeField, Min(0f)] private float _stanceFootSpread = 0.12f;
        [Tooltip("How far the feet turn with the body in a stance, in degrees.")]
        [SerializeField, Range(0f, 80f)] private float _footTurn = 25f;

        [Header("Walking")]
        [Tooltip("Share of the leg that is thigh (hip to knee); the rest is shin and foot.")]
        [SerializeField, Range(0.3f, 0.7f)] private float _thighShare = 0.51f;
        [Tooltip("How much of the stride is kept in a fighting stance (it is stepping, not striding).")]
        [SerializeField, Range(0f, 1f)] private float _stanceStride = 0.45f;

        [Header("Looks")]
        [SerializeField] private Color _skin = new Color(0.86f, 0.68f, 0.52f);
        [Tooltip("Human legs. The height should match Leg Length on the Player Controller.")]
        [SerializeField] private Vector3 _legSize = new Vector3(0.2f, 0.82f, 0.2f);
        [SerializeField] private Vector3 _footSize = new Vector3(0.12f, 0.08f, 0.25f);

        private readonly Transform[] _legs = new Transform[2];
        private readonly Transform[] _knees = new Transform[2];
        private readonly Transform[] _ankles = new Transform[2];
        private readonly Transform[] _shinArmor = new Transform[2];

        private PlayerCombat _combat;
        private PlayerController _controller;
        private Health _health;
        private PlayerIdentity _identity;
        private Transform _model;
        private Transform _pivot;
        private Transform _legRoot;
        private float _stance;
        private float _nextScan;
        private float _lastActive = float.NegativeInfinity;
        private bool _enemyNear;
        private CharacterRig _rig;
        private Locomotion _locomotion;
        private float _dressStart = float.NegativeInfinity;
        private float _dressTime = 0.5f;

        /// <summary>The transform that holds the torso, visor, tunic and body armor.</summary>
        private readonly System.Collections.Generic.List<Renderer> _skinParts = new System.Collections.Generic.List<Renderer>();

        /// <summary>The legs' root: its position is the hip line (with the crouch and step drop).</summary>
        public Transform LegRoot => _legRoot;

        public Transform Pivot
        {
            get
            {
                Build();
                return _pivot;
            }
        }

        /// <summary>One of the two legs, hanging from the hip. Armor for the legs and feet is built under these.</summary>
        public Transform GetLeg(bool isRight)
        {
            Build();
            return _legs[isRight ? Right : Left];
        }

        /// <summary>
        /// Leg armor below the knee is built under this, so it bends with the shin. It sits at the hip's height when
        /// the knee is straight, so parts drawn for the whole leg line up.
        /// </summary>
        /// <summary>The knee joint of one leg (the shin hangs from it).</summary>
        public Transform GetKnee(bool isRight) => _knees[isRight ? Right : Left];

        /// <summary>The ankle joint of one leg (the foot hangs from it, kept level).</summary>
        public Transform GetAnkle(bool isRight) => _ankles[isRight ? Right : Left];

        /// <summary>Shows or hides the gray-box thighs, shins and feet (armor stays); they still move.</summary>
        public void SetLegsVisible(bool visible)
        {
            foreach (Renderer part in _skinParts)
            {
                if (part != null)
                {
                    part.enabled = visible;
                }
            }
        }

        public Transform GetShinArmorAnchor(bool isRight)
        {
            Build();
            return _shinArmor[isRight ? Right : Left];
        }

        /// <summary>Where along the leg (from the hip, downwards) the knee is, in meters at standing height.</summary>
        public float KneeDepth => _legSize.y * _thighShare;

        /// <summary>Where in the walking step the legs are (radians).</summary>
        public float StepPhase => _locomotion != null ? _locomotion.Phase : 0f;

        /// <summary>The head and arms of the character.</summary>
        public CharacterRig Rig
        {
            get
            {
                Build();
                return _rig;
            }
        }

        /// <summary>True while the character is in a fighting stance.</summary>
        public bool IsInStance => _stance > 0.5f;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _controller = GetComponent<PlayerController>();
            _health = GetComponent<Health>();
            _identity = GetComponent<PlayerIdentity>();
            Build();
        }

        /// <summary>Visual only: a quick bow forward while putting armor on, for this long in seconds.</summary>
        public void PlayDress(float seconds)
        {
            _dressStart = Time.time;
            _dressTime = Mathf.Max(0.1f, seconds);
        }

        // Safe to call more than once; other scripts may ask for the pivot before this one wakes up.
        private void Build()
        {
            if (_pivot != null)
            {
                return;
            }

            _model = transform.Find("Model");
            if (_model == null)
            {
                _pivot = transform;
                return;
            }

            _pivot = new GameObject("Body Pivot").transform;
            _pivot.SetParent(_model, false);

            // The torso (and its visor) moves under the pivot.
            Transform body = _model.Find("Body");
            if (body != null)
            {
                body.SetParent(_pivot, false);
            }

            // The big head and the arms are built and moved by the rig, under the same pivot.
            _rig = GetComponent<CharacterRig>();
            if (_rig == null)
            {
                _rig = gameObject.AddComponent<CharacterRig>();
            }

            _rig.Build(_pivot, _skin);

            _locomotion = GetComponent<Locomotion>();
            if (_locomotion == null)
            {
                _locomotion = gameObject.AddComponent<Locomotion>();
            }

            if (GetComponent<SurvivalGame.Audio.FootstepAudio>() == null)
            {
                gameObject.AddComponent<SurvivalGame.Audio.FootstepAudio>();
            }

            _legRoot = new GameObject("Legs").transform;
            _legRoot.SetParent(_model, false);
            for (int side = 0; side < 2; side++)
            {
                BuildLeg(side, side == Right ? "Right Leg" : "Left Leg");
            }

            // The skinned stand-in body over the proxy skeleton (looks only; see HumanoidBody).
            if (HumanoidBody.Enabled && GetComponent<HumanoidBody>() == null)
            {
                gameObject.AddComponent<HumanoidBody>();
            }
        }

        private void Collect(Renderer part)
        {
            if (part != null)
            {
                _skinParts.Add(part);
            }
        }

        // Hip (the leg itself) > thigh, knee > shin, ankle > foot. Each joint turns its own part.
        private void BuildLeg(int side, string legName)
        {
            float length = _legSize.y;
            float thigh = length * _thighShare;
            float shin = length - thigh - _footSize.y;

            Transform leg = new GameObject(legName).transform;
            leg.SetParent(_legRoot, false);
            Collect(WeaponModelBuilder.CreatePart(PrimitiveType.Capsule, leg, new Vector3(0f, -thigh * 0.5f, 0f),
                Quaternion.identity, new Vector3(_legSize.x * 1.05f, thigh * 0.5f + 0.03f, _legSize.z * 1.05f), _skin));

            Transform knee = new GameObject("Knee").transform;
            knee.SetParent(leg, false);
            knee.localPosition = new Vector3(0f, -thigh, 0f);
            Collect(WeaponModelBuilder.CreatePart(PrimitiveType.Capsule, knee, new Vector3(0f, -shin * 0.5f, 0f),
                Quaternion.identity, new Vector3(_legSize.x * 0.9f, shin * 0.5f + 0.04f, _legSize.z * 0.9f), _skin));

            Transform ankle = new GameObject("Ankle").transform;
            ankle.SetParent(knee, false);
            ankle.localPosition = new Vector3(0f, -shin, 0f);
            // A human foot: about a seventh of the height long, under half as wide, heel just behind the ankle.
            Collect(WeaponModelBuilder.CreatePart(PrimitiveType.Cube, ankle, new Vector3(0f, -_footSize.y * 0.5f, _footSize.z * 0.3f),
                Quaternion.identity, _footSize, _skin));

            // Lines up with the hip when the knee is straight (see GetShinArmorAnchor).
            Transform armor = new GameObject("Shin Armor").transform;
            armor.SetParent(knee, false);
            armor.localPosition = new Vector3(0f, thigh, 0f);

            _legs[side] = leg;
            _knees[side] = knee;
            _ankles[side] = ankle;
            _shinArmor[side] = armor;
        }

        private void LateUpdate()
        {
            if (_model == null)
            {
                return;
            }

            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + _scanInterval;
                _enemyNear = !_health.IsDead && IsEnemyClose();
            }

            if (_combat.Action != CombatAction.Idle)
            {
                _lastActive = Time.time;
            }

            bool inFight = !_health.IsDead && (_enemyNear || Time.time - _lastActive < _holdTime);
            _stance = Mathf.MoveTowards(_stance, inFight ? 1f : 0f, Time.deltaTime / _blendTime);
            float t = Mathf.SmoothStep(0f, 1f, _stance);

            // Putting armor on: bows forward and comes back.
            float dress = Mathf.Clamp01((Time.time - _dressStart) / _dressTime);
            float lean = Mathf.Sin(dress * Mathf.PI) * 16f * (dress < 1f ? 1f : 0f);

            // The legs first: how far the knees bend decides how far the hips (and the torso) drop.
            float drop = UpdateLegs(t, dress < 1f ? Mathf.Sin(dress * Mathf.PI) : 0f, out float hipHeight);

            // The torso also bobs, shifts its weight and leans with the stride and with momentum (the rig). It tips
            // about the hips, where it meets the legs, so a lean bends the body at the hips instead of sliding the
            // torso forward off the top of the legs (tipping about the feet did, and left the legs trailing behind).
            Quaternion turn = Quaternion.Euler(lean + _rig.Pitch, _bodyTurn * t + _rig.Twist, _rig.Roll);
            Vector3 hips = Vector3.up * hipHeight;
            _pivot.SetLocalPositionAndRotation(Vector3.up * (_rig.Bounce - drop) + hips - turn * hips, turn);
        }

        // Poses both legs and returns how far the hips sink so the lower foot touches the ground.
        private float UpdateLegs(float stance, float dressBend, out float hipHeight)
        {
            float frac = _controller.StandingFraction;
            float length = _legSize.y;
            float thigh = length * _thighShare;
            float shin = length - thigh;
            hipHeight = length * frac;
            _legRoot.localScale = Vector3.one;

            // Crouching bends the knees (forward) until the feet reach the ground, instead of squashing the legs.
            BendTo(hipHeight, thigh, shin, out float baseHip, out float baseKnee);

            float strideShare = 1f - (1f - _stanceStride) * stance;
            float spread = Mathf.Lerp(_footSpread, _stanceFootSpread, stance);
            float step = _footStride * stance;
            float lowest = 0f;
            for (int side = 0; side < 2; side++)
            {
                bool right = side == Right;
                float hip = baseHip + _locomotion.HipAngle(right) * strideShare + dressBend * 12f;
                float knee = baseKnee + _locomotion.KneeAngle(right) * strideShare;

                Transform leg = _legs[side];
                leg.localPosition = new Vector3(right ? spread : -spread, 0f, right ? -step : step);
                leg.localRotation = Quaternion.Euler(-hip, _footTurn * stance, 0f);
                _knees[side].localRotation = Quaternion.Euler(knee, 0f, 0f);

                // The foot stays roughly level with the ground.
                _ankles[side].localRotation = Quaternion.Euler((hip - knee) * 0.85f, 0f, 0f);

                float reach = thigh * Mathf.Cos(hip * Mathf.Deg2Rad) + shin * Mathf.Cos((hip - knee) * Mathf.Deg2Rad);
                lowest = Mathf.Max(lowest, reach);
            }

            float drop = Mathf.Max(0f, hipHeight - lowest) * (1f - _locomotion.Airborne);
            _legRoot.localPosition = Vector3.up * (hipHeight - drop);
            return drop;
        }

        // Two-bone reach: the hip and knee angles that put the sole straight under the hip at this height.
        private static void BendTo(float height, float thigh, float shin, out float hip, out float knee)
        {
            float full = thigh + shin;
            if (height >= full - 0.001f)
            {
                hip = 0f;
                knee = 0f;
                return;
            }

            height = Mathf.Max(height, Mathf.Abs(thigh - shin) + 0.05f);
            float inner = Mathf.Acos(Mathf.Clamp((thigh * thigh + shin * shin - height * height) / (2f * thigh * shin), -1f, 1f));
            knee = 180f - inner * Mathf.Rad2Deg;
            hip = Mathf.Acos(Mathf.Clamp((thigh * thigh + height * height - shin * shin) / (2f * thigh * height), -1f, 1f)) *
                  Mathf.Rad2Deg;
        }

        private bool IsEnemyClose()
        {
            return EnemyProximity.IsEnemyWithin(_identity, transform.position, _enemyRange);
        }
    }
}
