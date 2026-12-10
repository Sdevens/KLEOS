using SurvivalGame.Trials;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.DevTools
{
    /// <summary>
    /// The F1 panel's SKY section (time of day, storm). Host only. Drawn by <see cref="DevPanel"/>.
    /// </summary>
    public static class DevWorldTools
    {
        private static readonly float[] Times = { SkyClock.Sunrise, 0.12f, SkyClock.Noon, 0.42f, SkyClock.Sunset, 0.6f, SkyClock.Midnight, 0.93f };
        private static readonly string[] TimeNames = { "Sunrise", "Morning", "Noon", "Afternoon", "Sunset", "Evening", "Midnight", "Pre-dawn" };

        public static void DrawSky()
        {
            SkyClock clock = SkyClock.Instance;
            if (clock == null || !clock.IsSpawned)
            {
                return;
            }

            GUILayout.Space(8f);
            float day = SkyClock.TimeOfDay;
            string storm = SkyClock.IsStorm ? $"STORM ({SkyClock.StormSecondsLeft:0} s left)"
                : SkyClock.StormSecondsLeft < 0f ? $"storm in {-SkyClock.StormSecondsLeft:0} s" : "clear";
            GUILayout.Label($"SKY   {SkyClock.Describe(day)} ({day:0.00})   {(SkyClock.IsDay ? "DAY" : SkyClock.IsNight ? "NIGHT" : "twilight")}   {storm}");
            GUILayout.Label("Set time of day:");
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int i = row * 4; i < row * 4 + 4; i++)
                {
                    if (GUILayout.Button(TimeNames[i]))
                    {
                        clock.ServerSetTime(Times[i]);
                    }
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            TrialManager trials = TrialManager.Instance;
            if (GUILayout.Button("Force a storm now") && trials != null)
            {
                trials.DevStorm(true);
            }

            if (GUILayout.Button("End the storm") && trials != null)
            {
                trials.DevStorm(false);
            }

            GUILayout.EndHorizontal();
        }
    }
}
