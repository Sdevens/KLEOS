using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Moves the weapon holders (main hand, off hand) through the weapon's rest, swing, block, charge and draw/stow poses.
    /// This is the weapon-hand layer: <c>Characters/BeanAnimator</c> then lays the bean's arms onto those grips and moves
    /// the body. Looks only: hits are decided by the host using the same swing numbers.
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

        [Tooltip("How quickly the sword moves between poses when not attacking, in seconds.")]
        [SerializeField, Min(0.01f)] private float _poseTime = 0.1f;
        [SerializeField, ColorUsage(false, true)] private Color _chargedColor = new Color(4f, 1.2f, 0.1f);

        [Header("Switching weapons")]
        [Tooltip("How high the hand lifts in the middle of drawing or stowing, in meters.")]
        [SerializeField, Min(0f)] private float _switchLift = 0.12f;

        private readonly SwordPose[] _pose = new SwordPose[2];
        private readonly SwordPose[] _previousPose = new SwordPose[2];

        private PlayerCombat _combat;
        private PlayerController _controller;
        private Health _health;
        private WeaponMotion _motion;
        private WeaponVisuals _weapons;
        private WeaponSwitcher _switcher;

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
        }

        private void OnEnable()
        {
            _combat.ActionStarted += RememberPose;
        }

        private void OnDisable()
        {
            _combat.ActionStarted -= RememberPose;
        }

        private void LateUpdate()
        {
            UpdateWeapons();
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

        // Starts and stops gently instead of moving at one speed.
        private static float Ease(float t)
        {
            return Mathf.SmoothStep(0f, 1f, t);
        }
    }
}
