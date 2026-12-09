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
        [SerializeField, Min(5f)] private float _trial1Seconds = 240f;
        [SerializeField, Min(5f)] private float _trial2Seconds = 180f;
        [Tooltip("How long the entrances stay open after a trial ends.")]
        [SerializeField, Min(5f)] private float _windowSeconds = 60f;
        [Tooltip("The far exits open no sooner than this after the entrances are sealed.")]
        [SerializeField, Min(0f)] private float _minTunnelSeconds = 15f;
        [Tooltip("Anyone still in a tunnel after this long is put out of the far exit.")]
        [SerializeField, Min(10f)] private float _tunnelLimitSeconds = 120f;
        [Tooltip("In a solo match, surviving this long in the colosseum is a win.")]
        [SerializeField, Min(5f)] private float _soloWinSeconds = 120f;

        [Header("Bots")]
        [SerializeField, Min(1f)] private float _outskirtsRoam = 600f;
        [SerializeField, Min(1f)] private float _cityRoam = 365f;
        [SerializeField, Min(1f)] private float _colosseumRoam = 60f;
        [Tooltip("Bots roaming in Trial 1 stay outside this radius (the walled city).")]
        [SerializeField, Min(1f)] private float _cityRadius = 410f;

        private readonly NetworkVariable<byte> _phase = new NetworkVariable<byte>();
        private readonly NetworkVariable<double> _phaseEnd = new NetworkVariable<double>();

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
                        return TrialStage.City;
                    case TrialPhase.Trial3:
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
                    default: return string.Empty;
                }
            }
        }

        /// <summary>The words shown big in the middle of the screen when a phase begins.</summary>
        public string Announcement
        {
            get
            {
                switch (Phase)
                {
                    case TrialPhase.Trial1: return "Trial I: The Outskirts";
                    case TrialPhase.Window1: return "The labyrinth opens.\nFind an entrance.";
                    case TrialPhase.Transit1: return "The gates are sealed.\nThe passage leads on.";
                    case TrialPhase.Trial2: return "Trial II: The City";
                    case TrialPhase.Window2: return "The colosseum opens.\nFind an entrance.";
                    case TrialPhase.Transit2: return "The gates are sealed.\nThe passage leads on.";
                    case TrialPhase.Trial3: return "Trial III: The Colosseum\nLast one standing";
                    default: return string.Empty;
                }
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
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            _phase.OnValueChanged += HandlePhaseChanged;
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
            if (_handlersAdded && NetworkManager != null && NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= HandleLoaded;
                NetworkManager.SceneManager.OnUnloadEventCompleted -= HandleUnloaded;
            }

            _handlersAdded = false;
            StopAllCoroutines();
            _busy = false;
            BotBody.AreaMask = NavMesh.AllAreas;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandlePhaseChanged(byte previous, byte current)
        {
            PhaseChanged?.Invoke();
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
            MobSpawner.Paused = false;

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
            _cityReady = false;
            _exitsOpen = false;
            ResetTunnels(TunnelGroup.CityWall, TunnelMode.Loop);
            SetPhase(TrialPhase.Trial1, _trial1Seconds);
        }

        /// <summary>Host only: the round is over; the clock stops.</summary>
        public void EndTrials()
        {
            if (!IsServer)
            {
                return;
            }

            _phase.Value = (byte)TrialPhase.Inactive;
            _phaseEnd.Value = 0.0;
            MobSpawner.Paused = true;
        }

        private void SetPhase(TrialPhase phase, float seconds)
        {
            _phaseEnd.Value = seconds > 0f ? NetworkManager.ServerTime.Time + seconds : 0.0;
            _phase.Value = (byte)phase;
        }

        // ---------- The clock ----------

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            UpdateBotAreas();
            if (_busy || _match.State != MatchState.Playing)
            {
                return;
            }

            double now = NetworkManager.ServerTime.Time;
            switch (Phase)
            {
                case TrialPhase.Trial1:
                    if (now >= _phaseEnd.Value)
                    {
                        OpenWindow(TunnelGroup.CityWall, TrialPhase.Window1);
                    }

                    break;
                case TrialPhase.Trial2:
                    if (now >= _phaseEnd.Value)
                    {
                        OpenWindow(TunnelGroup.Colosseum, TrialPhase.Window2);
                    }

                    break;
                case TrialPhase.Window1:
                case TrialPhase.Window2:
                    if (now >= _phaseEnd.Value || EveryoneInside(CurrentGroup))
                    {
                        CloseWindow(CurrentGroup);
                    }

                    break;
                case TrialPhase.Transit1:
                case TrialPhase.Transit2:
                    UpdateTransit(now);
                    break;
                case TrialPhase.Trial3:
                    if (_match.IsSolo && now >= _phaseEnd.Value)
                    {
                        _soloWon = true;
                    }

                    break;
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

        private void OpenWindow(TunnelGroup group, TrialPhase phase)
        {
            SetGroupMode(group, TunnelMode.Open);
            SetPhase(phase, _windowSeconds);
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
                StartCoroutine(LoadCityRoutine());
            }

            SetPhase(group == TunnelGroup.CityWall ? TrialPhase.Transit1 : TrialPhase.Transit2, _tunnelLimitSeconds);
        }

        private IEnumerator LoadCityRoutine()
        {
            _busy = true;
            yield return LoadScene(_cityScene);
            MaterialSpawner.RestockScene(_cityScene);
            _cityReady = true;
            _busy = false;
        }

        private void UpdateTransit(double now)
        {
            TunnelGroup group = CurrentGroup;
            bool timeUp = now >= _phaseEnd.Value;
            if (!_exitsOpen && _cityReady && (now >= _sealedAt + _minTunnelSeconds || timeUp))
            {
                SetGroupMode(group, TunnelMode.Through);
                _exitsOpen = true;
            }

            if (!_exitsOpen)
            {
                return;
            }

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

        private void FinishTransit()
        {
            MatchManager.DespawnMobs();
            MobSpawner.Paused = false;
            if (MobSpawnManager.Instance != null)
            {
                MobSpawnManager.Instance.Restart();
            }

            if (Phase == TrialPhase.Transit1)
            {
                // The way back is shut for good.
                SetGroupMode(TunnelGroup.CityWall, TunnelMode.Locked);
                ResetTunnels(TunnelGroup.Colosseum, TunnelMode.Loop);
                SetPhase(TrialPhase.Trial2, _trial2Seconds);
                StartCoroutine(UnloadOutskirtsRoutine());
            }
            else
            {
                SetPhase(TrialPhase.Trial3, _match.IsSolo ? _soloWinSeconds : 0f);
            }
        }

        private IEnumerator UnloadOutskirtsRoutine()
        {
            _busy = true;
            yield return UnloadScene(_outskirtsScene);
            _busy = false;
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
            TrialStage stage = Stage;
            float radius = stage == TrialStage.Outskirts ? _outskirtsRoam :
                stage == TrialStage.City ? _cityRoam : _colosseumRoam;

            for (int i = 0; i < 12; i++)
            {
                Vector2 random = UnityEngine.Random.insideUnitCircle * radius;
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
            GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(column.GetComponent<Collider>());
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Renderer renderer = column.GetComponent<Renderer>();
            if (shader != null)
            {
                renderer.material = new Material(shader);
            }

            Color color = new Color(1f, 0.45f, 0.1f, 1f);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                float k = t / 1.5f;
                float width = Mathf.Lerp(2.5f, 0.2f, k);
                column.transform.position = position + Vector3.up * 15f;
                column.transform.localScale = new Vector3(width, 15f, width);
                renderer.material.color = Color.Lerp(color, new Color(1f, 0.9f, 0.5f), k);
                yield return null;
            }

            Destroy(column);
        }
    }
}
