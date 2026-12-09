using UnityEngine;

namespace SurvivalGame.Trials
{
    /// <summary>A quick dip to black on this computer's screen. The trial HUD draws it.</summary>
    public static class ScreenFade
    {
        private static float _level;
        private static float _rate = 3f;

        public static float Level => _level;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _level = 0f;
        }

        /// <summary>Goes black at once, then clears over this many seconds.</summary>
        public static void Cut(float seconds)
        {
            _level = 1f;
            _rate = 1f / Mathf.Max(0.05f, seconds);
        }

        public static void Tick(float deltaTime)
        {
            _level = Mathf.MoveTowards(_level, 0f, _rate * deltaTime);
        }
    }
}
