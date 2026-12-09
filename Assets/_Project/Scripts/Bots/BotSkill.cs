using System;
using UnityEngine;

namespace SurvivalGame.Bots
{
    /// <summary>
    /// The numbers behind one difficulty setting. Edit them on the Bot Brain component of the
    /// Player prefab.
    /// </summary>
    [Serializable]
    public class BotSkill
    {
        [Tooltip("Delay before it responds to a new enemy or an incoming swing, in seconds.")]
        [SerializeField, Min(0f)] private float _reactionTime = 0.3f;
        [Tooltip("How far off its bow aim can be, in degrees. Sway and bloom come on top.")]
        [SerializeField, Min(0f)] private float _aimError = 2f;
        [Tooltip("Chance to time a block as a parry.")]
        [SerializeField, Range(0f, 1f)] private float _parryChance = 0.2f;
        [Tooltip("Chance to simply block a swing it noticed.")]
        [SerializeField, Range(0f, 1f)] private float _blockChance = 0.4f;
        [Tooltip("Chance to dodge a swing it noticed.")]
        [SerializeField, Range(0f, 1f)] private float _dodgeChance = 0.2f;
        [Tooltip("How fast it turns, in degrees per second.")]
        [SerializeField, Min(30f)] private float _turnSpeed = 400f;
        [Tooltip("Rest between its attacks, in seconds.")]
        [SerializeField, Min(0f)] private float _attackPause = 0.5f;
        [Tooltip("Chance an attack is a charged heavy one.")]
        [SerializeField, Range(0f, 1f)] private float _heavyChance = 0.2f;
        [Tooltip("How far it draws the bow before letting go. 1 is a full draw.")]
        [SerializeField, Range(0.2f, 1f)] private float _releaseDraw = 0.9f;
        [Tooltip("How well it leads moving targets. 1 is perfect, 0 aims where they are now.")]
        [SerializeField, Range(0f, 1f)] private float _leadAccuracy = 0.5f;
        [Tooltip("Crouches for a steadier shot at long range.")]
        [SerializeField] private bool _crouchesToAim;

        public BotSkill()
        {
        }

        public BotSkill(float reactionTime, float aimError, float parryChance, float blockChance, float dodgeChance,
            float turnSpeed, float attackPause, float heavyChance, float releaseDraw, float leadAccuracy,
            bool crouchesToAim)
        {
            _reactionTime = reactionTime;
            _aimError = aimError;
            _parryChance = parryChance;
            _blockChance = blockChance;
            _dodgeChance = dodgeChance;
            _turnSpeed = turnSpeed;
            _attackPause = attackPause;
            _heavyChance = heavyChance;
            _releaseDraw = releaseDraw;
            _leadAccuracy = leadAccuracy;
            _crouchesToAim = crouchesToAim;
        }

        public float ReactionTime => _reactionTime;
        public float AimError => _aimError;
        public float ParryChance => _parryChance;
        public float BlockChance => _blockChance;
        public float DodgeChance => _dodgeChance;
        public float TurnSpeed => _turnSpeed;
        public float AttackPause => _attackPause;
        public float HeavyChance => _heavyChance;
        public float ReleaseDraw => _releaseDraw;
        public float LeadAccuracy => _leadAccuracy;
        public bool CrouchesToAim => _crouchesToAim;
    }
}
