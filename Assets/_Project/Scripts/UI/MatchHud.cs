using System.Text;
using SurvivalGame.Bots;
using SurvivalGame.CameraRig;
using SurvivalGame.Match;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The room panel (who is here, add bots, start), the countdown, the number still alive and
    /// the winner announcement. Only the host sees the buttons.
    /// </summary>
    public class MatchHud : MonoBehaviour
    {
        [Header("Room panel")]
        [SerializeField] private GameObject _panel;
        [SerializeField] private Text _title;
        [SerializeField] private Text _roster;
        [SerializeField] private Text _hint;
        [SerializeField] private GameObject _hostControls;
        [SerializeField] private Button _difficultyButton;
        [SerializeField] private Text _difficultyLabel;
        [SerializeField] private Button _addButton;
        [SerializeField] private Button _fillButton;
        [SerializeField] private Button _removeButton;
        [SerializeField] private Button _startButton;
        [SerializeField] private Text _startLabel;
        [SerializeField] private Button _lobbyButton;

        [Header("Announcements")]
        [SerializeField] private Text _banner;
        [SerializeField] private Text _status;
        [SerializeField] private SpectatorCamera _spectator;

        [Tooltip("After a round, waits this long before the panel comes back, in seconds.")]
        [SerializeField, Min(0f)] private float _resultsDelay = 1.5f;
        [Tooltip("Seats Fill Seats tops the room up to, counting people.")]
        [SerializeField, Min(2)] private int _fillTo = 4;

        private readonly StringBuilder _text = new StringBuilder();

        private LocalPlayer _player;
        private MatchState _lastState;
        private float _stateStart;
        private bool _isFresh;
        private bool _wantsPanel;
        private bool _isPanelOpen;

        private void Awake()
        {
            _difficultyButton.onClick.AddListener(CycleDifficulty);
            _addButton.onClick.AddListener(AddBot);
            _fillButton.onClick.AddListener(FillSeats);
            _removeButton.onClick.AddListener(RemoveBot);
            _startButton.onClick.AddListener(StartRound);
            _lobbyButton.onClick.AddListener(ReturnToLobby);
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            if (_player == null)
            {
                HideAll();
            }
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
        }

        private void Attach(LocalPlayer player)
        {
            _player = player;
            _isFresh = true;
        }

        private void Detach()
        {
            _player = null;
            _isPanelOpen = false;

            // May already be gone if the whole scene is closing.
            if (_panel != null)
            {
                HideAll();
            }
        }

        private void HideAll()
        {
            _panel.SetActive(false);
            _banner.text = string.Empty;
            _status.text = string.Empty;
        }

        private void Update()
        {
            MatchManager match = MatchManager.Instance;
            if (_player == null || match == null || !match.IsSpawned)
            {
                return;
            }

            if (_isFresh || match.State != _lastState)
            {
                _isFresh = false;
                _lastState = match.State;
                _stateStart = Time.unscaledTime;
                _wantsPanel = match.State == MatchState.Lobby || match.State == MatchState.Finished;
            }

            UpdatePanel(match);
            UpdateAnnouncements(match);
        }

        private void ReadPanelKeys(bool canToggle)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !canToggle)
            {
                return;
            }

            if (keyboard.mKey.wasPressedThisFrame)
            {
                _wantsPanel = !_isPanelOpen;
            }
            else if (_isPanelOpen && keyboard.escapeKey.wasPressedThisFrame)
            {
                _wantsPanel = false;
            }
        }

        private void UpdatePanel(MatchManager match)
        {
            bool isBetweenRounds = match.State == MatchState.Lobby || match.State == MatchState.Finished;
            ReadPanelKeys(isBetweenRounds);

            bool waiting = match.State == MatchState.Finished && Time.unscaledTime - _stateStart < _resultsDelay;
            // The inventory screen takes the middle of the screen, so the lobby panel hides while it is up.
            bool isOpen = isBetweenRounds && _wantsPanel && !waiting && !InventoryPanel.IsShown && !RunSummaryHud.IsShown;
            if (isOpen != _isPanelOpen)
            {
                _isPanelOpen = isOpen;
                _panel.SetActive(isOpen);
                _player.Look.SetMenuOpen(this, isOpen);
            }

            if (isOpen)
            {
                Refresh(match);
            }
        }

        private void Refresh(MatchManager match)
        {
            bool isHost = match.IsServer;
            bool isFinished = match.State == MatchState.Finished;
            SetText(_title, isFinished ? "Round over" : "Lobby");

            _text.Clear();
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                _text.Append(player.DisplayName);
                if (player.IsLocalHuman)
                {
                    _text.Append("  (you)");
                }

                _text.Append('\n');
            }

            SetText(_roster, _text.ToString());
            SetText(_hint, isHost
                ? "M closes this so you can walk around. M opens it again."
                : "Waiting for the host to start. M closes this.");

            _hostControls.SetActive(isHost);
            if (!isHost)
            {
                return;
            }

            SetText(_difficultyLabel, $"Bot difficulty: {match.Bots.Difficulty}");
            SetText(_startLabel, isFinished ? "Play again" : "Start round");
            _addButton.interactable = match.Bots.CanAddBot;
            _fillButton.interactable = match.Bots.CanAddBot && PlayerIdentity.All.Count < _fillTo;
            _removeButton.interactable = match.Bots.Bots.Count > 0;
            _startButton.interactable = match.CanStart;
            _lobbyButton.gameObject.SetActive(isFinished);
        }

        private void UpdateAnnouncements(MatchManager match)
        {
            string banner = string.Empty;
            string status = string.Empty;
            bool isDead = _player.Health.IsDead;

            switch (match.State)
            {
                case MatchState.Lobby:
                    status = _isPanelOpen ? string.Empty : "Lobby  -  press M for the room panel";
                    break;
                case MatchState.Countdown:
                    banner = match.Countdown.ToString();
                    status = "Get ready";
                    break;
                case MatchState.Playing:
                    status = $"Alive: {match.AliveCount} / {match.ContestantCount}";
                    if (isDead)
                    {
                        banner = "Eliminated";
                        if (_spectator.WatchingName.Length > 0)
                        {
                            status += $"  -  watching {_spectator.WatchingName} (click for next)";
                        }
                    }
                    else if (Time.unscaledTime - _stateStart < 1.2f)
                    {
                        banner = "Fight!";
                    }

                    break;
                case MatchState.Finished:
                    if (match.LocalPlayerWon)
                    {
                        banner = "You win!";
                    }
                    else
                    {
                        banner = match.WinnerName.Length > 0 ? $"{match.WinnerName} wins!" : "Draw!";
                    }

                    break;
            }

            // Nothing is drawn over the inventory screen.
            if (InventoryPanel.IsShown)
            {
                banner = string.Empty;
                status = string.Empty;
            }

            SetText(_banner, banner);
            SetText(_status, status);
        }

        private void CycleDifficulty()
        {
            BotSpawner bots = MatchManager.Instance.Bots;
            bots.Difficulty = (BotDifficulty)(((int)bots.Difficulty + 1) % 3);
            Deselect();
        }

        private void AddBot()
        {
            MatchManager.Instance.Bots.AddBot();
            Deselect();
        }

        private void FillSeats()
        {
            BotSpawner bots = MatchManager.Instance.Bots;
            while (PlayerIdentity.All.Count < _fillTo && bots.AddBot() != null)
            {
            }

            Deselect();
        }

        private void RemoveBot()
        {
            MatchManager.Instance.Bots.RemoveBot();
            Deselect();
        }

        private void StartRound()
        {
            MatchManager.Instance.StartRound();
            Deselect();
        }

        private void ReturnToLobby()
        {
            MatchManager.Instance.ReturnToLobby();
            Deselect();
        }

        // A clicked button stays selected, and Space or Enter would then press it again.
        private static void Deselect()
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private static void SetText(Text label, string value)
        {
            if (label.text != value)
            {
                label.text = value;
            }
        }
    }
}
