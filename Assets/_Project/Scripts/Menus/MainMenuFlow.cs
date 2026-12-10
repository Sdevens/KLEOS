using System.Collections;
using SurvivalGame.CameraRig;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Stats;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// Decides which screen belongs where: the title screen when no game is running, the lobby when a room is
    /// open, the death screen when you fall, the summary when a match ends, the Esc menu in between. All the
    /// "when does this open" rules are in this one file; the screens themselves only know how to draw.
    /// </summary>
    public class MainMenuFlow : MonoBehaviour
    {
        private const float FinishDelay = 2.4f;
        private const float SummaryWait = 3f;

        private LocalPlayer _player;
        private SpectatorCamera _spectator;
        private MatchState _lastState = (MatchState)255;
        private float _stateSince;
        private int _versionAtFinish;
        private bool _postShown;
        private bool _deathShown;
        private float _deadSince;
        private bool _menuWasOpen;
        private bool _paused;
        private float _savedScale = 1f;

        private InputAction _journalKey;
        private InputAction _mapKey;
        private GameObject _hintRoot;
        private Text _hintText;

        private void Start()
        {
            MenuManager.EscapeWithNothingOpen += HandleEscape;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            LocalPlayer.Spawned += HandleSpawned;
            LocalPlayer.Despawned += HandleDespawned;
            BuildHint();
            if (MenuManager.IsGameScene(SceneManager.GetActiveScene()) && !GameSession.InGame)
            {
                ShowMainMenu();
            }
        }

        private void OnDestroy()
        {
            MenuManager.EscapeWithNothingOpen -= HandleEscape;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            LocalPlayer.Spawned -= HandleSpawned;
            LocalPlayer.Despawned -= HandleDespawned;
        }

        // ---------- Title screen ----------

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && MenuManager.IsGameScene(scene) && !GameSession.InGame)
            {
                StartCoroutine(ShowMainMenuNextFrame());
            }
        }

        private IEnumerator ShowMainMenuNextFrame()
        {
            yield return null;
            if (!GameSession.InGame)
            {
                ShowMainMenu();
            }
        }

        private void ShowMainMenu()
        {
            _player = null;
            _lastState = (MatchState)255;
            _postShown = false;
            _deathShown = false;
            MatchReport.Clear();
            MenuBackdrop.SetActive(true);
            MenuManager.Instance.Show<MainMenuScreen>();
            LoadingOverlay.Instance.Release("session");
        }

        // ---------- A game starts and stops ----------

        private void HandleSpawned(LocalPlayer player)
        {
            _player = player;
            _spectator = FindAnyObjectByType<SpectatorCamera>();
            _lastState = (MatchState)255;
            _postShown = false;
            _deathShown = false;
            MenuBackdrop.SetActive(false);
            MenuManager.Instance.CloseAll();
            GameSession.Instance.NotifyPlayerReady();
        }

        private void HandleDespawned()
        {
            _player = null;
            SetHint(false);
        }

        // ---------- Esc in a match ----------

        private void HandleEscape()
        {
            if (_player == null || LoadingOverlay.IsShowing || _menuWasOpen || _player.Look.IsMenuOpen)
            {
                return;
            }

            MatchManager match = MatchManager.Instance;
            if (match == null || !match.IsSpawned)
            {
                return;
            }

            MenuManager.Instance.Push<PauseScreen>();
        }

        private void LateUpdate()
        {
            _menuWasOpen = _player != null && _player.Look != null && _player.Look.IsMenuOpen;
        }

        // ---------- Every frame ----------

        private void Update()
        {
            UpdatePause();

            MatchManager match = MatchManager.Instance;
            if (_player == null || match == null || !match.IsSpawned)
            {
                SetHint(false);
                return;
            }

            MenuManager menus = MenuManager.Instance;
            if (match.State != _lastState)
            {
                _lastState = match.State;
                _stateSince = Time.unscaledTime;
                OnStateChanged(match, menus);
            }

            switch (match.State)
            {
                case MatchState.Lobby:
                    OpenLobbyWithKey(menus);
                    break;
                case MatchState.Playing:
                    UpdateDeath(match, menus);
                    break;
                case MatchState.Finished:
                    UpdateFinished(menus);
                    break;
            }

            UpdateGameKeys(match, menus);
            UpdateHint(match, menus);
        }

        // ---------- J journal, M map ----------

        private static InputAction FindKey(string name)
        {
            InputAction action = GameSettings.Actions != null ? GameSettings.Actions.FindAction("Player/" + name) : null;
            action?.Enable();
            return action;
        }

        /// <summary>The map key (M by default), shared with the lobby (it reopens the lobby screen there).</summary>
        private bool MapPressed()
        {
            _mapKey ??= FindKey("Map");
            return _mapKey != null && _mapKey.WasPressedThisFrame() && !KeybindRow.IsBusy;
        }

        private void UpdateGameKeys(MatchManager match, MenuManager menus)
        {
            _journalKey ??= FindKey("Journal");
            if (menus.IsOpen || _menuWasOpen || _player.Look.IsMenuOpen || LoadingOverlay.IsShowing ||
                SurvivalGame.UI.InventoryPanel.IsShown || SurvivalGame.Economy.MerchantUi.IsShown)
            {
                return;
            }

            if (_journalKey != null && _journalKey.WasPressedThisFrame() && !KeybindRow.IsBusy)
            {
                menus.Push<JournalScreen>();
            }
            else if (MapPressed() && SurvivalGame.Trials.TrialManager.Instance != null &&
                     SurvivalGame.Trials.TrialManager.Instance.IsIslandMap)
            {
                menus.Push<MapScreen>();
            }
        }

        private void OnStateChanged(MatchManager match, MenuManager menus)
        {
            switch (match.State)
            {
                case MatchState.Lobby:
                    _postShown = false;
                    _deathShown = false;
                    MatchReport.ClearDeath();
                    menus.CloseAll();
                    if (GameSession.Mode == SessionMode.Host || GameSession.Mode == SessionMode.Client)
                    {
                        menus.Push<LobbyScreen>();
                    }

                    break;
                case MatchState.Countdown:
                    MatchReport.Clear();
                    _postShown = false;
                    _deathShown = false;
                    menus.CloseAll();
                    break;
                case MatchState.Finished:
                    _versionAtFinish = MatchReport.Version;
                    _postShown = false;
                    break;
            }
        }

        // M brings the lobby screen back when you walked around the armory.
        private void OpenLobbyWithKey(MenuManager menus)
        {
            bool online = GameSession.Mode == SessionMode.Host || GameSession.Mode == SessionMode.Client;
            if (online && !menus.IsOpen && !_player.Look.IsMenuOpen && MapPressed())
            {
                menus.Push<LobbyScreen>();
            }
        }

        private void UpdateDeath(MatchManager match, MenuManager menus)
        {
            bool dead = _player.Health.IsDead;
            if (!dead)
            {
                _deathShown = false;
                _deadSince = 0f;
                MatchReport.ClearDeath();
                return;
            }

            // A one-person run goes straight to the summary; nobody is left to watch.
            if (_deathShown || match.ContestantCount <= 1 || MatchManager.ObserverMode)
            {
                return;
            }

            if (_deadSince <= 0f)
            {
                _deadSince = Time.unscaledTime;
            }

            // Give the host a moment to say who did it.
            if ((MatchReport.HasDeath || Time.unscaledTime - _deadSince > 0.6f) && !menus.IsOpen)
            {
                _deathShown = true;
                menus.Push<DeathScreen>();
            }
        }

        private void UpdateFinished(MenuManager menus)
        {
            float waited = Time.unscaledTime - _stateSince;
            bool tableArrived = MatchReport.Version != _versionAtFinish || waited > FinishDelay + SummaryWait;
            if (!_postShown && waited >= FinishDelay && tableArrived && !MatchManager.ObserverMode)
            {
                _postShown = true;
                menus.CloseAll();
                menus.Push<PostMatchScreen>();
            }
        }

        // ---------- Pausing (offline only) ----------

        private void UpdatePause()
        {
            MenuManager menus = MenuManager.Instance;
            bool wantPause = menus != null && GameSession.IsOffline && menus.IsShown<PauseScreen>();
            if (wantPause && !_paused)
            {
                _paused = true;
                _savedScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                GamePause.IsPaused = true;
            }
            else if (!wantPause && _paused)
            {
                _paused = false;
                Time.timeScale = _savedScale;
                GamePause.IsPaused = false;
            }
        }

        // ---------- The spectating hint ----------

        private void BuildHint()
        {
            GameObject canvasObject = new GameObject("Spectate Hint", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _hintRoot = canvasObject;

            Text watching = UiKit.Label(canvasObject.transform, string.Empty, 36, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            UiKit.Place(watching.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1200f, 50f));
            _hintText = watching;
            Text keys = UiKit.Label(canvasObject.transform, Loc.T("death.hint"), 24, FontStyle.Normal, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Place(keys.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 105f), new Vector2(1200f, 40f));
            _hintRoot.SetActive(false);
        }

        private void UpdateHint(MatchManager match, MenuManager menus)
        {
            bool spectating = match.State == MatchState.Playing && _player.Health.IsDead && !menus.IsOpen &&
                match.ContestantCount > 1;
            SetHint(spectating);
            if (spectating && _spectator != null)
            {
                string name = _spectator.WatchingName;
                _hintText.text = name.Length > 0 ? Loc.F("death.watching", name) : string.Empty;
            }
        }

        private void SetHint(bool shown)
        {
            if (_hintRoot != null && _hintRoot.activeSelf != shown)
            {
                _hintRoot.SetActive(shown);
            }
        }
    }
}
