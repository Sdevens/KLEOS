using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// The camera the player is looking through right now: the match intro's fly-over camera while it plays, otherwise
    /// the main camera. Sky effects (rain, lightning glow, post-processing, night fill light) follow this one so the
    /// intro shows the real time of day and weather.
    /// </summary>
    public static class ViewCamera
    {
        /// <summary>Set by the intro while its camera is drawing; null otherwise.</summary>
        public static Camera Override { get; set; }

        public static Camera Current => Override != null && Override.enabled ? Override : Camera.main;

        /// <summary>True while a camera other than the main one is showing the game.</summary>
        public static bool IsOverridden => Override != null && Override.enabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Override = null;
        }
    }
}
