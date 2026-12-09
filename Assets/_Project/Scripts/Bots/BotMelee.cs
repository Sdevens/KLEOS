using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using UnityEngine;

namespace SurvivalGame.Bots
{
    /// <summary>
    /// A bot's sword fighting: closes in, swings light combos and charged heavies, and tries to
    /// parry, block or dodge what it sees coming. It only presses buttons; the usual combat
    /// rules decide what happens.
    /// </summary>
    [RequireComponent(typeof(PlayerControls))]
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerCombatInput))]
    [RequireComponent(typeof(Stamina))]
    [RequireComponent(typeof(BotBody))]
    public class BotMelee : MonoBehaviour
    {
        private enum Defence
        {
            None,
            Parry,
            Block,
            Dodge,
        }

        [Header("Ranges (meters)")]
        [Tooltip("Swings when the enemy is within the weapon's reach plus this much.")]
        [SerializeField, Min(0f)] private float _swingMargin = 0.9f;
        [Tooltip("Tries to stay at this fraction of the swing range.")]
        [SerializeField, Range(0.3f, 1f)] private float _preferredFraction = 0.75f;
        [SerializeField, Min(0f)] private float _sprintBeyond = 5f;
        [Tooltip("How close an enemy's swing must be to bother defending.")]
        [SerializeField, Min(0f)] private float _threatRange = 3.5f;

        [Header("Moves")]
        [Tooltip("Chance per decision to kick a blocking enemy. Scaled by the difficulty's parry chance.")]
        [SerializeField, Range(0f, 1f)] private float _kickChance = 0.5f;
        [Tooltip("Chance to feint a swing in its windup. Scaled by the difficulty's parry chance.")]
        [SerializeField, Range(0f, 1f)] private float _feintChance = 0.25f;
        [Tooltip("Throws a dagger at an enemy between these distances, when it has one to spare.")]
        [SerializeField, Min(0f)] private float _throwMinRange = 4f;
        [SerializeField, Min(0f)] private float _throwMaxRange = 11f;
        [SerializeField, Min(0f)] private float _throwCooldown = 4f;

        [Header("Habits")]
        [Tooltip("Below this fraction of stamina it backs off instead of attacking.")]
        [SerializeField, Range(0f, 1f)] private float _tiredStamina = 0.25f;
        [Tooltip("A parry press is timed this long before the blow lands, in seconds.")]
        [SerializeField, Min(0f)] private float _parryLead = 0.1f;

        private PlayerControls _controls;
        private PlayerCombat _combat;
        private PlayerCombatInput _input;
        private Stamina _stamina;
        private BotBody _body;
        private DaggerThrow _throw;
        private PlayerHotbar _hotbar;

        private HitTarget _enemy;
        private float _nextThrow;
        private float _nextKick;
        private bool _feintDecided;
        private Defence _defence;
        private float _defendAt;
        private float _defendUntil;
        private float _nextAttack;
        private float _chargeUntil;
        private float _strafeSign = 1f;
        private float _nextStrafe;
        private float _enemySwingElapsed;
        private bool _enemyWasSwinging;

        private void Awake()
        {
            _controls = GetComponent<PlayerControls>();
            _combat = GetComponent<PlayerCombat>();
            _input = GetComponent<PlayerCombatInput>();
            _stamina = GetComponent<Stamina>();
            _body = GetComponent<BotBody>();
            _throw = GetComponent<DaggerThrow>();
            _hotbar = GetComponent<PlayerHotbar>();
        }

        // How close counts as swinging distance depends on the weapon: a spear reaches further than a dagger.
        private float SwingRange => _combat.Weapon.BladeLength + _swingMargin;

        private float PreferredRange => SwingRange * _preferredFraction;

        /// <summary>Lets go of any held swing or block.</summary>
        public void Stop()
        {
            _chargeUntil = 0f;
            _defence = Defence.None;
            _controls.Attack.Hold(false);
            _controls.Block.Hold(false);
        }

        /// <summary>Call every frame while fighting this enemy with the sword out.</summary>
        public void Fight(HitTarget enemy, BotSkill skill)
        {
            if (enemy != _enemy)
            {
                _enemy = enemy;
                _enemyWasSwinging = false;
                _defence = Defence.None;
                _nextAttack = Mathf.Max(_nextAttack, Time.time + skill.ReactionTime);
            }

            Vector3 offset = enemy.LatestPosition - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;

            float aimError = _body.Face(offset, skill.TurnSpeed);
            WatchForSwings(skill, distance);

            if (UpdateDefence())
            {
                MoveAround(offset, distance, false);
                return;
            }

            if (UpdateMoves(skill, distance, aimError))
            {
                MoveAround(offset, distance, false);
                return;
            }

            UpdateAttack(skill, distance, aimError);
            MoveAround(offset, distance, distance > _sprintBeyond && _chargeUntil <= 0f);
        }

        // Notices the start of an enemy's swing and decides what to do about it.
        private void WatchForSwings(BotSkill skill, float distance)
        {
            if (!TryGetSwing(out float elapsed, out float untilHit, out bool isHeavy))
            {
                _enemyWasSwinging = false;
                return;
            }

            bool isNew = !_enemyWasSwinging || elapsed < _enemySwingElapsed;
            _enemyWasSwinging = true;
            _enemySwingElapsed = elapsed;
            if (!isNew || distance > _threatRange)
            {
                return;
            }

            float noticed = Time.time + Mathf.Max(0f, skill.ReactionTime - elapsed);
            float hitTime = Time.time + untilHit;

            // Too slow to do anything about this one.
            if (noticed > hitTime)
            {
                return;
            }

            float roll = Random.value;
            if (roll < skill.ParryChance)
            {
                _defence = Defence.Parry;
                _defendAt = Mathf.Max(noticed, hitTime - _parryLead);
            }
            else if (roll < skill.ParryChance + skill.BlockChance && !isHeavy)
            {
                _defence = Defence.Block;
                _defendAt = noticed;
            }
            else if (roll < skill.ParryChance + skill.BlockChance + skill.DodgeChance)
            {
                _defence = Defence.Dodge;
                _defendAt = noticed;
            }
            else
            {
                return;
            }

            _defendUntil = hitTime + 0.25f;
        }

        // How far into a swing the enemy is, and how long until it lands.
        private bool TryGetSwing(out float elapsed, out float untilHit, out bool isHeavy)
        {
            elapsed = 0f;
            untilHit = 0f;
            isHeavy = false;

            if (_enemy is PlayerHitTarget player)
            {
                PlayerCombat combat = player.Combat;
                if (combat.Action != CombatAction.Attacking)
                {
                    return false;
                }

                AttackDefinition attack = combat.CurrentAttack;
                elapsed = combat.Elapsed;
                untilHit = attack.Windup + attack.Active * 0.4f + combat.HitDelay - elapsed;
                isHeavy = attack.BreaksBlock;
                return untilHit > 0f;
            }

            if (_enemy is MobHitTarget mob && mob.Brain.State == MobState.Attack)
            {
                elapsed = mob.Brain.StateTime;
                untilHit = mob.Melee.Windup + mob.Melee.Active * 0.4f + mob.Melee.HitDelay - elapsed;
                return untilHit > 0f;
            }

            return false;
        }

        // Returns true while busy defending.
        private bool UpdateDefence()
        {
            if (_defence == Defence.None)
            {
                return false;
            }

            if (Time.time < _defendAt)
            {
                return false;
            }

            if (Time.time >= _defendUntil)
            {
                _defence = Defence.None;
                _controls.Block.Hold(false);
                return false;
            }

            // Drop a charge so the block or dodge can happen.
            _chargeUntil = 0f;
            _controls.Attack.Hold(false);

            if (_defence == Defence.Dodge)
            {
                _controls.Dodge.Tap();
                _defence = Defence.None;
                return false;
            }

            _controls.Block.Hold(true);
            return true;
        }

        // Kick a blocking enemy, throw a spare dagger from a distance, and sometimes feint a swing.
        // Returns true when it pressed one of those buttons this frame.
        private bool UpdateMoves(BotSkill skill, float distance, float aimError)
        {
            // Feint: change its mind while the swing is still winding up.
            if (_combat.Action == CombatAction.Attacking && _combat.Elapsed < _combat.CurrentAttack.Windup * 0.8f)
            {
                if (!_feintDecided)
                {
                    _feintDecided = true;
                    if (Random.value < _feintChance * skill.ParryChance * 2f)
                    {
                        _controls.Feint.Tap();
                        _nextAttack = Time.time + 0.25f;
                        return true;
                    }
                }
            }
            else
            {
                _feintDecided = false;
            }

            if (_combat.Action != CombatAction.Idle || aimError > 25f)
            {
                return false;
            }

            // Kick someone hiding behind a block.
            if (Time.time >= _nextKick && distance <= 1.7f && _stamina.Normalized > _tiredStamina &&
                _enemy is PlayerHitTarget player && player.Combat.Action == CombatAction.Blocking)
            {
                _nextKick = Time.time + 1.5f;
                if (Random.value < _kickChance * Mathf.Max(0.3f, skill.ParryChance * 2f))
                {
                    _controls.Kick.Tap();
                    return true;
                }
            }

            // Throw a dagger from a distance, but only when it wields a pair and so keeps something to fight with.
            if (Time.time >= _nextThrow && _throw != null && _hotbar.IsDualWielding && _combat.Weapon.CanThrow && _throw.HasThrowable &&
                distance >= _throwMinRange && distance <= _throwMaxRange && _stamina.Normalized > _tiredStamina)
            {
                _nextThrow = Time.time + _throwCooldown * Random.Range(0.8f, 1.4f);
                _controls.Throw.Tap();
                return true;
            }

            return false;
        }

        private void UpdateAttack(BotSkill skill, float distance, float aimError)
        {
            _controls.Block.Hold(false);

            if (_chargeUntil > 0f)
            {
                // Letting go swings the heavy attack.
                bool release = Time.time >= _chargeUntil && distance <= SwingRange + 0.4f;
                if (release || Time.time >= _chargeUntil + 1.2f)
                {
                    _chargeUntil = 0f;
                    _controls.Attack.Hold(false);
                    _nextAttack = Time.time + 0.9f + skill.AttackPause;
                }
                else
                {
                    _controls.Attack.Hold(true);
                }

                return;
            }

            if (Time.time < _nextAttack || distance > SwingRange || aimError > 35f ||
                _combat.Action != CombatAction.Idle && _combat.Action != CombatAction.Attacking ||
                _stamina.Normalized < _tiredStamina)
            {
                return;
            }

            if (Random.value < skill.HeavyChance && _combat.Action == CombatAction.Idle)
            {
                _chargeUntil = Time.time + _input.HoldToCharge +
                    Random.Range(0.3f, 1f) * _combat.Weapon.FullChargeTime;
                _controls.Attack.Hold(true);
                return;
            }

            _controls.Attack.Tap();
            _nextAttack = Time.time + 0.4f + skill.AttackPause * Random.Range(0.5f, 1.5f);
        }

        private void MoveAround(Vector3 offset, float distance, bool sprint)
        {
            if (distance > SwingRange)
            {
                _body.MoveTo(_enemy.LatestPosition, sprint);
                return;
            }

            if (Time.time >= _nextStrafe)
            {
                _nextStrafe = Time.time + Random.Range(0.6f, 1.6f);
                _strafeSign = Random.value < 0.5f ? -1f : 1f;
            }

            Vector3 toEnemy = offset.normalized;
            Vector3 direction = Vector3.Cross(Vector3.up, toEnemy) * (_strafeSign * 0.7f);
            if (_stamina.Normalized < _tiredStamina || distance < PreferredRange * 0.7f)
            {
                direction -= toEnemy;
            }
            else if (distance > PreferredRange)
            {
                direction += toEnemy;
            }

            _body.Move(direction, false);
        }
    }
}
