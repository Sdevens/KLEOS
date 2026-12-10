using System;
using System.Collections.Generic;
using SurvivalGame.Combat;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// A mob's swipe: wind-up, swing, recovery. The host checks who it touches and asks each
    /// player's own defense what happens, so blocking, parrying and dodging work exactly as
    /// they do against another player.
    /// </summary>
    public class MobMelee : NetworkBehaviour
    {
        [SerializeField, Min(0f)] private float _damage = 15f;
        [SerializeField, Min(0f)] private float _knockback = 4f;

        [Header("Timing (seconds)")]
        [Tooltip("The lean back players can react to.")]
        [SerializeField, Min(0.01f)] private float _windup = 0.6f;
        [SerializeField, Min(0.01f)] private float _active = 0.18f;
        [SerializeField, Min(0.01f)] private float _recovery = 0.55f;

        [Tooltip("A hit counts this long after the swipe starts to move, so the arm is seen to arrive first.")]
        [SerializeField, Range(0f, 0.3f)] private float _hitDelay = 0.1f;

        [Header("Area")]
        [Tooltip("How far the swipe reaches from the mob's middle to the player's middle, in meters.")]
        [SerializeField, Min(0f)] private float _reach = 2.3f;
        [Tooltip("Width of the swipe in front of the mob, in degrees.")]
        [SerializeField, Range(0f, 360f)] private float _arc = 130f;
        [Tooltip("What stops a swipe, such as walls.")]
        [SerializeField] private LayerMask _wallMask = 1;

        /// <summary>
        /// The body radius the reach number was tuned against (the old 0.5 m collider). Reach is measured
        /// to the surface of whoever is hit, so a slimmer or fatter body does not change how far a mob hits.
        /// </summary>
        private const float ReferenceBodyRadius = 0.5f;

        private readonly HashSet<HitTarget> _touched = new HashSet<HitTarget>();
        private float _damageScale = 1f;

        /// <summary>Raised on every computer when a swipe touches a player.</summary>
        public event Action<HitOutcome, Vector3> Connected;

        public float Windup => _windup;

        public float Active => _active;

        public float Recovery => _recovery;

        /// <summary>How far hit checks run behind the swipe on screen, in seconds.</summary>
        public float HitDelay => _hitDelay;

        public float Duration => _windup + _active + _recovery;

        public float Reach => _reach;

        public float Arc => _arc;

        /// <summary>Host only: multiplies damage, for difficulty.</summary>
        public void SetDamageScale(float scale)
        {
            _damageScale = scale;
        }

        /// <summary>Host only: forgets who the last swipe touched.</summary>
        public void BeginSwing()
        {
            _touched.Clear();
        }

        /// <summary>
        /// Host only: checks the part of the attack between two times.
        /// Returns true if someone parried it.
        /// </summary>
        public bool Swing(float from, float to)
        {
            from -= _hitDelay;
            to -= _hitDelay;
            if (to < _windup || from >= _windup + _active)
            {
                return false;
            }

            foreach (HitTarget target in HitTarget.All)
            {
                if (!(target is PlayerHitTarget) || _touched.Contains(target) || !IsInSwipe(target))
                {
                    continue;
                }

                // One chance per swipe: a dodge that was timed right stays dodged.
                _touched.Add(target);

                Vector3 direction = target.LatestPosition - transform.position;
                direction.y = 0f;
                direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;

                float damage = MobLethality.Adjust(target.Health, _damage * _damageScale);
                HitInfo hit = new HitInfo(damage, direction, _knockback, false, 0f, HitReaction.Flinch);
                HitOutcome outcome = target.ReceiveHit(hit, out float damageDealt);
                if (outcome == HitOutcome.Ignored)
                {
                    continue;
                }

                SurvivalGame.Stats.MatchStats.RecordMobDamage(gameObject, target, damageDealt);
                ShowHitRpc(target, outcome, damageDealt, direction);
                if (outcome == HitOutcome.Parried)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsInSwipe(HitTarget target)
        {
            Vector3 offset = target.LatestPosition - transform.position;
            if (Mathf.Abs(offset.y) > 1.5f)
            {
                return false;
            }

            offset.y = 0f;
            if (offset.magnitude > _reach - ReferenceBodyRadius + target.Radius || Vector3.Angle(transform.forward, offset) > _arc * 0.5f)
            {
                return false;
            }

            // Chest to chest, so nobody gets hit through a wall.
            Vector3 chest = transform.position + Vector3.up;
            Vector3 targetChest = target.LatestPosition + Vector3.up * (target.Height * 0.6f);
            return !Physics.Linecast(chest, targetChest, _wallMask, QueryTriggerInteraction.Ignore);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShowHitRpc(NetworkBehaviourReference targetReference, HitOutcome outcome, float damage,
            Vector3 direction)
        {
            if (targetReference.TryGet(out HitTarget target))
            {
                target.ShowHit(outcome, damage, direction);
                Connected?.Invoke(outcome, target.transform.position + Vector3.up * (target.Height * 0.6f));
            }
        }
    }
}
