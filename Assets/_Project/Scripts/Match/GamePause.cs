using UnityEngine;

namespace SurvivalGame.Match
{
    /// <summary>
    /// True while a solo or practice game is paused by the Esc menu (set by <see cref="SurvivalGame.Menus.MainMenuFlow"/>;
    /// a game with other people never pauses). Time.timeScale 0 stops movement, but deadlines kept in network time
    /// (the trial clock, the arena ring, the sky, challenge timers, the boss's attacks) would run on, so each of those
    /// pushes its deadlines back by <see cref="PausedDelta"/> every frame while paused.
    /// </summary>
    public static class GamePause
    {
        public static bool IsPaused { get; set; }

        /// <summary>Real seconds that passed this frame while paused (0 when not paused).</summary>
        public static float PausedDelta => IsPaused ? Time.unscaledDeltaTime : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsPaused = false;
        }
    }
}
