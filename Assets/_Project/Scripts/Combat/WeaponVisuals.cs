using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Shows what a player holds. Melee weapons are gray-box models built from each weapon's shape
    /// data, one in each hand when dual wielding (<see cref="PlayerVisuals"/> moves them). It also
    /// animates the bow: carried low while moving, raised when drawing or aiming, limbs bending as
    /// the string comes back and a kick on release. Looks only.
    /// </summary>
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(PlayerBow))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(WeaponMotion))]
    [RequireComponent(typeof(WeaponSwitcher))]
    public class WeaponVisuals : MonoBehaviour
    {
        [Tooltip("The main hand's weapon holder. The old hand-made sword and axe models under it are switched off; models are built from weapon data now.")]
        [SerializeField] private GameObject _sword;
        [SerializeField] private GameObject _swordModel;
        [SerializeField] private GameObject _axeModel;
        [SerializeField] private Transform _bow;
        [Tooltip("Pivot at the grip holding the top half of the bow.")]
        [SerializeField] private Transform _upperArm;
        [SerializeField] private Transform _lowerArm;
        [SerializeField] private Transform _upperString;
        [SerializeField] private Transform _lowerString;
        [SerializeField] private GameObject _nockedArrow;

        [Header("Carried (walking and running)")]
        [SerializeField] private Vector3 _carryPosition = new Vector3(0.56f, 0.8f, 0.12f);
        [SerializeField] private Vector3 _carryAngles = new Vector3(38f, 8f, -22f);
        [Tooltip("Extra tilt forward at a full run, in degrees.")]
        [SerializeField] private float _runTilt = 18f;

        [Header("Raised (drawing and aiming)")]
        [Tooltip("Should match Grip Offset on Player Bow, so arrows leave from the bow.")]
        [SerializeField] private Vector3 _raisedPosition = new Vector3(0.78f, 1.3f, 0.45f);
        [Tooltip("A slight sideways lean, in degrees.")]
        [SerializeField] private float _raisedCant = -10f;
        [SerializeField, Min(0.01f)] private float _raiseTime = 0.18f;
        [SerializeField, Min(0.01f)] private float _lowerTime = 0.3f;

        [Header("Draw and release")]
        [Tooltip("Where the string joins the top of the bow, relative to the grip. The bottom mirrors it.")]
        [SerializeField] private Vector3 _stringTip = new Vector3(0f, 0.62f, -0.2f);
        [Tooltip("How far the string moves back at full draw.")]
        [SerializeField, Min(0f)] private float _pullDistance = 0.4f;
        [Tooltip("How far the limbs bend back at full draw, in degrees.")]
        [SerializeField, Min(0f)] private float _limbBend = 14f;
        [SerializeField, Min(0f)] private float _arrowLength = 0.8f;
        [SerializeField, Min(0.01f)] private float _releaseTime = 0.25f;
        [Tooltip("How far the bow kicks forward on release, in meters.")]
        [SerializeField, Min(0f)] private float _releaseKick = 0.1f;
        [Tooltip("How far the loose string shakes, in meters.")]
        [SerializeField, Min(0f)] private float _stringShake = 0.07f;

        private readonly List<Renderer> _bladeRenderers = new List<Renderer>();
        private readonly List<Color> _bladeColors = new List<Color>();
        private readonly List<Renderer> _scratch = new List<Renderer>();
        private MaterialPropertyBlock _glow;
        private Transform _offHand;
        private ItemDefinition _shownMain;
        private ItemDefinition _shownOff;
        private Transform _mainModel;
        private Transform _offModel;
        private WeaponSwitcher _switcher;
        private PlayerHotbar _hotbar;
        private PlayerBow _playerBow;
        private PlayerCombat _combat;
        private PlayerController _controller;
        private WeaponMotion _motion;
        private float _raise;
        private float _release;
        private float _bend;

        /// <summary>The holder the main hand's weapon hangs on. Moved by PlayerVisuals.</summary>
        public Transform MainHand => _sword.transform;

        /// <summary>The bow, with its grip at the origin.</summary>
        public Transform Bow => _bow;

        /// <summary>True while the bow is out in hand.</summary>
        public bool IsBowShown => _bow != null && _bow.gameObject.activeSelf;

        /// <summary>The nocked arrow, which sits at the drawn string. Only active while drawing.</summary>
        public Transform NockedArrow => _nockedArrow.transform;

        /// <summary>The holder for the off hand's weapon. Only active when dual wielding.</summary>
        public Transform OffHand => _offHand;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// <summary>Makes the blade in each hand glow (both when dual wielding), from 0 (not at all) to 1 (fully charged).</summary>
        public void SetBladeGlow(float amount, Color glow)
        {
            for (int i = 0; i < _bladeRenderers.Count; i++)
            {
                if (_bladeRenderers[i] == null)
                {
                    continue;
                }

                _glow.SetColor(BaseColor, Color.Lerp(_bladeColors[i], glow, amount));
                _bladeRenderers[i].SetPropertyBlock(_glow);
            }
        }

        private void Awake()
        {
            _switcher = GetComponent<WeaponSwitcher>();
            _glow = new MaterialPropertyBlock();
            _offHand = new GameObject("Off Hand").transform;
            _offHand.SetParent(_sword.transform.parent, false);
            _swordModel.SetActive(false);
            _axeModel.SetActive(false);
            _hotbar = GetComponent<PlayerHotbar>();
            _playerBow = GetComponent<PlayerBow>();
            _combat = GetComponent<PlayerCombat>();
            _controller = GetComponent<PlayerController>();
            _motion = GetComponent<WeaponMotion>();
            // Swing arcs (looks only, every computer).
            gameObject.AddComponent<WeaponTrail>().Init(_sword.transform, _offHand, _combat);
        }

        private void OnEnable()
        {
            _playerBow.Fired += StartRelease;
        }

        private void OnDisable()
        {
            _playerBow.Fired -= StartRelease;
        }

        private void StartRelease()
        {
            _release = 1f;
        }

        private void LateUpdate()
        {
            ShowMeleeModels();

            // The bow comes out once the old weapon is away.
            bool holdsBow = _hotbar.Current == WeaponType.Bow && _switcher.Phase != SwitchPhase.Stow;
            _bow.gameObject.SetActive(holdsBow);
            if (!holdsBow)
            {
                _raise = 0f;
                _release = 0f;
                _bend = 0f;
                return;
            }

            // Stays up for the moment after a shot, instead of dropping instantly.
            bool isRaised = _playerBow.IsDrawing || _playerBow.IsAiming || _release > 0f;
            _raise = Mathf.MoveTowards(_raise, isRaised ? 1f : 0f,
                Time.deltaTime / (isRaised ? _raiseTime : _lowerTime));
            _release = Mathf.MoveTowards(_release, 0f, Time.deltaTime / _releaseTime);

            PoseBow();
            PoseString();
        }

        // Builds a model for whatever is in each hand right now (the old weapon while it is being stowed).
        private void ShowMeleeModels()
        {
            WeaponSwitcher.Loadout shown = _switcher.Displayed;
            ItemDefinition main = IsMeleeItem(shown.Main) ? shown.Main : null;
            ItemDefinition off = IsMeleeItem(shown.Off) ? shown.Off : null;

            if (main != _shownMain || (main != null && _mainModel == null))
            {
                _shownMain = main;
                RebuildMain(main);
            }

            if (off != _shownOff || (off != null && _offModel == null))
            {
                _shownOff = off;
                if (_offModel != null)
                {
                    Destroy(_offModel.gameObject);
                }

                RebuildOff(off);
            }

            _sword.SetActive(main != null);
            _offHand.gameObject.SetActive(off != null);
        }

        private void RebuildMain(ItemDefinition main)
        {
            if (_mainModel != null)
            {
                Destroy(_mainModel.gameObject);
            }

            _scratch.Clear();
            _mainModel = main != null ? WeaponModelBuilder.BuildWeapon(main.MeleeWeapon, _sword.transform, _scratch) : null;
            CollectBlades(main, _scratch);
        }

        private void RebuildOff(ItemDefinition off)
        {
            _scratch.Clear();
            _offModel = off != null ? WeaponModelBuilder.BuildWeapon(off.MeleeWeapon, _offHand, _scratch) : null;
            CollectBlades(off, _scratch);
        }

        // Remember each glowing piece's own colour so charging can fade back to it. Pieces of a model that has
        // been replaced are destroyed, so the lists drop them first.
        private void CollectBlades(ItemDefinition weapon, List<Renderer> built)
        {
            for (int i = _bladeRenderers.Count - 1; i >= 0; i--)
            {
                if (_bladeRenderers[i] == null || IsBeingDestroyed(_bladeRenderers[i]))
                {
                    _bladeRenderers.RemoveAt(i);
                    _bladeColors.RemoveAt(i);
                }
            }

            WeaponShapePart[] parts = weapon != null ? weapon.MeleeWeapon.Shape : null;
            int blade = 0;
            if (parts == null)
            {
                return;
            }

            foreach (WeaponShapePart part in parts)
            {
                if (part.IsBlade && blade < built.Count)
                {
                    _bladeRenderers.Add(built[blade++]);
                    _bladeColors.Add(part.Color);
                }
            }
        }

        // Destroy() takes effect at the end of the frame; a model being replaced is no longer under either hand's model.
        private bool IsBeingDestroyed(Renderer renderer)
        {
            Transform t = renderer.transform;
            return (_mainModel == null || !t.IsChildOf(_mainModel)) && (_offModel == null || !t.IsChildOf(_offModel));
        }

        private static bool IsMeleeItem(ItemDefinition item)
        {
            return item != null && item.Type == ItemType.Weapon && item.WeaponType.IsMelee() &&
                item.MeleeWeapon != null;
        }

        private void PoseBow()
        {
            float raise = Mathf.SmoothStep(0f, 1f, _raise);
            Vector3 carryAngles = _carryAngles + Vector3.right * (_runTilt * _motion.Run);
            Quaternion raised = Quaternion.Euler(_playerBow.AimPitch, 0f, 0f) * Quaternion.Euler(0f, 0f, _raisedCant);

            Vector3 position = Vector3.Lerp(_carryPosition, _raisedPosition, raise);
            position.y *= _controller.HeightFraction;
            Quaternion rotation = Quaternion.Slerp(Quaternion.Euler(carryAngles), raised, raise);

            // Bobbing mostly stops once the bow is up and being aimed.
            position += _motion.Offset * (1f - raise * 0.85f);
            position += rotation * Vector3.forward * (_releaseKick * _release * _release);
            rotation *= Quaternion.Euler(12f * _release * _release, 0f, 0f);

            // Placeholder bash: the bow is jabbed forward and across. Replace with an animation later.
            if (_combat.IsBashing && _combat.Action == CombatAction.Attacking)
            {
                float t = Mathf.Clamp01(_combat.Elapsed / _combat.CurrentAttack.Duration);
                float jab = Mathf.Sin(t * Mathf.PI);
                position += new Vector3(-0.25f * jab, 0.05f * jab, 0.55f * jab);
                rotation *= Quaternion.Euler(-35f * jab, 35f * jab, 0f);
            }

            _bow.SetLocalPositionAndRotation(position, rotation);
        }

        private void PoseString()
        {
            // Eases out, so the string comes back fast and then settles into full draw.
            float draw = _playerBow.Draw;
            float pull = 1f - (1f - draw) * (1f - draw);

            // The limbs spring straight again quickly after a shot.
            _bend = _playerBow.IsDrawing ? pull : Mathf.MoveTowards(_bend, 0f, Time.deltaTime * 12f);
            Quaternion upperBend = Quaternion.Euler(-_limbBend * _bend, 0f, 0f);
            Quaternion lowerBend = Quaternion.Euler(_limbBend * _bend, 0f, 0f);
            _upperArm.localRotation = upperBend;
            _lowerArm.localRotation = lowerBend;

            Vector3 upperTip = upperBend * _stringTip;
            Vector3 lowerTip = lowerBend * new Vector3(_stringTip.x, -_stringTip.y, _stringTip.z);
            float shake = Mathf.Sin(_release * 40f) * _stringShake * _release;
            Vector3 nock = new Vector3(0f, 0f,
                _playerBow.IsDrawing ? _stringTip.z - _pullDistance * pull : _stringTip.z + shake);

            Stretch(_upperString, upperTip, nock);
            Stretch(_lowerString, lowerTip, nock);

            _nockedArrow.SetActive(_playerBow.IsDrawing);
            _nockedArrow.transform.localPosition = nock + Vector3.forward * _arrowLength;
        }

        // Places a thin cube so that it joins two points.
        private static void Stretch(Transform cube, Vector3 from, Vector3 to)
        {
            Vector3 offset = to - from;
            cube.SetLocalPositionAndRotation(from + offset * 0.5f, Quaternion.LookRotation(offset));
            Vector3 scale = cube.localScale;
            scale.z = offset.magnitude;
            cube.localScale = scale;
        }
    }
}
