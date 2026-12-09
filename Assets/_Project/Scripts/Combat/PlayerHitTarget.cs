using System;
using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Decides what a hit does to a player: dodged, parried, blocked or taken.
    /// The decision runs only on the host.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(Stamina))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(HitFlash))]
    public class PlayerHitTarget : HitTarget
    {
        [Tooltip("Arrows stuck in this player move with this, so they fall and flip with the body.")]
        [SerializeField] private Transform _model;

        [Header("Block")]
        [Tooltip("Fraction of damage and knockback a block removes. 0.7 is 70%.")]
        [SerializeField, Range(0f, 1f)] private float _blockReduction = 0.7f;
        [Tooltip("Stamina lost for each hit blocked. With less than this left, the block breaks.")]
        [SerializeField, Min(0f)] private float _blockHitCost = 15f;
        [Tooltip("Width of the area a block covers in front of the player, in degrees.")]
        [SerializeField, Range(0f, 360f)] private float _blockAngle = 150f;
        [Tooltip("How long a player is stunned when their block is broken, in seconds.")]
        [SerializeField, Min(0f)] private float _guardBreakStagger = 0.6f;

        [Header("Parry")]
        [Tooltip("A block raised this soon before the hit lands is a parry, in seconds.")]
        [SerializeField, Min(0f)] private float _parryWindow = 0.2f;

        private PlayerController _controller;
        private PlayerCombat _combat;
        private Stamina _stamina;
        private Health _health;
        private HitFlash _flash;
        private float _protectedUntil = float.NegativeInfinity;

        /// <summary>Raised on every computer when this player is hit, blocks or parries.</summary>
        public event Action<HitOutcome> WasHit;

        public override float Radius => _controller.Radius;

        public override float Height => _controller.Height;

        public override Transform ArrowAnchor => _model;

        public override Health Health => _health;

        public PlayerCombat Combat => _combat;

        /// <summary>True while a dodge or spawn protection means nothing can touch this player.</summary>
        public bool IsUntouchable => _combat.IsInvulnerable || Time.time < _protectedUntil;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _combat = GetComponent<PlayerCombat>();
            _stamina = GetComponent<Stamina>();
            _health = GetComponent<Health>();
            _flash = GetComponent<HitFlash>();
        }

        /// <summary>
        /// Host only: ignores all hits for a while, for example after respawning. Zero ends
        /// any protection.
        /// </summary>
        public void Protect(float seconds)
        {
            _protectedUntil = Time.time + seconds;
        }

        public override HitOutcome ReceiveHit(in HitInfo hit, out float damageDealt)
        {
            damageDealt = 0f;
            if (_health.IsDead || _combat.IsInvulnerable || Time.time < _protectedUntil)
            {
                return HitOutcome.Ignored;
            }

            HitOutcome outcome = ResolveDefense(hit);
            if (outcome == HitOutcome.Parried)
            {
                return outcome;
            }

            float taken = outcome == HitOutcome.Blocked ? 1f - _blockReduction : 1f;
            damageDealt = hit.Damage * taken;
            _health.ApplyDamage(damageDealt);
            PushRpc(hit.Direction * (hit.Knockback * taken));

            if (outcome == HitOutcome.GuardBroken)
            {
                _combat.Stagger(_guardBreakStagger);
            }
            else
            {
                // A block takes one level off the reaction: a heavy blow only flinches, a light one does nothing.
                _combat.React(outcome == HitOutcome.Blocked ? hit.Reaction.Reduced() : hit.Reaction);
            }

            return outcome;
        }

        public override HitOutcome GuessOutcome(in HitInfo hit)
        {
            if (_health.IsDead || _combat.IsInvulnerable)
            {
                return HitOutcome.Ignored;
            }

            if (!IsBlocking(hit))
            {
                return HitOutcome.Hit;
            }

            return hit.BreaksBlock ? HitOutcome.GuardBroken : HitOutcome.Blocked;
        }

        public override void ShowHit(HitOutcome outcome, float damage, Vector3 direction, bool isHeadshot = false)
        {
            _combat.Freeze(_combat.HitStop);
            _flash.Flash(outcome);
            WasHit?.Invoke(outcome);
        }

        // A block only covers the front.
        private bool IsBlocking(in HitInfo hit)
        {
            return _combat.Action == CombatAction.Blocking &&
                Vector3.Angle(LatestRotation * Vector3.forward, -hit.Direction) <= _blockAngle * 0.5f;
        }

        private HitOutcome ResolveDefense(in HitInfo hit)
        {
            if (!IsBlocking(hit))
            {
                return HitOutcome.Hit;
            }

            if (_combat.CanParry && _combat.Elapsed <= _parryWindow)
            {
                return HitOutcome.Parried;
            }

            if (!hit.BreaksBlock && _stamina.TrySpend(_blockHitCost))
            {
                return HitOutcome.Blocked;
            }

            // Too tired to hold the block: it breaks and uses up what was left.
            if (!hit.BreaksBlock)
            {
                _stamina.Empty();
            }

            return HitOutcome.GuardBroken;
        }

        // Movement belongs to the owner, so the host asks them to slide back.
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void PushRpc(Vector3 velocity)
        {
            _controller.Push(velocity);
        }
    }
}
