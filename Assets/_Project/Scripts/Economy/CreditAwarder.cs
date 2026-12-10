using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Economy
{
    /// <summary>Host only: every moment, pays out credits for kills.</summary>
    public class CreditAwarder : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float _interval = 0.1f;

        private float _next;

        private void Update()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsServer || Time.time < _next)
            {
                return;
            }

            _next = Time.time + _interval;
            CreditRewards.PayOutDeaths();
        }
    }
}
