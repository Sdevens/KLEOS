using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Inventory;
using SurvivalGame.Magic;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Stats;
using SurvivalGame.Trials;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// The Fates' director, on the Match object. The host watches the match and decides what is said and to whom;
    /// it picks the variant, so everyone hears the same words, and sends the line's index to every computer, where
    /// <see cref="FatesVoice"/> queues it. Lines about one player only (low health, the tunnel, 10 s left outside)
    /// are decided on that player's computer by <see cref="FatesLocalCues"/>.
    ///
    /// Deaths: the first is always voiced; after that every death plays a soft snip, with a voice line at most every
    /// <see cref="_deathVoiceGap"/> seconds; the last three deaths are always voiced. The victim hears their own line.
    /// Hints: halfway through a trial, each challenge still unclaimed and possible now (day, night, storm) may get its
    /// hint line from Lachesis.
    /// </summary>
    public class FatesNarrator : NetworkBehaviour
    {
        [Tooltip("After the first death, a death is voiced at most this often (the last three always are), in seconds.")]
        [SerializeField, Min(0f)] private float _deathVoiceGap = 20f;
        [Tooltip("Halfway through a trial, at most this many challenge hints are spoken.")]
        [SerializeField, Min(0)] private int _hintsPerTrial = 2;
        [Tooltip("Kills without dying that earn \"One of you cuts threads like a Fate\".")]
        [SerializeField, Min(2)] private int _streakKills = 3;

        // Host only.
        private MatchState _lastState;
        private TrialPhase _lastPhase;
        private float _phaseLength;
        private bool _hintsDone;
        private bool _arenaWasClosing;
        private bool _wasStorm;
        private float _lastTimeOfDay = -1f;
        private int _deaths;
        private float _lastDeathVoice = -999f;
        private bool _lastTwoSaid;
        private bool _bossRaged;
        private readonly Dictionary<PlayerIdentity, int> _streaks = new Dictionary<PlayerIdentity, int>();
        private readonly HashSet<PlayerIdentity> _smitten = new HashSet<PlayerIdentity>();
        private readonly HashSet<God> _claimed = new HashSet<God>();

        public static FatesNarrator Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                MatchStats.PlayerDied += HandleDeath;
                MatchManager.ServerSmiting += HandleSmite;
                PlayerInventory.AnyServerItemAdded += HandleItemAdded;
                MinotaurBoss.ServerAwakened += HandleBossAwake;
                MinotaurBoss.ServerPhaseChanged += HandleBossPhase;
            }
        }

        public override void OnNetworkDespawn()
        {
            MatchStats.PlayerDied -= HandleDeath;
            MatchManager.ServerSmiting -= HandleSmite;
            PlayerInventory.AnyServerItemAdded -= HandleItemAdded;
            MinotaurBoss.ServerAwakened -= HandleBossAwake;
            MinotaurBoss.ServerPhaseChanged -= HandleBossPhase;
            FatesVoice.Clear();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        // ---------- Sending ----------

        /// <summary>
        /// Host only: says the next variant of an event. `only` (a player's network object id, 0 for none) limits it to
        /// that player's computer; `except` leaves that player out. Forced lines skip the non-critical spacing.
        /// </summary>
        public void ServerSay(string evt, ulong only = 0, ulong except = 0, bool force = false)
        {
            FateLine line = FatesScript.Pick(evt);
            if (IsServer && IsSpawned && line != null)
            {
                SayRpc((ushort)line.Index, only, except, force);
            }
        }

        /// <summary>Host only: says one exact line to everyone (developer panel).</summary>
        public void ServerSayLine(FateLine line)
        {
            if (IsServer && IsSpawned && line != null)
            {
                SayRpc((ushort)line.Index, 0, 0, true);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SayRpc(ushort index, ulong only, ulong except, bool force)
        {
            ulong mine = LocalObjectId();
            if (only != 0 && only != mine || except != 0 && except == mine)
            {
                return;
            }

            FatesVoice.Say(FatesScript.Get(index), force);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SnipRpc()
        {
            FatesVoice.Snip();
        }

        private ulong LocalObjectId()
        {
            NetworkObject mine = NetworkManager.LocalClient != null ? NetworkManager.LocalClient.PlayerObject : null;
            return mine != null ? mine.NetworkObjectId : ulong.MaxValue;
        }

        // ---------- Watching (host) ----------

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            MatchManager match = MatchManager.Instance;
            TrialManager trials = TrialManager.Instance;
            if (match == null || !match.IsSpawned)
            {
                return;
            }

            WatchState(match, trials);
            if (match.State != MatchState.Playing || trials == null)
            {
                return;
            }

            WatchPhase(trials, match);
            WatchArena(trials);
            WatchSky();
            WatchHints(trials);
            WatchLastTwo(match);
        }

        private void WatchState(MatchManager match, TrialManager trials)
        {
            MatchState state = match.State;
            if (state == _lastState)
            {
                return;
            }

            _lastState = state;
            if (state == MatchState.Countdown)
            {
                ResetMatch();
                ServerSay(FateEvents.MatchStart, force: true);
            }
            else if (state == MatchState.Finished)
            {
                bool solo = trials != null && trials.IsSoloRun;
                if (solo)
                {
                    // The solo death already had its line; only a win is announced here.
                    if (trials.SoloWon || BossFight.IsDefeated)
                    {
                        ServerSay(FateEvents.SoloVictory, force: true);
                    }
                }
                else if (match.WinnerName.Length > 0)
                {
                    ServerSay(FateEvents.Winner, force: true);
                }
            }
        }

        private void ResetMatch()
        {
            _deaths = 0;
            _lastDeathVoice = -999f;
            _lastTwoSaid = false;
            _bossRaged = false;
            _streaks.Clear();
            _smitten.Clear();
            _claimed.Clear();
            _lastPhase = TrialPhase.Inactive;
            _arenaWasClosing = false;
            _wasStorm = SkyClock.IsStorm;
            _lastTimeOfDay = -1f;
        }

        private void WatchPhase(TrialManager trials, MatchManager match)
        {
            TrialPhase phase = trials.Phase;
            if (phase == _lastPhase)
            {
                return;
            }

            _lastPhase = phase;
            _phaseLength = trials.HasClock ? trials.Remaining : 0f;
            _hintsDone = false;
            switch (phase)
            {
                case TrialPhase.Trial1:
                    ServerSay(FateEvents.Trial1Begin);
                    break;
                case TrialPhase.Window1:
                    ServerSay(FateEvents.LabyrinthOpen);
                    break;
                case TrialPhase.Window2:
                    ServerSay(FateEvents.ColosseumOpen);
                    break;
                case TrialPhase.Countdown2:
                case TrialPhase.Countdown3:
                    ServerSay(FateEvents.CountdownLoom);
                    break;
                case TrialPhase.Trial2:
                    ServerSay(FateEvents.Trial2Begin);
                    break;
                case TrialPhase.Trial3:
                    // Solo: the Minotaur's own line follows at once; one is enough.
                    if (!match.IsSolo)
                    {
                        ServerSay(FateEvents.Trial3Begin);
                    }

                    break;
            }
        }

        private void WatchArena(TrialManager trials)
        {
            bool closing = trials.ArenaClosing;
            if (closing && !_arenaWasClosing)
            {
                ServerSay(FateEvents.ArenaClosing);
            }

            _arenaWasClosing = closing;
        }

        private void WatchSky()
        {
            bool storm = SkyClock.IsStorm;
            if (storm && !_wasStorm)
            {
                ServerSay(FateEvents.Storm);
            }

            _wasStorm = storm;
            if (SkyClock.Instance == null)
            {
                return;
            }

            // Sunrise is 0 (and 1), sunset is 0.5.
            float day = Mathf.Repeat(SkyClock.TimeOfDay, 1f);

            // The clock is re-aimed at each trial start and may jump; only a natural turn of the light counts.
            float step = Mathf.Repeat(day - _lastTimeOfDay, 1f);
            if (_lastTimeOfDay >= 0f && step < 0.02f)
            {
                bool sunset = _lastTimeOfDay < 0.5f && day >= 0.5f;
                bool sunrise = day < _lastTimeOfDay;
                if (sunset || sunrise)
                {
                    ServerSay(FateEvents.LightTurns);
                }
            }

            _lastTimeOfDay = day;
        }

        // Halfway through a trial with a clock: hints for challenges nobody has won yet and that can be done now.
        private void WatchHints(TrialManager trials)
        {
            if (_hintsDone || _phaseLength <= 0f || !trials.HasClock ||
                trials.Phase != TrialPhase.Trial1 && trials.Phase != TrialPhase.Trial2 ||
                trials.Remaining > _phaseLength * 0.5f)
            {
                return;
            }

            _hintsDone = true;
            ChallengeManager challenges = ChallengeManager.Instance;
            if (challenges == null)
            {
                return;
            }

            List<string> hints = new List<string>();
            for (int i = 0; i < challenges.Challenges.Count; i++)
            {
                GodChallenge challenge = challenges.Challenges[i];
                ChallengeStatus status = challenges.Get(i).State;
                string evt = FateEvents.Hint(challenge.God);
                bool open = status == ChallengeStatus.Ready || status == ChallengeStatus.Active;
                if (open && challenge.AvailableNow && FatesScript.HasEvent(evt))
                {
                    hints.Add(evt);
                }
            }

            for (int i = 0; i < _hintsPerTrial && hints.Count > 0; i++)
            {
                int pick = Random.Range(0, hints.Count);
                ServerSay(hints[pick]);
                hints.RemoveAt(pick);
            }
        }

        private void WatchLastTwo(MatchManager match)
        {
            if (!_lastTwoSaid && match.ContestantCount > 2 && match.AliveCount == 2 && !match.IsSolo)
            {
                _lastTwoSaid = true;
                ServerSay(FateEvents.LastTwo, force: true);
            }
        }

        // ---------- Host events ----------

        private void HandleSmite(PlayerIdentity player)
        {
            _smitten.Add(player);
        }

        private void HandleDeath(PlayerIdentity victim, PlayerIdentity killer, string killerName, string source)
        {
            MatchManager match = MatchManager.Instance;
            if (match == null || victim == null)
            {
                return;
            }

            ulong victimId = victim.NetworkObjectId;
            if (match.IsSolo)
            {
                ServerSay(FateEvents.SoloDefeat, only: victimId, force: true);
                return;
            }

            _deaths++;
            _streaks.Remove(victim);
            int aliveAfter = match.LivingContestants().Count;

            SnipRpc();

            // The victim's own line.
            ServerSay(_smitten.Contains(victim) ? FateEvents.DivineFire : FateEvents.DeathYou, only: victimId, force: true);

            // Everyone else.
            bool first = _deaths == 1;
            bool lastThree = aliveAfter <= 3 && match.ContestantCount > 1;
            if (first)
            {
                _lastDeathVoice = Time.unscaledTime;
                ServerSay(FateEvents.DeathFirst, except: victimId, force: true);
            }
            else if (lastThree || Time.unscaledTime - _lastDeathVoice >= _deathVoiceGap)
            {
                _lastDeathVoice = Time.unscaledTime;
                ServerSay(FateEvents.DeathAny, except: victimId, force: lastThree);
            }

            if (killer != null && killer != victim)
            {
                _streaks.TryGetValue(killer, out int streak);
                streak++;
                _streaks[killer] = streak;
                if (streak == _streakKills)
                {
                    ServerSay(FateEvents.Streak);
                }
            }
        }

        // A god's sigil, won at its challenge this match, is picked up for the first time.
        private void HandleItemAdded(PlayerInventory inventory, ItemDefinition item)
        {
            if (item == null || !item.IsSigil || _claimed.Contains(item.God) || MatchManager.Instance == null ||
                MatchManager.Instance.State != MatchState.Playing)
            {
                return;
            }

            ChallengeManager challenges = ChallengeManager.Instance;
            if (challenges == null || !challenges.IsWon(item.God))
            {
                return;
            }

            _claimed.Add(item.God);
            ulong claimer = inventory.NetworkObjectId;
            string unique = FateEvents.UniqueClaim(item.God);
            ServerSay(unique ?? FateEvents.SigilClaimed, except: claimer);
            ServerSay(FateEvents.SigilYours, only: claimer);
        }

        private void HandleBossAwake(MinotaurBoss boss)
        {
            ServerSay(FateEvents.MinotaurWake, force: true);
        }

        private void HandleBossPhase(MinotaurBoss boss, int phase)
        {
            if (!_bossRaged)
            {
                _bossRaged = true;
                ServerSay(FateEvents.MinotaurRage, force: true);
            }
        }
    }
}
