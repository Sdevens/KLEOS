using SurvivalGame.CameraRig;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The on-screen words of a round: the countdown, "Fight!", how many are still alive and who won. They are drawn by
    /// the shared message system (<see cref="HudMessages"/>): the big words in the banner, the status line in the status
    /// panel. The scene's own Banner and Status texts are kept only so old scenes still load; they stay hidden.
    /// </summary>
    public class MatchHud : MonoBehaviour
    {
        [Header("Announcements")]
        [SerializeField] private Text _banner;
        [SerializeField] private Text _status;
        [SerializeField] private SpectatorCamera _spectator;

        private LocalPlayer _player;
        private const string CountdownKey = "match.countdown";
        private const string ResultKey = "match.result";

        private MatchState _lastState;
        private bool _isFresh;
        private bool _announceFight;
        private bool _wasDead;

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
            HudMessages.Release(CountdownKey);
            HudMessages.Release(ResultKey);
            HudMessages.MatchStatus = string.Empty;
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
                _announceFight = !_isFresh && match.State == MatchState.Playing;
                _isFresh = false;
                _lastState = match.State;
            }

            UpdateAnnouncements(match);
        }

        private void UpdateAnnouncements(MatchManager match)
        {
            string status = string.Empty;
            bool isDead = _player.Health.IsDead;
            bool online = GameSession.Mode == SessionMode.Host || GameSession.Mode == SessionMode.Client;

            switch (match.State)
            {
                case MatchState.Lobby:
                    status = online ? "Lobby  -  press M for the lobby screen" : string.Empty;
                    break;
                case MatchState.Countdown:
                    // During the match intro the numbers only come for the last three seconds.
                    if (match.Countdown <= 3)
                    {
                        HudMessages.Hold(CountdownKey, match.Countdown.ToString(), "Get ready", HudTone.Gold, 60);
                    }

                    break;
                case MatchState.Playing:
                    status = $"Alive: {match.AliveCount} / {match.ContestantCount}";
                    if (isDead)
                    {
                        string watching = _spectator != null && _spectator.WatchingName.Length > 0
                            ? $"watching {_spectator.WatchingName}" : "watching the others";
                        status += "  -  " + watching;
                        if (!_wasDead)
                        {
                            HudMessages.Announce("Eliminated", "You are out of this round. Watching the others.",
                                HudTone.Danger, 4f);
                        }
                    }
                    else if (_announceFight)
                    {
                        _announceFight = false;
                        HudMessages.Announce("Fight!", string.Empty, HudTone.Danger, 1.2f);
                    }

                    break;
                case MatchState.Finished:
                    string banner = match.LocalPlayerWon ? "Victory!"
                        : match.WinnerName.Length > 0 ? $"{match.WinnerName} wins" : "Draw";
                    HudMessages.Hold(ResultKey, banner, match.LocalPlayerWon ? "The gods will sing of you" : string.Empty,
                        match.LocalPlayerWon ? HudTone.Gold : HudTone.Normal, 70);
                    break;
            }

            // Held words go as soon as their state ends (held ones are kept, not re-made, so they don't flicker).
            if (match.State != MatchState.Countdown)
            {
                HudMessages.Release(CountdownKey);
            }

            if (match.State != MatchState.Finished)
            {
                HudMessages.Release(ResultKey);
            }

            _wasDead = isDead;
            HudMessages.MatchStatus = status;
        }
    }
}
