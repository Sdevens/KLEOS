using UnityEngine;

namespace SurvivalGame.Economy
{
    /// <summary>Makes the credits screen parts when the game starts, so no scene needs wiring.</summary>
    public static class EconomyBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Economy");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<CreditAwarder>();
            go.AddComponent<CreditsHud>();
            go.AddComponent<MerchantUi>();
        }
    }
}
