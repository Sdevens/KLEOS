using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Crafting;
using SurvivalGame.Inventory;
using SurvivalGame.Loot;
using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using SurvivalGame.Trials;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.Bots
{
    /// <summary>
    /// Decides what a bot does: loot, wander, fight the nearest rival, deal with a satyr in the
    /// way, or run off and heal. Runs only on the host, and does nothing on a person's character.
    /// </summary>
    [RequireComponent(typeof(PlayerIdentity))]
    [RequireComponent(typeof(PlayerControls))]
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerInteractor))]
    [RequireComponent(typeof(PlayerConsumables))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(Quiver))]
    [RequireComponent(typeof(BotBody))]
    [RequireComponent(typeof(BotMelee))]
    [RequireComponent(typeof(BotArcher))]
    [DefaultExecutionOrder(-20)] // Press the buttons before anything reads them this frame.
    public class BotBrain : NetworkBehaviour
    {
        private enum Goal
        {
            Idle,
            Fight,
            Retreat,
            Heal,
            Craft,
            Loot,
            Roam,
            Tunnel,
            Challenge,
        }

        [Header("Difficulty")]
        [SerializeField] private BotSkill _easy =
            new BotSkill(0.55f, 5f, 0.05f, 0.25f, 0.1f, 240f, 0.9f, 0.1f, 0.65f, 0.1f, false);
        [SerializeField] private BotSkill _normal =
            new BotSkill(0.3f, 2.5f, 0.2f, 0.4f, 0.2f, 420f, 0.45f, 0.2f, 0.9f, 0.6f, false);
        [SerializeField] private BotSkill _hard =
            new BotSkill(0.12f, 0.8f, 0.5f, 0.3f, 0.18f, 720f, 0.15f, 0.25f, 1f, 0.95f, true);

        [Header("Senses (meters)")]
        [SerializeField, Min(0f)] private float _sightRange = 25f;
        [Tooltip("Enemies this close are noticed even from behind a wall.")]
        [SerializeField, Min(0f)] private float _hearingRange = 5f;
        [Tooltip("A mob this close, right in the way of where the bot is walking, gets attacked.")]
        [SerializeField, Min(0f)] private float _mobRange = 5f;
        [Tooltip("A mob that is chasing or attacking the bot is fought when it is this close.")]
        [SerializeField, Min(0f)] private float _mobChaserRange = 10f;
        [SerializeField, Min(0f)] private float _lootRange = 40f;
        [Tooltip("Early in a round, with no bow, it loots first if every rival is further than this.")]
        [SerializeField, Min(0f)] private float _lootFirstDistance = 14f;
        [SerializeField] private LayerMask _sightMask = 1;

        [Header("Choices")]
        [Tooltip("Uses the bow beyond this distance, the sword inside it, in meters.")]
        [SerializeField, Min(0f)] private float _bowRange = 8f;
        [Tooltip("Runs away below this fraction of health.")]
        [SerializeField, Range(0f, 1f)] private float _retreatHealth = 0.3f;
        [Tooltip("Longest it runs before turning to fight again, in seconds.")]
        [SerializeField, Min(0f)] private float _retreatTime = 5f;
        [SerializeField, Min(0f)] private float _retreatCooldown = 10f;
        [Tooltip("Drinks a healing item below this fraction of health, when it is safe.")]
        [SerializeField, Range(0f, 1f)] private float _healHealth = 0.65f;
        [Tooltip("This long into a round it stops waiting around and goes looking for rivals, in seconds.")]
        [SerializeField, Min(0f)] private float _huntAfter = 25f;
        [Tooltip("The arena it roams, as a distance from the middle, in meters.")]
        [SerializeField, Min(5f)] private float _roamRadius = 30f;
        [Tooltip("A bot only crafts when no enemy (player, bot or mob) is closer than this.")]
        [SerializeField, Min(0f)] private float _craftSafeDistance = 30f;
        [SerializeField, Min(0.05f)] private float _thinkInterval = 0.2f;

        private PlayerIdentity _identity;
        private PlayerControls _controls;
        private PlayerHotbar _hotbar;
        private PlayerBow _playerBow;
        private PlayerInventory _inventory;
        private PlayerInteractor _interactor;
        private BotChallenges _challenges;
        private PlayerConsumables _consumables;
        private PlayerCrafting _crafting;
        private Recipe _craftRecipe;
        private Health _health;
        private Quiver _quiver;
        private BotBody _body;
        private BotMelee _melee;
        private BotArcher _archer;
        private BotMagic _botMagic;

        private BotDifficulty _difficulty = BotDifficulty.Normal;
        private Goal _goal;
        private HitTarget _enemy;
        private IInteractable _loot;
        private Vector3 _roamPoint;
        private float _nextThink;
        private float _activeSince;
        private float _retreatUntil;
        private float _nextRetreat;
        private float _giveUpLootAt;
        private float _nextRoam;
        private int _routeIndex;
        private Tunnel _chosenTunnel;
        private Tunnel _shoppedAt;
        private bool _tunnelReachable = true;
        private float _tunnelBest;
        private float _tunnelProgressAt;
        private IInteractable _ignoredLoot;
        private bool _isUsingBow;
        private Vector3 _heading;
        private Vector3 _headingFrom;

        /// <summary>Host only: set by the match. Bots rest while it is false.</summary>
        public bool RoundActive { get; set; }

        /// <summary>Host only: lets a bot act outside a round, for developer testing.</summary>
        public bool ActsOutsideRounds { get; set; }

        private BotSkill Skill => _difficulty switch
        {
            BotDifficulty.Easy => _easy,
            BotDifficulty.Hard => _hard,
            _ => _normal,
        };

        private void Awake()
        {
            _identity = GetComponent<PlayerIdentity>();
            _controls = GetComponent<PlayerControls>();
            _hotbar = GetComponent<PlayerHotbar>();
            _playerBow = GetComponent<PlayerBow>();
            _inventory = GetComponent<PlayerInventory>();
            _interactor = GetComponent<PlayerInteractor>();
            _challenges = new BotChallenges(_identity);
            _consumables = GetComponent<PlayerConsumables>();
            _crafting = GetComponent<PlayerCrafting>();
            _health = GetComponent<Health>();
            _quiver = GetComponent<Quiver>();
            _body = GetComponent<BotBody>();
            _melee = GetComponent<BotMelee>();
            _archer = GetComponent<BotArcher>();
            _botMagic = GetComponent<BotMagic>();
        }

        /// <summary>Host only.</summary>
        public void SetDifficulty(BotDifficulty difficulty)
        {
            _difficulty = difficulty;
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || !_identity.IsBot)
            {
                return;
            }

            if (_health.IsDead || PlayerControls.Frozen || !(RoundActive || ActsOutsideRounds))
            {
                Rest();
                return;
            }

            if (Time.time >= _nextThink)
            {
                _nextThink = Time.time + _thinkInterval;
                Think();
            }

            Act();
            if (_botMagic != null)
            {
                _botMagic.Tick(_goal == Goal.Fight || _goal == Goal.Retreat ? _enemy : null, _goal == Goal.Retreat);
            }
        }

        private void Rest()
        {
            _goal = Goal.Idle;
            _enemy = null;
            _loot = null;
            _activeSince = Time.time;
            _retreatUntil = 0f;
            _nextRetreat = 0f;
            _melee.Stop();
            _archer.Stop();
            _body.Stop();
            _controls.ReleaseAll();
            if (_botMagic != null)
            {
                _botMagic.Stop();
            }
        }

        // ---------- Deciding ----------

        private void Think()
        {
            EquipFromPouch();
            if (_botMagic != null)
            {
                _botMagic.Equip();
            }

            // Trial 3: outside the closing ring, getting back in beats any fight.
            TrialManager trials = TrialManager.Instance;
            if (trials != null && trials.IsOutsideArena(transform.position, 3f))
            {
                SetGoal(Goal.Roam, null);
                if (trials.IsOutsideArena(_roamPoint, 6f))
                {
                    _nextRoam = 0f;
                }

                return;
            }

            HitTarget rival = FindRival(_sightRange, true);
            HitTarget mob = FindMobThreat();

            // Players and bots come first. A mob only matters when it is attacking or blocking the way,
            // and then only if it is closer than the rival.
            HitTarget threat = rival;
            if (mob != null && (rival == null || Distance(mob) < Distance(rival)))
            {
                threat = mob;
            }

            // While the labyrinth is open, getting into a tunnel matters more than anything but a brawl at arm's length.
            // Damage is off while the gates are open, so nothing is worth stopping for.
            if (TrialManager.Instance != null && TrialManager.Instance.WantsTunnel)
            {
                SetGoal(Goal.Tunnel, null);
            }
            else if (ShouldRetreat(threat))
            {
                SetGoal(Goal.Retreat, threat);
            }
            else if (threat != null && !WouldRatherLoot(threat))
            {
                SetGoal(Goal.Fight, threat);
            }
            else if (_health.Normalized < _healHealth && FindHealingSlot() >= 0 && !_consumables.IsHealing)
            {
                SetGoal(Goal.Heal, null);
            }
            else if (TryChooseCraft())
            {
                SetGoal(Goal.Craft, null);
            }
            else if (_challenges.Wants())
            {
                SetGoal(Goal.Challenge, null);
            }
            else if (TryChooseLoot())
            {
                SetGoal(Goal.Loot, null);
            }
            else
            {
                // Late in a round, head for whoever is left so it can't stall.
                bool isHunting = Time.time - _activeSince >= _huntAfter;
                SetGoal(Goal.Roam, isHunting ? FindRival(float.MaxValue, false) : null);
            }
        }

        // Gearing up beats picking a fight with someone still far away.
        private bool WouldRatherLoot(HitTarget threat)
        {
            return threat is PlayerHitTarget && Distance(threat) > _lootFirstDistance &&
                Time.time - _activeSince < _huntAfter && _health.Normalized >= 1f &&
                FindWeaponSlot(WeaponType.Bow) < 0 && TryChooseLoot() &&
                Vector3.Distance(transform.position, _loot.Transform.position) < _lootRange * 0.5f;
        }

        private void SetGoal(Goal goal, HitTarget enemy)
        {
            if (goal != _goal)
            {
                // Walking off in the middle of a craft spoils it, so the materials aren't wasted.
                if (_goal == Goal.Craft && _crafting != null)
                {
                    _crafting.RequestCancel();
                }

                // Let go of whatever the last goal was holding.
                _melee.Stop();
                _archer.Stop();
                _controls.ReleaseAll();
                _goal = goal;
                _routeIndex = 0;
                _chosenTunnel = null;
                _shoppedAt = null;
            }

            _enemy = enemy;
        }

        private bool ShouldRetreat(HitTarget threat)
        {
            if (threat == null || _health.Normalized >= _retreatHealth)
            {
                return false;
            }

            if (_goal == Goal.Retreat)
            {
                return Time.time < _retreatUntil;
            }

            if (Time.time < _nextRetreat)
            {
                return false;
            }

            _retreatUntil = Time.time + _retreatTime;
            _nextRetreat = _retreatUntil + _retreatCooldown;
            return true;
        }

        // ---------- Doing ----------

        private void Act()
        {
            switch (_goal)
            {
                case Goal.Fight:
                    Fight();
                    break;
                case Goal.Retreat:
                    Retreat();
                    break;
                case Goal.Heal:
                    _body.Stop();
                    Drink();
                    break;
                case Goal.Craft:
                    _body.Stop();
                    Craft();
                    break;
                case Goal.Loot:
                    Loot();
                    break;
                case Goal.Roam:
                    Roam();
                    break;
                case Goal.Tunnel:
                    GoThroughTunnel();
                    break;
                case Goal.Challenge:
                    DoChallenge();
                    break;
                default:
                    _body.Stop();
                    break;
            }
        }

        // Walks to the nearest entrance, then along the tunnel's way points (straight lines, so it
        // doesn't depend on the navigation mesh inside). It waits in the hall until the far exit opens.
        private void GoThroughTunnel()
        {
            TrialManager trials = TrialManager.Instance;
            if (trials == null)
            {
                _body.Stop();
                return;
            }

            Vector3 position = transform.position;
            Tunnel tunnel = null;
            foreach (Tunnel candidate in Tunnel.All)
            {
                if (candidate.Group == trials.CurrentGroup && candidate.IsInside(position))
                {
                    tunnel = candidate;
                }
            }

            if (tunnel == null)
            {
                // Pick by walking distance, not straight-line: the nearest mouth as the crow flies can be
                // behind a wall of houses. Chosen once per trip so the bot does not dither.
                if (_chosenTunnel == null || _chosenTunnel.Group != trials.CurrentGroup)
                {
                    _chosenTunnel = ChooseTunnel(trials.CurrentGroup, position, out _tunnelReachable);
                    _tunnelBest = float.MaxValue;
                    _tunnelProgressAt = Time.time;
                }

                tunnel = _chosenTunnel;
            }

            if (tunnel == null || (tunnel.Mode == TunnelMode.Locked && !tunnel.IsInside(position)))
            {
                _body.Stop();
                return;
            }

            // A bot that crossed a swap is now in a different space: skip the way points it has already passed.
            int space = tunnel.SpaceOf(position);
            while (space > 0 && _routeIndex < tunnel.ExitIndex && tunnel.RouteSpace(_routeIndex) < space)
            {
                _routeIndex++;
            }

            // Passing the merchant: buy what is useful in one go, without stopping.
            if (space == 2 && _shoppedAt != tunnel && tunnel.MerchantOpen &&
                (tunnel.StallTransform.position - position).sqrMagnitude < 25f)
            {
                _shoppedAt = tunnel;
                SurvivalGame.Economy.BotShopping.Shop(GetComponent<PlayerIdentity>(), tunnel);
            }

            bool atMouth = (tunnel.MouthPoint - position).sqrMagnitude < 9f;
            if (space == 0 && !atMouth && _routeIndex == 0)
            {
                // Always a way in: with no walkable route (shut in the arena, boxed in), or no progress for a while,
                // the bot is set down at the doorway instead of walking into a wall forever.
                float distance = (tunnel.MouthPoint - position).magnitude;
                if (distance < _tunnelBest - 2f)
                {
                    _tunnelBest = distance;
                    _tunnelProgressAt = Time.time;
                }

                if (!_tunnelReachable && Time.time - _tunnelProgressAt > 1.5f ||
                    Time.time - _tunnelProgressAt > 8f)
                {
                    GetComponent<PlayerController>().Teleport(tunnel.MouthPoint, tunnel.transform.rotation);
                    _body.Stop();
                    _tunnelProgressAt = Time.time;
                    _tunnelBest = float.MaxValue;
                    return;
                }

                Vector3 heading = _body.MoveTo(tunnel.MouthPoint, true);
                _body.Face(heading, Skill.TurnSpeed);
                return;
            }

            int last = tunnel.Mode == TunnelMode.Through ? tunnel.ExitIndex : tunnel.HallIndex;
            if (_routeIndex > last)
            {
                _routeIndex = last;
            }

            Vector3 target = tunnel.RoutePoint(_routeIndex);
            Vector3 toTarget = target - position;
            toTarget.y = 0f;
            if (toTarget.magnitude < 1.2f)
            {
                if (_routeIndex < last)
                {
                    _routeIndex++;
                }
                else
                {
                    _body.Stop();
                }

                return;
            }

            _body.Move(toTarget, false);
            _body.Face(toTarget, Skill.TurnSpeed);
        }

        private static Tunnel ChooseTunnel(TunnelGroup group, Vector3 from, out bool reachable)
        {
            reachable = false;
            Tunnel best = null;
            float bestLength = float.MaxValue;
            NavMeshPath path = new NavMeshPath();
            BotBody.TryFindGround(from, 2f, out Vector3 start);
            foreach (Tunnel candidate in Tunnel.All)
            {
                if (candidate.Group != group || candidate.Mode == TunnelMode.Locked || !candidate.IsReachable)
                {
                    continue;
                }

                BotBody.TryFindGround(candidate.MouthPoint, 3f, out Vector3 end);
                float length = (candidate.MouthPoint - from).magnitude * 3f; // fallback: straight line, penalised
                if (NavMesh.CalculatePath(start, end, BotBody.AreaMask, path) &&
                    path.status == NavMeshPathStatus.PathComplete)
                {
                    length = 0f;
                    reachable = true;
                    for (int i = 1; i < path.corners.Length; i++)
                    {
                        length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                    }
                }

                if (length < bestLength)
                {
                    bestLength = length;
                    best = candidate;
                }
            }

            return best != null ? best : Tunnel.Nearest(group, from);
        }

        private void Fight()
        {
            if (!IsAlive(_enemy))
            {
                _nextThink = 0f;
                _body.Stop();
                return;
            }

            // A little slack stops it flickering between weapons at the boundary.
            float switchAt = _isUsingBow ? _bowRange * 0.7f : _bowRange;
            int bow = FindWeaponSlot(WeaponType.Bow);
            int sword = FindMeleeSlot();
            // Too close to draw: the same rule as for people, so it goes to melee.
            bool wantsBow = bow >= 0 && _quiver.HasArrows && !_playerBow.IsEnemyTooClose &&
                (sword < 0 || Distance(_enemy) > switchAt && CanSee(_enemy));

            // With no sword the bot fights with the wood axe it started with.
            if (sword < 0)
            {
                sword = _inventory.AxeSlot;
            }

            if (wantsBow != _isUsingBow)
            {
                _melee.Stop();
                _archer.Stop();
                _isUsingBow = wantsBow;
            }

            int slot = wantsBow ? bow : sword;
            if (slot >= 0 && _hotbar.SelectedSlot != slot)
            {
                _hotbar.Select(slot);
            }

            if (wantsBow)
            {
                if (_hotbar.Current == WeaponType.Bow)
                {
                    _archer.Shoot(_enemy, Skill);
                }
            }
            else
            {
                _melee.Fight(_enemy, Skill);
            }
        }

        private void Retreat()
        {
            if (!IsAlive(_enemy))
            {
                _nextThink = 0f;
                _body.Stop();
                return;
            }

            Vector3 away = transform.position - _enemy.LatestPosition;
            away.y = 0f;

            // Far enough to risk a drink.
            if (away.magnitude > 9f && FindHealingSlot() >= 0 && !_consumables.IsHealing)
            {
                _body.Stop();
                Drink();
                return;
            }

            Vector3 direction = away.normalized;

            // Against the edge of the arena, slide around it instead.
            if (!BotBody.TryFindGround(transform.position + direction * 6f, 2f, out Vector3 goal))
            {
                direction = Vector3.Cross(Vector3.up, direction);
                BotBody.TryFindGround(transform.position + direction * 6f, 4f, out goal);
            }

            Vector3 heading = _body.MoveTo(goal, true);
            _body.Face(heading, Skill.TurnSpeed);
        }

        private void Drink()
        {
            int slot = FindHealingSlot();
            if (slot < 0)
            {
                return;
            }

            if (_hotbar.SelectedSlot != slot)
            {
                _hotbar.Select(slot);
            }
            else if (!_consumables.IsHealing)
            {
                _controls.Attack.Tap();
            }
        }

        // ---------- Crafting ----------

        // Only recipes marked for bots (Arrows, Healing Herb Bundle), only with the materials in the pouch,
        // and only when nobody hostile is close, because a craft keeps the hands busy.
        private bool TryChooseCraft()
        {
            _craftRecipe = null;
            if (_crafting == null || _crafting.Book == null || !IsSafeToCraft())
            {
                return false;
            }

            foreach (Recipe recipe in _crafting.Book.Recipes)
            {
                if (recipe != null && recipe.BotsCraft && recipe.Inputs.Count <= 2 && recipe.CanCraft(_inventory))
                {
                    _craftRecipe = recipe;
                    return true;
                }
            }

            return false;
        }

        // No living enemy player, bot or mob inside the safe distance, seen or not.
        private bool IsSafeToCraft()
        {
            foreach (PlayerIdentity other in PlayerIdentity.All)
            {
                PlayerHitTarget target = other.Parts.HitTarget;
                if (_identity.IsEnemyOf(other) && IsAlive(target) && Distance(target) < _craftSafeDistance)
                {
                    return false;
                }
            }

            foreach (HitTarget target in HitTarget.All)
            {
                if (target is MobHitTarget && IsAlive(target) && Distance(target) < _craftSafeDistance)
                {
                    return false;
                }
            }

            return true;
        }

        private void Craft()
        {
            if (_crafting.IsCrafting)
            {
                return;
            }

            if (_craftRecipe == null || !_craftRecipe.CanCraft(_inventory))
            {
                _nextThink = 0f;
                return;
            }

            // Bots press no button for this; they ask for the same craft the inventory screen does.
            IReadOnlyList<ItemAmount> inputs = _craftRecipe.Inputs;
            ItemAmount second = inputs.Count > 1 ? inputs[1] : null;
            _crafting.RequestCraft(inputs[0].Item, inputs[0].Count, second?.Item, second != null ? second.Count : 0);
        }

        private void Loot()
        {
            if (!IsStillThere(_loot))
            {
                _nextThink = 0f;
                _body.Stop();
                return;
            }

            // Something unreachable is given up on for a while.
            if (Time.time >= _giveUpLootAt)
            {
                _ignoredLoot = _loot;
                _loot = null;
                return;
            }

            Vector3 target = _loot.Transform.position;
            Vector3 offset = target - transform.position;
            float reach = _interactor.Range * 0.8f;
            // Everything on the ground is picked up just by walking over it; chests need a press.
            bool isWalkOver = _loot is ItemPickup;
            offset.y = 0f;

            if (isWalkOver || offset.magnitude > reach)
            {
                Vector3 heading = _body.MoveTo(target, offset.magnitude > 8f);
                _body.Face(heading, Skill.TurnSpeed);
                return;
            }

            _body.Stop();
            _body.Face(offset, Skill.TurnSpeed);
            _interactor.Use(_loot);
            _loot = null;
            _nextThink = Time.time + 0.5f;
        }

        // A god challenge: walk to the next prop and press E on it when close.
        private void DoChallenge()
        {
            if (!_challenges.Step(out Vector3 target, out SurvivalGame.Magic.ChallengeProp use))
            {
                _body.Stop();
                _nextThink = 0f;
                return;
            }

            Vector3 offset = target - transform.position;
            offset.y = 0f;
            float reach = _interactor.Range * 0.7f;
            if (use == null || offset.magnitude > reach)
            {
                if (offset.magnitude < 1f)
                {
                    _body.Stop();
                    return;
                }

                Vector3 heading = _body.MoveTo(target, offset.magnitude > 6f);
                _body.Face(heading, Skill.TurnSpeed);
                return;
            }

            _body.Stop();
            _body.Face(offset, Skill.TurnSpeed);
            _interactor.Use(use);
            _nextThink = Time.time + 0.5f;
        }

        private void Roam()
        {
            Vector3 goal;
            if (_enemy != null && IsAlive(_enemy))
            {
                goal = _enemy.LatestPosition;
            }
            else
            {
                if (Time.time >= _nextRoam || (transform.position - _roamPoint).sqrMagnitude < 4f)
                {
                    _nextRoam = Time.time + 8f;
                    if (TrialManager.Instance != null)
                    {
                        _roamPoint = TrialManager.Instance.PickRoamPoint(transform.position);
                    }
                    else
                    {
                        Vector2 random = Random.insideUnitCircle * _roamRadius;
                        BotBody.TryFindGround(new Vector3(random.x, 0f, random.y), 6f, out _roamPoint);
                    }
                }

                goal = _roamPoint;
            }

            Vector3 heading = _body.MoveTo(goal, _enemy != null && Distance(_enemy) > 15f);
            _body.Face(heading, Skill.TurnSpeed);
        }

        // ---------- Looking around ----------

        private HitTarget FindRival(float range, bool mustNotice)
        {
            HitTarget best = null;
            float bestDistance = range;

            foreach (PlayerIdentity other in PlayerIdentity.All)
            {
                PlayerHitTarget target = other.Parts.HitTarget;
                if (!_identity.IsEnemyOf(other) || !IsAlive(target))
                {
                    continue;
                }

                float distance = Distance(target);
                if (distance < bestDistance && (!mustNotice || distance <= _hearingRange || CanSee(target)))
                {
                    best = target;
                    bestDistance = distance;
                }
            }

            return best;
        }

        // A mob is only fought if it is attacking this bot, or standing in the way of where it is walking.
        private HitTarget FindMobThreat()
        {
            Vector3 moved = transform.position - _headingFrom;
            moved.y = 0f;
            if (moved.magnitude > 0.3f)
            {
                _heading = moved.normalized;
                _headingFrom = transform.position;
            }

            HitTarget me = _identity.Parts.HitTarget;
            HitTarget best = null;
            float bestDistance = float.MaxValue;

            foreach (HitTarget target in HitTarget.All)
            {
                if (!(target is MobHitTarget mob) || !IsAlive(target))
                {
                    continue;
                }

                float distance = Distance(target);
                bool isAttackingMe = mob.Brain.Target == me && distance < _mobChaserRange &&
                    (mob.Brain.State == MobState.Chase || mob.Brain.State == MobState.Attack);

                Vector3 toMob = target.LatestPosition - transform.position;
                toMob.y = 0f;
                bool isInTheWay = distance < _mobRange && _heading != Vector3.zero &&
                    Vector3.Angle(_heading, toMob) < 50f;

                if ((isAttackingMe || isInTheWay) && distance < bestDistance && CanSee(target))
                {
                    best = target;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private bool TryChooseLoot()
        {
            IInteractable best = null;
            float bestDistance = _lootRange;

            foreach (IInteractable candidate in PlayerInteractor.All)
            {
                if (candidate == _ignoredLoot || !IsWanted(candidate))
                {
                    continue;
                }

                float distance = Vector3.Distance(transform.position, candidate.Transform.position);
                if (distance < bestDistance)
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }

            if (best != _loot)
            {
                _loot = best;
                _giveUpLootAt = Time.time + 4f + bestDistance / 3f;
            }

            return best != null;
        }

        // Chests, a weapon it lacks, healing it has room for, and arrows if it has a bow.
        private bool IsWanted(IInteractable candidate)
        {
            if (candidate is LootChest chest)
            {
                return chest.CanInteract;
            }

            if (!(candidate is ItemPickup pickup) || !pickup.IsSpawned || pickup.Item == null)
            {
                return false;
            }

            ItemDefinition item = pickup.Item;
            switch (item.Type)
            {
                case ItemType.Weapon:
                    // A second dagger or short sword is worth having: it makes a dual-wield pair.
                    return _inventory.GetTotal(item) == 0 ||
                        (item.WeaponType.CanDualWield() && _inventory.GetTotal(item) < 2 && HasLightWeapon());
                case ItemType.Armor:
                    return item.IsArmor && _inventory.GetWorn(item.ArmorSlot) == null;
                case ItemType.Consumable:
                    return _inventory.GetTotal(item) < item.MaxStack;
                case ItemType.Ammo:
                    return FindWeaponSlot(WeaponType.Bow) >= 0 && _quiver.Count < 15;
                default:
                    return false;
            }
        }

        private bool HasLightWeapon()
        {
            for (int slot = LoadoutSlots.MeleeA; slot <= LoadoutSlots.MeleeB; slot++)
            {
                ItemDefinition held = _inventory.GetItem(slot);
                if (held != null && held.Type == ItemType.Weapon && held.WeaponType.CanDualWield())
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsStillThere(IInteractable loot)
        {
            if (!(loot is NetworkBehaviour behaviour) || behaviour == null || !behaviour.IsSpawned)
            {
                return false;
            }

            return loot is ItemPickup pickup ? pickup.Item != null && pickup.Count > 0 : loot.CanInteract;
        }

        // Bots can't drag items, so they put what they picked up into empty loadout slots.
        private void EquipFromPouch()
        {
            for (int i = 0; i < _inventory.PouchCount; i++)
            {
                ItemStack stack = _inventory.GetPouchStack(i);
                ItemDefinition item = _inventory.Database.Get(stack.ItemId);

                // Armor is just put on, over nothing or over a worse piece.
                if (item != null && item.IsArmor)
                {
                    bool isFree = _inventory.GetWorn(item.ArmorSlot) == null;
                    if (isFree)
                    {
                        _inventory.EquipArmor(i);
                        return;
                    }
                }

                if (item == null || !item.CanBeEquipped)
                {
                    continue;
                }

                for (int slot = 0; slot < _inventory.HotbarSize; slot++)
                {
                    // Only empty slots, or more of the same heal. Never swaps out what it already uses.
                    ItemStack held = _inventory.GetSlot(slot);
                    bool fits = item.FitsLoadoutSlot(slot) && (held.IsEmpty || (held.ItemId == stack.ItemId &&
                        item.Type == ItemType.Consumable && held.Count < item.MaxStack));
                    if (fits)
                    {
                        _inventory.Equip(i, slot, stack.Count);
                        return;
                    }
                }
            }
        }

        // The melee slot to fight with. A valid pair wins, because selecting either slot wields both;
        // otherwise the best single weapon, never going to a slot with nothing in it.
        private int FindMeleeSlot()
        {
            ItemDefinition a = _inventory.GetItem(LoadoutSlots.MeleeA);
            ItemDefinition b = _inventory.GetItem(LoadoutSlots.MeleeB);
            bool hasA = a != null && a.Type == ItemType.Weapon;
            bool hasB = b != null && b.Type == ItemType.Weapon;
            if (hasA && hasB && WeaponTypeRules.IsValidPair(a.WeaponType, b.WeaponType))
            {
                return LoadoutSlots.MeleeA;
            }

            if (hasA && hasB)
            {
                return MeleeScore(a.WeaponType) >= MeleeScore(b.WeaponType) ? LoadoutSlots.MeleeA : LoadoutSlots.MeleeB;
            }

            return hasA ? LoadoutSlots.MeleeA : hasB ? LoadoutSlots.MeleeB : -1;
        }

        // Bots like the sword and the reach of a spear best, and a lone dagger least.
        private static int MeleeScore(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Sword:
                    return 5;
                case WeaponType.Spear:
                    return 4;
                case WeaponType.Staff:
                    return 3;
                case WeaponType.ShortSword:
                    return 2;
                default:
                    return 1;
            }
        }

        private int FindWeaponSlot(WeaponType type)
        {
            for (int i = 0; i < _inventory.HotbarSize; i++)
            {
                ItemDefinition item = _inventory.GetItem(i);
                if (item != null && item.Type == ItemType.Weapon && item.WeaponType == type)
                {
                    return i;
                }
            }

            return -1;
        }

        private int FindHealingSlot()
        {
            for (int i = 0; i < _inventory.HotbarSize; i++)
            {
                ItemDefinition item = _inventory.GetItem(i);
                if (item != null && item.Type == ItemType.Consumable)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool IsAlive(HitTarget target)
        {
            return target != null && target.IsSpawned && !target.Health.IsDead;
        }

        private float Distance(HitTarget target)
        {
            return Vector3.Distance(transform.position, target.LatestPosition);
        }

        private bool CanSee(HitTarget target)
        {
            Vector3 eyes = transform.position + Vector3.up * 1.6f;
            Vector3 chest = target.LatestPosition + Vector3.up * (target.Height * 0.7f);
            return !Physics.Linecast(eyes, chest, _sightMask, QueryTriggerInteraction.Ignore);
        }
    }
}
