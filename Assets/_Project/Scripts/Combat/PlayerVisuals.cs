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
    public class PlayerVisuals : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [Tooltip("Parent of the body and sword.")]
        [SerializeField] private Transform _model;
        [SerializeField] private Transform _sword;
        [SerializeField] private Renderer _blade;

        [Tooltip("How quickly the sword moves between poses when not attacking, in seconds.")]
        [SerializeField, Min(0.01f)] private float _poseTime = 0.1f;
        [SerializeField, ColorUsage(false, true)] private Color _bladeColor = new Color(0.8f, 0.85f, 0.9f);
        [SerializeField, ColorUsage(false, true)] private Color _chargedColor = new Color(4f, 1.2f, 0.1f);

        [Header("Body")]
        [SerializeField, Min(0.05f)] private float _fallTime = 0.45f;
        [SerializeField] private float _staggerLean = 25f;
        [Tooltip("How far a flinch jolts the body back, in degrees.")]
        [SerializeField] private float _flinchLean = 10f;
        [Tooltip("How far the body tilts into a hop, in degrees.")]
        [SerializeField] private float _hopLean = 15f;

        private PlayerCombat _combat;
        private PlayerController _controller;
        private Health _health;
        private WeaponMotion _motion;
        private MaterialPropertyBlock _bladeBlock;
        private SwordPose _pose;
        private SwordPose _previousPose;
        private float _fall;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _controller = GetComponent<PlayerController>();
            _health = GetComponent<Health>();
            _motion = GetComponent<WeaponMotion>();
            _bladeBlock = new MaterialPropertyBlock();
            _pose = _previousPose = _combat.Weapon.RestPose;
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
            UpdateSword();
            UpdateBody();
        }

        // Each action blends from wherever the sword was when it started.
        private void RememberPose()
        {
            _previousPose = _pose;
        }

        private void UpdateSword()
        {
            _pose = GetPose();
            Vector3 hand = _pose.HandPosition;
            hand.y *= _controller.HeightFraction;

            // Swings stay exact, because the host checks hits along the same path.
            if (_combat.Action == CombatAction.Idle)
            {
                hand += _motion.Offset;
            }

            _sword.SetLocalPositionAndRotation(hand, Quaternion.Euler(_pose.BladeAngles));

            _bladeBlock.SetColor(BaseColor, Color.Lerp(_bladeColor, _chargedColor, _combat.Charge));
            _blade.SetPropertyBlock(_bladeBlock);
        }

        private SwordPose GetPose()
        {
            MeleeWeapon weapon = _combat.Weapon;
            float elapsed = _combat.Elapsed;

            switch (_combat.Action)
            {
                case CombatAction.Attacking:
                    AttackDefinition attack = _combat.CurrentAttack;
                    if (elapsed < attack.Windup)
                    {
                        return SwordPose.Lerp(_previousPose, attack.SwingStart, Ease(elapsed / attack.Windup));
                    }

                    if (elapsed < attack.ActiveEnd)
                    {
                        return SwordPose.Lerp(attack.SwingStart, attack.SwingEnd,
                            (elapsed - attack.Windup) / attack.Active);
                    }

                    // Hold the end of the swing briefly, then return to rest.
                    float recovery = (elapsed - attack.ActiveEnd) / attack.Recovery;
                    return SwordPose.Lerp(attack.SwingEnd, weapon.RestPose, Ease(recovery));
                case CombatAction.Charging:
                    SwordPose raised = weapon.GetAttack(weapon.HeavyId).SwingStart;
                    return SwordPose.Lerp(_previousPose, raised, Ease(elapsed / (_poseTime * 2f)));
                case CombatAction.Blocking:
                    return SwordPose.Lerp(_previousPose, weapon.BlockPose, Ease(elapsed / _poseTime));
                default:
                    return SwordPose.Lerp(_previousPose, weapon.RestPose, Ease(elapsed / _poseTime));
            }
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
                _model.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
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
