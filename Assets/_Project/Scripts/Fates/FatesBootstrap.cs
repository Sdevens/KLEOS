using UnityEngine;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// Makes the Fates' parts that every computer needs when the game starts (no scene wiring): the voice, the local
    /// cues, the subtitles, the kill feed and the match intro. The host-side director (<see cref="FatesNarrator"/>) is
    /// a network component on the Match object instead.
    /// </summary>
    public static class FatesBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("The Fates");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<FatesVoice>();
            go.AddComponent<FatesLocalCues>();
            go.AddComponent<FatesSubtitles>();
            go.AddComponent<KillFeed>();
            go.AddComponent<MatchIntro>();
        }
    }
}
