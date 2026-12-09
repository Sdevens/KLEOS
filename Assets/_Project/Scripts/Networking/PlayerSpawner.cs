using System;
using System.Collections.Generic;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Networking
{
    /// <summary>
    /// Runs on the host. Gives each joining player and bot the lowest free slot (seat) number,
    /// which decides where they spawn and which color they get.
    /// </summary>
    public class PlayerSpawner : MonoBehaviour
    {
        // Stepping around a circle by this angle never lands on the same spot twice,
        // so it works for any number of players.
        private const float GoldenAngle = 137.508f;

        [SerializeField] private NetworkManager _networkManager;
        [Tooltip("Players spawn on a circle of this radius around this object.")]
        [SerializeField, Min(1f)] private float _spawnRadius = 7f;

        [Tooltip("Seats in a room, people and bots together.")]
        [SerializeField, Min(2)] private int _maxSeats = 8;

        private readonly Dictionary<ulong, int> _slotsByClient = new Dictionary<ulong, int>();
        private readonly HashSet<int> _botSlots = new HashSet<int>();

        public int MaxSeats => _maxSeats;

        public bool HasFreeSeat => _slotsByClient.Count + _botSlots.Count < _maxSeats;

        /// <summary>
        /// Called when a person wants to join a full room. Return true after giving up a bot's seat.
        /// </summary>
        public Func<bool> MakeRoom { get; set; }

        /// <summary>Host only: takes a seat for a bot.</summary>
        public int ReserveBotSlot()
        {
            int slot = GetFreeSlot();
            _botSlots.Add(slot);
            return slot;
        }

        /// <summary>Host only.</summary>
        public void ReleaseBotSlot(int slot)
        {
            _botSlots.Remove(slot);
        }

        /// <summary>Host only: the slot number of a connected player.</summary>
        public int GetSlot(ulong clientId)
        {
            return _slotsByClient[clientId];
        }

        /// <summary>The place on the spawn circle that belongs to a slot, facing the middle.</summary>
        public void GetSpawnPoint(int slot, out Vector3 position, out Quaternion rotation)
        {
            // The round island starts everyone equally spaced around its edge.
            if (WorldLayout.TryGetSpawn(slot, _maxSeats, 0f, out position, out rotation))
            {
                return;
            }

            // Older maps with armories start everyone inside one.
            if (Armory.TryGetSpawn(slot, out position, out rotation))
            {
                return;
            }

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
            if (!HasFreeSeat && (MakeRoom == null || !MakeRoom()))
            {
                response.Approved = false;
                response.Reason = "The room is full.";
                return;
            }

            int slot = GetFreeSlot();
            _slotsByClient[request.ClientNetworkId] = slot;

            GetSpawnPoint(slot, out Vector3 position, out Quaternion rotation);
            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Position = position;
            response.Rotation = rotation;
        }

        private int GetFreeSlot()
        {
            int slot = 0;
            while (_slotsByClient.ContainsValue(slot) || _botSlots.Contains(slot))
            {
                slot++;
            }

            return slot;
        }

        private void ReleaseSlot(ulong clientId)
        {
            _slotsByClient.Remove(clientId);
        }

        private void ReleaseAllSlots(bool wasHost)
        {
            _slotsByClient.Clear();
            _botSlots.Clear();
        }
    }
}
