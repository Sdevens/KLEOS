using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SurvivalGame.Bots;
using SurvivalGame.Match;
using SurvivalGame.Trials;
using UnityEngine;

namespace SurvivalGame.Stats
{
    /// <summary>
    /// Developer tool: plays several bot-only matches back to back at high speed and totals the results, so
    /// weapons, spells and trials can be balanced with numbers instead of guesses. The person at the host's
    /// screen watches (they are not in the round). Each match also writes its own stats file.
    /// </summary>
    public class BatchRunner : MonoBehaviour
    {
        private enum Step
        {
            Idle,
            ToLobby,
            Start,
            Running,
            Pause,
        }

        private readonly List<MatchRecord> _results = new List<MatchRecord>();
        private Step _step;
        private int _total;
        private int _done;
        private int _botCount;
        private float _speed;
        private float _timerScale;
        private float _stepStarted;
        private float _savedTimeScale = 1f;
        private float _savedMaxDelta = 0.333f;
        private float _savedFixed = 0.02f;
        private bool _gotRecord;
        private float _lastLobbyCall = -10f;

        public static BatchRunner Instance { get; private set; }

        public bool IsRunning => _step != Step.Idle;

        public string Status { get; private set; } = string.Empty;

        /// <summary>The summary of the last finished batch.</summary>
        public string Summary { get; private set; } = string.Empty;

        public string SummaryFile { get; private set; } = string.Empty;

        public int Done => _done;

        public int Total => _total;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Begin(int matches, int bots, float speed, float timerScale)
        {
            MatchManager match = MatchManager.Instance;
            if (IsRunning || match == null || !match.IsSpawned || !match.IsServer)
            {
                return;
            }

            _results.Clear();
            _total = Mathf.Max(1, matches);
            _done = 0;
            _botCount = Mathf.Clamp(bots, 2, 7);
            _speed = Mathf.Clamp(speed, 1f, 20f);
            _timerScale = timerScale;
            Summary = string.Empty;
            SummaryFile = string.Empty;

            _savedTimeScale = Time.timeScale;
            _savedMaxDelta = Time.maximumDeltaTime;
            _savedFixed = Time.fixedDeltaTime;
            MatchStats.Completed += OnCompleted;
            MatchManager.ObserverMode = true;
            SetStep(Step.ToLobby);
            Status = "Starting...";
        }

        public void Stop(bool summarise = true)
        {
            if (!IsRunning)
            {
                return;
            }

            Finish(summarise);
        }

        private void OnCompleted(MatchRecord record)
        {
            _results.Add(record);
            _gotRecord = true;
        }

        private void SetStep(Step step)
        {
            _step = step;
            _stepStarted = Time.realtimeSinceStartup;
        }

        private float Waited => Time.realtimeSinceStartup - _stepStarted;

        private void Update()
        {
            if (!IsRunning)
            {
                return;
            }

            MatchManager match = MatchManager.Instance;
            TrialManager trials = TrialManager.Instance;
            if (match == null || !match.IsSpawned || trials == null)
            {
                Finish(true);
                return;
            }

            switch (_step)
            {
                case Step.ToLobby:
                    Time.timeScale = 1f;
                    if (match.State != MatchState.Lobby)
                    {
                        if (!trials.IsBusy && Time.realtimeSinceStartup - _lastLobbyCall > 3f)
                        {
                            _lastLobbyCall = Time.realtimeSinceStartup;
                            match.ReturnToLobby();
                        }

                        if (Waited > 60f)
                        {
                            Finish(true);
                        }

                        break;
                    }

                    if (Waited > 1.5f && !trials.IsBusy)
                    {
                        PrepareBots(match);
                        SetStep(Step.Start);
                    }

                    break;
                case Step.Start:
                    if (Waited < 1f || !match.CanStart)
                    {
                        break;
                    }

                    trials.DurationScale = _timerScale;
                    Time.maximumDeltaTime = 0.5f;
                    Time.timeScale = _speed;
                    _gotRecord = false;
                    match.StartRound();
                    SetStep(Step.Running);
                    break;
                case Step.Running:
                    Status = $"Match {_done + 1} of {_total}  -  {match.State}, {match.AliveCount} alive, {Waited:0}s";
                    if (_gotRecord)
                    {
                        _done++;
                        Time.timeScale = 1f;
                        SetStep(Step.Pause);
                    }
                    else if (Waited > 1500f)
                    {
                        Debug.LogWarning("A batch match took too long and was abandoned.");
                        _done++;
                        Time.timeScale = 1f;
                        SetStep(Step.Pause);
                    }

                    break;
                case Step.Pause:
                    Status = $"Finished {_done} of {_total}";
                    if (Waited > 2f)
                    {
                        if (_done >= _total)
                        {
                            Finish(true);
                        }
                        else
                        {
                            SetStep(Step.ToLobby);
                        }
                    }

                    break;
            }
        }

        // Exactly the wanted number of bots, so every match is the same size.
        private void PrepareBots(MatchManager match)
        {
            BotSpawner bots = match.Bots;
            while (bots.Bots.Count > _botCount && bots.RemoveBot())
            {
            }

            while (bots.Bots.Count < _botCount && bots.AddBot() != null)
            {
            }
        }

        private void Finish(bool summarise)
        {
            MatchStats.Completed -= OnCompleted;
            MatchManager.ObserverMode = false;
            Time.timeScale = 1f;
            Time.maximumDeltaTime = _savedMaxDelta;
            Time.fixedDeltaTime = _savedFixed;
            _step = Step.Idle;
            Status = string.Empty;
            if (summarise)
            {
                Summary = Summarise(_results);
                SummaryFile = SaveSummary(Summary);
            }
        }

        // ---------- Totals ----------

        private static string Summarise(List<MatchRecord> results)
        {
            StringBuilder text = new StringBuilder();
            int n = results.Count;
            text.Append("BATCH OF ").Append(n).Append(" BOT MATCHES\n");
            if (n == 0)
            {
                return text.Append("No match finished.").ToString();
            }

            float length = 0f;
            float[] trial = new float[3];
            int reached3 = 0;
            int draws = 0;
            int credits = 0;
            int spent = 0;
            int mobKills = 0;
            Dictionary<string, float> kills = new Dictionary<string, float>();
            Dictionary<string, float> mobKillsBy = new Dictionary<string, float>();
            Dictionary<string, float> damage = new Dictionary<string, float>();
            Dictionary<string, float> items = new Dictionary<string, float>();
            Dictionary<string, float> causes = new Dictionary<string, float>();
            Dictionary<string, float> wins = new Dictionary<string, float>();
            Dictionary<string, float> winnerKills = new Dictionary<string, float>();

            foreach (MatchRecord record in results)
            {
                length += record.DurationSeconds;
                for (int i = 0; i < 3; i++)
                {
                    trial[i] += record.TrialSeconds[i];
                }

                if (record.TrialSeconds[2] > 0.5f)
                {
                    reached3++;
                }

                if (record.Winner.Length == 0)
                {
                    draws++;
                }
                else
                {
                    Add(wins, record.Winner, 1f);
                }

                credits += record.CreditsEarned;
                spent += record.CreditsSpent;
                mobKills += record.MobKills;
                Merge(kills, record.KillsBySource);
                Merge(mobKillsBy, record.MobKillsBySource);
                Merge(damage, record.DamageBySource);
                Merge(items, record.ItemsBought);
                foreach (PlayerRecord player in record.Players)
                {
                    if (!player.Survived && player.KilledBy.Length > 0)
                    {
                        Add(causes, player.KilledWith.Length > 0 ? player.KilledWith : player.KilledBy, 1f);
                    }

                    if (player.Placement == 1 && player.Survived)
                    {
                        Add(winnerKills, "kills by winners", player.PlayerKills);
                    }
                }
            }

            text.Append($"Average match length: {Format(length / n)}\n");
            text.Append($"Average time in trial 1 / 2 / 3: {Format(trial[0] / n)} / {Format(trial[1] / n)} / {Format(trial[2] / n)}\n");
            text.Append($"Matches that reached trial 3: {reached3} of {n}    Draws: {draws}\n");
            text.Append($"Credits earned per match: {credits / (float)n:0}    spent: {spent / (float)n:0}    mob kills: {mobKills / (float)n:0.0}\n");
            text.Append("\nPLAYER KILLS BY WEAPON OR SPELL\n").Append(Table(kills, n));
            text.Append("\nMOB KILLS BY WEAPON OR SPELL\n").Append(Table(mobKillsBy, n));
            text.Append("\nDAMAGE BY WEAPON, SPELL OR MOB\n").Append(Table(damage, n));
            text.Append("\nITEMS BOUGHT\n").Append(Table(items, n));
            text.Append("\nHOW THEY DIED (weapon or mob)\n").Append(Table(causes, n));
            text.Append("\nWINS BY NAME\n").Append(Table(wins, n));
            return text.ToString();
        }

        private static void Add(Dictionary<string, float> map, string key, float amount)
        {
            map.TryGetValue(key, out float old);
            map[key] = old + amount;
        }

        private static void Merge(Dictionary<string, float> map, List<StatEntry> entries)
        {
            foreach (StatEntry entry in entries)
            {
                Add(map, entry.Key, entry.Value);
            }
        }

        private static string Format(float seconds)
        {
            int s = Mathf.RoundToInt(seconds);
            return $"{s / 60}:{s % 60:00}";
        }

        private static string Table(Dictionary<string, float> map, int matches)
        {
            if (map.Count == 0)
            {
                return "  (none)\n";
            }

            List<KeyValuePair<string, float>> rows = new List<KeyValuePair<string, float>>(map);
            rows.Sort((a, b) => b.Value.CompareTo(a.Value));
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, float> row in rows)
            {
                text.Append($"  {row.Key,-24} {row.Value,9:0.#}   ({row.Value / matches:0.##} per match)\n");
            }

            return text.ToString();
        }

        private static string SaveSummary(string summary)
        {
            try
            {
                Directory.CreateDirectory(MatchStats.Folder);
                string path = Path.Combine(MatchStats.Folder, "batch_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
                File.WriteAllText(path, summary);
                return path;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not save the batch summary: " + exception.Message);
                return string.Empty;
            }
        }
    }
}
