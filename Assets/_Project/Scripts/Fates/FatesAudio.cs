using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// Finds the recorded voice of a line, or makes the placeholder sounds when there is none.
    /// Recorded voices live in any Resources folder (this project: Assets/_Project/Resources/Narration):
    ///   Narration/Clotho/&lt;id&gt;, Narration/Lachesis/&lt;id&gt;, Narration/Atropos/&lt;id&gt;  (.wav, .ogg or .mp3)
    ///   Narration/Chorus/&lt;id&gt;  one file already mixed from the three voices, or else
    ///   Narration/Chorus/&lt;id&gt;_Clotho, _Lachesis, _Atropos  three files the game overlaps a moment apart.
    /// A line with no file gets a soft hum (a different pitch per sister) under its subtitle.
    /// </summary>
    public static class FatesAudio
    {
        /// <summary>How far apart the three chorus voices start, in seconds, so they overlap instead of matching.</summary>
        public static readonly float[] ChorusOffsets = { 0f, 0.07f, 0.15f };

        private const int Rate = 22050;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();
        private static readonly Dictionary<string, AudioClip> Synth = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Cache.Clear();
            Synth.Clear();
        }

        /// <summary>Resources path (no extension) of a line's own file for one speaker.</summary>
        public static string PathFor(FateLine line, FateSpeaker voice)
        {
            return line.Speaker == FateSpeaker.All
                ? $"{FatesScript.AudioRoot}/Chorus/{line.Id}_{voice}"
                : $"{FatesScript.AudioRoot}/{line.Speaker}/{line.Id}";
        }

        /// <summary>
        /// The recorded clips of a line: one clip, or for a chorus line without a mixed file, up to three (one per sister).
        /// Empty when nothing was recorded.
        /// </summary>
        public static List<AudioClip> Clips(FateLine line)
        {
            List<AudioClip> clips = new List<AudioClip>();
            if (line.Speaker != FateSpeaker.All)
            {
                AddIfFound(clips, $"{FatesScript.AudioRoot}/{line.Speaker}/{line.Id}");
                return clips;
            }

            AddIfFound(clips, $"{FatesScript.AudioRoot}/Chorus/{line.Id}");
            if (clips.Count == 0)
            {
                AddIfFound(clips, PathFor(line, FateSpeaker.Clotho));
                AddIfFound(clips, PathFor(line, FateSpeaker.Lachesis));
                AddIfFound(clips, PathFor(line, FateSpeaker.Atropos));
            }

            return clips;
        }

        public static bool HasAudio(FateLine line)
        {
            return Clips(line).Count > 0;
        }

        private static void AddIfFound(List<AudioClip> clips, string path)
        {
            if (!Cache.TryGetValue(path, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>(path);
                Cache[path] = clip;
            }

            if (clip != null)
            {
                clips.Add(clip);
            }
        }

        /// <summary>Forgets what was looked up, so newly added files are found (developer panel).</summary>
        public static void Forget()
        {
            Cache.Clear();
        }

        /// <summary>The soft placeholder cue for a speaker with no recording: a breath and a low hum.</summary>
        public static AudioClip Placeholder(FateSpeaker speaker)
        {
            float pitch = speaker == FateSpeaker.Clotho ? 523f : speaker == FateSpeaker.Lachesis ? 392f : 262f;
            bool chord = speaker == FateSpeaker.All;
            return Make("Fates cue " + speaker, 1.1f, (t, n) =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 1.1f) * Mathf.PI);
                env *= env;
                float hum = chord
                    ? (Sine(t, 262f) + Sine(t, 392f) + Sine(t, 523f)) / 3f
                    : Sine(t, pitch) * 0.7f + Sine(t, pitch * 1.5f) * 0.2f;
                float shimmer = 1f + 0.15f * Mathf.Sin(t * 9f);
                return (hum * shimmer * 0.22f + n * 0.08f) * env;
            });
        }

        /// <summary>A soft scissor snip: two small metal clicks and a thin ring.</summary>
        public static AudioClip Snip => Make("Fates snip", 0.5f, (t, n) =>
        {
            float click = Click(t, 0f) + Click(t, 0.075f) * 1.3f;
            float ring = t > 0.075f ? Sine(t, 3100f) * Mathf.Exp(-(t - 0.075f) * 18f) * 0.25f : 0f;
            return click * 0.6f + ring;
        });

        private static float Click(float t, float start)
        {
            float x = t - start;
            return x < 0f || x > 0.02f ? 0f : (Random.value * 2f - 1f) * (1f - x / 0.02f);
        }

        private static float Sine(float t, float frequency)
        {
            return Mathf.Sin(t * frequency * Mathf.PI * 2f);
        }

        private static AudioClip Make(string name, float seconds, System.Func<float, float, float> wave)
        {
            if (Synth.TryGetValue(name, out AudioClip clip) && clip != null)
            {
                return clip;
            }

            int count = Mathf.CeilToInt(seconds * Rate);
            float[] data = new float[count];
            Random.State saved = Random.state;
            Random.InitState(name.GetHashCode());
            float smooth = 0f;
            for (int i = 0; i < count; i++)
            {
                smooth = Mathf.Lerp(smooth, Random.value * 2f - 1f, 0.2f);
                data[i] = Mathf.Clamp(wave(i / (float)Rate, smooth), -1f, 1f);
            }

            Random.state = saved;
            clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            Synth[name] = clip;
            return clip;
        }
    }
}
