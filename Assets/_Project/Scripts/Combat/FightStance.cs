using SurvivalGame.AI;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// The character's legs and fighting stance. Holds the "body pivot" (torso, visor, tunic and
    /// armor) and two gray-box legs with feet. While a character is in a fight (swinging, blocking,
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
        [Tooltip("How far the legs swing when running, in degrees.")]
        [SerializeField, Range(0f, 70f)] private float _stride = 38f;
        [SerializeField, Min(0f)] private float _stepRate = 9f;

        [Header("Looks")]
        [SerializeField] private Color _skin = new Color(0.86f, 0.68f, 0.52f);
        [Tooltip("Stubby legs: thick and short. The height should match Leg Length on the Player Controller.")]
        [SerializeField] private Vector3 _legSize = new Vector3(0.3f, 0.45f, 0.3f);
        [SerializeField] private Vector3 _footSize = new Vector3(0.32f, 0.14f, 0.44f);

        private readonly Transform[] _legs = new Transform[2];

        private PlayerCombat _combat;
        private PlayerController _controller;
        private Health _health;
        private PlayerIdentity _identity;
        private WeaponMotion _motion;
        private Transform _model;
        private Transform _pivot;
        private Transform _legRoot;
        private float _stance;
        private float _nextScan;
        private float _lastActive = float.NegativeInfinity;
        private bool _enemyNear;
        private CharacterRig _rig;
        private float _step;
        private float _dressStart = float.NegativeInfinity;
        private float _dressTime = 0.5f;

        /// <summary>The transform that holds the torso, visor, tunic and body armor.</summary>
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

        /// <summary>Where in the walking step the legs are (radians). The waddle and arm swing follow it.</summary>
        public float StepPhase => _step;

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
            _motion = GetComponent<WeaponMotion>();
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

            _legRoot = new GameObject("Legs").transform;
            _legRoot.SetParent(_model, false);
            for (int side = 0; side < 2; side++)
            {
                _legs[side] = BuildLeg(side == Right ? "Right Leg" : "Left Leg");
            }
        }

        // The leg hangs from the hip, so it swings from the top. Everything is a child of the leg.
        private Transform BuildLeg(string legName)
        {
            Transform leg = new GameObject(legName).transform;
            leg.SetParent(_legRoot, false);
            float height = _legSize.y;
            WeaponModelBuilder.CreatePart(PrimitiveType.Cylinder, leg, new Vector3(0f, -height * 0.5f, 0f),
                Quaternion.identity, new Vector3(_legSize.x, height * 0.5f, _legSize.z), _skin);
            WeaponModelBuilder.CreatePart(PrimitiveType.Cube, leg,
                new Vector3(0f, -height + _footSize.y * 0.5f, _footSize.z * 0.25f), Quaternion.identity, _footSize, _skin);
            return leg;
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

            // The torso also rocks with the walk (waddle) and leans with momentum; the rig works those out.
            _pivot.SetLocalPositionAndRotation(Vector3.up * _rig.Bounce,
                Quaternion.Euler(lean + _rig.Pitch, _bodyTurn * t, _rig.Roll));
            UpdateLegs(t, dress < 1f ? Mathf.Sin(dress * Mathf.PI) : 0f);
        }

        private void UpdateLegs(float stance, float dressBend)
        {
            float frac = _controller.StandingFraction;
            _legRoot.localPosition = Vector3.up * (_legSize.y * frac);
            _legRoot.localScale = new Vector3(1f, frac, 1f);

            // Legs swing while running, and only a little in a stance (it is stepping, not striding).
            float run = _motion.Run;
            if (run > 0.05f)
            {
                _step += Time.deltaTime * _stepRate * run;
            }

            float swing = Mathf.Sin(_step) * _stride * run * (1f - 0.55f * stance);
            float spread = Mathf.Lerp(_footSpread, _stanceFootSpread, stance);
            float stride = _footStride * stance;

            // The left foot leads and the right trails; the feet turn a little with the chest.
            SetLeg(_legs[Left], -spread, stride, swing, _footTurn * stance, dressBend);
            SetLeg(_legs[Right], spread, -stride, -swing, _footTurn * stance, dressBend);
        }

        private static void SetLeg(Transform leg, float x, float z, float swing, float turn, float bend)
        {
            leg.localPosition = new Vector3(x, 0f, z);
            leg.localRotation = Quaternion.Euler(swing - bend * 12f, turn, 0f);
        }

        private bool IsEnemyClose()
        {
            float limit = _enemyRange * _enemyRange;
            Vector3 here = transform.position;

            foreach (PlayerIdentity other in PlayerIdentity.All)
            {
                if (other == _identity || !_identity.IsEnemyOf(other) || other.Parts.Health.IsDead)
                {
                    continue;
                }

                if ((other.Parts.HitTarget.LatestPosition - here).sqrMagnitude <= limit)
                {
                    return true;
                }
            }

            foreach (HitTarget target in HitTarget.All)
            {
                if (target is MobHitTarget && !target.Health.IsDead && (target.LatestPosition - here).sqrMagnitude <= limit)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
