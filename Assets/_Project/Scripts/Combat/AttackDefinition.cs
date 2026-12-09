using System;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// All the numbers for one attack. An attack has three parts: windup (getting ready),
    /// active (the blade can hurt people) and recovery (returning to rest).
    /// The two poses are the placeholder animation; an animation clip can be added later and
    /// the code that plays it needs no change to the data.
    /// </summary>
    [Serializable]
    public class AttackDefinition
    {
        [SerializeField] private string _name;
        [SerializeField, Min(0f)] private float _damage = 10f;
        [SerializeField, Min(0f)] private float _staminaCost = 8f;
        [Tooltip("How hard the target is pushed back, in meters per second.")]
        [SerializeField, Min(0f)] private float _knockback = 3f;
        [Tooltip("Goes straight through a block and staggers the blocker.")]
        [SerializeField] private bool _breaksBlock;
        [Tooltip("How hard this throws the victim off balance. Light attacks flinch, heavy attacks and " +
            "running charges stagger, a fully charged spear thrust knocks down. A block lowers it one level.")]
        [SerializeField] private HitReaction _reaction = HitReaction.Flinch;
        [Tooltip("Heavy attacks only: the reaction used instead when fully charged (a charged spear thrust knocks down). None keeps the normal one.")]
        [SerializeField] private HitReaction _fullChargeReaction = HitReaction.None;

        [Header("Timing (seconds, before the weapon's swing speed is applied)")]
        [SerializeField, Min(0.01f)] private float _windup = 0.1f;
        [SerializeField, Min(0.01f)] private float _active = 0.12f;
        [SerializeField, Min(0.01f)] private float _recovery = 0.18f;

        [Header("Movement")]
        [Tooltip("Walking speed during the attack. 1 is normal.")]
        [SerializeField, Range(0f, 1f)] private float _moveMultiplier = 0.6f;
        [Tooltip("Forward rush built into this attack, in meters per second. 0 for none.")]
        [SerializeField, Min(0f)] private float _dashSpeed;
        [SerializeField, Min(0f)] private float _dashDuration;
        [Tooltip("Plunge only: how fast the player is driven down at the start, in meters per second.")]
        [SerializeField, Min(0f)] private float _slamSpeed;

        [Header("Reach and hands")]
        [Tooltip("Length of the hit line for this attack in meters. 0 uses the weapon's own reach. " +
            "Kicks use a short one.")]
        [SerializeField, Min(0f)] private float _reach;
        [Tooltip("Dual wield only: which hand swings. Both makes the off hand mirror the main hand.")]
        [SerializeField] private AttackHand _hand = AttackHand.Main;
        [Tooltip("A kick: the poses below describe the foot, and the weapon stays at rest.")]
        [SerializeField] private bool _isBodyAttack;

        [Header("Swing (placeholder animation)")]
        [SerializeField] private SwordPose _swingStart;
        [SerializeField] private SwordPose _swingEnd;

        [Header("Real animation (optional, later)")]
        [Tooltip("Played instead of the placeholder poses once there is a character rig. Leave empty for now.")]
        [SerializeField] private AnimationClip _clip;
        [Tooltip("Name of the animator state to play, for a rig that uses states instead of clips.")]
        [SerializeField] private string _animationState;

        public string Name => _name;
        public float Damage => _damage;
        public float StaminaCost => _staminaCost;
        public float Knockback => _knockback;
        public bool BreaksBlock => _breaksBlock;
        public HitReaction Reaction => _reaction;

        /// <summary>The reaction this attack causes at a given charge from 0 to 1.</summary>
        public HitReaction GetReaction(float charge)
        {
            return charge >= 0.95f && _fullChargeReaction != HitReaction.None ? _fullChargeReaction : _reaction;
        }
        public float Windup => _windup;
        public float Active => _active;
        public float ActiveEnd => _windup + _active;
        public float Recovery => _recovery;
        public float Duration => _windup + _active + _recovery;
        public float MoveMultiplier => _moveMultiplier;
        public float DashSpeed => _dashSpeed;
        public float DashDuration => _dashDuration;
        public float SlamSpeed => _slamSpeed;
        public float Reach => _reach;
        public AttackHand Hand => _hand;
        public bool IsBodyAttack => _isBodyAttack;
        public SwordPose SwingStart => _swingStart;
        public SwordPose SwingEnd => _swingEnd;
        public AnimationClip Clip => _clip;
        public string AnimationState => _animationState;

        /// <summary>How many hit lines this attack has: two when both hands swing together.</summary>
        public int BladeCount => _hand == AttackHand.Both ? 2 : 1;

        /// <summary>
        /// A copy made faster or slower, and with a wider or narrower sideways arc. The weapon
        /// builds these once, so everything that reads an attack sees the same numbers.
        /// </summary>
        public AttackDefinition Scaled(float speed, float arc)
        {
            AttackDefinition copy = (AttackDefinition)MemberwiseClone();
            speed = Mathf.Max(0.1f, speed);
            copy._windup = _windup / speed;
            copy._active = _active / speed;
            copy._recovery = _recovery / speed;
            copy._dashDuration = _dashDuration / speed;

            if (!Mathf.Approximately(arc, 1f))
            {
                // Widen the sideways travel around the middle of the swing.
                SwordPose middle = SwordPose.Lerp(_swingStart, _swingEnd, 0.5f);
                copy._swingStart = Widen(_swingStart, middle, arc);
                copy._swingEnd = Widen(_swingEnd, middle, arc);
            }

            return copy;
        }

        private static SwordPose Widen(SwordPose pose, SwordPose middle, float arc)
        {
            pose.HandPosition.x = middle.HandPosition.x + (pose.HandPosition.x - middle.HandPosition.x) * arc;
            pose.BladeAngles.y = middle.BladeAngles.y + (pose.BladeAngles.y - middle.BladeAngles.y) * arc;
            return pose;
        }
    }
}
