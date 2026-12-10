using System.IO;
using SurvivalGame.Menus;
using SurvivalGame.Match;
using SurvivalGame.Networking;
using SurvivalGame.Stats;
using UnityEngine;

namespace SurvivalGame.DevTools
{
    /// <summary>
    /// The F1 panel's sections for the network (lag simulation), the match statistics and the bot-only batch runs.
    /// Drawn by <see cref="DevPanel"/>.
    /// </summary>
    public static class DevNetworkTools
    {
        private static readonly int[] Delays = { 0, 50, 100, 200, 400 };
        private static readonly float[] Losses = { 0f, 2f, 5f, 10f, 20f };

        private static int _batchMatches = 3;
        private static int _batchBots = 4;
        private static int _batchSpeed = 1;
        private static int _batchTimer = 2;
        private static readonly int[] MatchChoices = { 1, 3, 5, 10 };
        private static readonly int[] BotChoices = { 2, 4, 6, 7 };
        private static readonly float[] Speeds = { 2f, 5f, 8f, 12f };
        private static readonly float[] Timers = { 1f, 0.5f, 0.25f, 0.1f };

        private static GameObject _runnerHolder;

        /// <summary>The panel when no game is running: start a lobby without internet, and set lag for the next game.</summary>
        public static void DrawOffline()
        {
            GUILayout.Label("No game is running.");
            if (GUILayout.Button("Start an offline lobby (no internet)") && GameSession.Instance != null)
            {
                GameSession.Instance.StartOfflineLobby();
            }

            DrawLag();
            DrawStatsFiles();
        }

        public static void Draw(MatchManager match)
        {
            GUILayout.Space(8f);
            DrawLag();
            GUILayout.Space(8f);
            DrawStatsFiles();
            if (match != null && match.IsServer)
            {
                GUILayout.Space(8f);
                DrawBatch(match);
            }
        }

        // ---------- Lag ----------

        private static void DrawLag()
        {
            GUILayout.Label("LAG SIMULATION (this computer)");
            if (!LagSimulator.IsAvailable)
            {
                GUILayout.Label("Only in the editor and development builds.");
                return;
            }

            GUILayout.Label($"Delay on everything this computer sends: {LagSimulator.DelayMs} ms");
            int delay = System.Array.IndexOf(Delays, LagSimulator.DelayMs);
            int newDelay = GUILayout.SelectionGrid(delay, new[] { "Off", "50", "100", "200", "400" }, 5);
            GUILayout.Label($"Packet loss (both ways): {LagSimulator.LossPercent}%");
            int loss = System.Array.IndexOf(Losses, LagSimulator.LossPercent);
            int newLoss = GUILayout.SelectionGrid(loss, new[] { "0", "2%", "5%", "10%", "20%" }, 5);
            if (newDelay != delay || newLoss != loss)
            {
                int d = newDelay >= 0 ? Delays[newDelay] : 0;
                LagSimulator.Set(d, d / 5, newLoss >= 0 ? Losses[newLoss] : 0f);
            }

            GUILayout.Label("Jitter is 20% of the delay. It only has an effect while another\ncomputer or editor (Multiplayer Play Mode) is connected:\na host alone has no network. Set it on both sides for a\nround trip of twice the delay.");
        }

        // ---------- Stats ----------

        private static void DrawStatsFiles()
        {
            GUILayout.Label("MATCH STATS");
            GUILayout.Label("Every match writes a file to:\n" + MatchStats.Folder);
            if (MatchStats.LastFile.Length > 0)
            {
                GUILayout.Label("Last: " + Path.GetFileName(MatchStats.LastFile));
            }

            if (GUILayout.Button("Open the stats folder"))
            {
                Directory.CreateDirectory(MatchStats.Folder);
                Application.OpenURL("file:///" + MatchStats.Folder.Replace('\\', '/'));
            }
        }

        // ---------- Batch ----------

        private static BatchRunner Runner
        {
            get
            {
                if (BatchRunner.Instance == null)
                {
                    _runnerHolder = new GameObject("Batch Runner");
                    Object.DontDestroyOnLoad(_runnerHolder);
                    _runnerHolder.AddComponent<BatchRunner>();
                }

                return BatchRunner.Instance;
            }
        }

        private static void DrawBatch(MatchManager match)
        {
            GUILayout.Label("BOT-ONLY BATCH (fast, you watch)");
            BatchRunner runner = Runner;
            if (runner.IsRunning)
            {
                GUILayout.Label(runner.Status);
                if (GUILayout.Button("Stop and summarize"))
                {
                    runner.Stop();
                }

                return;
            }

            GUILayout.Label("Matches:");
            _batchMatches = GUILayout.SelectionGrid(_batchMatches, new[] { "1", "3", "5", "10" }, 4);
            GUILayout.Label("Bots per match:");
            _batchBots = GUILayout.SelectionGrid(_batchBots, new[] { "2", "4", "6", "7" }, 4);
            GUILayout.Label("Game speed:");
            _batchSpeed = GUILayout.SelectionGrid(_batchSpeed, new[] { "2x", "5x", "8x", "12x" }, 4);
            GUILayout.Label("Trial timers:");
            _batchTimer = GUILayout.SelectionGrid(_batchTimer, new[] { "1x", "0.5x", "0.25x", "0.1x" }, 4);

            if (GUILayout.Button("Run the batch"))
            {
                runner.Begin(MatchChoices[_batchMatches], BotChoices[_batchBots], Speeds[_batchSpeed], Timers[_batchTimer]);
            }

            if (runner.Summary.Length > 0)
            {
                GUILayout.Space(6f);
                GUILayout.TextArea(runner.Summary);
                if (runner.SummaryFile.Length > 0)
                {
                    GUILayout.Label("Saved: " + runner.SummaryFile);
                }
            }
        }
    }
}
