using SurvivalGame.UI;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// A practice target. Never dies, never moves, and shows how much damage each hit did.
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(HitFlash))]
    public class TrainingDummy : HitTarget
    {
        [SerializeField] private DamageNumber _damageNumberPrefab;

        private CapsuleCollider _collider;
        private HitFlash _flash;

        public override float Radius => _collider.radius;

        public override float Height => _collider.height;

        private void Awake()
        {
            _collider = GetComponent<CapsuleCollider>();
            _flash = GetComponent<HitFlash>();
        }

        public override HitOutcome ReceiveHit(in HitInfo hit, out float damageDealt)
        {
            damageDealt = hit.Damage;
            return HitOutcome.Hit;
        }

        public override HitOutcome GuessOutcome(in HitInfo hit)
        {
            return HitOutcome.Hit;
        }

        public override void ShowHit(HitOutcome outcome, float damage, Vector3 direction, bool isHeadshot = false)
        {
            _flash.Flash(outcome);

            // Scatter the numbers a little so combo hits don't overlap.
            Vector3 position = transform.position + Vector3.up * (Height + 0.3f) + Random.insideUnitSphere * 0.3f;
            Instantiate(_damageNumberPrefab, position, Quaternion.identity).Show(damage, isHeadshot);
        }
    }
}
