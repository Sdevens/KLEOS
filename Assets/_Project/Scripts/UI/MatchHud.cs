using SurvivalGame.CameraRig;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The on-screen words of a round: the countdown, "Fight!", how many are still alive and who won. The room
    /// panel that used to live here is now the lobby screen (<see cref="LobbyScreen"/>).
    /// </summary>
    public class MatchHud : MonoBehaviour
    {
        [Header("Announcements")]
        [SerializeField] private Text _banner;
        [SerializeField] private Text _status;
        [SerializeField] private SpectatorCamera _spectator;

        private LocalPlayer _player;
        private MatchState _lastState;
        private float _stateStart;
        private bool _isFresh;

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

            // May already be gone if the whole scene is closing.
            if (_banner != null)
            {
                HideAll();
            }
        }

        private void HideAll()
        {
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
            }

            UpdateAnnouncements(match);
        }

        private void UpdateAnnouncements(MatchManager match)
        {
            string banner = string.Empty;
            string status = string.Empty;
            bool isDead = _player.Health.IsDead;

            switch (match.State)
            {
                case MatchState.Lobby:
                    bool online = GameSession.Mode == SessionMode.Host || GameSession.Mode == SessionMode.Client;
                    status = online ? "Lobby  -  press M for the lobby screen" : string.Empty;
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
                            status += $"  -  watching {_spectator.WatchingName}";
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

            // Nothing is drawn over the inventory screen or a menu.
            if (InventoryPanel.IsShown || MenuManager.Instance != null && MenuManager.Instance.IsOpen)
            {
                banner = string.Empty;
                status = string.Empty;
            }

            SetText(_banner, banner);
            SetText(_status, status);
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
