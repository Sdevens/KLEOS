using System.Collections.Generic;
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
    public class SwordSweep : NetworkBehaviour
    {
        [Tooltip("The blade is checked once per this many seconds of swing.")]
        [SerializeField, Range(0.002f, 0.05f)] private float _stepTime = 0.01f;

        [Tooltip("How far in the past other players are shown to keep their movement smooth, in seconds.")]
        [SerializeField, Min(0f)] private float _interpolationDelay = 0.14f;

        [Tooltip("The most lag that is forgiven. Higher helps laggy attackers but feels unfair to their targets.")]
        [SerializeField, Range(0f, 0.5f)] private float _maxRewind = 0.3f;

        [Tooltip("What stops a blade, such as walls.")]
        [SerializeField] private LayerMask _wallMask = 1;

        private PlayerController _controller;
        private HitTarget _self;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _self = GetComponent<HitTarget>();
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
            float rewind = GetRewind();
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) * attack.Active / _stepTime));

            for (int step = 0; step <= steps; step++)
            {
                float t = Mathf.Lerp(from, to, (float)step / steps);
                SwordPose pose = SwordPose.Lerp(attack.SwingStart, attack.SwingEnd, t);
                pose.HandPosition.y *= _controller.HeightFraction;

                Vector3 hand = feet + facing * pose.HandPosition;
                Vector3 blade = facing * Quaternion.Euler(pose.BladeAngles) * Vector3.forward;
                Vector3 tip = hand + blade * weapon.BladeLength;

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

        private bool Touches(HitTarget target, float rewind, Vector3 feet, Vector3 hand, Vector3 tip,
            float bladeRadius)
        {
            // The host looks back in time to what the attacker saw. The attacker just uses their screen.
            Vector3 targetFeet = IsServer ? target.GetPositionAgo(rewind) : target.transform.position;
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

        // How far in the past this attacker saw everyone else when they swung.
        private float GetRewind()
        {
            float roundTrip = 0f;
            if (!IsOwnedByServer)
            {
                roundTrip = NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(OwnerClientId) / 1000f;
            }

            return Mathf.Min(roundTrip + _interpolationDelay, _maxRewind);
        }
    }
}
