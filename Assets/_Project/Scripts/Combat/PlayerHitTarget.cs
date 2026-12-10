using System;
using SurvivalGame.Inventory;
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

        [Header("Head")]
        [Tooltip("The headshot zone starts this far below the middle of the head, as a share of the head's radius. " +
                 "0 is the top half of the head, 1 is the whole head; 0.35 is the eyes and up. The head is big, so " +
                 "the zone is kept smaller than the whole head to stop headshots being too easy.")]
        [SerializeField, Range(-1f, 1f)] private float _headZoneBelowCenter = 0.6f;

        [Header("Block (how good it is depends on the weapon, see its Block settings)")]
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
        private PlayerInventory _inventory;
        private IHitModifier _modifier;
        private float _protectedUntil = float.NegativeInfinity;

        /// <summary>Raised on every computer when this player is hit, blocks or parries.</summary>
        public event Action<HitOutcome> WasHit;

        public override float Radius => _controller.Radius;

        public override float Height => _controller.Height;

        public override Transform ArrowAnchor => _model;

        // The head is never squashed, so the zone is the same size standing and crouching.
        public override float GetHeadZoneBottom(float defaultFraction)
        {
            return _controller.HeadCenterHeight - _controller.HeadSize * 0.5f * _headZoneBelowCenter;
        }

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
            _inventory = GetComponent<PlayerInventory>();
            _modifier = GetComponent<IHitModifier>();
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

            // A spell on the victim (a shield in front) may stop the hit or soften it.
            float share = 1f;
            if (_modifier != null && _modifier.TryStopHit(hit, out share))
            {
                return HitOutcome.Blocked;
            }

            if (hit.IsMagic)
            {
                HitOutcome magic = ReceiveMagic(hit, share, out damageDealt);
                return magic;
            }

            HitOutcome outcome = ResolveDefense(hit);
            if (outcome == HitOutcome.Parried)
            {
                return outcome;
            }

            // The weapon in hand decides how much a block takes away.
            float taken = outcome == HitOutcome.Blocked ? 1f - _combat.Weapon.BlockReduction : 1f;

            // Worn armor takes a share off whatever damage is left, whether it came from a player, a mob or an arrow.
            damageDealt = hit.Damage * taken * share * (1f - _inventory.ArmorReduction);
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

        // A weapon block only covers part of a spell; there is no parry and no stamina cost.
        private HitOutcome ReceiveMagic(in HitInfo hit, float share, out float damageDealt)
        {
            bool blocked = IsBlocking(hit);
            float taken = blocked ? 1f - _combat.Weapon.BlockReduction * MagicBlockShare : 1f;
            damageDealt = hit.Damage * taken * share * (1f - _inventory.ArmorReduction);
            _health.ApplyDamage(damageDealt);
            if (hit.Knockback > 0f)
            {
                PushRpc(hit.Direction * hit.Knockback);
            }

            if (hit.Reaction != HitReaction.None)
            {
                _combat.React(blocked ? hit.Reaction.Reduced() : hit.Reaction);
            }

            return blocked ? HitOutcome.Blocked : HitOutcome.Hit;
        }

        /// <summary>How much of a weapon's normal block reduction works against magic.</summary>
        private const float MagicBlockShare = 0.4f;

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
                Vector3.Angle(LatestRotation * Vector3.forward, -hit.Direction) <= _combat.Weapon.BlockAngle * 0.5f;
        }

        private HitOutcome ResolveDefense(in HitInfo hit)
        {
            if (!IsBlocking(hit))
            {
                return HitOutcome.Hit;
            }

            // Some weapons are easier to parry with than others (the sword best of all).
            if (_combat.CanParry && _combat.Elapsed <= _parryWindow * _combat.Weapon.ParryWindowMultiplier)
            {
                return HitOutcome.Parried;
            }

            if (!hit.BreaksBlock && _stamina.TrySpend(_combat.Weapon.BlockHitCost * (1f + hit.GuardDamage)))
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
