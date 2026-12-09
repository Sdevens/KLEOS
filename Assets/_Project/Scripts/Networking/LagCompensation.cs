using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Networking
{
    /// <summary>
    /// Works out how far in the past a player saw everyone else, so the host can judge their
    /// sword swings and arrows by what was on their screen.
    /// </summary>
    public class LagCompensation : NetworkBehaviour
    {
        [Tooltip("How far in the past other players are shown to keep their movement smooth, in seconds.")]
        [SerializeField, Min(0f)] private float _interpolationDelay = 0.14f;

        [Tooltip("The most lag that is forgiven. Higher helps laggy attackers but feels unfair to their targets.")]
        [SerializeField, Range(0f, 0.5f)] private float _maxRewind = 0.3f;

        private PlayerIdentity _identity;

        private void Awake()
        {
            _identity = GetComponent<PlayerIdentity>();
        }

        /// <summary>Host only: how far to look back when judging this player's attacks, in seconds.</summary>
        public float GetRewind()
        {
            // A bot has no screen: it acts on where things are right now.
            if (_identity.IsBot)
            {
                return 0f;
            }

            float roundTrip = 0f;
            if (!IsOwnedByServer)
            {
                roundTrip = NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(OwnerClientId) / 1000f;
            }

            return Mathf.Min(roundTrip + _interpolationDelay, _maxRewind);
        }
    }
}
