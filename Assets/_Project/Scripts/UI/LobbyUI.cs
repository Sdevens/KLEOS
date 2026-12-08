using System;
using System.Threading.Tasks;
using SurvivalGame.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The start screen: host a room, or join one with a code.
    /// </summary>
    public class LobbyUI : MonoBehaviour
    {
        [Header("Networking")]
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private RelayConnection _relay;

        [Header("Start screen")]
        [SerializeField] private GameObject _menu;
        [SerializeField] private Button _hostButton;
        [SerializeField] private InputField _codeField;
        [SerializeField] private Button _joinButton;
        [SerializeField] private Text _statusText;

        [Header("In game")]
        [SerializeField] private Text _joinCodeText;

        private void Awake()
        {
            _hostButton.onClick.AddListener(Host);
            _joinButton.onClick.AddListener(Join);
            _networkManager.OnClientConnectedCallback += HandleClientConnected;
            _networkManager.OnClientStopped += HandleStopped;
            ShowMenu(string.Empty);
        }

        private void OnDestroy()
        {
            if (_networkManager != null)
            {
                _networkManager.OnClientConnectedCallback -= HandleClientConnected;
                _networkManager.OnClientStopped -= HandleStopped;
            }
        }

        private async void Host()
        {
            await RunAsync("Creating room...", async () =>
            {
                string joinCode = await _relay.HostAsync();
                GUIUtility.systemCopyBuffer = joinCode;
                _joinCodeText.text = $"Join code: {joinCode}  (copied)";
                _joinCodeText.gameObject.SetActive(true);
            });
        }

        private async void Join()
        {
            string joinCode = _codeField.text.Trim().ToUpperInvariant();
            if (joinCode.Length == 0)
            {
                _statusText.text = "Type a join code first.";
                return;
            }

            await RunAsync("Joining...", () => _relay.JoinAsync(joinCode));
        }

        // Locks the buttons while connecting, and shows the menu again if it fails.
        private async Task RunAsync(string status, Func<Task> connect)
        {
            SetButtonsInteractable(false);
            _statusText.text = status;

            try
            {
                await connect();
            }
            catch (TaskCanceledException)
            {
                // Play mode was stopped while connecting. Nothing to show.
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (this != null)
                {
                    ShowMenu($"Could not connect: {exception.Message}");
                }
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (clientId == _networkManager.LocalClientId)
            {
                _menu.SetActive(false);
            }
        }

        // Called when a game ends or a join attempt fails.
        private void HandleStopped(bool wasHost)
        {
            // The menu may already be gone if the whole scene is closing.
            if (_menu != null)
            {
                ShowMenu("Disconnected.");
            }
        }

        private void ShowMenu(string status)
        {
            _menu.SetActive(true);
            _joinCodeText.gameObject.SetActive(false);
            _statusText.text = status;
            SetButtonsInteractable(true);
        }

        private void SetButtonsInteractable(bool interactable)
        {
            _hostButton.interactable = interactable;
            _joinButton.interactable = interactable;
            _codeField.interactable = interactable;
        }
    }
}
