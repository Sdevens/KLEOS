using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Stats
{
    /// <summary>
    /// What this computer was told about how the last match went: the final table and how the local player
    /// died. The host sends it (see MatchManager); the death and post-match screens read it.
    /// </summary>
    public static class MatchReport
    {
        public class Line
        {
            public string Name;
            public bool IsBot;
            public int Placement;
            public int Kills;
            public int MobKills;
            public int Damage;
            public int Credits;
            public int Trial;
            public bool Survived;
            public string KilledBy;
            public string KilledWith;
            public int Taken;
        }

        public static readonly List<Line> Lines = new List<Line>();

        public static string Winner { get; private set; } = string.Empty;
        public static int DurationSeconds { get; private set; }
        public static bool Solo { get; private set; }
        public static bool BossDefeated { get; private set; }
        public static int MobKills { get; private set; }
        public static int RunTrial { get; private set; } = 1;

        /// <summary>Changes every time a new table arrives, so screens know to redraw.</summary>
        public static int Version { get; private set; }

        public static bool HasDeath { get; private set; }
        public static string DeathKiller { get; private set; } = string.Empty;
        public static string DeathSource { get; private set; } = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Clear();
            Version = 0;
        }

        public static void Clear()
        {
            Lines.Clear();
            Winner = string.Empty;
            DurationSeconds = 0;
            HasDeath = false;
            DeathKiller = string.Empty;
            DeathSource = string.Empty;
        }

        public static void SetDeath(string killer, string source)
        {
            HasDeath = true;
            DeathKiller = killer;
            DeathSource = source;
        }

        public static void ClearDeath()
        {
            HasDeath = false;
            DeathKiller = string.Empty;
            DeathSource = string.Empty;
        }

        public static void Set(string packed)
        {
            Lines.Clear();
            string[] rows = packed.Split('\n');
            if (rows.Length == 0)
            {
                return;
            }

            string[] head = rows[0].Split('|');
            if (head.Length >= 6)
            {
                Winner = head[0];
                DurationSeconds = Int(head[1]);
                Solo = Int(head[2]) == 1;
                BossDefeated = Int(head[3]) == 1;
                MobKills = Int(head[4]);
                RunTrial = Mathf.Clamp(Int(head[5]), 1, 3);
            }

            for (int i = 1; i < rows.Length; i++)
            {
                string[] f = rows[i].Split('|');
                if (f.Length < 12)
                {
                    continue;
                }

                Lines.Add(new Line
                {
                    Name = f[0],
                    IsBot = Int(f[1]) == 1,
                    Placement = Int(f[2]),
                    Kills = Int(f[3]),
                    MobKills = Int(f[4]),
                    Damage = Int(f[5]),
                    Credits = Int(f[6]),
                    Trial = Int(f[7]),
                    Survived = Int(f[8]) == 1,
                    KilledBy = f[9],
                    KilledWith = f[10],
                    Taken = Int(f[11]),
                });
            }

            Version++;
        }

        private static int Int(string value)
        {
            return int.TryParse(value, out int number) ? number : 0;
        }
    }
}
