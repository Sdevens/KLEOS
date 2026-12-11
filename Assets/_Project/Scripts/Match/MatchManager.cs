using System;
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Bots;
using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Loot;
using SurvivalGame.Player;
using SurvivalGame.Stats;
using SurvivalGame.Trials;
using SurvivalGame.World;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Match
{
    /// <summary>
    /// The rules of a round: lobby, countdown, last player standing, winner. The host runs it
    /// and everyone is told the state.
    /// </summary>
    [RequireComponent(typeof(BotSpawner))]
    [RequireComponent(typeof(TrialManager))]
    public class MatchManager : NetworkBehaviour
    {
        [SerializeField, Min(0f)] private float _countdownSeconds = 3f;
        [Tooltip("On the island the countdown is the match intro instead (the Fates speak over a sweep of the island, then everyone descends on a golden thread). Keep it under about 8 s.")]
        [SerializeField, Min(0f)] private float _introSeconds = 7.5f;
        [Tooltip("Players needed to start a round, bots included.")]
        [SerializeField, Min(1)] private int _minPlayers = 2;
        [Tooltip("Rounds start with players spread around a circle of this radius, in meters.")]
        [SerializeField, Min(5f)] private float _roundSpawnRadius = 22f;
        [Tooltip("Waits this long after the second-to-last death, so a trade counts as a draw, in seconds.")]
        [SerializeField, Min(0f)] private float _decisionDelay = 0.6f;

        private readonly NetworkVariable<MatchState> _state = new NetworkVariable<MatchState>();
        private readonly NetworkVariable<byte> _countdown = new NetworkVariable<byte>();
        private readonly NetworkVariable<byte> _alive = new NetworkVariable<byte>();
        private readonly NetworkVariable<byte> _total = new NetworkVariable<byte>();
        private readonly NetworkVariable<FixedString32Bytes> _winnerName = new NetworkVariable<FixedString32Bytes>();
        private readonly NetworkVariable<ulong> _winnerId = new NetworkVariable<ulong>();
        // When the countdown ends and how long it is, in network time, so every computer plays the intro in step.
        private readonly NetworkVariable<double> _countdownEndsAt = new NetworkVariable<double>();
        private readonly NetworkVariable<float> _countdownLength = new NetworkVariable<float>();

        // Host only: who started this round.
        private readonly HashSet<PlayerIdentity> _contestants = new HashSet<PlayerIdentity>();

        private BotSpawner _bots;
        private TrialManager _trials;
        private float _countdownEnds;
        private float _decideAt;
        private bool _worldStocked;
        private float _spawnOffset;

        /// <summary>The match in the current game, or null.</summary>
        public static MatchManager Instance { get; private set; }

        /// <summary>Raised on every computer when the state changes.</summary>
        public event Action StateChanged;

        /// <summary>Host only: someone is about to be smitten by the gods' fire (left outside when the gates closed).</summary>
        public static event Action<PlayerIdentity> ServerSmiting;

        /// <summary>Every computer: a contestant died (victim's network object id, killer in words, weapon or cause).</summary>
        public static event Action<ulong, string, string> DeathShown;

        /// <summary>Network time when the countdown (or the intro) ends.</summary>
        public double CountdownEndsAt => _countdownEndsAt.Value;

        /// <summary>How long the countdown (or the intro) lasts, in seconds.</summary>
        public float CountdownLength => _countdownLength.Value;

        /// <summary>True when this round's countdown is the match intro (the island map, people watching).</summary>
        public bool CountdownIsIntro => _countdownLength.Value > _countdownSeconds + 0.5f;

        public MatchState State => _state.Value;

        /// <summary>Whole seconds left before the round begins.</summary>
        public int Countdown => _countdown.Value;

        public int AliveCount => _alive.Value;

        public int ContestantCount => _total.Value;

        /// <summary>The winner's name, or empty for a draw.</summary>
        public string WinnerName => _winnerName.Value.ToString();

        /// <summary>True if this computer's own player won.</summary>
        public bool LocalPlayerWon => State == MatchState.Finished && !_winnerName.Value.IsEmpty &&
            NetworkManager.LocalClient.PlayerObject != null &&
            NetworkManager.LocalClient.PlayerObject.NetworkObjectId == _winnerId.Value;

        public BotSpawner Bots => _bots;

        /// <summary>Host only: when true the person at the host's screen is not in the round (bot-only test matches).</summary>
        public static bool ObserverMode { get; set; }

        public int MinPlayers => _minPlayers;

        /// <summary>Host only: a round with one person and nobody else (no bots). Surviving the colosseum wins it.</summary>
        public bool IsSolo => _contestants.Count == 1;

        /// <summary>Host only.</summary>
        public bool CanStart => IsSpawned && IsServer && PlayerIdentity.All.Count >= 1 && !_trials.IsBusy &&
            (State == MatchState.Lobby || State == MatchState.Finished);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            ServerSmiting = null;
            DeathShown = null;
        }

        private void Awake()
        {
            _bots = GetComponent<BotSpawner>();
            _trials = GetComponent<TrialManager>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            _state.OnValueChanged += HandleStateChanged;
            if (IsServer)
            {
                _state.Value = MatchState.Lobby;
                MobSpawner.Paused = false;
            }

            ApplyState();
        }

        public override void OnNetworkDespawn()
        {
            _state.OnValueChanged -= HandleStateChanged;
            _bots.Clear();
            _contestants.Clear();
            _worldStocked = false;
            PlayerControls.Frozen = false;
            MobSpawner.Paused = false;
            ObserverMode = false;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>Host only: resets the arena and counts down to a new round.</summary>
        public void StartRound()
        {
            if (!CanStart)
            {
                return;
            }

            // The City goes and the Outskirts come back first, if the last round left them otherwise.
            _trials.PrepareWorld(StartRoundNow);
        }

        private void StartRoundNow()
        {
            // A different turn of the start ring each round.
            _spawnOffset = UnityEngine.Random.Range(0f, 360f);

            // Which map sections are in play: set before the arena is stocked, so closed ones stay empty.
            List<PlayerIdentity> players = new List<PlayerIdentity>(PlayerIdentity.All);
            if (ObserverMode)
            {
                // Bot-only test matches: the person at the host's screen just watches.
                players.RemoveAll(p => p.IsLocalHuman);
            }

            _trials.ServerAssignSections(players.Count);
            ClearArena();
            MobSpawner.Paused = true;
            Shuffle(players);

            _contestants.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                _contestants.Add(players[i]);
                PlacePlayer(players[i], i, players.Count);
            }

            MatchReport.Clear();
            _alive.Value = (byte)players.Count;
            _total.Value = (byte)players.Count;
            _winnerName.Value = default;
            _decideAt = 0f;
            // The island gets the intro; bot-only test matches and the practice map keep the short countdown.
            float countdown = _trials.IsIslandMap && !ObserverMode ? Mathf.Max(_countdownSeconds, _introSeconds) : _countdownSeconds;
            _countdownEnds = Time.time + countdown;
            _countdownLength.Value = countdown;
            _countdownEndsAt.Value = NetworkManager.ServerTime.Time + countdown;
            _countdown.Value = (byte)Mathf.CeilToInt(countdown);
            _state.Value = MatchState.Countdown;
        }

        /// <summary>Host only: everyone back on their feet, free to practise.</summary>
        public void ReturnToLobby()
        {
            if (!IsSpawned || !IsServer || _trials.IsBusy)
            {
                return;
            }

            _trials.PrepareWorld(ReturnToLobbyNow);
        }

        private void ReturnToLobbyNow()
        {
            _trials.ServerClearSections();
            ClearArena();
            _contestants.Clear();
            MobSpawner.Paused = false;
            _spawnOffset = 0f;
            PlaceAllForLobby();
            _state.Value = MatchState.Lobby;
        }

        /// <summary>Host only: puts everyone in an armory, alive and free to practise.</summary>
        public void PlaceAllForLobby()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            int index = 0;
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                PlacePlayer(player, index++, PlayerIdentity.All.Count);
                player.GetComponent<PlayerRespawn>().AutoRespawn = true;
                player.GetComponent<PlayerHitTarget>().Protect(1f);
            }
        }

        /// <summary>Host only: everyone who started this round and is still alive.</summary>
        public List<PlayerIdentity> LivingContestants()
        {
            List<PlayerIdentity> living = new List<PlayerIdentity>();
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (_contestants.Contains(player) && !player.Parts.Health.IsDead)
                {
                    living.Add(player);
                }
            }

            return living;
        }

        /// <summary>Host only: removes someone from the round (the divine fire of an entry window).</summary>
        public void Smite(PlayerIdentity player)
        {
            if (IsServer)
            {
                ServerSmiting?.Invoke(player);
                MatchStats.NoteCause(player, "the gods' fire");
                SitOut(player);
            }
        }

        /// <summary>Host only: counts a late arrival in the current round. Developer tools use this.</summary>
        public void Enlist(PlayerIdentity player)
        {
            if (IsServer && (State == MatchState.Countdown || State == MatchState.Playing) &&
                _contestants.Add(player))
            {
                player.GetComponent<PlayerRespawn>().AutoRespawn = false;
                _total.Value++;
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            // The first frame after starting: stock the armories and place the satyr, once every scene object exists.
            if (!_worldStocked)
            {
                _worldStocked = true;
                Armory.RestockAll();
                MaterialSpawner.RestockAll();
                if (SatyrSpawner.Instance != null)
                {
                    SatyrSpawner.Instance.Restart();
                }
            }

            foreach (BotBrain bot in _bots.Bots)
            {
                if (bot != null)
                {
                    bot.RoundActive = State == MatchState.Playing;
                }
            }

            if (State == MatchState.Countdown)
            {
                UpdateCountdown();
            }
            else if (State == MatchState.Playing)
            {
                UpdateRound();
            }
        }

        private void UpdateCountdown()
        {
            // A paused solo game: the intro (kept in network time) waits too.
            float paused = GamePause.PausedDelta;
            if (paused > 0f)
            {
                _countdownEndsAt.Value += paused;
            }

            float left = _countdownEnds - Time.time;
            _countdown.Value = (byte)Mathf.Max(0, Mathf.CeilToInt(left));
            if (left > 0f)
            {
                return;
            }

            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                player.GetComponent<PlayerHitTarget>().Protect(0f);
            }

            MobSpawner.Paused = false;
            _state.Value = MatchState.Playing;
            _trials.BeginTrials();
            MatchStats.Begin(_contestants, IsSolo, _bots.Difficulty, _trials.DurationScale);
        }

        private void UpdateRound()
        {
            MatchStats.Tick();
            int alive = 0;
            PlayerIdentity survivor = null;

            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                // Someone who arrives mid-round watches until the next one.
                if (!_contestants.Contains(player))
                {
                    SitOut(player);
                    continue;
                }

                if (!player.Parts.Health.IsDead)
                {
                    alive++;
                    survivor = player;
                }
            }

            _alive.Value = (byte)alive;

            if (IsSolo)
            {
                // One person against the mobs: survive the colosseum for long enough, or die trying.
                if (alive > 0)
                {
                    _decideAt = 0f;
                    if (_trials.SoloWon)
                    {
                        Finish(survivor);
                    }

                    return;
                }
            }
            else if (alive > 1)
            {
                _decideAt = 0f;
                return;
            }

            if (_decideAt <= 0f)
            {
                _decideAt = Time.time + _decisionDelay;
            }

            if (Time.time >= _decideAt)
            {
                Finish(survivor);
            }
        }

        private void Finish(PlayerIdentity winner)
        {
            if (winner != null)
            {
                _winnerName.Value = winner.DisplayName;
                _winnerId.Value = winner.NetworkObjectId;

                // Nothing can steal the win now.
                winner.GetComponent<PlayerHitTarget>().Protect(float.PositiveInfinity);
            }

            MobSpawner.Paused = true;
            DespawnMobs();
            MatchRecord record = MatchStats.End(winner, _trials.SoloWon, Mathf.Max(1, _trials.RunTrial));
            if (record != null)
            {
                ShowSummaryRpc(MatchStats.Pack(record, Mathf.Max(1, _trials.RunTrial)));
            }

            _trials.EndTrials();
            _state.Value = MatchState.Finished;
        }

        private static void SitOut(PlayerIdentity player)
        {
            Health health = player.Parts.Health;
            if (!health.IsDead)
            {
                // Set before dying, so they don't come back during this round.
                player.GetComponent<PlayerRespawn>().AutoRespawn = false;

                // Taken first, so a late arrival doesn't leave free loot behind.
                player.Parts.Inventory.TakeEverything();
                health.Kill();
            }
        }

        private void PlacePlayer(PlayerIdentity player, int index, int count)
        {
            Vector3 position;
            Quaternion facing;
            if (MapSections.TryGetSpawn(index, count, out position, out facing))
            {
                // Spread evenly over the map sections in play.
            }
            else if (WorldLayout.TryGetSpawn(index, count, _spawnOffset, out position, out facing))
            {
                // Equally spaced around the edge of the island.
            }
            else if (!Armory.TryGetSpawn(index, out position, out facing))
            {
                // No armories on this map: spread out around a circle.
                Quaternion around = Quaternion.Euler(0f, index * 360f / count, 0f);
                position = around * Vector3.back * _roundSpawnRadius;
                if (BotBody.TryFindGround(position, 6f, out Vector3 ground))
                {
                    position = ground;
                }

                facing = Quaternion.LookRotation(-new Vector3(position.x, 0f, position.z));
            }

            PlayerRespawn respawn = player.GetComponent<PlayerRespawn>();
            respawn.AutoRespawn = false;
            respawn.Revive(position, facing);
            player.GetComponent<PlayerHitTarget>().Protect(float.PositiveInfinity);
        }

        // Removes loot and mobs, stands the trees back up and shuts the chests, so every round starts the same.
        private void ClearArena()
        {
            ClearPickups();
            SurvivalGame.Economy.PlayerCredits.ServerResetAll();
            SurvivalGame.Magic.PlayerMagic.ServerResetAll();
            SurvivalGame.Magic.ChallengeManager.ServerResetAll();

            foreach (LootChest chest in LootChest.All)
            {
                chest.Close();
            }

            foreach (ChoppableTree tree in ChoppableTree.All)
            {
                tree.Regrow();
            }

            DespawnMobs();
            foreach (MobSpawner spawner in MobSpawner.All)
            {
                spawner.Restart();
            }

            if (MobSpawnManager.Instance != null)
            {
                MobSpawnManager.Instance.Restart();
            }

            if (SatyrSpawner.Instance != null)
            {
                SatyrSpawner.Instance.Restart();
            }

            Armory.RestockAll();
            MaterialSpawner.RestockAll();
        }

        /// <summary>Host only: removes every loose item lying about.</summary>
        public static void ClearPickups()
        {
            List<ItemPickup> pickups = new List<ItemPickup>();
            foreach (IInteractable interactable in PlayerInteractor.All)
            {
                if (interactable is ItemPickup pickup)
                {
                    pickups.Add(pickup);
                }
            }

            foreach (ItemPickup pickup in pickups)
            {
                pickup.NetworkObject.Despawn();
            }
        }

        /// <summary>Host only: removes every mob.</summary>
        public static void DespawnMobs()
        {
            List<MobHitTarget> mobs = new List<MobHitTarget>();
            foreach (HitTarget target in HitTarget.All)
            {
                if (target is MobHitTarget mob)
                {
                    mobs.Add(mob);
                }
            }

            foreach (MobHitTarget mob in mobs)
            {
                mob.NetworkObject.Despawn();
            }
        }

        private static void Shuffle(List<PlayerIdentity> players)
        {
            for (int i = players.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (players[i], players[j]) = (players[j], players[i]);
            }
        }

        /// <summary>Host only: tells everyone how a character died (only that character's screen uses it).</summary>
        public void ServerAnnounceDeath(ulong victimObjectId, string killer, string source)
        {
            if (IsServer && IsSpawned)
            {
                ShowDeathRpc(victimObjectId, killer, source);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShowDeathRpc(ulong victimObjectId, FixedString64Bytes killer, FixedString64Bytes source)
        {
            NetworkObject mine = NetworkManager.LocalClient != null ? NetworkManager.LocalClient.PlayerObject : null;
            if (mine != null && mine.NetworkObjectId == victimObjectId)
            {
                MatchReport.SetDeath(killer.ToString(), source.ToString());
            }

            DeathShown?.Invoke(victimObjectId, killer.ToString(), source.ToString());
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShowSummaryRpc(FixedString4096Bytes table)
        {
            MatchReport.Set(table.ToString());
        }

        private void HandleStateChanged(MatchState previous, MatchState current)
        {
            ApplyState();
        }

        private void ApplyState()
        {
            PlayerControls.Frozen = State == MatchState.Countdown;
            _bots.MayGiveUpSeats = State == MatchState.Lobby || State == MatchState.Finished;
            StateChanged?.Invoke();
        }
    }
}
