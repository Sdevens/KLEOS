using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// The narrator script: every line the Fates can say, read once from Resources/Narration/FatesScript.txt (one row
    /// per line, tab-separated: id, event, speaker, audience, priority, text, delivery, goal). Lines sharing an event
    /// are variants; <see cref="Pick"/> rotates them through a shuffle bag kept in PlayerPrefs, so the same line does not
    /// come back until the others have been heard, across matches too. Every computer reads the same file, so lines
    /// travel over the network as their index.
    /// </summary>
    public static class FatesScript
    {
        public const string ResourcePath = "Narration/FatesScript";

        /// <summary>Where the voice files live under a Resources folder: Narration/&lt;Speaker&gt;/&lt;line id&gt;.</summary>
        public const string AudioRoot = "Narration";

        private static List<FateLine> _lines;
        private static Dictionary<string, List<FateLine>> _byEvent;
        private static Dictionary<string, FateLine> _byId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _lines = null;
            _byEvent = null;
            _byId = null;
        }

        public static IReadOnlyList<FateLine> Lines
        {
            get
            {
                Load();
                return _lines;
            }
        }

        public static FateLine Get(int index)
        {
            Load();
            return index >= 0 && index < _lines.Count ? _lines[index] : null;
        }

        public static FateLine Find(string id)
        {
            Load();
            return id != null && _byId.TryGetValue(id, out FateLine line) ? line : null;
        }

        public static bool HasEvent(string evt)
        {
            Load();
            return evt != null && _byEvent.ContainsKey(evt);
        }

        /// <summary>
        /// The next variant for an event: a shuffle bag, so every variant is heard before any repeats. The bag is saved
        /// on this computer, so a new match carries on where the last one stopped. Null if the event has no lines.
        /// </summary>
        public static FateLine Pick(string evt)
        {
            Load();
            if (evt == null || !_byEvent.TryGetValue(evt, out List<FateLine> variants) || variants.Count == 0)
            {
                return null;
            }

            if (variants.Count == 1)
            {
                return variants[0];
            }

            string key = "fates.bag." + evt;
            List<int> left = new List<int>();
            foreach (string part in PlayerPrefs.GetString(key, string.Empty).Split(','))
            {
                if (int.TryParse(part, out int i) && i >= 0 && i < variants.Count && !left.Contains(i))
                {
                    left.Add(i);
                }
            }

            if (left.Count == 0)
            {
                int last = PlayerPrefs.GetInt(key + ".last", -1);
                for (int i = 0; i < variants.Count; i++)
                {
                    if (i != last)
                    {
                        left.Add(i);
                    }
                }

                // The one heard last goes at the end of the new bag, never first.
                Shuffle(left);
                if (last >= 0 && last < variants.Count)
                {
                    left.Add(last);
                }
            }

            int chosen = left[0];
            left.RemoveAt(0);
            PlayerPrefs.SetString(key, string.Join(",", left));
            PlayerPrefs.SetInt(key + ".last", chosen);
            return variants[chosen];
        }

        /// <summary>Re-reads the file (after editing it while the game runs).</summary>
        public static void Reload()
        {
            _lines = null;
            Load();
        }

        private static void Load()
        {
            if (_lines != null)
            {
                return;
            }

            _lines = new List<FateLine>();
            _byEvent = new Dictionary<string, List<FateLine>>();
            _byId = new Dictionary<string, FateLine>();
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                Debug.LogWarning("The Fates: no narrator script at Resources/" + ResourcePath + ".txt");
                return;
            }

            Parse(asset.text, _lines);
            foreach (FateLine line in _lines)
            {
                _byId[line.Id] = line;
                if (!_byEvent.TryGetValue(line.Event, out List<FateLine> list))
                {
                    list = new List<FateLine>();
                    _byEvent[line.Event] = list;
                }

                list.Add(line);
            }
        }

        /// <summary>Reads the tab-separated rows (also used by the editor export).</summary>
        public static void Parse(string text, List<FateLine> into)
        {
            string[] rows = text.Replace("\r", string.Empty).Split('\n');
            foreach (string row in rows)
            {
                if (row.Length == 0 || row.StartsWith("#", StringComparison.Ordinal) || row.StartsWith("id\t", StringComparison.Ordinal))
                {
                    continue;
                }

                string[] c = row.Split('\t');
                if (c.Length < 6 || c[0].Trim().Length == 0)
                {
                    continue;
                }

                FateLine line = new FateLine
                {
                    Index = into.Count,
                    Id = c[0].Trim(),
                    Event = c[1].Trim(),
                    Speaker = ParseEnum(c[2], FateSpeaker.Lachesis),
                    Audience = ParseEnum(c[3], FateAudience.All),
                    Priority = ParseEnum(c[4], FatePriority.Flavor),
                    Text = c[5].Trim(),
                    Delivery = c.Length > 6 ? c[6].Trim() : string.Empty,
                };

                string goal = c.Length > 7 ? c[7].Trim() : string.Empty;
                int bar = goal.IndexOf('|');
                line.GoalTitle = bar >= 0 ? goal.Substring(0, bar).Trim() : goal;
                line.GoalDetail = bar >= 0 ? goal.Substring(bar + 1).Trim() : string.Empty;
                into.Add(line);
            }
        }

        private static T ParseEnum<T>(string value, T fallback) where T : struct
        {
            return Enum.TryParse(value.Trim(), true, out T parsed) ? parsed : fallback;
        }

        private static void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
