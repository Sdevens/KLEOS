using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using UnityEngine;

namespace SurvivalGame.Networking
{
    /// <summary>
    /// Adds fake lag and packet loss to this computer's connection, using the network simulator built into
    /// Unity Transport (editor and development builds only). Everything this computer SENDS is delayed by
    /// <see cref="DelayMs"/> (plus up to <see cref="JitterMs"/> of jitter), and packets are dropped both ways at
    /// <see cref="LossPercent"/>. With the simulator on at both ends, a round trip is twice the delay.
    /// It only matters when another computer or editor instance is connected: a host playing alone has no network.
    /// </summary>
    public static class LagSimulator
    {
        public static int DelayMs { get; private set; }
        public static int JitterMs { get; private set; }
        public static float LossPercent { get; private set; }

        public static bool IsOn => DelayMs > 0 || JitterMs > 0 || LossPercent > 0f;

        /// <summary>False in release builds, where Unity compiles the simulator out.</summary>
        public static bool IsAvailable => Debug.isDebugBuild;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            DelayMs = 0;
            JitterMs = 0;
            LossPercent = 0f;
        }

        /// <summary>Sets the numbers and applies them to the running connection (and to the next one).</summary>
        public static void Set(int delayMs, int jitterMs, float lossPercent)
        {
            DelayMs = Mathf.Max(0, delayMs);
            JitterMs = Mathf.Max(0, jitterMs);
            LossPercent = Mathf.Clamp(lossPercent, 0f, 100f);
            Apply();
        }

        /// <summary>Puts the current numbers into the transport. Call again after a new connection starts.</summary>
        public static void Apply()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsListening)
            {
                return;
            }

            UnityTransport transport = network.NetworkConfig != null ? network.NetworkConfig.NetworkTransport as UnityTransport : null;
            if (transport == null)
            {
                return;
            }

            try
            {
                NetworkDriver driver = transport.GetNetworkDriver();
                driver.ModifyNetworkSimulatorParameters(new NetworkSimulatorParameter
                {
                    SendDelayMS = (uint)DelayMs,
                    SendJitterMS = (uint)JitterMs,
                    SendPacketLossPercent = LossPercent,
                    ReceivePacketLossPercent = LossPercent,
                    SendDuplicatePercent = 0f,
                    ReceiveMtu = 0,
                });
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("The network simulator could not be set: " + exception.Message);
            }
        }
    }
}
