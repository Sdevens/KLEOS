using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Bots;
using SurvivalGame.Combat;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalGame.Trials
{
    /// <summary>
    /// The three trials of a match: Outskirts, City, Colosseum. The host runs the clock, opens and
    /// seals the tunnels, loads and unloads the City and Outskirts scenes (through the network scene
    /// manager, so everyone has the same scenes) and removes anyone who is not in a tunnel when an
    /// entry window closes. Everyone else just reads the phase and the end time.
    /// </summary>
    [RequireComponent(typeof(MatchManager))]
    public class TrialManager : NetworkBehaviour
    {
        // Jump is a built-in navigation area that nothing else uses; tunnel floors are painted with it.
        private const int TunnelArea = 2;

        [Header("Scenes")]
        [SerializeField] private string _outskirtsScene = "Outskirts";
        [SerializeField] private string _cityScene = "City";

        [Header("Durations, in seconds")]
        [Tooltip("Trial 1 in the Outskirts: about 12 minutes, time to reach a god town and explore.")]
        [SerializeField, Min(5f)] private float _trial1Seconds = 420f;
        [Tooltip("Trial 2 in the City: about 10 minutes across its districts.")]
        [SerializeField, Min(5f)] private float _trial2Seconds = 420f;
        [Tooltip("How long the entrances stay open after a trial ends.")]
        [SerializeField, Min(5f)] private float _windowSeconds = 60f;
        [Tooltip("The window is stretched so the farthest living contestant can reach a tunnel: straight distance x detour / run speed + spare time. Not shortened by the timer scale.")]
        [SerializeField, Min(1f)] private float _windowDetour = 1.4f;
        [SerializeField, Min(1f)] private float _windowRunSpeed = 6.5f;
        [SerializeField, Min(0f)] private float _windowSpareSeconds = 15f;
        [SerializeField, Min(5f)] private float _windowMaxSeconds = 150f;
        [Tooltip("The far exits open no sooner than this after the entrances are sealed.")]
        [SerializeField, Min(0f)] private float _minTunnelSeconds = 0f;
        [Tooltip("Starts when the far exits open. Anyone still in a tunnel after this long is put out of the far exit.")]
        [SerializeField, Min(10f)] private float _tunnelLimitSeconds = 90f;
        [Tooltip("The \"Your next trial begins in 3, 2, 1\" wait after the tunnels, in seconds. Damage is off during it.")]
        [SerializeField, Min(1f)] private float _startCountdownSeconds = 3f;
        [Tooltip("In a solo match, surviving this long in the colosseum is a win.")]
        [SerializeField, Min(5f)] private float _soloWinSeconds = 120f;
        [Tooltip("How long the Trial 2 storm lasts (it starts at a random moment in the first half of the trial).")]
        [SerializeField, Min(10f)] private float _stormSeconds = 150f;

        [Header("Trial III: the closing arena (not in a solo boss fight)")]
        [Tooltip("Trial 3 has no time limit; after this long the arena starts to shrink.")]
        [SerializeField, Min(5f)] private float _shrinkAfterSeconds = 360f;
        [Tooltip("How long the ring takes to close from the full arena to its smallest.")]
        [SerializeField, Min(5f)] private float _shrinkSeconds = 240f;
        [SerializeField, Min(5f)] private float _arenaStartRadius = 74f;
        [SerializeField, Min(2f)] private float _arenaEndRadius = 12f;
        [Tooltip("Damage per second to anyone outside the ring (the gods' fire).")]
        [SerializeField, Min(0f)] private float _ringDamagePerSecond = 6f;

        [Header("Ending a trial early (solo uses the timers only)")]
        [Tooltip("Trial 1 ends when this share of the starting players is left (8 players: 5). At least 2.")]
        [SerializeField, Range(0.1f, 1f)] private float _trial1RemainingShare = 0.6f;
        [Tooltip("Trial 2 ends when this many players are left.")]
        [SerializeField, Min(2)] private int _trial2PlayersLeft = 3;

        [Header("Testing")]
        [Tooltip("Multiplies every trial timer that starts from now on (0.25 makes them four times shorter). Developer panel.")]
        [SerializeField, Min(0.02f)] private float _durationScale = 1f;

        [Header("Bots")]
        [SerializeField, Min(1f)] private float _outskirtsRoam = 600f;
        [SerializeField, Min(1f)] private float _cityRoam = 365f;
        [SerializeField, Min(1f)] private float _colosseumRoam = 60f;
        [Tooltip("Chance that a bot picking somewhere to roam heads for a god town (Trial 1) or a city district (Trial 2).")]
        [SerializeField, Range(0f, 1f)] private float _landmarkRoamChance = 0.35f;
        [Tooltip("Bots roaming in Trial 1 stay outside this radius (the walled city).")]
        [SerializeField, Min(1f)] private float _cityRadius = 410f;

        private readonly NetworkVariable<byte> _phase = new NetworkVariable<byte>();
        private readonly NetworkVariable<double> _phaseEnd = new NetworkVariable<double>();

        // How many players left ends this trial (0: only the clock does), and whether the last trial ended that way.
        private readonly NetworkVariable<byte> _endAt = new NetworkVariable<byte>();
        private readonly NetworkVariable<bool> _endedEarly = new NetworkVariable<bool>();
        // The map sections in play this round (a run of neighbours; count 0 = none chosen, the island is open).
        private readonly NetworkVariable<byte> _sectionStart = new NetworkVariable<byte>();
        private readonly NetworkVariable<byte> _sectionCount = new NetworkVariable<byte>();
        // A solo run (one human, no bots): what the summary screen shows.
        private readonly NetworkVariable<bool> _soloRun = new NetworkVariable<bool>();
        private readonly NetworkVariable<ushort> _runKills = new NetworkVariable<ushort>();
        private readonly NetworkVariable<byte> _runTrial = new NetworkVariable<byte>();
        private readonly NetworkVariable<float> _runDuration = new NetworkVariable<float>();
        // Trial 3: when the ring began to close (0: not yet) and how long it takes. Every computer draws it.
        private readonly NetworkVariable<double> _shrinkStart = new NetworkVariable<double>();
        private readonly NetworkVariable<float> _shrinkDuration = new NetworkVariable<float>();
        private float _nextRingDamage;
        private float _runStartTime;
        private readonly Dictionary<PlayerIdentity, Tunnel> _entered = new Dictionary<PlayerIdentity, Tunnel>();
        private int _trialStartAlive;
        private int _jumpTo;
        private bool _frozen;

        // Host only.
        private readonly HashSet<string> _completedLoads = new HashSet<string>();
        private readonly HashSet<string> _completedUnloads = new HashSet<string>();
        private MatchManager _match;
        private bool _busy;
        private bool _cityReady;
        private bool _exitsOpen;
        private double _sealedAt;
        private bool _soloWon;
        private bool _handlersAdded;

        public static TrialManager Instance { get; private set; }

        /// <summary>This round is a solo run (one human, no bots). Set when the trials begin.</summary>
        public bool IsSoloRun => _soloRun.Value;

        /// <summary>Solo run: ordinary mobs killed.</summary>
        public int RunKills => _runKills.Value;

        /// <summary>Solo run: the furthest trial reached (1 to 3).</summary>
        public int RunTrial => Mathf.Max(1, (int)_runTrial.Value);

        /// <summary>Solo run: seconds from the start to the end.</summary>
        public float RunDuration => _runDuration.Value;

        /// <summary>Host only: a mob was killed by a player. Counted for the solo summary.</summary>
        public void ServerCountKill()
        {
            if (IsServer && _soloRun.Value && _runKills.Value < ushort.MaxValue)
            {
                _runKills.Value++;
            }
        }

        /// <summary>Trial 3: the ring has begun to close. Works on every computer.</summary>
        public bool ArenaClosing => Phase == TrialPhase.Trial3 && _shrinkStart.Value > 0.0;

        /// <summary>Trial 3: seconds until the ring starts to close, or 0 when it is closing (or not this trial).</summary>
        public float ArenaShrinksIn => Phase == TrialPhase.Trial3 && _shrinkStart.Value <= 0.0 && HasClock && !_soloRun.Value ? Remaining : 0f;

        /// <summary>The ring's radius round the arena centre now (the full arena when it is not closing).</summary>
        public float ArenaRadius
        {
            get
            {
                if (!ArenaClosing || NetworkManager == null)
                {
                    return _arenaStartRadius;
                }

                float t = Mathf.Clamp01((float)(NetworkManager.ServerTime.Time - _shrinkStart.Value) / Mathf.Max(1f, _shrinkDuration.Value));
                return Mathf.Lerp(_arenaStartRadius, _arenaEndRadius, t);
            }
        }

        /// <summary>True when a point is outside the closing ring by more than `margin` meters.</summary>
        public bool IsOutsideArena(Vector3 point, float margin = 0f)
        {
            if (!ArenaClosing)
            {
                return false;
            }

            return new Vector2(point.x, point.z).magnitude > ArenaRadius - margin;
        }

        /// <summary>Raised on every computer when the phase changes.</summary>
        public event Action PhaseChanged;

        public TrialPhase Phase => (TrialPhase)_phase.Value;

        /// <summary>Seconds left in this phase, or 0 if it has no clock.</summary>
        public float Remaining => _phaseEnd.Value <= 0.0 || NetworkManager == null ? 0f :
            Mathf.Max(0f, (float)(_phaseEnd.Value - NetworkManager.ServerTime.Time));

        public bool HasClock => _phaseEnd.Value > 0.0;

        /// <summary>Host only: the world is being loaded or unloaded.</summary>
        public bool IsBusy => _busy;

        /// <summary>Host only: a solo player has lasted long enough in the colosseum.</summary>
        public bool SoloWon => _soloWon;

        public TrialStage Stage
        {
            get
            {
                switch (Phase)
                {
                    case TrialPhase.Trial2:
                    case TrialPhase.Window2:
                    case TrialPhase.Transit2:
                    case TrialPhase.Countdown2:
                        return TrialStage.City;
                    case TrialPhase.Trial3:
                    case TrialPhase.Countdown3:
                        return TrialStage.Colosseum;
                    default:
                        return TrialStage.Outskirts;
                }
            }
        }

        /// <summary>The name shown on the screen, or empty between matches.</summary>
        public string PhaseTitle
        {
            get
            {
                switch (Phase)
                {
                    case TrialPhase.Trial1: return "Trial I: The Outskirts";
                    case TrialPhase.Window1: return "The Labyrinth Opens";
                    case TrialPhase.Transit1: return "The Passage";
                    case TrialPhase.Trial2: return "Trial II: The City";
                    case TrialPhase.Window2: return "The Colosseum Opens";
                    case TrialPhase.Transit2: return "The Passage";
                    case TrialPhase.Trial3: return "Trial III: The Colosseum";
                    case TrialPhase.Countdown2: return "Trial II: The City";
                    case TrialPhase.Countdown3: return "Trial III: The Colosseum";
                    default: return string.Empty;
                }
            }
        }

        /// <summary>The words shown big in the middle of the screen when a phase begins.</summary>
        public string Announcement
        {
            get
            {
                string why1 = _endedEarly.Value ? "Enough blood has been spilled." : "The gods grow impatient.";
                switch (Phase)
                {
                    case TrialPhase.Trial1:
                        return MapSections.Restricted
                            ? $"Trial I: The Outskirts\nSurvive. The gods have closed off {MapSections.Total - MapSections.Count} of {MapSections.Total} lands."
                            : "Trial I: The Outskirts\nSurvive";
                    case TrialPhase.Window1: return "The gates of the city open\n" + why1 + " Enter a tunnel before they close!";
                    case TrialPhase.Transit1: return "The gates are sealed\nThe city awaits beyond the passage.";
                    case TrialPhase.Trial2: return "Trial II: The City\nSurvive";
                    case TrialPhase.Window2: return "The colosseum opens\n" + why1 + " Enter a tunnel before the gates close!";
                    case TrialPhase.Transit2: return "The gates are sealed\nThe arena awaits beyond the passage.";
                    case TrialPhase.Trial3:
                        return _soloRun.Value && BossFight.Available
                            ? "Trial III: The Colosseum\nSlay the Minotaur"
                            : "Trial III: The Colosseum\nLast one standing";
                    default: return string.Empty;
                }
            }
        }

        /// <summary>Which trial (1 to 3) the match is in or heading to, or 0 between matches.</summary>
        public int TrialNumber
        {
            get
            {
                switch (Phase)
                {
                    case TrialPhase.Trial1:
                    case TrialPhase.Window1:
                    case TrialPhase.Transit1:
                        return 1;
                    case TrialPhase.Trial2:
                    case TrialPhase.Window2:
                    case TrialPhase.Transit2:
                    case TrialPhase.Countdown2:
                        return 2;
                    case TrialPhase.Trial3:
                    case TrialPhase.Countdown3:
                        return 3;
                    default:
                        return 0;
                }
            }
        }

        /// <summary>The short step name in the status panel: what kind of moment this is.</summary>
        public string StepLabel
        {
            get
            {
                switch (Phase)
                {
                    case TrialPhase.Trial1:
                    case TrialPhase.Trial2:
                    case TrialPhase.Trial3:
                        return "FIGHT";
                    case TrialPhase.Window1:
                    case TrialPhase.Window2:
                        return "GATES OPEN";
                    case TrialPhase.Transit1:
                    case TrialPhase.Transit2:
                        return "THE PASSAGE";
                    case TrialPhase.Countdown2:
                    case TrialPhase.Countdown3:
                        return "GET READY";
                    default:
                        return string.Empty;
                }
            }
        }

        /// <summary>What the clock counts down to, in a few words, or empty when there is no clock.</summary>
        public string ClockLabel
        {
            get
            {
                if (!HasClock)
                {
                    return Phase == TrialPhase.Transit1 || Phase == TrialPhase.Transit2 ? "way opening..." : string.Empty;
                }

                switch (Phase)
                {
                    case TrialPhase.Trial1:
                    case TrialPhase.Trial2:
                        return "trial ends in";
                    case TrialPhase.Trial3:
                        return _soloRun.Value ? "survive" : _shrinkStart.Value > 0.0 ? "arena fully closed in" : "arena shrinks in";
                    case TrialPhase.Window1:
                    case TrialPhase.Window2:
                        return "gates close in";
                    case TrialPhase.Transit1:
                    case TrialPhase.Transit2:
                        return "tunnel closes in";
                    case TrialPhase.Countdown2:
                    case TrialPhase.Countdown3:
                        return "starts in";
                    default:
                        return string.Empty;
                }
            }
        }

        /// <summary>True while nobody can be hurt (windows, tunnels, countdowns). Works on every computer.</summary>
        public bool IsPeaceful => Phase == TrialPhase.Window1 || Phase == TrialPhase.Window2 ||
            Phase == TrialPhase.Transit1 || Phase == TrialPhase.Transit2 || IsCountdown;

        /// <summary>True in the short wait before a trial, when the big countdown shows.</summary>
        public bool IsCountdown => Phase == TrialPhase.Countdown2 || Phase == TrialPhase.Countdown3;

        /// <summary>The big "Your next trial begins in 3..." line, or empty.</summary>
        public string CountdownText => IsCountdown ? $"Your next trial begins in {Mathf.Max(1, Mathf.CeilToInt(Remaining))}..." : string.Empty;

        /// <summary>Players left that would end this trial early, or 0 when only the clock ends it.</summary>
        public int EndsAtPlayersLeft => _endAt.Value;

        /// <summary>
        /// What the person at this screen should do next, one short line. Works on every computer: it reads the
        /// phase, the clock and where the local player stands.
        /// </summary>
        public string Instruction(PlayerIdentity local)
        {
            if (local == null || Phase == TrialPhase.Inactive)
            {
                return string.Empty;
            }

            if (local.Parts.Health.IsDead)
            {
                return "You have fallen. You are watching the others.";
            }

            TunnelGroup group = CurrentGroup;
            bool inside = false;
            foreach (Tunnel tunnel in Tunnel.All)
            {
                inside |= tunnel.Group == group && tunnel.IsInside(local.transform.position);
            }

            string target = group == TunnelGroup.CityWall ? "the city" : "the colosseum";
            switch (Phase)
            {
                case TrialPhase.Trial1:
                case TrialPhase.Trial2:
                    return _endAt.Value > 0
                        ? $"Survive and gather loot. The gates open when {_endAt.Value} are left or the clock runs out."
                        : "Survive and gather loot. The gates open when the clock runs out.";
                case TrialPhase.Window1:
                case TrialPhase.Window2:
                    return inside
                        ? "You are in. Walk on to the hall and wait for the others."
                        : $"Get into a tunnel before the gates close, or the gods strike you down. It leads to {target}.";
                case TrialPhase.Transit1:
                case TrialPhase.Transit2:
                    return !_exitsOpen && !HasClock
                        ? "The gates are sealed. Wait in the tunnel: the way ahead is opening."
                        : inside
                            ? "The way is open. Shop at the merchant, then walk out. You are pushed out when time ends."
                            : "Wait for the others to come out. The next trial starts soon.";
                case TrialPhase.Countdown2:
                case TrialPhase.Countdown3:
                    return "Get ready. Fighting starts when the countdown ends.";
                case TrialPhase.Trial3:
                    if (_soloRun.Value && BossFight.Available)
                    {
                        return "Slay the Minotaur. Read the warnings on the floor; strike in its openings.";
                    }

                    if (IsOutsideArena(local.transform.position))
                    {
                        return "Get inside the ring! The gods' fire burns everyone outside it.";
                    }

                    return ArenaClosing
                        ? "The arena is closing in. Stay inside the ring. Last one standing wins."
                        : "Last one standing wins. The arena starts to shrink when the clock runs out.";
                default:
                    return string.Empty;
            }
        }

        /// <summary>Host only: bots should be heading for (or walking through) a tunnel.</summary>
        public bool WantsTunnel => Phase == TrialPhase.Window1 || Phase == TrialPhase.Transit1 ||
            Phase == TrialPhase.Window2 || Phase == TrialPhase.Transit2;

        public TunnelGroup CurrentGroup => Phase == TrialPhase.Window2 || Phase == TrialPhase.Transit2
            ? TunnelGroup.Colosseum : TunnelGroup.CityWall;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            _match = GetComponent<MatchManager>();
            if (GetComponent<TrialHud>() == null)
            {
                gameObject.AddComponent<TrialHud>();
            }

            if (GetComponent<SurvivalGame.UI.BossHealthBar>() == null)
            {
                gameObject.AddComponent<SurvivalGame.UI.BossHealthBar>();
            }

            if (GetComponent<SectionBarrier>() == null)
            {
                gameObject.AddComponent<SectionBarrier>();
            }

            if (GetComponent<ArenaRing>() == null)
            {
                gameObject.AddComponent<ArenaRing>();
            }
        }

        /// <summary>
        /// True on the island map (TestMap: it has a <see cref="WorldLayout"/>). Elsewhere (the Sandbox training yard)
        /// no trial scenes are loaded and no trials run: loading the Outskirts there put whole towns floating in the
        /// sky, because the island's terrain lives in TestMap.
        /// </summary>
        public bool IsIslandMap { get; private set; }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            IsIslandMap = FindAnyObjectByType<WorldLayout>() != null;
            _phase.OnValueChanged += HandlePhaseChanged;
            _sectionStart.OnValueChanged += HandleSectionChanged;
            _sectionCount.OnValueChanged += HandleSectionChanged;
            ApplySections();
            if (IsServer)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted += HandleLoaded;
                NetworkManager.SceneManager.OnUnloadEventCompleted += HandleUnloaded;
                _handlersAdded = true;
                _phase.Value = (byte)TrialPhase.Inactive;
                PrepareWorld(_match.PlaceAllForLobby);
            }

            PhaseChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            _phase.OnValueChanged -= HandlePhaseChanged;
            _sectionStart.OnValueChanged -= HandleSectionChanged;
            _sectionCount.OnValueChanged -= HandleSectionChanged;
            MapSections.Clear();
            if (_handlersAdded && NetworkManager != null && NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= HandleLoaded;
                NetworkManager.SceneManager.OnUnloadEventCompleted -= HandleUnloaded;
            }

            _handlersAdded = false;
            StopAllCoroutines();
            _busy = false;
            _cityLoading = false;
            Application.backgroundLoadingPriority = ThreadPriority.Normal;
            BotBody.AreaMask = NavMesh.AllAreas;
            Health.DamageEnabled = true;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandlePhaseChanged(byte previous, byte current)
        {
            // While Trial 1 is on and its window is open, scenes that load in the background are integrated a little each
            // frame (so the City's arrival is not one long freeze); everywhere else loads run at full speed.
            TrialPhase now = (TrialPhase)current;
            Application.backgroundLoadingPriority = now == TrialPhase.Trial1 || now == TrialPhase.Window1
                ? ThreadPriority.Low : ThreadPriority.Normal;
            PhaseChanged?.Invoke();
        }

        private void HandleSectionChanged(byte previous, byte current)
        {
            ApplySections();
        }

        private void ApplySections()
        {
            MapSections.Set(_sectionStart.Value, _sectionCount.Value);
        }

        // ---------- Map sections ----------

        /// <summary>
        /// Host only, at the start of a round: picks a random run of neighbouring sections, as many as there are
        /// characters (at least 2, so a solo player gets 2; the developer panel can force a number). Everyone is told.
        /// </summary>
        public void ServerAssignSections(int characters)
        {
            if (!IsServer)
            {
                return;
            }

            int count = MapSections.ForcedCount > 0 ? MapSections.ForcedCount : characters;
            count = Mathf.Clamp(count, 2, MapSections.Total);
            if (!IsIslandMap)
            {
                // The training yard has no sections: everything stays open (and no mist walls appear in the sky).
                count = MapSections.Total;
            }

            _sectionStart.Value = (byte)UnityEngine.Random.Range(0, MapSections.Total);
            _sectionCount.Value = (byte)count;
            MapSections.SetSpawnShift(UnityEngine.Random.Range(0, count));
            ApplySections();
        }

        /// <summary>Host only: no round, the whole island is open (lobby).</summary>
        public void ServerClearSections()
        {
            if (!IsServer)
            {
                return;
            }

            _sectionCount.Value = 0;
            ApplySections();
        }

        // ---------- Starting and stopping ----------

        /// <summary>
        /// Host only: gets the world ready for a new round (City gone, Outskirts loaded, tunnels looping),
        /// then calls back.
        /// </summary>
        public void PrepareWorld(Action done)
        {
            if (!IsServer || _busy)
            {
                return;
            }

            StartCoroutine(PrepareRoutine(done));
        }

        private IEnumerator PrepareRoutine(Action done)
        {
            _busy = true;
            _phase.Value = (byte)TrialPhase.Inactive;
            _phaseEnd.Value = 0.0;
            _soloWon = false;
            if (SkyClock.Instance != null)
            {
                SkyClock.Instance.ServerReset();
            }
            MobSpawner.Paused = false;
            if (!IsIslandMap)
            {
                _busy = false;
                done?.Invoke();
                yield break;
            }

            yield return UnloadScene(_cityScene);
            bool firstLoad = !SceneManager.GetSceneByName(_outskirtsScene).isLoaded;
            yield return LoadScene(_outskirtsScene);

            ResetTunnels(TunnelGroup.CityWall, TunnelMode.Loop);
            if (firstLoad)
            {
                // The scene's own armories and chests are new.
                Armory.RestockAll();
                MaterialSpawner.RestockScene(_outskirtsScene);
            }

            _busy = false;
            done?.Invoke();
        }

        /// <summary>Host only: the trials begin (the round has just started).</summary>
        public void BeginTrials()
        {
            if (!IsServer)
            {
                return;
            }

            _soloWon = false;
            if (!IsIslandMap)
            {
                return;
            }

            _cityReady = false;
            _exitsOpen = false;
            _soloRun.Value = _match.IsSolo;
            _runKills.Value = 0;
            _runTrial.Value = 1;
            _runDuration.Value = 0f;
            _runStartTime = Time.time;
            BossFight.Reset();
            ResetTunnels(TunnelGroup.CityWall, TunnelMode.Loop);
            if (_jumpTo >= 2)
            {
                int trial = _jumpTo;
                _jumpTo = 0;
                StartCoroutine(JumpRoutine(trial));
                return;
            }

            if (SkyClock.Instance != null)
            {
                SkyClock.Instance.ServerPlanMatch(SecondsToFinale(1));
            }

            SetPhase(TrialPhase.Trial1, _trial1Seconds);
            SurvivalGame.Magic.SigilPlacer.OnTrialStart(1);
        }

        /// <summary>Host only: the round is over; the clock stops.</summary>
        public void EndTrials()
        {
            if (!IsServer)
            {
                return;
            }

            if (_soloRun.Value)
            {
                _runDuration.Value = Time.time - _runStartTime;
            }

            _phase.Value = (byte)TrialPhase.Inactive;
            _phaseEnd.Value = 0.0;
            MobSpawner.Paused = true;
        }

        private void SetPhase(TrialPhase phase, float seconds)
        {
            if (phase == TrialPhase.Trial1 || phase == TrialPhase.Trial2)
            {
                ArmEarlyEnd(phase);
            }
            else
            {
                _endAt.Value = 0;
            }

            if (_soloRun.Value)
            {
                int number = phase == TrialPhase.Trial3 ? 3 : phase == TrialPhase.Trial2 ? 2 : phase == TrialPhase.Trial1 ? 1 : 0;
                if (number > _runTrial.Value)
                {
                    _runTrial.Value = (byte)number;
                }
            }

            _entered.Clear();
            _shrinkStart.Value = 0.0;
            _phaseEnd.Value = seconds > 0f ? NetworkManager.ServerTime.Time + seconds * _durationScale : 0.0;
            _phase.Value = (byte)phase;
        }

        // Works out how many players left ends this trial early. Not in a solo match, and not if no one could die first.
        private void ArmEarlyEnd(TrialPhase phase)
        {
            _trialStartAlive = _match.LivingContestants().Count;
            int threshold = 0;
            if (!_match.IsSolo)
            {
                threshold = phase == TrialPhase.Trial1
                    ? Mathf.Max(2, Mathf.RoundToInt(_match.ContestantCount * _trial1RemainingShare + 0.0001f))
                    : _trial2PlayersLeft;
            }

            _endAt.Value = (byte)(threshold > 0 && threshold < _trialStartAlive ? threshold : 0);
        }

        // ---------- The clock ----------

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            // A paused solo game: every deadline waits (they are kept in network time, which never stops).
            float paused = GamePause.PausedDelta;
            if (paused > 0f)
            {
                if (HasClock)
                {
                    _phaseEnd.Value += paused;
                }

                if (_shrinkStart.Value > 0.0)
                {
                    _shrinkStart.Value += paused;
                }

                _sealedAt += paused;
                return;
            }

            UpdateBotAreas();
            UpdateDamage();
            if (_frozen && HasClock)
            {
                _phaseEnd.Value += Time.deltaTime;
            }

            if (_busy || _match.State != MatchState.Playing)
            {
                return;
            }

            double now = NetworkManager.ServerTime.Time;
            switch (Phase)
            {
                case TrialPhase.Trial1:
                    if (now >= _phaseEnd.Value || FewEnoughLeft())
                    {
                        OpenWindow(TunnelGroup.CityWall, TrialPhase.Window1, now < _phaseEnd.Value);
                    }

                    break;
                case TrialPhase.Trial2:
                    if (now >= _phaseEnd.Value || FewEnoughLeft())
                    {
                        OpenWindow(TunnelGroup.Colosseum, TrialPhase.Window2, now < _phaseEnd.Value);
                    }

                    break;
                case TrialPhase.Window1:
                case TrialPhase.Window2:
                    KeepInside(CurrentGroup);
                    if (now >= _phaseEnd.Value || EveryoneInside(CurrentGroup))
                    {
                        CloseWindow(CurrentGroup);
                    }

                    break;
                case TrialPhase.Transit1:
                case TrialPhase.Transit2:
                    UpdateTransit(now);
                    break;
                case TrialPhase.Countdown2:
                case TrialPhase.Countdown3:
                    if (now >= _phaseEnd.Value)
                    {
                        StartTrial(Phase == TrialPhase.Countdown2 ? TrialPhase.Trial2 : TrialPhase.Trial3);
                    }

                    break;
                case TrialPhase.Trial3:
                    // Solo: beat the Minotaur (or, if there is no boss prefab, last out the clock).
                    if (_match.IsSolo && (BossFight.Available ? BossFight.IsDefeated : now >= _phaseEnd.Value))
                    {
                        _soloWon = true;
                    }
                    else if (!_match.IsSolo)
                    {
                        UpdateClosingArena(now);
                    }

                    break;
            }
        }

        // Trial 3 with others: when the clock runs out the ring starts to close; anyone outside it burns.
        private void UpdateClosingArena(double now)
        {
            if (_shrinkStart.Value <= 0.0)
            {
                if (HasClock && now >= _phaseEnd.Value)
                {
                    _shrinkDuration.Value = _shrinkSeconds * _durationScale;
                    _shrinkStart.Value = now;
                    _phaseEnd.Value = now + _shrinkDuration.Value;
                }

                return;
            }

            if (HasClock && now >= _phaseEnd.Value)
            {
                // Fully closed: no more clock, the ring stays at its smallest.
                _phaseEnd.Value = 0.0;
            }

            if (Time.time < _nextRingDamage)
            {
                return;
            }

            _nextRingDamage = Time.time + 1f;
            float radius = ArenaRadius;
            foreach (PlayerIdentity player in _match.LivingContestants())
            {
                Vector3 p = player.transform.position;
                if (new Vector2(p.x, p.z).magnitude > radius + 0.5f)
                {
                    player.Parts.Health.ApplyDamage(_ringDamagePerSecond);
                }
            }
        }

        // Nobody can be hurt (and mobs do not attack) while the entry windows, tunnels and countdowns last.
        private void UpdateDamage()
        {
            bool peace;
            switch (Phase)
            {
                case TrialPhase.Window1:
                case TrialPhase.Transit1:
                case TrialPhase.Window2:
                case TrialPhase.Transit2:
                case TrialPhase.Countdown2:
                case TrialPhase.Countdown3:
                    peace = true;
                    break;
                default:
                    peace = false;
                    break;
            }

            Health.DamageEnabled = !peace;
        }

        private bool FewEnoughLeft()
        {
            if (_endAt.Value == 0)
            {
                return false;
            }

            int living = _match.LivingContestants().Count;
            return living >= 2 && living <= _endAt.Value && living < _trialStartAlive;
        }

        // Tunnels are one-way: whoever has gone in cannot walk back out of the entrance.
        private void KeepInside(TunnelGroup group)
        {
            foreach (PlayerIdentity player in _match.LivingContestants())
            {
                Tunnel inside = TunnelContaining(group, player.transform.position);
                if (inside != null)
                {
                    _entered[player] = inside;
                }
                else if (_entered.TryGetValue(player, out Tunnel was) && was != null)
                {
                    player.GetComponent<PlayerRespawn>().Relocate(was.transform.TransformPoint(0f, 0f, 9f),
                        was.transform.rotation);
                }
            }
        }

        // Bots stay out of looping tunnels: their routes may not cross the tunnel floor while any tunnel loops.
        private static void UpdateBotAreas()
        {
            bool anyLoop = false;
            foreach (Tunnel tunnel in Tunnel.All)
            {
                anyLoop |= tunnel.Mode == TunnelMode.Loop;
            }

            BotBody.AreaMask = anyLoop ? NavMesh.AllAreas & ~(1 << TunnelArea) : NavMesh.AllAreas;
        }

        private void OpenWindow(TunnelGroup group, TrialPhase phase, bool endedEarly)
        {
            _endedEarly.Value = endedEarly;

            // Those still standing are paid for getting through the trial.
            foreach (PlayerIdentity survivor in _match.LivingContestants())
            {
                SurvivalGame.Economy.PlayerCredits credits = survivor.GetComponent<SurvivalGame.Economy.PlayerCredits>();
                if (credits != null)
                {
                    credits.ServerAdd(SurvivalGame.Economy.CreditRewards.TrialSurvived, "Survived");
                }
            }

            SetGroupMode(group, TunnelMode.Open);
            SetPhase(phase, FairWindowSeconds(group));
            if (group == TunnelGroup.CityWall && !_cityLoading)
            {
                // The city is hidden behind its wall, so it can arrive while the gates stand open: the load then spreads
                // over the window instead of freezing the game when someone walks into a tunnel.
                StartCoroutine(PreloadCity());
            }
        }

        private bool _cityLoading;

        private IEnumerator PreloadCity()
        {
            _cityLoading = true;
            yield return LoadScene(_cityScene);
            MaterialSpawner.RestockScene(_cityScene);
            _cityLoading = false;
        }

        // The normal window, or longer if someone is too far from every entrance to make it at a run.
        private float FairWindowSeconds(TunnelGroup group)
        {
            float farthest = 0f;
            foreach (PlayerIdentity player in _match.LivingContestants())
            {
                Tunnel nearest = Tunnel.Nearest(group, player.transform.position);
                if (nearest != null)
                {
                    farthest = Mathf.Max(farthest, (nearest.MouthPoint - player.transform.position).magnitude);
                }
            }

            float needed = farthest * _windowDetour / _windowRunSpeed + _windowSpareSeconds;
            float normal = _windowSeconds * _durationScale;
            float seconds = Mathf.Min(Mathf.Max(normal, needed), _windowMaxSeconds);

            // SetPhase multiplies by the timer scale again, so undo it.
            return seconds / Mathf.Max(0.01f, _durationScale);
        }

        private void CloseWindow(TunnelGroup group)
        {
            foreach (PlayerIdentity player in _match.LivingContestants())
            {
                if (!InsideAny(group, player.transform.position))
                {
                    SmiteEffectRpc(player.transform.position);
                    _match.Smite(player);
                }
            }

            // Nothing is left outside, so what lay there goes.
            MatchManager.ClearPickups();
            MatchManager.DespawnMobs();
            MobSpawner.Paused = true;
            if (MobSpawnManager.Instance != null)
            {
                MobSpawnManager.Instance.Restart();
            }

            SetGroupMode(group, TunnelMode.Locked);
            _sealedAt = NetworkManager.ServerTime.Time;
            _exitsOpen = false;
            _cityReady = group != TunnelGroup.CityWall;
            if (group == TunnelGroup.CityWall)
            {
                StartCoroutine(SwapWorldRoutine());
            }

            // No clock until the far exits open; then the tunnel timer starts.
            SetPhase(group == TunnelGroup.CityWall ? TrialPhase.Transit1 : TrialPhase.Transit2, 0f);
        }

        // The entrances are sealed: the city loads and the Outskirts go.
        private IEnumerator SwapWorldRoutine()
        {
            _busy = true;
            while (_cityLoading)
            {
                yield return null;
            }

            if (!SceneManager.GetSceneByName(_cityScene).isLoaded)
            {
                yield return LoadScene(_cityScene);
                MaterialSpawner.RestockScene(_cityScene);
            }

            // The Outskirts stay until everyone is out of the tunnels (FinishTransit): unloading them is a freeze, and it
            // used to land right as someone walked in.
            _cityReady = true;
            _busy = false;
        }

        private void UpdateTransit(double now)
        {
            TunnelGroup group = CurrentGroup;
            if (!_exitsOpen)
            {
                if (_cityReady && now >= _sealedAt + _minTunnelSeconds * _durationScale)
                {
                    SetGroupMode(group, TunnelMode.Through);
                    _exitsOpen = true;
                    _phaseEnd.Value = now + _tunnelLimitSeconds * _durationScale;
                }

                return;
            }

            bool timeUp = now >= _phaseEnd.Value;
            bool anyInside = false;
            foreach (PlayerIdentity player in _match.LivingContestants())
            {
                Tunnel tunnel = TunnelContaining(group, player.transform.position);
                if (tunnel == null)
                {
                    continue;
                }

                if (timeUp)
                {
                    // Out they go.
                    player.GetComponent<PlayerRespawn>().Relocate(tunnel.ExitOutside, tunnel.ExitFacing);
                }
                else
                {
                    anyInside = true;
                }
            }

            if (!anyInside)
            {
                FinishTransit();
            }
        }

        // Everyone is out of the tunnels: the short countdown, still at peace.
        private void FinishTransit()
        {
            MatchManager.DespawnMobs();
            MobSpawner.Paused = true;
            if (Phase == TrialPhase.Transit1)
            {
                // The way back is shut for good.
                SetGroupMode(TunnelGroup.CityWall, TunnelMode.Locked);
                ResetTunnels(TunnelGroup.Colosseum, TunnelMode.Loop);
                SetPhase(TrialPhase.Countdown2, _startCountdownSeconds);
                if (SceneManager.GetSceneByName(_outskirtsScene).isLoaded)
                {
                    StartCoroutine(UnloadScene(_outskirtsScene));
                }
            }
            else
            {
                SetPhase(TrialPhase.Countdown3, _startCountdownSeconds);
            }
        }

        // The countdown is over: damage and mobs come back.
        private void StartTrial(TrialPhase trial)
        {
            MatchManager.DespawnMobs();
            MobSpawner.Paused = false;
            if (MobSpawnManager.Instance != null)
            {
                MobSpawnManager.Instance.Restart();
            }

            SurvivalGame.Magic.PlayerMagic.ServerAddFavorToAll(1);
            SurvivalGame.Magic.SigilPlacer.OnTrialStart(trial == TrialPhase.Trial2 ? 2 : 3);
            bool soloBoss = trial == TrialPhase.Trial3 && _match.IsSolo && BossFight.Available;
            SetPhase(trial, trial == TrialPhase.Trial2 ? _trial2Seconds : soloBoss ? 0f : _match.IsSolo ? _soloWinSeconds : _shrinkAfterSeconds);
            if (soloBoss)
            {
                BossFight.Begin();
            }

            UpdateSky(trial);
        }

        // The sky: the final trial gets its sunrise or sunset, Trial 2 gets a storm (Zeus's altar needs one).
        private void UpdateSky(TrialPhase trial)
        {
            SkyClock sky = SkyClock.Instance;
            if (sky == null)
            {
                return;
            }

            if (trial == TrialPhase.Trial2)
            {
                sky.ServerAim(SecondsToFinale(2));
                float length = _trial2Seconds * _durationScale;
                sky.ServerStorm(UnityEngine.Random.Range(Mathf.Min(45f, length * 0.2f), Mathf.Max(50f, length * 0.45f)), _stormSeconds);
            }
            else if (trial == TrialPhase.Trial3)
            {
                sky.ServerClearStorm();
                sky.ServerAimFinale(_match.IsSolo);
            }
        }

        // About how long from the start of this trial until the final one begins, plus its lead-in.
        private float SecondsToFinale(int fromTrial)
        {
            float between = _windowSeconds + 50f + _startCountdownSeconds;
            float seconds = fromTrial <= 1
                ? (_trial1Seconds + _trial2Seconds) * _durationScale + between * 2f
                : _trial2Seconds * _durationScale + between;
            return seconds + 120f;
        }

        /// <summary>Host only (dev panel): start the Trial 2 storm now, wherever the match is.</summary>
        public void DevStorm(bool on)
        {
            if (IsServer && SkyClock.Instance != null)
            {
                if (on)
                {
                    SkyClock.Instance.ServerStorm(0f, _stormSeconds);
                }
                else
                {
                    SkyClock.Instance.ServerClearStorm();
                }
            }
        }

        // ---------- Testing (the developer panel calls these; host only) ----------

        /// <summary>Multiplies every timer that starts from now on. 0.25 makes them four times shorter.</summary>
        public float DurationScale
        {
            get => _durationScale;
            set => _durationScale = Mathf.Clamp(value, 0.02f, 10f);
        }

        /// <summary>The clock stops while this is true.</summary>
        public bool Frozen
        {
            get => _frozen;
            set => _frozen = value;
        }

        /// <summary>
        /// Starts a new match straight at a trial (1, 2 or 3). From a running match it first goes back to the lobby.
        /// Trials 2 and 3 load the City, take the Outskirts away and put everyone alive in that area.
        /// </summary>
        public void DevStartAt(int trial)
        {
            if (IsServer && !_busy && IsIslandMap)
            {
                StartCoroutine(DevStartRoutine(Mathf.Clamp(trial, 1, 3)));
            }
        }

        private IEnumerator DevStartRoutine(int trial)
        {
            if (_match.State == MatchState.Playing || _match.State == MatchState.Countdown)
            {
                _match.ReturnToLobby();
                while (_busy || _match.State != MatchState.Lobby)
                {
                    yield return null;
                }
            }

            _jumpTo = trial;
            _match.StartRound();
        }

        /// <summary>Trial 3 with others: start closing the ring now instead of waiting for the clock.</summary>
        public void DevCloseArena()
        {
            if (IsServer && Phase == TrialPhase.Trial3 && !_match.IsSolo && _shrinkStart.Value <= 0.0)
            {
                _phaseEnd.Value = NetworkManager.ServerTime.Time;
            }
        }

        /// <summary>Ends whatever the match is doing now and moves on to the next step, as if its condition had been met.</summary>
        public void DevForceEnd()
        {
            if (!IsServer || _busy || _match.State != MatchState.Playing)
            {
                return;
            }

            switch (Phase)
            {
                case TrialPhase.Trial1:
                    OpenWindow(TunnelGroup.CityWall, TrialPhase.Window1, true);
                    break;
                case TrialPhase.Trial2:
                    OpenWindow(TunnelGroup.Colosseum, TrialPhase.Window2, true);
                    break;
                case TrialPhase.Window1:
                case TrialPhase.Window2:
                    CloseWindow(CurrentGroup);
                    break;
                default:
                    DevSkipTimer();
                    break;
            }
        }

        /// <summary>Makes the clock of this phase run out right now.</summary>
        public void DevSkipTimer()
        {
            if (IsServer && HasClock)
            {
                _phaseEnd.Value = NetworkManager.ServerTime.Time - 0.01;
            }
            else if (IsServer && (Phase == TrialPhase.Transit1 || Phase == TrialPhase.Transit2))
            {
                _sealedAt = -1e9;
            }
        }

        private IEnumerator JumpRoutine(int trial)
        {
            _busy = true;
            MobSpawner.Paused = true;
            MatchManager.DespawnMobs();
            yield return LoadScene(_cityScene);
            MaterialSpawner.RestockScene(_cityScene);
            yield return UnloadScene(_outskirtsScene);
            yield return null;

            SetGroupMode(TunnelGroup.CityWall, TunnelMode.Locked);
            ResetTunnels(TunnelGroup.Colosseum, trial == 2 ? TunnelMode.Loop : TunnelMode.Locked);

            TrialStage stage = trial == 2 ? TrialStage.City : TrialStage.Colosseum;
            List<PlayerIdentity> living = _match.LivingContestants();
            for (int i = 0; i < living.Count; i++)
            {
                Vector3 point = PickPoint(stage, living[i].transform.position, living.Count, i);
                Vector3 flat = new Vector3(-point.x, 0f, -point.z);
                living[i].GetComponent<PlayerRespawn>().Relocate(point,
                    flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat) : Quaternion.identity);
            }

            _cityReady = true;
            _exitsOpen = false;
            _busy = false;
            StartTrial(trial == 2 ? TrialPhase.Trial2 : TrialPhase.Trial3);
        }

        // ---------- Tunnels ----------

        private static void ResetTunnels(TunnelGroup group, TunnelMode mode)
        {
            foreach (Tunnel tunnel in Tunnel.All)
            {
                if (tunnel.Group == group)
                {
                    tunnel.ServerSet(UnityEngine.Random.value < 0.5f, mode);
                }
            }
        }

        private static void SetGroupMode(TunnelGroup group, TunnelMode mode)
        {
            foreach (Tunnel tunnel in Tunnel.All)
            {
                if (tunnel.Group == group)
                {
                    tunnel.ServerSetMode(mode);
                }
            }
        }

        private static Tunnel TunnelContaining(TunnelGroup group, Vector3 point)
        {
            foreach (Tunnel tunnel in Tunnel.All)
            {
                if (tunnel.Group == group && tunnel.IsInside(point))
                {
                    return tunnel;
                }
            }

            return null;
        }

        private static bool InsideAny(TunnelGroup group, Vector3 point)
        {
            return TunnelContaining(group, point) != null;
        }

        private bool EveryoneInside(TunnelGroup group)
        {
            foreach (PlayerIdentity player in _match.LivingContestants())
            {
                if (!InsideAny(group, player.transform.position))
                {
                    return false;
                }
            }

            return true;
        }

        // ---------- Where bots may wander ----------

        /// <summary>A walkable point for a roaming bot, inside the area that is in play.</summary>
        public Vector3 PickRoamPoint(Vector3 fallback)
        {
            // Now and then a bot heads for a town or a district in play: that is where the loot and the fights are.
            if (UnityEngine.Random.value < _landmarkRoamChance && TryPickLandmark(Stage, out Vector3 place))
            {
                return place;
            }

            return PickPoint(Stage, fallback, 1, 0);
        }

        private readonly List<Landmark> _roamPlaces = new List<Landmark>();

        private bool TryPickLandmark(TrialStage stage, out Vector3 point)
        {
            point = default;
            if (stage == TrialStage.Colosseum)
            {
                return false;
            }

            _roamPlaces.Clear();
            foreach (Landmark place in Landmark.All)
            {
                bool wanted = stage == TrialStage.Outskirts ? place.Kind == LandmarkKind.Town : place.Kind == LandmarkKind.District;
                if (wanted && (stage != TrialStage.Outskirts || MapSections.IsOpen(place.transform.position)))
                {
                    _roamPlaces.Add(place);
                }
            }

            if (_roamPlaces.Count == 0)
            {
                return false;
            }

            Landmark chosen = _roamPlaces[UnityEngine.Random.Range(0, _roamPlaces.Count)];
            Vector2 offset = UnityEngine.Random.insideUnitCircle * chosen.Radius * 0.5f;
            Vector3 p = chosen.transform.position + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 6f, NavMesh.AllAreas))
            {
                point = hit.position;
                return true;
            }

            return false;
        }

        // A walkable point in a stage; with several players (count > 1) the points are spread round the area.
        private Vector3 PickPoint(TrialStage stage, Vector3 fallback, int count, int index)
        {
            float radius = stage == TrialStage.Outskirts ? _outskirtsRoam :
                stage == TrialStage.City ? _cityRoam : Mathf.Min(_colosseumRoam, ArenaRadius - 6f);

            for (int i = 0; i < 12; i++)
            {
                Vector2 random = UnityEngine.Random.insideUnitCircle * radius;
                if (count > 1)
                {
                    float angle = (index + UnityEngine.Random.value * 0.5f) / count * Mathf.PI * 2f;
                    random = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * UnityEngine.Random.Range(0.4f, 0.9f);
                }

                if (stage == TrialStage.Outskirts && MapSections.Restricted)
                {
                    // Only the open sections: pick the spot straight from them, not by luck.
                    Vector3 open = MapSections.RandomOpenPoint(_cityRadius + 10f, radius - 15f);
                    random = new Vector2(open.x, open.z);
                }

                bool inCity = random.magnitude < _cityRadius;
                if ((stage == TrialStage.Outskirts && inCity) || (stage == TrialStage.City && random.magnitude < 135f))
                {
                    continue;
                }

                if (NavMesh.SamplePosition(new Vector3(random.x, WorldLayout.GroundHeight(new Vector3(random.x, 0f, random.y)), random.y), out NavMeshHit hit, 4f, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }

            return fallback;
        }

        // ---------- Scenes ----------

        private void HandleLoaded(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            _completedLoads.Add(sceneName);
        }

        private void HandleUnloaded(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            _completedUnloads.Add(sceneName);
        }

        private IEnumerator LoadScene(string sceneName)
        {
            if (SceneManager.GetSceneByName(sceneName).isLoaded)
            {
                yield break;
            }

            _completedLoads.Remove(sceneName);
            float began = Time.realtimeSinceStartup;
            SceneEventProgressStatus status;
            while ((status = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive)) ==
                SceneEventProgressStatus.SceneEventInProgress)
            {
                yield return null;
            }

            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogWarning($"Could not load scene {sceneName}: {status}. Is it in Build Settings?");
                yield break;
            }

            float giveUp = Time.time + 30f;
            while (!_completedLoads.Contains(sceneName) && Time.time < giveUp)
            {
                yield return null;
            }

            SurvivalGame.DevTools.Perf.HitchProbe.Load("Load " + sceneName, Time.realtimeSinceStartup - began);
            // New objects made on the host (mobs, pickups) belong in the main scene.
            SceneManager.SetActiveScene(gameObject.scene);
        }

        private IEnumerator UnloadScene(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.isLoaded)
            {
                yield break;
            }

            _completedUnloads.Remove(sceneName);
            SceneEventProgressStatus status;
            while ((status = NetworkManager.SceneManager.UnloadScene(scene)) == SceneEventProgressStatus.SceneEventInProgress)
            {
                yield return null;
            }

            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogWarning($"Could not unload scene {sceneName}: {status}.");
                yield break;
            }

            float giveUp = Time.time + 30f;
            while (!_completedUnloads.Contains(sceneName) && Time.time < giveUp)
            {
                yield return null;
            }
        }

        // ---------- Divine fire (placeholder) ----------

        [Rpc(SendTo.Everyone)]
        private void SmiteEffectRpc(Vector3 position)
        {
            StartCoroutine(FireRoutine(position));
        }

        private static IEnumerator FireRoutine(Vector3 position)
        {
            GameObject column = SurvivalGame.World.Primitives.Create(PrimitiveType.Cylinder);
            Destroy(column.GetComponent<Collider>());
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Renderer renderer = column.GetComponent<Renderer>();
            if (shader != null)
            {
                renderer.material = new Material(shader);
            }

            Color color = new Color(1f, 0.45f, 0.1f, 1f);
            // The strike: a blinding flash, a ring of fire on the ground and a spray of sparks.
            SurvivalGame.Effects.Fx.Flash(position + Vector3.up, new Color(1f, 0.8f, 0.4f) * 1.6f, 7f);
            SurvivalGame.Effects.Fx.Ring(position + Vector3.up * 0.5f, color, 6f, 0.5f);
            SurvivalGame.Effects.Fx.Sparks(position + Vector3.up, Vector3.up, 30, color, 9f, 0.08f);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                if (UnityEngine.Random.value < 0.6f)
                {
                    SurvivalGame.Effects.Fx.Motes(position, 2, color, 1.2f, 3f, 1.2f);
                }

                float k = t / 1.5f;
                float width = Mathf.Lerp(2.5f, 0.2f, k);
                column.transform.position = position + Vector3.up * 15f;
                column.transform.localScale = new Vector3(width, 15f, width);
                renderer.material.color = Color.Lerp(color, new Color(1f, 0.9f, 0.5f), k);
                yield return null;
            }

            SurvivalGame.Effects.Fx.Puff(position + Vector3.up * 0.3f, 8, new Color(0.22f, 0.2f, 0.2f, 0.55f), 1.2f, 1.2f, 1.2f);
            Destroy(column);
        }
    }
}
