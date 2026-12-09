using System.Collections.Generic;
using SurvivalGame.Networking;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Bots
{
    /// <summary>
    /// Host only: adds and removes bots. A bot is the ordinary Player prefab, owned by the host,
    /// with its brain switched on.
    /// </summary>
    public class BotSpawner : MonoBehaviour
    {
        [SerializeField] private NetworkObject _playerPrefab;
        [Tooltip("How skilled newly added bots are.")]
        [SerializeField] private BotDifficulty _difficulty = BotDifficulty.Normal;
        [SerializeField] private string[] _names =
        {
            "Atalanta", "Perseus", "Medea", "Orion", "Circe", "Ajax", "Daphne", "Hector",
        };

        private readonly List<BotBrain> _bots = new List<BotBrain>();

        private PlayerSpawner _seats;
        private int _nextName;

        public IReadOnlyList<BotBrain> Bots => _bots;

        /// <summary>Whether a person joining a full room may take a bot's place. Off during rounds.</summary>
        public bool MayGiveUpSeats { get; set; } = true;

        /// <summary>Changing this also changes the bots already here.</summary>
        public BotDifficulty Difficulty
        {
            get => _difficulty;
            set
            {
                _difficulty = value;
                foreach (BotBrain bot in _bots)
                {
                    if (bot != null)
                    {
                        bot.SetDifficulty(value);
                    }
                }
            }
        }

        private static NetworkManager Network => NetworkManager.Singleton;

        private PlayerSpawner Seats
        {
            get
            {
                if (_seats == null)
                {
                    _seats = Network.GetComponent<PlayerSpawner>();
                }

                return _seats;
            }
        }

        public bool CanAddBot => Network != null && Network.IsServer && Seats.HasFreeSeat;

        /// <summary>Adds a bot at its seat's spawn point, or at a given spot.</summary>
        public BotBrain AddBot(Vector3? position = null)
        {
            if (!CanAddBot)
            {
                return null;
            }

            Seats.MakeRoom = () => MayGiveUpSeats && RemoveBot();
            int slot = Seats.ReserveBotSlot();
            Seats.GetSpawnPoint(slot, out Vector3 point, out Quaternion rotation);

            NetworkObject character = Instantiate(_playerPrefab, position ?? point, rotation);
            character.GetComponent<PlayerIdentity>().PrepareBot(NextName(), slot);
            BotBrain bot = character.GetComponent<BotBrain>();
            bot.SetDifficulty(_difficulty);
            character.Spawn(true);

            _bots.Add(bot);
            return bot;
        }

        /// <summary>Removes the newest bot. Returns false if there are none.</summary>
        public bool RemoveBot()
        {
            _bots.RemoveAll(bot => bot == null || !bot.IsSpawned);
            if (_bots.Count == 0 || Network == null || !Network.IsServer)
            {
                return false;
            }

            BotBrain last = _bots[_bots.Count - 1];
            _bots.RemoveAt(_bots.Count - 1);
            Seats.ReleaseBotSlot(last.GetComponent<PlayerIdentity>().Slot);
            last.NetworkObject.Despawn();
            return true;
        }

        /// <summary>Forgets every bot, after the game has shut down.</summary>
        public void Clear()
        {
            _bots.Clear();
            _nextName = 0;
        }

        private string NextName()
        {
            string baseName = _names[_nextName % _names.Length];
            int round = _nextName / _names.Length;
            _nextName++;
            return round == 0 ? $"{baseName} (bot)" : $"{baseName} {round + 1} (bot)";
        }
    }
}
