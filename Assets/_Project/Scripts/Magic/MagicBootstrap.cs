using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>Makes the spell screen parts when the game starts, so no scene needs wiring.</summary>
    public static class MagicBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Magic");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<SpellHud>();
        }
    }
}
