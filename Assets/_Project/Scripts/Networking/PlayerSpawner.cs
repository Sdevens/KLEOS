using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Networking
{
    /// <summary>
    /// Runs on the host. Gives each joining player the lowest free slot number, which
    /// decides where they spawn and which color they get.
    /// </summary>
    public class PlayerSpawner : MonoBehaviour
    {
        // Stepping around a circle by this angle never lands on the same spot twice,
        // so it works for any number of players.
        private const float GoldenAngle = 137.508f;

        [SerializeField] private NetworkManager _networkManager;
        [Tooltip("Players spawn on a circle of this radius around this object.")]
        [SerializeField, Min(1f)] private float _spawnRadius = 7f;

        private readonly Dictionary<ulong, int> _slotsByClient = new Dictionary<ulong, int>();

        /// <summary>Host only: the slot number of a connected player.</summary>
        public int GetSlot(ulong clientId)
        {
            return _slotsByClient[clientId];
        }

        /// <summary>The place on the spawn circle that belongs to a slot, facing the middle.</summary>
        public void GetSpawnPoint(int slot, out Vector3 position, out Quaternion rotation)
        {
            Vector3 offset = Quaternion.Euler(0f, slot * GoldenAngle, 0f) * Vector3.back * _spawnRadius;
            position = transform.position + offset;
            rotation = Quaternion.LookRotation(-offset);
        }

        private void Awake()
        {
            _networkManager.ConnectionApprovalCallback = ApproveConnection;
            _networkManager.OnClientDisconnectCallback += ReleaseSlot;
            _networkManager.OnServerStopped += ReleaseAllSlots;
        }

        private void OnDestroy()
        {
            if (_networkManager != null)
            {
                _networkManager.ConnectionApprovalCallback = null;
                _networkManager.OnClientDisconnectCallback -= ReleaseSlot;
                _networkManager.OnServerStopped -= ReleaseAllSlots;
            }
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            int slot = 0;
            while (_slotsByClient.ContainsValue(slot))
            {
                slot++;
            }

            _slotsByClient[request.ClientNetworkId] = slot;

            GetSpawnPoint(slot, out Vector3 position, out Quaternion rotation);
            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Position = position;
            response.Rotation = rotation;
        }

        private void ReleaseSlot(ulong clientId)
        {
            _slotsByClient.Remove(clientId);
        }

        private void ReleaseAllSlots(bool wasHost)
        {
            _slotsByClient.Clear();
        }
    }
}
