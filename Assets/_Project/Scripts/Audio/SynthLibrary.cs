using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// Stand-in sounds made from simple waves and noise at startup, for events no free pack covers well (whooshes,
    /// spells, creatures, fanfares). Every one is a placeholder in the registry; a dropped-in final file wins
    /// (<see cref="Sfx.ClipFor"/>). Built once, on first use.
    /// </summary>
    public static class SynthLibrary
    {
        public static AudioClip Whoosh => SynthSounds.Make("Whoosh", 0.32f, (t, n) =>
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.32f) * Mathf.PI);
            return n * env * env * 1.6f;
        });

        public static AudioClip HeavyWhoosh => SynthSounds.Make("HeavyWhoosh", 0.55f, (t, n) =>
        {
            float x = Mathf.Clamp01(t / 0.55f);
            float env = Mathf.Pow(Mathf.Sin(x * Mathf.PI), 1.5f);
            return (n * 1.4f + Mathf.Sin(t * 90f * Mathf.PI * 2f) * 0.15f) * env;
        });

        public static AudioClip Twang => SynthSounds.Make("Twang", 0.45f, (t, n) =>
        {
            float f = 180f + 60f * Mathf.Exp(-t * 20f);
            return (Mathf.Sin(t * f * Mathf.PI * 2f) * 0.6f + Saw(t * f) * 0.2f + n * 0.3f * Mathf.Exp(-t * 40f)) * Mathf.Exp(-t * 9f);
        });

        public static AudioClip Impact => SynthSounds.Make("Impact", 0.45f, (t, n) =>
        {
            float body = Mathf.Sin(t * (140f - 80f * t) * Mathf.PI * 2f) * Mathf.Exp(-t * 9f);
            return (n * 1.2f * Mathf.Exp(-t * 18f) + body * 0.6f) * 0.9f;
        });

        public static AudioClip Dodge => SynthSounds.Make("Dodge", 0.4f, (t, n) => n * Mathf.Sin(Mathf.Clamp01(t / 0.4f) * Mathf.PI) * 1.2f);

        public static AudioClip Fire => SynthSounds.Make("Fire", 1.2f, (t, n) =>
        {
            float crackle = Random.value < 0.004f ? 1f : 0f;
            return (n * 0.9f * (0.7f + 0.3f * Mathf.PerlinNoise(t * 12f, 0f)) + crackle * 0.6f) * Mathf.Clamp01(t * 10f) * Mathf.Clamp01((1.2f - t) * 6f);
        });

        public static AudioClip Lightning => SynthSounds.Make("Lightning", 0.8f, (t, n) =>
        {
            float buzz = Mathf.Sign(Mathf.Sin(t * 120f * Mathf.PI * 2f)) * 0.25f;
            float crack = (Random.value * 2f - 1f) * Mathf.Exp(-t * 14f);
            return (crack * 0.9f + (buzz + n * 0.4f) * Mathf.Exp(-t * 3f)) * 0.9f;
        });

        public static AudioClip SunBolt => SynthSounds.Make("SunBolt", 0.6f, (t, n) =>
        {
            float f = 900f - 500f * t;
            return (Mathf.Sin(t * f * Mathf.PI * 2f) * 0.4f + Mathf.Sin(t * f * 1.5f * Mathf.PI * 2f) * 0.2f + n * 0.2f) * Mathf.Exp(-t * 4f);
        });

        public static AudioClip Blink => SynthSounds.Make("Blink", 0.35f, (t, n) =>
        {
            float f = 400f + 2400f * t;
            return Mathf.Sin(t * f * Mathf.PI * 2f) * 0.35f * Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI) + n * 0.3f * Mathf.Exp(-t * 10f);
        });

        public static AudioClip Vines => SynthSounds.Make("Vines", 0.9f, (t, n) =>
        {
            float rustle = n * (0.5f + 0.5f * Mathf.PerlinNoise(t * 30f, 1f));
            float creak = Mathf.Sin(t * (90f + 30f * Mathf.Sin(t * 7f)) * Mathf.PI * 2f) * 0.25f;
            return (rustle * 0.8f + creak) * Mathf.Clamp01(t * 8f) * Mathf.Exp(-t * 2f);
        });

        public static AudioClip Wave => SynthSounds.Make("Wave", 1.6f, (t, n) =>
        {
            float swell = Mathf.Sin(Mathf.Clamp01(t / 1.6f) * Mathf.PI);
            return n * swell * swell * 1.5f + Mathf.Sin(t * 55f * Mathf.PI * 2f) * 0.2f * swell;
        });

        public static AudioClip Drain => SynthSounds.Make("Drain", 1.4f, (t, n) =>
        {
            float f = 160f + 40f * Mathf.Sin(t * 6f);
            return (Mathf.Sin(t * f * Mathf.PI * 2f) * 0.35f + Mathf.Sin(t * f * 1.01f * Mathf.PI * 2f) * 0.35f + n * 0.15f) * Mathf.Sin(Mathf.Clamp01(t / 1.4f) * Mathf.PI);
        });

        public static AudioClip Shield => SynthSounds.Make("Shield", 1.0f, (t, n) =>
            (Mathf.Sin(t * 440f * Mathf.PI * 2f) + Mathf.Sin(t * 660f * Mathf.PI * 2f) * 0.5f + Mathf.Sin(t * 880f * Mathf.PI * 2f) * 0.3f) * 0.25f * Mathf.Exp(-t * 3f));

        public static AudioClip WarCry => SynthSounds.Make("WarCry", 1.1f, (t, n) =>
        {
            float f = 140f + 50f * Mathf.Clamp01(t * 3f);
            return (Saw(t * f) * 0.4f + Saw(t * f * 1.5f) * 0.2f + n * 0.25f) * Mathf.Clamp01(t * 8f) * Mathf.Clamp01((1.1f - t) * 4f);
        });

        public static AudioClip Heal => SynthSounds.Make("Heal", 1.0f, (t, n) =>
        {
            float a = Mathf.Sin(t * 523f * Mathf.PI * 2f) * Mathf.Exp(-t * 4f);
            float b = t > 0.12f ? Mathf.Sin(t * 659f * Mathf.PI * 2f) * Mathf.Exp(-(t - 0.12f) * 4f) : 0f;
            float c = t > 0.24f ? Mathf.Sin(t * 784f * Mathf.PI * 2f) * Mathf.Exp(-(t - 0.24f) * 3f) : 0f;
            return (a + b + c) * 0.3f;
        });

        public static AudioClip Screech => SynthSounds.Make("Screech", 0.6f, (t, n) =>
        {
            float f = 1400f + 500f * Mathf.Sin(t * 30f);
            return (Saw(t * f) * 0.35f + n * 0.3f) * Mathf.Sin(Mathf.Clamp01(t / 0.6f) * Mathf.PI);
        });

        public static AudioClip Growl => SynthSounds.Make("Growl", 1.0f, (t, n) =>
        {
            float f = 70f + 15f * Mathf.PerlinNoise(t * 8f, 2f);
            return (Saw(t * f) * 0.5f + n * 0.4f) * Mathf.Sin(Mathf.Clamp01(t / 1f) * Mathf.PI);
        });

        public static AudioClip Roar => SynthSounds.Make("Roar", 2.2f, (t, n) =>
        {
            float f = 85f + 40f * Mathf.Sin(Mathf.Clamp01(t / 2.2f) * Mathf.PI);
            float env = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((2.2f - t) * 2f);
            return (Saw(t * f) * 0.45f + Saw(t * f * 1.02f) * 0.3f + n * 0.5f) * env;
        });

        public static AudioClip Boom => SynthSounds.Make("Boom", 1.4f, (t, n) =>
            (Mathf.Sin(t * (60f - 25f * t) * Mathf.PI * 2f) * 0.8f + n * 0.5f * Mathf.Exp(-t * 8f)) * Mathf.Exp(-t * 3f));

        public static AudioClip Stomp => SynthSounds.Make("Stomp", 0.4f, (t, n) =>
            (Mathf.Sin(t * 55f * Mathf.PI * 2f) * 0.7f + n * 0.4f) * Mathf.Exp(-t * 12f));

        public static AudioClip Gong => SynthSounds.Make("Gong", 3.5f, (t, n) =>
        {
            float s = Mathf.Sin(t * 110f * Mathf.PI * 2f) + Mathf.Sin(t * 167f * Mathf.PI * 2f) * 0.6f + Mathf.Sin(t * 243f * Mathf.PI * 2f) * 0.4f + Mathf.Sin(t * 331f * Mathf.PI * 2f) * 0.25f;
            return s * 0.25f * Mathf.Exp(-t * 1.1f) * Mathf.Clamp01(t * 200f);
        });

        public static AudioClip Fanfare => SynthSounds.Make("Fanfare", 2.6f, (t, n) =>
        {
            float[] notes = { 392f, 523f, 659f, 784f };
            int i = Mathf.Min(3, Mathf.FloorToInt(t / 0.32f));
            float local = t - i * 0.32f;
            float env = i == 3 ? Mathf.Exp(-local * 1.2f) : Mathf.Exp(-local * 5f);
            return (Saw(t * notes[i]) * 0.3f + Mathf.Sin(t * notes[i] * Mathf.PI * 2f) * 0.3f) * env;
        });

        public static AudioClip Lament => SynthSounds.Make("Lament", 3.0f, (t, n) =>
        {
            float[] notes = { 330f, 311f, 262f };
            int i = Mathf.Min(2, Mathf.FloorToInt(t / 0.8f));
            float local = t - i * 0.8f;
            float vib = 1f + 0.006f * Mathf.Sin(t * 30f);
            return Mathf.Sin(t * notes[i] * vib * Mathf.PI * 2f) * 0.35f * Mathf.Clamp01(local * 10f) * (i == 2 ? Mathf.Exp(-local * 0.9f) : 1f);
        });

        public static AudioClip Bell => SynthSounds.Make("SmallBell", 1.2f, (t, n) =>
            (Mathf.Sin(t * 1320f * Mathf.PI * 2f) + Mathf.Sin(t * 1980f * Mathf.PI * 2f) * 0.4f) * 0.25f * Mathf.Exp(-t * 4f));

        public static AudioClip Death => SynthSounds.Make("DeathThud", 0.9f, (t, n) =>
            (Mathf.Sin(t * (90f - 40f * t) * Mathf.PI * 2f) * 0.6f + n * 0.4f) * Mathf.Exp(-t * 5f));

        public static AudioClip Ladder => SynthSounds.Make("LadderRung", 0.18f, (t, n) =>
            (Mathf.Sin(t * 240f * Mathf.PI * 2f) * 0.4f + n * 0.4f) * Mathf.Exp(-t * 30f));

        public static AudioClip Splash => SynthSounds.Splash;
        public static AudioClip Thunder => SynthSounds.Thunder;
        public static AudioClip Horn => SynthSounds.Horn;
        public static AudioClip Owl => SynthSounds.Owl;
        public static AudioClip Wail => SynthSounds.Wail;
        public static AudioClip Chime => SynthSounds.Chime;
        public static AudioClip Bellows => SynthSounds.Bellows;

        private static float Saw(float x)
        {
            return Mathf.Repeat(x, 1f) * 2f - 1f;
        }
    }
}
