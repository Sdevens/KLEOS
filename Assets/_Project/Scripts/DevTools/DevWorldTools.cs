using SurvivalGame.Magic;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using Unity.Netcode;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.DevTools
{
    /// <summary>
    /// The F1 panel's SKY section (time of day, storm) and CHALLENGES section (open, visit or win each god's
    /// challenge). Host only. Drawn by <see cref="DevPanel"/>.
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

        public static void DrawChallenges()
        {
            ChallengeManager manager = ChallengeManager.Instance;
            if (manager == null || !manager.IsSpawned)
            {
                return;
            }

            GUILayout.Space(8f);
            GUILayout.Label("CHALLENGES   Open = start it now (any trial)   Go = put me there   Win = complete it now");
            GUILayout.Label("Trial 1 ones need the Outskirts loaded, Trial 2 ones the City (start at Trial 2 first).");
            foreach (GodChallenge challenge in manager.Challenges)
            {
                ChallengeSync s = challenge.State;
                GUILayout.BeginHorizontal();
                string where = challenge.IsBuilt ? "" : " (not loaded)";
                GUILayout.Label($"{challenge.God} (T{challenge.Trial}): {s.State}{where}", GUILayout.Width(250f));
                if (GUILayout.Button("Open", GUILayout.Width(55f)))
                {
                    manager.DevOpen(challenge.God);
                }

                GUI.enabled = challenge.IsBuilt;
                if (GUILayout.Button("Go", GUILayout.Width(45f)))
                {
                    GoTo(challenge.DevSpot);
                }

                GUI.enabled = true;
                if (GUILayout.Button("Win", GUILayout.Width(45f)))
                {
                    manager.DevComplete(challenge.God);
                }

                GUILayout.EndHorizontal();
            }
        }

        private static void GoTo(Vector3 point)
        {
            NetworkManager network = NetworkManager.Singleton;
            NetworkObject mine = network != null && network.LocalClient != null ? network.LocalClient.PlayerObject : null;
            PlayerController body = mine != null ? mine.GetComponent<PlayerController>() : null;
            if (body != null)
            {
                Vector3 spot = ChallengeKit.Walkable(point, 10f) + Vector3.up * 0.2f;
                body.Teleport(spot, body.transform.rotation);
            }
        }
    }
}
