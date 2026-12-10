using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.UI
{
    /// <summary>How a message is coloured.</summary>
    public enum HudTone
    {
        Normal,
        Gold,
        Danger,
        Calm,
        Good,
    }

    /// <summary>
    /// The one system for words that appear over the game: big announcements and countdowns in the banner
    /// (only one is ever shown), short notices (toasts) at the left, and the match's status line. Anything that wants
    /// to say something calls this; <see cref="HudMessageView"/> and <see cref="HudStatusPanel"/> draw it, each in its
    /// own zone (<see cref="HudLayout"/>), so nothing stacks on top of anything else.
    ///
    /// Banner rules: a held message (a countdown, "Eliminated", the winner) shows while it is held, highest priority
    /// first; otherwise announcements play one after another from a queue. Repeats of the same words are dropped.
    /// </summary>
    public static class HudMessages
    {
        public sealed class Banner
        {
            public string Key;
            public string Title;
            public string Subtitle;
            public HudTone Tone;
            public int Priority;
            public float Seconds;
            public float ShownAt = -1f;
        }

        public sealed class Toast
        {
            public string Text;
            public HudTone Tone;
            public float ShownAt;
            public float Seconds = ToastSeconds;
        }

        /// <summary>The shortest time a toast stays up. Longer ones stay longer (<see cref="ReadingSeconds"/>).</summary>
        public const float ToastSeconds = 5f;
        private const float LongestToast = 15f;

        // About 15 characters a second while also playing, plus a moment to notice the message.
        private const float CharactersPerSecond = 15f;
        private const float NoticeSeconds = 2f;
        private const int MaxQueued = 4;

        private static readonly List<Banner> Queue = new List<Banner>();
        private static readonly Dictionary<string, Banner> Held = new Dictionary<string, Banner>();
        private static readonly List<Toast> Toasts = new List<Toast>();

        /// <summary>A line about the match when no trial is running (lobby, practice), drawn in the status panel.</summary>
        public static string MatchStatus { get; set; } = string.Empty;

        public static IReadOnlyList<Toast> ActiveToasts => Toasts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Queue.Clear();
            Held.Clear();
            Toasts.Clear();
            MatchStatus = string.Empty;
        }

        /// <summary>A big message in the banner for a few seconds. Waits its turn behind the one showing.</summary>
        public static void Announce(string title, string subtitle = "", HudTone tone = HudTone.Gold, float seconds = 3.5f)
        {
            if (string.IsNullOrEmpty(title))
            {
                return;
            }

            foreach (Banner queued in Queue)
            {
                if (queued.Title == title && queued.Subtitle == subtitle)
                {
                    return;
                }
            }

            // A long queue means old news: drop the oldest that has not started.
            if (Queue.Count >= MaxQueued)
            {
                Queue.RemoveAt(Queue[0].ShownAt >= 0f && Queue.Count > 1 ? 1 : 0);
            }

            subtitle = subtitle ?? string.Empty;
            seconds = Mathf.Max(seconds, Mathf.Min(9f, ReadingSeconds(title.Length + subtitle.Length) - 1f));
            Queue.Add(new Banner { Title = title, Subtitle = subtitle, Tone = tone, Seconds = seconds });
            HudJournal.Record(string.IsNullOrEmpty(subtitle) ? title : title + ": " + subtitle, tone);
        }

        /// <summary>
        /// Announces text written as "Title\nmore lines": the first line is the title, the rest the subtitle.
        /// </summary>
        public static void AnnounceLines(string text, HudTone tone = HudTone.Gold, float seconds = 4f)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            int split = text.IndexOf('\n');
            Announce(split < 0 ? text : text.Substring(0, split),
                split < 0 ? string.Empty : text.Substring(split + 1).Replace("\n", "   "), tone, seconds);
        }

        /// <summary>Shows a message in the banner until <see cref="Release"/> is called with the same key.</summary>
        public static void Hold(string key, string title, string subtitle = "", HudTone tone = HudTone.Gold, int priority = 10)
        {
            if (!Held.TryGetValue(key, out Banner banner))
            {
                banner = new Banner { Key = key };
                Held[key] = banner;
            }

            banner.Title = title;
            banner.Subtitle = subtitle ?? string.Empty;
            banner.Tone = tone;
            banner.Priority = priority;
        }

        public static void Release(string key)
        {
            Held.Remove(key);
        }

        public static bool IsHeld(string key)
        {
            return Held.ContainsKey(key);
        }

        /// <summary>A short notice at the left of the screen. The same words again just refresh the old one.</summary>
        public static void Notify(string text, HudTone tone = HudTone.Normal)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            float now = Time.unscaledTime;
            HudJournal.Record(text, tone);
            foreach (Toast toast in Toasts)
            {
                if (toast.Text == text)
                {
                    toast.ShownAt = now;
                    return;
                }
            }

            // Important news (gold, danger) stays a little longer than chatter.
            float seconds = ReadingSeconds(text.Length) + (tone == HudTone.Gold || tone == HudTone.Danger ? 1.5f : 0f);
            Toasts.Add(new Toast { Text = text, Tone = tone, ShownAt = now, Seconds = Mathf.Clamp(seconds, ToastSeconds, LongestToast) });
            while (Toasts.Count > HudLayout.ToastRows)
            {
                Toasts.RemoveAt(0);
            }
        }

        /// <summary>Drops everything shown or waiting (a new match, leaving to the menu).</summary>
        public static void Clear()
        {
            Queue.Clear();
            Held.Clear();
            Toasts.Clear();
        }

        /// <summary>What the banner shows now, or null. Called once a frame by the view.</summary>
        public static Banner Current()
        {
            float now = Time.unscaledTime;
            Toasts.RemoveAll(toast => now - toast.ShownAt > toast.Seconds);

            Banner held = null;
            foreach (Banner banner in Held.Values)
            {
                if (held == null || banner.Priority > held.Priority)
                {
                    held = banner;
                }
            }

            if (held != null)
            {
                return held;
            }

            while (Queue.Count > 0)
            {
                Banner next = Queue[0];
                if (next.ShownAt < 0f)
                {
                    next.ShownAt = now;
                }

                if (now - next.ShownAt < next.Seconds)
                {
                    return next;
                }

                Queue.RemoveAt(0);
            }

            return null;
        }

        /// <summary>How long a message of this many characters needs to be read comfortably.</summary>
        public static float ReadingSeconds(int characters)
        {
            return NoticeSeconds + characters / CharactersPerSecond;
        }

        public static Color ColorOf(HudTone tone)
        {
            switch (tone)
            {
                case HudTone.Gold: return HudLayout.Gold;
                case HudTone.Danger: return HudLayout.Crimson;
                case HudTone.Calm: return HudLayout.Calm;
                case HudTone.Good: return HudLayout.Good;
                default: return HudLayout.Parchment;
            }
        }
    }
}
