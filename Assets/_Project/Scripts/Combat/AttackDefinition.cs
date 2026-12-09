using System;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// All the numbers for one attack. An attack has three parts: windup (getting ready),
    /// active (the blade can hurt people) and recovery (returning to rest).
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

        [Header("Timing (seconds)")]
        [SerializeField, Min(0.01f)] private float _windup = 0.1f;
        [SerializeField, Min(0.01f)] private float _active = 0.12f;
        [SerializeField, Min(0.01f)] private float _recovery = 0.18f;

        [Header("Movement")]
        [Tooltip("Walking speed during the attack. 1 is normal.")]
        [SerializeField, Range(0f, 1f)] private float _moveMultiplier = 0.6f;
        [Tooltip("Forward rush built into this attack, in meters per second. 0 for none.")]
        [SerializeField, Min(0f)] private float _dashSpeed;
        [SerializeField, Min(0f)] private float _dashDuration;

        [Header("Swing")]
        [SerializeField] private SwordPose _swingStart;
        [SerializeField] private SwordPose _swingEnd;

        public string Name => _name;
        public float Damage => _damage;
        public float StaminaCost => _staminaCost;
        public float Knockback => _knockback;
        public bool BreaksBlock => _breaksBlock;
        public HitReaction Reaction => _reaction;
        public float Windup => _windup;
        public float Active => _active;
        public float ActiveEnd => _windup + _active;
        public float Recovery => _recovery;
        public float Duration => _windup + _active + _recovery;
        public float MoveMultiplier => _moveMultiplier;
        public float DashSpeed => _dashSpeed;
        public float DashDuration => _dashDuration;
        public SwordPose SwingStart => _swingStart;
        public SwordPose SwingEnd => _swingEnd;
    }
}
