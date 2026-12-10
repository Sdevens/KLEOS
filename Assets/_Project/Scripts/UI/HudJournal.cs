using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The player's journal, on this computer only: the goals that are still open (a challenge you found, a sealed
    /// door, a timer you are racing) and a log of every message shown (toasts and banners), so nothing missed is lost.
    /// <see cref="ObjectiveTracker"/> keeps the open goals on screen in a compact list at the left;
    /// <see cref="SurvivalGame.Menus.JournalScreen"/> (J) shows everything, with the full log.
    /// Anything can add a goal: <see cref="SetObjective"/>, then <see cref="SetDetail"/> as it moves on, and
    /// <see cref="Complete"/> when it is done.
    /// </summary>
    public static class HudJournal
    {
        public sealed class Objective
        {
            public string Key;
            public string Title;
            public string Detail;
            public string Timer = string.Empty;
            public string Note = string.Empty;
            public HudTone Tone;
            public float Updated;
        }

        public sealed class Entry
        {
            public float At;
            public string Text;
            public HudTone Tone;
        }

        private const int MaxLog = 120;

        private static readonly List<Objective> Goals = new List<Objective>();
        private static readonly List<Entry> Entries = new List<Entry>();
        private static float _since;

        public static IReadOnlyList<Objective> Objectives => Goals;

        /// <summary>The message log, oldest first.</summary>
        public static IReadOnlyList<Entry> Log => Entries;

        /// <summary>Bumped whenever anything changes, so views redraw only then.</summary>
        public static int Version { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Goals.Clear();
            Entries.Clear();
            _since = 0f;
            Version = 0;
        }

        /// <summary>Adds a goal, or updates the one with this key (and moves it to the top).</summary>
        public static void SetObjective(string key, string title, string detail, HudTone tone = HudTone.Gold)
        {
            Objective goal = Find(key);
            if (goal == null)
            {
                goal = new Objective { Key = key };
                Goals.Insert(0, goal);
                Record("New goal: " + title, tone);
            }

            goal.Title = title;
            goal.Detail = detail ?? string.Empty;
            goal.Tone = tone;
            goal.Updated = Time.unscaledTime;
            Version++;
        }

        public static bool Has(string key)
        {
            return Find(key) != null;
        }

        /// <summary>Changes what a goal says (the next step). Ignored if there is no such goal.</summary>
        public static void SetDetail(string key, string detail)
        {
            Objective goal = Find(key);
            if (goal != null && goal.Detail != detail)
            {
                goal.Detail = detail ?? string.Empty;
                goal.Updated = Time.unscaledTime;
                Version++;
            }
        }

        /// <summary>A short line under the goal, such as "only at night" (empty: none).</summary>
        public static void SetNote(string key, string note)
        {
            Objective goal = Find(key);
            note = note ?? string.Empty;
            if (goal != null && goal.Note != note)
            {
                goal.Note = note;
                Version++;
            }
        }

        /// <summary>A running timer for a goal ("12 s left"), or empty to hide it.</summary>
        public static void SetTimer(string key, string timer)
        {
            Objective goal = Find(key);
            timer = timer ?? string.Empty;
            if (goal != null && goal.Timer != timer)
            {
                goal.Timer = timer;
                Version++;
            }
        }

        /// <summary>The goal is done (or gone): it leaves the list, with a line in the log.</summary>
        public static void Complete(string key, string logLine = null)
        {
            Objective goal = Find(key);
            if (goal == null)
            {
                return;
            }

            Goals.Remove(goal);
            Record(string.IsNullOrEmpty(logLine) ? "Done: " + goal.Title : logLine, HudTone.Good);
            Version++;
        }

        /// <summary>Removes every goal whose key starts with this (a new round).</summary>
        public static void ClearObjectives(string prefix = "")
        {
            if (Goals.RemoveAll(goal => goal.Key.StartsWith(prefix)) > 0)
            {
                Version++;
            }
        }

        /// <summary>Adds a line to the log (toasts and banners do this on their own).</summary>
        public static void Record(string text, HudTone tone)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            // The same words again within a few seconds are one message.
            if (Entries.Count > 0)
            {
                Entry last = Entries[Entries.Count - 1];
                if (last.Text == text && Time.unscaledTime - (_since + last.At) < 5f)
                {
                    return;
                }
            }

            Entries.Add(new Entry { At = Time.unscaledTime - _since, Text = text, Tone = tone });
            if (Entries.Count > MaxLog)
            {
                Entries.RemoveAt(0);
            }

            Version++;
        }

        /// <summary>A fresh start (a new scene): everything is forgotten.</summary>
        public static void Clear()
        {
            Goals.Clear();
            Entries.Clear();
            _since = Time.unscaledTime;
            Version++;
        }

        /// <summary>"m:ss" since the journal started, for the log.</summary>
        public static string Stamp(Entry entry)
        {
            int seconds = Mathf.Max(0, Mathf.FloorToInt(entry.At));
            return $"{seconds / 60}:{seconds % 60:00}";
        }

        private static Objective Find(string key)
        {
            foreach (Objective goal in Goals)
            {
                if (goal.Key == key)
                {
                    return goal;
                }
            }

            return null;
        }
    }
}
