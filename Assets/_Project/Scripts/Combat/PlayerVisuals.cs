using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Moves the sword and tips the body to show what a player is doing. Looks only: hits are
    /// decided by the host using the same swing numbers.
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(WeaponMotion))]
    [RequireComponent(typeof(WeaponVisuals))]
    [RequireComponent(typeof(WeaponSwitcher))]
    public class PlayerVisuals : MonoBehaviour
    {
        private const int Main = 0;
        private const int Off = 1;

        [Tooltip("Parent of the body and sword.")]
        [SerializeField] private Transform _model;

        [Tooltip("How quickly the sword moves between poses when not attacking, in seconds.")]
        [SerializeField, Min(0.01f)] private float _poseTime = 0.1f;
        [SerializeField, ColorUsage(false, true)] private Color _chargedColor = new Color(4f, 1.2f, 0.1f);

        [Header("Switching weapons")]
        [Tooltip("How high the hand lifts in the middle of drawing or stowing, in meters.")]
        [SerializeField, Min(0f)] private float _switchLift = 0.12f;

        [Header("Kick")]
        [Tooltip("Where the kicking leg starts, relative to the feet.")]
        [SerializeField] private Vector3 _hip = new Vector3(0.2f, 0.9f, 0f);
        [SerializeField] private Vector3 _legSize = new Vector3(0.2f, 0.2f, 1f);
        [SerializeField] private Color _legColor = new Color(0.7f, 0.72f, 0.78f);

        [Header("Body")]
        [SerializeField, Min(0.05f)] private float _fallTime = 0.45f;
        [SerializeField] private float _staggerLean = 25f;
        [Tooltip("How far a flinch jolts the body back, in degrees.")]
        [SerializeField] private float _flinchLean = 10f;
        [Tooltip("How far the body tilts into a hop, in degrees.")]
        [SerializeField] private float _hopLean = 15f;

        private readonly SwordPose[] _pose = new SwordPose[2];
        private readonly SwordPose[] _previousPose = new SwordPose[2];

        private PlayerCombat _combat;
        private PlayerController _controller;
        private Health _health;
        private WeaponMotion _motion;
        private WeaponVisuals _weapons;
        private WeaponSwitcher _switcher;
        private Transform _leg;
        private float _fall;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _controller = GetComponent<PlayerController>();
            _health = GetComponent<Health>();
            _motion = GetComponent<WeaponMotion>();
            _weapons = GetComponent<WeaponVisuals>();
            _switcher = GetComponent<WeaponSwitcher>();

            SwordPose rest = _combat.Weapon.RestPose;
            _pose[Main] = _previousPose[Main] = rest;
            _pose[Off] = _previousPose[Off] = rest.Mirrored();

            // The kicking leg is a plain gray box that only shows during a kick.
            _leg = WeaponModelBuilder.CreatePart(PrimitiveType.Cube, _model, Vector3.zero, Quaternion.identity,
                _legSize, _legColor).transform;
            _leg.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _combat.ActionStarted += RememberPose;
        }

        private void OnDisable()
        {
            _combat.ActionStarted -= RememberPose;
        }

        /// <summary>
        /// Looks only: lifts the body this far above the character (the match intro lowers everyone onto their
        /// spawn on a golden thread). Zero the rest of the time.
        /// </summary>
        public float IntroLift { get; set; }

        private void LateUpdate()
        {
            UpdateWeapons();
            UpdateBody();
        }

        // Each action blends from wherever each hand was when it started.
        private void RememberPose()
        {
            _previousPose[Main] = _pose[Main];
            _previousPose[Off] = _pose[Off];
        }

        private void UpdateWeapons()
        {
            if (_switcher.IsSwitching)
            {
                PoseForSwitch();
            }
            else
            {
                _pose[Main] = GetPose(Main);
                _pose[Off] = GetPose(Off);
            }

            Place(_weapons.MainHand, _pose[Main]);
            Place(_weapons.OffHand, _pose[Off]);
            _weapons.SetBladeGlow(_combat.Charge, _chargedColor);
            UpdateLeg();
        }

        private void Place(Transform hand, SwordPose pose)
        {
            Vector3 position = pose.HandPosition;
            position.y *= _controller.HeightFraction;

            // Swings stay exact, because the host checks hits along the same path.
            if (_combat.Action == CombatAction.Idle && !_switcher.IsSwitching)
            {
                position += _motion.Bob;
            }

            hand.SetLocalPositionAndRotation(position, Quaternion.Euler(pose.BladeAngles));
        }

        // Drawing and stowing: each weapon travels between its holster on the belt and its rest pose.
        // It carries on whatever happens to the body, so taking a hit doesn't interrupt it.
        private void PoseForSwitch()
        {
            WeaponSwitcher.Loadout shown = _switcher.Displayed;
            MeleeWeapon weapon = shown.Weapon;
            bool isStowing = _switcher.Phase == SwitchPhase.Stow;
            float t = Ease(_switcher.PhaseProgress);
            float lift = Mathf.Sin(t * Mathf.PI) * _switchLift;

            if (weapon == null)
            {
                _pose[Main] = _pose[Off] = _combat.Weapon.RestPose;
                return;
            }

            _pose[Main] = SwitchPose(weapon.RestPose, shown.Main, shown.MainSlot, isStowing, t, lift);
            _pose[Off] = SwitchPose(weapon.RestPose.Mirrored(), shown.Off, shown.OffSlot, isStowing, t, lift);
        }

        private static SwordPose SwitchPose(SwordPose rest, ItemDefinition item, int slot, bool isStowing, float t,
            float lift)
        {
            if (item == null || item.MeleeWeapon == null)
            {
                return rest;
            }

            SwordPose holster = WeaponBelt.GetHolsterPose(item.MeleeWeapon, slot);
            SwordPose pose = isStowing ? SwordPose.Lerp(rest, holster, t) : SwordPose.Lerp(holster, rest, t);
            pose.HandPosition.y += lift;
            return pose;
        }

        private SwordPose GetPose(int hand)
        {
            MeleeWeapon weapon = _combat.Weapon;
            float elapsed = _combat.Elapsed;
            SwordPose rest = hand == Main ? weapon.RestPose : weapon.RestPose.Mirrored();
            SwordPose block = hand == Main ? weapon.BlockPose : weapon.BlockPose.Mirrored();

            switch (_combat.Action)
            {
                case CombatAction.Attacking:
                    AttackDefinition attack = _combat.CurrentAttack;

                    // A kick uses the leg; the weapon just stays ready.
                    bool followsSwing = !attack.IsBodyAttack && (attack.Hand == AttackHand.Both ||
                        (attack.Hand == AttackHand.Main && hand == Main) ||
                        (attack.Hand == AttackHand.Off && hand == Off));
                    if (!followsSwing)
                    {
                        return SwordPose.Lerp(_previousPose[hand], rest, Ease(elapsed / _poseTime));
                    }

                    bool mirror = attack.Hand == AttackHand.Both && hand == Off;
                    SwordPose start = mirror ? attack.SwingStart.Mirrored() : attack.SwingStart;
                    SwordPose end = mirror ? attack.SwingEnd.Mirrored() : attack.SwingEnd;
                    if (elapsed < attack.Windup)
                    {
                        return SwordPose.Lerp(_previousPose[hand], start, Ease(elapsed / attack.Windup));
                    }

                    if (elapsed < attack.ActiveEnd)
                    {
                        return SwordPose.Lerp(start, end, (elapsed - attack.Windup) / attack.Active);
                    }

                    // Hold the end of the swing briefly, then return to rest.
                    float recovery = (elapsed - attack.ActiveEnd) / attack.Recovery;
                    return SwordPose.Lerp(end, rest, Ease(recovery));
                case CombatAction.Charging:
                    AttackDefinition heavy = weapon.GetAttack(weapon.HeavyId);
                    SwordPose raised = hand == Off && heavy.Hand == AttackHand.Both
                        ? heavy.SwingStart.Mirrored()
                        : heavy.Hand == AttackHand.Off && hand == Main ? rest : heavy.SwingStart;
                    return SwordPose.Lerp(_previousPose[hand], raised, Ease(elapsed / (_poseTime * 2f)));
                case CombatAction.Blocking:
                    return SwordPose.Lerp(_previousPose[hand], block, Ease(elapsed / _poseTime));
                default:
                    return SwordPose.Lerp(_previousPose[hand], rest, Ease(elapsed / _poseTime));
            }
        }

        // Stretches a gray-box leg from the hip to the foot while kicking.
        private void UpdateLeg()
        {
            bool isKicking = _combat.Action == CombatAction.Attacking && _combat.CurrentAttack.IsBodyAttack;
            _leg.gameObject.SetActive(isKicking);
            if (!isKicking)
            {
                return;
            }

            AttackDefinition attack = _combat.CurrentAttack;
            float elapsed = _combat.Elapsed;
            SwordPose foot;
            if (elapsed < attack.Windup)
            {
                foot = SwordPose.Lerp(new SwordPose(_hip, Vector3.zero), attack.SwingStart,
                    Ease(elapsed / attack.Windup));
            }
            else if (elapsed < attack.ActiveEnd)
            {
                foot = SwordPose.Lerp(attack.SwingStart, attack.SwingEnd, (elapsed - attack.Windup) / attack.Active);
            }
            else
            {
                foot = SwordPose.Lerp(attack.SwingEnd, new SwordPose(_hip, Vector3.zero),
                    Ease((elapsed - attack.ActiveEnd) / attack.Recovery));
            }

            Vector3 hip = _hip;
            hip.y *= _controller.HeightFraction;
            Vector3 toe = foot.HandPosition;
            toe.y *= _controller.HeightFraction;
            Vector3 offset = toe - hip;
            float length = Mathf.Max(0.05f, offset.magnitude);
            _leg.SetLocalPositionAndRotation(hip + offset * 0.5f,
                offset.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(offset) : Quaternion.identity);
            _leg.localScale = new Vector3(_legSize.x, _legSize.y, length);
        }

        // Starts and stops gently instead of moving at one speed.
        private static float Ease(float t)
        {
            return Mathf.SmoothStep(0f, 1f, t);
        }

        private void UpdateBody()
        {
            _fall = Mathf.MoveTowards(_fall, _health.IsDead ? 1f : 0f, Time.deltaTime / _fallTime);

            if (_fall > 0f)
            {
                // Tip over backward, speeding up like a falling tree. Lifted so the body lies on the ground.
                float amount = _fall * _fall;
                _model.SetLocalPositionAndRotation(Vector3.up * (_controller.Radius * amount),
                    Quaternion.Euler(-90f * amount, 0f, 0f));
            }
            else if (_combat.Action == CombatAction.Dodging)
            {
                UpdateDodge();
            }
            else if (_combat.Action == CombatAction.Staggered)
            {
                UpdateReaction();
            }
            else
            {
                _model.SetLocalPositionAndRotation(Vector3.up * IntroLift, Quaternion.identity);
            }
        }

        // Placeholder body motion for a hit reaction, driven only by the reaction level and how far
        // through it we are. A real animation per level can replace this method without touching
        // the combat code.
        private void UpdateReaction()
        {
            float t = _combat.ReactionProgress;
            switch (_combat.Reaction)
            {
                case HitReaction.Flinch:
                    // A quick jolt back and return.
                    float jolt = Mathf.Sin(t * Mathf.PI) * _flinchLean;
                    _model.SetLocalPositionAndRotation(Vector3.back * (0.04f * jolt / _flinchLean),
                        Quaternion.Euler(-jolt, 0f, 0f));
                    break;
                case HitReaction.Knockdown:
                    // Falls over backward, lies there, then gets back up.
                    float down = Mathf.SmoothStep(0f, 1f, Mathf.Min(t / 0.2f, (1f - t) / 0.25f));
                    _model.SetLocalPositionAndRotation(Vector3.up * (_controller.Radius * down),
                        Quaternion.Euler(-90f * down, 0f, 0f));
                    break;
                default:
                    // Lean back and sway dizzily.
                    float sway = Mathf.Sin(_combat.Elapsed * 14f) * _staggerLean * 0.4f;
                    _model.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(-_staggerLean, 0f, sway));
                    break;
            }
        }

        // Tips the body toward the dodge: all the way around for a flip, a little for a hop.
        // Going forward that makes a front flip, sideways a side flip and backward a backflip.
        private void UpdateDodge()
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
            Quaternion rotation = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up, direction));

            // Turn around the middle of the body instead of the feet.
            Vector3 middle = Vector3.up * (_controller.Height * 0.5f);
            _model.SetLocalPositionAndRotation(middle - rotation * middle, rotation);
        }
    }
}
