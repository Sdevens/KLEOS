using SurvivalGame.Combat;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// What a hit does to a mob. Swords and arrows find it the same way they find players.
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(HitFlash))]
    [RequireComponent(typeof(MobBrain))]
    public class MobHitTarget : HitTarget
    {
        [Tooltip("Arrows stuck in the mob move with this, so they fall with the body.")]
        [SerializeField] private Transform _model;

        private CapsuleCollider _collider;
        private Health _health;
        private HitFlash _flash;
        private MobBrain _brain;
        private MobMelee _melee;

        public override float Radius => _collider.radius;

        public override float Height => _collider.height;

        public override Transform ArrowAnchor => _model;

        public override Health Health => _health;

        public MobBrain Brain => _brain;

        public MobMelee Melee => _melee;

        private void Awake()
        {
            _collider = GetComponent<CapsuleCollider>();
            _health = GetComponent<Health>();
            _flash = GetComponent<HitFlash>();
            _brain = GetComponent<MobBrain>();
            _melee = GetComponent<MobMelee>();
        }

        public override HitOutcome ReceiveHit(in HitInfo hit, out float damageDealt)
        {
            damageDealt = 0f;
            if (_health.IsDead)
            {
                return HitOutcome.Ignored;
            }

            damageDealt = hit.Damage;
            _health.ApplyDamage(damageDealt);
            _brain.Push(hit.Direction * hit.Knockback);

            // Only heavy attacks break blocks, and the same weight staggers a mob.
            if (hit.BreaksBlock || hit.Reaction >= HitReaction.Stagger)
            {
                _brain.StaggerFromHeavy();
            }

            return HitOutcome.Hit;
        }

        public override HitOutcome GuessOutcome(in HitInfo hit)
        {
            return _health.IsDead ? HitOutcome.Ignored : HitOutcome.Hit;
        }

        public override void ShowHit(HitOutcome outcome, float damage, Vector3 direction, bool isHeadshot = false)
        {
            _flash.Flash(outcome);
        }
    }
}
