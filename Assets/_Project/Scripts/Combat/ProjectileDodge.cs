using System.Collections.Generic;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// When an arrow from someone you are facing, fairly close by, is about to hit, the
    /// character slips sideways with a short hop on their own. This keeps archers from
    /// winning at arm's length and pushes fights into melee. It is limited: it only works
    /// against shooters in front of you and inside a range, not every arrow, not while busy,
    /// and it costs the normal dodge stamina. Runs on whoever controls the character, and
    /// uses the normal dodge, so the host still checks it.
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(PlayerBow))]
    [RequireComponent(typeof(Health))]
    public class ProjectileDodge : NetworkBehaviour
    {
        [Tooltip("Only shooters closer than this are slipped, in meters. Far shots still have to be dodged by hand.")]
        [SerializeField, Min(0f)] private float _maxShooterDistance = 14f;
        [Tooltip("You only slip shots from someone inside this angle of where you face, in degrees either side.")]
        [SerializeField, Range(0f, 180f)] private float _facingAngle = 60f;
        [Tooltip("Starts the hop when an arrow would hit within this long, in seconds.")]
        [SerializeField, Min(0.05f)] private float _reactTime = 0.28f;
        [Tooltip("Chance to slip each arrow. Below 1 so some shots still land.")]
        [SerializeField, Range(0f, 1f)] private float _chance = 0.75f;
        [Tooltip("Minimum time between automatic hops, in seconds.")]
        [SerializeField, Min(0f)] private float _cooldown = 2.5f;
        [Tooltip("How much wider than the body counts as a hit, in meters.")]
        [SerializeField, Min(0f)] private float _margin = 0.25f;
        [SerializeField] private LayerMask _wallMask = 1;

        private readonly HashSet<Arrow> _considered = new HashSet<Arrow>();

        private PlayerCombat _combat;
        private PlayerController _controller;
        private PlayerBow _bow;
        private Health _health;
        private float _nextAllowed;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _controller = GetComponent<PlayerController>();
            _bow = GetComponent<PlayerBow>();
            _health = GetComponent<Health>();
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner || PlayerControls.Frozen)
            {
                return;
            }

            _considered.RemoveWhere(arrow => arrow == null);
            if (Time.time < _nextAllowed || _health.IsDead || _combat.Action != CombatAction.Idle ||
                _bow.IsDrawing || _bow.IsAiming)
            {
                return;
            }

            foreach (Arrow arrow in Arrow.InFlight)
            {
                if (!_considered.Contains(arrow) && IsAboutToHit(arrow, out Vector3 direction))
                {
                    // One roll per arrow.
                    _considered.Add(arrow);
                    if (Random.value <= _chance && TrySlip(direction))
                    {
                        _nextAllowed = Time.time + _cooldown;
                        return;
                    }
                }
            }
        }

        // Is this arrow from a close shooter in front of us, and heading into our body very soon?
        private bool IsAboutToHit(Arrow arrow, out Vector3 flightDirection)
        {
            flightDirection = Vector3.zero;
            Vector3 toShooter = arrow.Origin - transform.position;
            toShooter.y = 0f;
            float distance = toShooter.magnitude;

            // Our own arrows start beside us.
            if (distance < 2f || distance > _maxShooterDistance ||
                Vector3.Angle(transform.forward, toShooter) > _facingAngle)
            {
                return false;
            }

            float reach = _controller.Radius + arrow.Radius + _margin;
            Vector3 previous = arrow.PositionAfter(0f);
            for (float time = 0.04f; time <= _reactTime; time += 0.04f)
            {
                Vector3 point = arrow.PositionAfter(time);
                Vector3 local = point - transform.position;
                float flat = new Vector2(local.x, local.z).magnitude;
                if (flat <= reach && local.y > -0.2f && local.y < _controller.Height + 0.2f)
                {
                    flightDirection = point - previous;
                    return flightDirection.sqrMagnitude > 0.0001f;
                }

                previous = point;
            }

            return false;
        }

        // Hops to whichever side is clear, away from the arrow's line.
        private bool TrySlip(Vector3 flightDirection)
        {
            flightDirection.y = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, flightDirection.normalized);
            float sign = Random.value < 0.5f ? 1f : -1f;

            for (int attempt = 0; attempt < 2; attempt++)
            {
                Vector3 direction = right * sign;
                if (!Physics.Raycast(transform.position + Vector3.up * 0.5f, direction, 2.6f, _wallMask,
                        QueryTriggerInteraction.Ignore))
                {
                    float angle = Vector3.SignedAngle(transform.forward, direction, Vector3.up);
                    return _combat.TryDodgeToward(angle);
                }

                sign = -sign;
            }

            return false;
        }
    }
}
