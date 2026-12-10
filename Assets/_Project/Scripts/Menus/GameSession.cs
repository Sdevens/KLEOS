using System;
using System.Collections;
using System.Threading.Tasks;
using SurvivalGame.Match;
using SurvivalGame.Networking;
using SurvivalGame.Player;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.Menus
{
    /// <summary>How the current game was started.</summary>
    public enum SessionMode
    {
        None,
        Solo,
        Practice,
        Host,
        Client,
    }

    /// <summary>
    /// Starting and leaving games: solo and practice (a host with nobody else, no internet needed), hosting a
    /// room with a join code, joining one, and getting back to the main menu cleanly. The menus call this
    /// and nothing else touches the network manager's start and stop.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        private const string LoadKey = "session";
        public const string MenuScene = "TestMap";
        public const string PracticeScene = "Sandbox";

        private bool _autoStartSolo;
        private bool _leaving;
        private string _pendingMessage = string.Empty;

        public static GameSession Instance { get; private set; }

        public static SessionMode Mode { get; private set; }

        /// <summary>The code friends type to join. Empty unless hosting through Relay.</summary>
        public static string JoinCode { get; private set; } = string.Empty;

        /// <summary>True for solo and practice: nobody else can be here, so the game may pause.</summary>
        public static bool IsOffline => Mode == SessionMode.Solo || Mode == SessionMode.Practice;

        public static bool InGame => Mode != SessionMode.None;

        /// <summary>A short message for the main menu (why we came back).</summary>
        public static string MenuMessage { get; set; } = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Mode = SessionMode.None;
            JoinCode = string.Empty;
            MenuMessage = string.Empty;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance != null)
            {
                return;
            }

            GameObject holder = new GameObject("Game Session");
            DontDestroyOnLoad(holder);
            holder.AddComponent<GameSession>();
            holder.AddComponent<LoadingOverlay>();
            holder.AddComponent<MainMenuFlow>();
        }

        private void Awake()
        {
            Instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            Hook();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        // ---------- Starting ----------

        /// <summary>One person against the mobs and the Minotaur. Needs no internet.</summary>
        public void StartSolo()
        {
            StartCoroutine(StartOffline(SessionMode.Solo, null));
        }

        /// <summary>
        /// Developer tool: a lobby with no internet, so the lobby screen, ready-up, bots and host controls can
        /// be tried alone. It behaves like a hosted room with no join code.
        /// </summary>
        public void StartOfflineLobby()
        {
            StartCoroutine(StartOffline(SessionMode.Host, null));
        }

        /// <summary>The training yard with dummies.</summary>
        public void StartPractice()
        {
            StartCoroutine(StartOffline(SessionMode.Practice, PracticeScene));
        }

        private IEnumerator StartOffline(SessionMode mode, string scene)
        {
            LoadingOverlay.Instance.Hold(LoadKey, mode == SessionMode.Practice ? "loading.practice" : "loading.match");
            MenuManager.Instance.CloseAll();
            if (scene != null && SceneManager.GetActiveScene().name != scene)
            {
                yield return SceneManager.LoadSceneAsync(scene);
                yield return null;
            }

            yield return MenuBackdrop.UnloadWorld();
            NetworkManager network = NetworkManager.Singleton;
            if (network == null)
            {
                Fail("No network manager in this scene.");
                yield break;
            }

            UnityTransport transport = network.GetComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 7777, "127.0.0.1");
            Mode = mode;
            JoinCode = string.Empty;
            _autoStartSolo = mode == SessionMode.Solo;
            if (!network.StartHost())
            {
                Fail("The game could not be started.");
            }
        }

        /// <summary>Creates a room through Relay. The lobby opens once the host's player has spawned.</summary>
        public async Task<bool> HostAsync(Action<string> onError)
        {
            LoadingOverlay.Instance.Hold(LoadKey, "host.creating");
            try
            {
                await RunRoutine(MenuBackdrop.UnloadWorld());
                RelayConnection relay = FindAnyObjectByType<RelayConnection>();
                Mode = SessionMode.Host;
                JoinCode = await relay.HostAsync();
                GUIUtility.systemCopyBuffer = JoinCode;
                return true;
            }
            catch (TaskCanceledException)
            {
                return false;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Mode = SessionMode.None;
                LoadingOverlay.Instance.Release(LoadKey);
                onError?.Invoke(Loc.F("host.failed", exception.Message));
                return false;
            }
        }

        public async Task<bool> JoinAsync(string code, Action<string> onError)
        {
            LoadingOverlay.Instance.Hold(LoadKey, "join.connecting");
            try
            {
                await RunRoutine(MenuBackdrop.UnloadWorld());
                RelayConnection relay = FindAnyObjectByType<RelayConnection>();
                Mode = SessionMode.Client;
                JoinCode = code;
                await relay.JoinAsync(code);
                return true;
            }
            catch (TaskCanceledException)
            {
                return false;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Mode = SessionMode.None;
                JoinCode = string.Empty;
                LoadingOverlay.Instance.Release(LoadKey);
                onError?.Invoke(Loc.F("join.failed", exception.Message));
                return false;
            }
        }

        // Lets async code wait for a coroutine (the menu's world unloading).
        private Task RunRoutine(IEnumerator routine)
        {
            TaskCompletionSource<bool> done = new TaskCompletionSource<bool>();
            StartCoroutine(Finish(routine, done));
            return done.Task;
        }

        private static IEnumerator Finish(IEnumerator routine, TaskCompletionSource<bool> done)
        {
            yield return routine;
            done.TrySetResult(true);
        }

        private void Fail(string message)
        {
            Mode = SessionMode.None;
            LoadingOverlay.Instance.Release(LoadKey);
            MenuMessage = message;
            MenuManager.Instance.Show<MainMenuScreen>();
        }

        // ---------- Leaving ----------

        /// <summary>Stops the game and returns to the main menu.</summary>
        public void LeaveToMenu(string message = "")
        {
            if (_leaving)
            {
                return;
            }

            StartCoroutine(Leave(message));
        }

        private IEnumerator Leave(string message)
        {
            _leaving = true;
            Time.timeScale = 1f;
            LoadingOverlay.Instance.Hold(LoadKey, "loading.menu");
            MenuManager.Instance.CloseAll();
            yield return null;

            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsListening)
            {
                network.Shutdown();
                float waited = 0f;
                while (network != null && network.ShutdownInProgress && waited < 5f)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            Mode = SessionMode.None;
            JoinCode = string.Empty;
            MenuMessage = message;
            _autoStartSolo = false;
            yield return SceneManager.LoadSceneAsync(MenuScene);
            yield return null;
            _leaving = false;
        }

        // ---------- Events ----------

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !MenuManager.IsGameScene(scene))
            {
                return;
            }

            Hook();
        }

        private void Hook()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network != null)
            {
                network.OnClientStopped -= HandleStopped;
                network.OnTransportFailure -= HandleTransportFailure;
                network.OnServerStarted -= LagSimulator.Apply;
                network.OnClientStarted -= LagSimulator.Apply;
                network.OnClientStopped += HandleStopped;
                network.OnTransportFailure += HandleTransportFailure;
                network.OnServerStarted += LagSimulator.Apply;
                network.OnClientStarted += LagSimulator.Apply;
            }
        }

        private void HandleTransportFailure()
        {
            if (!_leaving && InGame)
            {
                LeaveToMenu(Loc.T("common.disconnected"));
            }
        }

        // Called when a game ends, a join attempt fails or the host goes away.
        private void HandleStopped(bool wasHost)
        {
            if (_leaving)
            {
                return;
            }

            NetworkManager network = NetworkManager.Singleton;
            if (network != null)
            {
                network.OnClientStopped -= HandleStopped;
                network.OnTransportFailure -= HandleTransportFailure;
            }

            if (InGame || LoadingOverlay.IsShowing)
            {
                LeaveToMenu(Loc.T("common.disconnected"));
            }
        }

        private void Update()
        {
            MatchManager match = MatchManager.Instance;
            if (_autoStartSolo && match != null && match.IsSpawned && match.IsServer && match.CanStart &&
                PlayerIdentity.All.Count >= 1)
            {
                _autoStartSolo = false;
                match.StartRound();
            }
        }

        /// <summary>Tells the session a local player now exists, so the loading screen can go.</summary>
        public void NotifyPlayerReady()
        {
            LoadingOverlay.Instance.Release(LoadKey);
        }
    }
}
