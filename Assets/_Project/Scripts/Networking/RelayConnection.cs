using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace SurvivalGame.Networking
{
    /// <summary>
    /// Connects players over the internet using Unity Relay, a Unity server that passes
    /// messages between players so nobody has to open ports on their router.
    /// </summary>
    public class RelayConnection : MonoBehaviour
    {
        // Encrypted UDP.
        private const string ConnectionType = "dtls";

        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private UnityTransport _transport;

        [Tooltip("Players per room, including the host.")]
        [SerializeField, Min(2)] private int _maxPlayers = 8;

        /// <summary>Starts a room with this player as host and returns its join code.</summary>
        public async Task<string> HostAsync()
        {
            await SignInAsync();

            // Relay counts only the players who join, not the host.
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(_maxPlayers - 1);
            Debug.Log($"Room created in Relay region {allocation.Region}.");
            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

            ThrowIfPlayModeEnded();
            _transport.SetRelayServerData(allocation.ToRelayServerData(ConnectionType));
            if (!_networkManager.StartHost())
            {
                throw new InvalidOperationException("The host could not be started.");
            }

            return joinCode;
        }

        /// <summary>Starts connecting to the room with the given join code.</summary>
        public async Task JoinAsync(string joinCode)
        {
            await SignInAsync();
            JoinAllocation allocation = await GetJoinAllocationAsync(joinCode);

            ThrowIfPlayModeEnded();
            _transport.SetRelayServerData(allocation.ToRelayServerData(ConnectionType));
            if (!_networkManager.StartClient())
            {
                throw new InvalidOperationException("The client could not be started.");
            }
        }

        private static async Task<JoinAllocation> GetJoinAllocationAsync(string joinCode)
        {
            try
            {
                return await RelayService.Instance.JoinAllocationAsync(joinCode);
            }
            catch (RelayServiceException exception) when (
                exception.Reason == RelayExceptionReason.JoinCodeNotFound ||
                exception.Reason == RelayExceptionReason.InvalidRequest)
            {
                throw new InvalidOperationException("no room found with that code.", exception);
            }
        }

        private static async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                InitializationOptions options = new InitializationOptions();
#if UNITY_EDITOR
                // Each Multiplayer Play Mode player runs from its own folder. Using the folder
                // to name the profile signs each one in as a different person.
                options.SetProfile("editor" + Hash128.Compute(Application.dataPath).ToString().Substring(0, 16));
#endif
                await UnityServices.InitializeAsync(options);
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        // Pressing Stop in Unity while still connecting destroys this object midway.
        private void ThrowIfPlayModeEnded()
        {
            if (this == null)
            {
                throw new TaskCanceledException();
            }
        }
    }
}
