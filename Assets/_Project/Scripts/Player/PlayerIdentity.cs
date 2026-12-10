using System.Collections.Generic;
using SurvivalGame.Networking;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Player
{
    /// <summary>
    /// Who a character is: a person or a bot, their name, and their seat in the room. Bots are
    /// owned by the host's computer, so "owned by me" does not mean "controlled by me"; use
    /// IsLocalHuman for anything about the person at this screen.
    /// </summary>
    public class PlayerIdentity : NetworkBehaviour
    {
        private static readonly List<PlayerIdentity> ActivePlayers = new List<PlayerIdentity>();

        private readonly NetworkVariable<bool> _isBot = new NetworkVariable<bool>();
        private readonly NetworkVariable<byte> _slot = new NetworkVariable<byte>();
        private readonly NetworkVariable<FixedString32Bytes> _name = new NetworkVariable<FixedString32Bytes>();

        // The lobby's ready-up. The person who owns this character writes it.
        private readonly NetworkVariable<bool> _ready = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Set on the host before spawning, so every script already knows while it spawns.
        private bool _spawningAsBot;
        private string _botName;
        private int _botSlot;

        private LocalPlayer _parts;

        /// <summary>Every person and bot in the game.</summary>
        public static IReadOnlyList<PlayerIdentity> All => ActivePlayers;

        public bool IsBot => _spawningAsBot || _isBot.Value;

        /// <summary>True for the one character the person at this computer controls.</summary>
        public bool IsLocalHuman => IsOwner && !IsBot;

        /// <summary>Seat number, which decides spawn point and colour. Known after spawning.</summary>
        public int Slot => _slot.Value;

        public string DisplayName => _name.Value.ToString();

        /// <summary>Ready to start in the lobby. Bots are always ready.</summary>
        public bool IsReady => IsBot || _ready.Value;

        /// <summary>The person at this computer (owner only): says they are ready, or not.</summary>
        public void SetReady(bool ready)
        {
            if (IsOwner && !IsBot)
            {
                _ready.Value = ready;
            }
        }

        /// <summary>
        /// This character's health, combat and so on, looked up once. Despite its name, the
        /// LocalPlayer component is on every character.
        /// </summary>
        public LocalPlayer Parts => _parts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActivePlayers.Clear();
        }

        private void Awake()
        {
            _parts = GetComponent<LocalPlayer>();
        }

        /// <summary>
        /// Whether these two may fight. Everyone is on their own for now; teams would be decided
        /// here and nowhere else.
        /// </summary>
        public bool IsEnemyOf(PlayerIdentity other)
        {
            return other != this;
        }

        /// <summary>Host only, before spawning.</summary>
        public void PrepareBot(string botName, int slot)
        {
            _spawningAsBot = true;
            _botName = botName;
            _botSlot = slot;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                int slot = _spawningAsBot
                    ? _botSlot
                    : NetworkManager.GetComponent<PlayerSpawner>().GetSlot(OwnerClientId);

                _slot.Value = (byte)slot;
                _isBot.Value = _spawningAsBot;
                _name.Value = _spawningAsBot ? _botName : $"Player {slot + 1}";
            }

            ActivePlayers.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            ActivePlayers.Remove(this);
        }

        public override void OnDestroy()
        {
            ActivePlayers.Remove(this);
            base.OnDestroy();
        }
    }
}
