using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// Placeholder sounds made from simple waves at startup (no audio files needed): thunder, a war horn, an owl
    /// cry, a ghostly wail, a holy chime, bellows, a splash. Replace any with a real clip later by changing what
    /// the property returns. <see cref="PlayAt"/> plays a sound in the world, heard across the island if asked.
    /// </summary>
    public static class SynthSounds
    {
        private const int Rate = 22050;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Cache.Clear();
        }

        public static AudioClip Thunder => Make("Thunder", 3.2f, (t, n) =>
        {
            float env = Mathf.Exp(-t * 1.3f) * Mathf.Clamp01(t * 30f);
            float rumble = Mathf.PerlinNoise(t * 40f, 0.3f) * 2f - 1f;
            float crack = t < 0.25f ? (Random.value * 2f - 1f) * (1f - t * 4f) : 0f;
            return (rumble * 0.8f + crack * 0.6f + n * 0.25f) * env;
        });

        public static AudioClip Horn => Make("Horn", 2.6f, (t, n) =>
        {
            float env = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((2.6f - t) * 2f);
            float f = 110f + Mathf.Sin(t * 5f) * 1.5f;
            float wave = Saw(t * f) * 0.5f + Saw(t * f * 1.5f) * 0.25f + Saw(t * f * 2f) * 0.15f;
            return wave * env * 0.6f;
        });

        public static AudioClip Owl => Make("Owl", 1.9f, (t, n) =>
        {
            // "hoo... hoo-hoo"
            float a = Hoot(t, 0f, 0.45f), b = Hoot(t, 0.9f, 0.3f), c = Hoot(t, 1.3f, 0.5f);
            float f = 380f - 40f * Mathf.Repeat(t * 2f, 1f);
            return Mathf.Sin(t * f * Mathf.PI * 2f) * (a + b + c) * 0.7f;
        });

        public static AudioClip Wail => Make("Wail", 3.5f, (t, n) =>
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / 3.5f) * Mathf.PI);
            float f = 300f + 180f * Mathf.Sin(t * 1.6f) + 12f * Mathf.Sin(t * 30f);
            return (Mathf.Sin(t * f * Mathf.PI * 2f) * 0.6f + n * 0.12f) * env * 0.6f;
        });

        public static AudioClip Chime => Make("Chime", 2.4f, (t, n) =>
        {
            float env = Mathf.Exp(-t * 1.8f);
            float w = Mathf.Sin(t * 880f * Mathf.PI * 2f) + 0.6f * Mathf.Sin(t * 1320f * Mathf.PI * 2f) + 0.35f * Mathf.Sin(t * 1760f * Mathf.PI * 2f);
            return w * env * 0.35f;
        });

        public static AudioClip Bellows => Make("Bellows", 0.8f, (t, n) =>
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.8f) * Mathf.PI);
            return n * env * 0.5f;
        });

        public static AudioClip Splash => Make("Splash", 1.6f, (t, n) =>
        {
            float env = Mathf.Exp(-t * 2.5f) * Mathf.Clamp01(t * 20f);
            return n * env * 0.7f;
        });

        /// <summary>
        /// Plays a clip at a point. `heardAcrossMap` makes it carry over the whole island, quieter with distance
        /// (signals); otherwise it fades out within about 60 m.
        /// </summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, bool heardAcrossMap = false)
        {
            if (clip == null)
            {
                return;
            }

            // Every signal goes through the sound system, so a final file dropped in for its id replaces it.
            string id = clip.name switch
            {
                "Thunder" => heardAcrossMap ? "sfx_signal_thunder" : "sfx_thunder",
                "Horn" => "sfx_signal_horn",
                "Owl" => "sfx_signal_owl",
                "Wail" => "sfx_signal_wail",
                "Chime" => "sfx_signal_chime",
                "Bellows" => "sfx_signal_bellows",
                "Splash" => "sfx_signal_splash",
                _ => null,
            };

            if (id != null && SurvivalGame.Audio.Sfx.Play(id, position, volume, 1f, heardAcrossMap ? -1f : 60f) != null)
            {
                return;
            }

            GameObject go = new GameObject("Sound " + clip.name);
            go.transform.position = position;
            AudioSource source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volume;
            source.spatialBlend = heardAcrossMap ? 0.6f : 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = heardAcrossMap ? 60f : 4f;
            source.maxDistance = heardAcrossMap ? 1600f : 60f;
            source.dopplerLevel = 0f;
            source.Play();
            Object.Destroy(go, clip.length + 0.2f);
        }

        private static float Hoot(float t, float start, float length)
        {
            float x = (t - start) / length;
            return x < 0f || x > 1f ? 0f : Mathf.Sin(x * Mathf.PI);
        }

        private static float Saw(float x)
        {
            return Mathf.Repeat(x, 1f) * 2f - 1f;
        }

        /// <summary>
        /// Makes (once) a mono clip of this length from a wave function of time and smoothed noise; used by the stand-in
        /// sounds of the audio system (<c>Audio/SynthLibrary</c>).
        /// </summary>
        public static AudioClip Make(string name, float seconds, System.Func<float, float, float> wave)
        {
            if (Cache.TryGetValue(name, out AudioClip clip) && clip != null)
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
                float noise = Random.value * 2f - 1f;
                smooth = Mathf.Lerp(smooth, noise, 0.25f);
                data[i] = Mathf.Clamp(wave(i / (float)Rate, smooth), -1f, 1f);
            }

            Random.state = saved;
            clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            Cache[name] = clip;
            return clip;
        }
    }
}
