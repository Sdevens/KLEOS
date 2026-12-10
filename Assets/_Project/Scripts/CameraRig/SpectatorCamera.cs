using SurvivalGame.Match;
using SurvivalGame.Player;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.CameraRig
{
    /// <summary>
    /// Once you are out of a round, follows someone still in it. Left click moves to the next.
    /// </summary>
    public class SpectatorCamera : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera _camera;
        [Tooltip("Stays on your own body this long before moving to someone else, in seconds.")]
        [SerializeField, Min(0f)] private float _delay = 2f;

        private LocalPlayer _player;
        private PlayerIdentity _watched;
        private float _deadFor;

        // Kept separately: whoever was being watched may have left the game since.
        private bool _isAway;

        /// <summary>The name of whoever is being watched, or empty.</summary>
        public string WatchingName => _watched != null ? _watched.DisplayName : string.Empty;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
        }

        private void Attach(LocalPlayer player)
        {
            _player = player;
            _watched = null;
            _deadFor = 0f;
            _isAway = false;
        }

        private void Detach()
        {
            _player = null;
            _watched = null;
        }

        private void Update()
        {
            if (_player == null)
            {
                return;
            }

            MatchManager match = MatchManager.Instance;
            bool isOut = match != null && _player.Health.IsDead &&
                (match.State == MatchState.Playing || match.State == MatchState.Finished);
            if (!isOut)
            {
                if (_isAway)
                {
                    _isAway = false;
                    _watched = null;
                    Follow(_player.CameraTarget);
                }

                _deadFor = 0f;
                return;
            }

            _deadFor += Time.unscaledDeltaTime;
            if (_deadFor < _delay)
            {
                return;
            }

            bool wantsNext = false;
            bool wantsPrevious = false;
            if (!_player.Look.IsMenuOpen)
            {
                Keyboard keyboard = Keyboard.current;
                Gamepad pad = Gamepad.current;
                wantsNext = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame ||
                    keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame ||
                    pad != null && pad.rightShoulder.wasPressedThisFrame;
                wantsPrevious = keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame ||
                    pad != null && pad.leftShoulder.wasPressedThisFrame;
            }

            if (wantsPrevious)
            {
                WatchNext(-1);
            }
            else if (wantsNext || !IsWorthWatching(_watched))
            {
                WatchNext(1);
            }
        }

        private void WatchNext(int direction)
        {
            int count = PlayerIdentity.All.Count;
            int start = direction > 0 ? 0 : count - 1;
            for (int i = 0; i < count; i++)
            {
                if (PlayerIdentity.All[i] == _watched)
                {
                    start = i + direction;
                }
            }

            for (int i = 0; i < count; i++)
            {
                PlayerIdentity candidate = PlayerIdentity.All[((start + i * direction) % count + count) % count];
                if (IsWorthWatching(candidate))
                {
                    _watched = candidate;
                    _isAway = true;
                    Follow(candidate.Parts.CameraTarget);
                    return;
                }
            }
        }

        private static bool IsWorthWatching(PlayerIdentity player)
        {
            return player != null && player.IsSpawned && !player.Parts.Health.IsDead;
        }

        private void Follow(Transform target)
        {
            _camera.Follow = target;
            _camera.PreviousStateIsValid = false;
        }
    }
}
