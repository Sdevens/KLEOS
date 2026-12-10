using System;
using System.Collections.Generic;

namespace SurvivalGame.Stats
{
    /// <summary>One name and one number. Unity's JSON cannot write dictionaries, so tallies are lists of these.</summary>
    [Serializable]
    public class StatEntry
    {
        public string Key;
        public float Value;
    }

    /// <summary>What one character did in a match.</summary>
    [Serializable]
    public class PlayerRecord
    {
        public string Name;
        public bool IsBot;
        public int Placement;
        public bool Survived;
        public int PlayerKills;
        public int MobKills;
        public float DamageDealt;
        public float DamageTaken;
        public int CreditsEarned;
        public int CreditsSpent;
        public int TrialReached = 1;

        /// <summary>How they died: "Perseus", "Spartoi", "the gods' fire". Empty if they survived.</summary>
        public string KilledBy = string.Empty;

        /// <summary>The weapon or spell that did it, or empty.</summary>
        public string KilledWith = string.Empty;

        public float DiedAtSeconds;
        public int DiedInTrial;
        public List<StatEntry> ItemsBought = new List<StatEntry>();
    }

    /// <summary>The numbers of one match, saved as a file for balancing later.</summary>
    [Serializable]
    public class MatchRecord
    {
        public int Version = 1;
        public string StartedUtc;
        public string Winner = string.Empty;
        public bool WinnerIsBot;
        public float DurationSeconds;
        public bool Solo;
        public bool BossDefeated;
        public int Humans;
        public int Bots;
        public string BotDifficulty;
        public int Sections;
        public float TimerScale;

        /// <summary>Game seconds spent in trial 1, 2 and 3.</summary>
        public float[] TrialSeconds = new float[3];

        /// <summary>Player kills by weapon or spell.</summary>
        public List<StatEntry> KillsBySource = new List<StatEntry>();

        /// <summary>Mob kills by weapon or spell.</summary>
        public List<StatEntry> MobKillsBySource = new List<StatEntry>();

        public List<StatEntry> DamageBySource = new List<StatEntry>();
        public List<StatEntry> ItemsBought = new List<StatEntry>();
        public int CreditsEarned;
        public int CreditsSpent;
        public int MobKills;
        public List<PlayerRecord> Players = new List<PlayerRecord>();

        public static void Add(List<StatEntry> list, string key, float amount)
        {
            foreach (StatEntry entry in list)
            {
                if (entry.Key == key)
                {
                    entry.Value += amount;
                    return;
                }
            }

            list.Add(new StatEntry { Key = key, Value = amount });
        }
    }
}
