using System.Collections.Generic;
using SurvivalGame.Networking;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Works out who a swing touches. It follows the blade along its path in many
    /// small steps, so a fast swing can't skip over someone between two frames. The host's
    /// answer is the real one; the attacker's computer only uses it for instant effects.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(LagCompensation))]
    public class SwordSweep : NetworkBehaviour
    {
        [Tooltip("The blade is checked once per this many seconds of swing.")]
        [SerializeField, Range(0.002f, 0.05f)] private float _stepTime = 0.01f;

        [Tooltip("What stops a blade, such as walls.")]
        [SerializeField] private LayerMask _wallMask = 1;

        private PlayerController _controller;
        private HitTarget _self;
        private LagCompensation _lag;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _self = GetComponent<HitTarget>();
            _lag = GetComponent<LagCompensation>();
        }

        /// <summary>
        /// Checks part of a swing, where 0 is its start and 1 its end. Adds anyone newly
        /// touched to both collections.
        /// </summary>
        public void Sweep(MeleeWeapon weapon, AttackDefinition attack, float from, float to,
            HashSet<HitTarget> alreadyHit, List<HitTarget> newHits)
        {
            Vector3 feet = _self.LatestPosition;
            Quaternion facing = _self.LatestRotation;
            float rewind = _lag.GetRewind();
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) * attack.Active / _stepTime));

            for (int step = 0; step <= steps; step++)
            {
                float t = Mathf.Lerp(from, to, (float)step / steps);
                GetBlade(weapon, attack, t, feet, facing, out Vector3 hand, out Vector3 tip);

                foreach (HitTarget target in HitTarget.All)
                {
                    if (target != _self && !alreadyHit.Contains(target) &&
                        Touches(target, rewind, feet, hand, tip, weapon.BladeRadius))
                    {
                        alreadyHit.Add(target);
                        newHits.Add(target);
                    }
                }
            }
        }

        /// <summary>Where the blade is at one moment of a swing, from 0 (start) to 1 (end).</summary>
        public void GetBlade(MeleeWeapon weapon, AttackDefinition attack, float t, Vector3 feet, Quaternion facing,
            out Vector3 hand, out Vector3 tip)
        {
            SwordPose pose = SwordPose.Lerp(attack.SwingStart, attack.SwingEnd, t);
            pose.HandPosition.y *= _controller.HeightFraction;

            hand = feet + facing * pose.HandPosition;
            tip = hand + facing * Quaternion.Euler(pose.BladeAngles) * Vector3.forward * weapon.BladeLength;
        }

        private bool Touches(HitTarget target, float rewind, Vector3 feet, Vector3 hand, Vector3 tip,
            float bladeRadius)
        {
            // The host looks back in time to what the attacker saw. The attacker just uses their screen.
            Vector3 targetFeet = IsServer
                ? target.GetPositionSeenBy(IsOwnedByServer, rewind)
                : target.transform.position;
            Vector3 bottom = targetFeet + Vector3.up * target.Radius;
            Vector3 top = targetFeet + Vector3.up * (target.Height - target.Radius);
            float reach = target.Radius + bladeRadius;

            if (SegmentMath.SqrDistance(hand, tip, bottom, top) > reach * reach)
            {
                return false;
            }

            // Chest to chest, so nobody gets hit through a wall.
            Vector3 chest = feet + Vector3.up * (_controller.Height * 0.6f);
            Vector3 targetChest = targetFeet + Vector3.up * (target.Height * 0.6f);
            return !Physics.Linecast(chest, targetChest, _wallMask, QueryTriggerInteraction.Ignore);
        }
    }
}
