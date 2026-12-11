using System;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// Stand-in ambience loops made from noise and simple voices (no files): wind, birds, cicadas, crickets, the sea,
    /// rain, the empty city, the colosseum's hollow air and the tunnels. Every one is a registry placeholder (amb_*);
    /// a dropped-in final loop replaces it. Pure maths, run on a worker thread by <see cref="AmbienceDirector"/>.
    /// </summary>
    public static class AmbienceSynth
    {
        public static readonly string[] Loops =
        {
            "amb_wind", "amb_birds", "amb_cicadas", "amb_crickets", "amb_sea", "amb_rain", "amb_city", "amb_colosseum", "amb_tunnel",
        };

        private const float Seconds = 18f;

        public static float[] Render(string id)
        {
            Random random = new Random(id.GetHashCode());
            float[] b = new float[(int)((Seconds + 2f) * Dsp.Rate)];
            switch (id)
            {
                case "amb_wind":
                    Dsp.Noise(b, 0.5f, t => 0.035f + 0.025f * Wave(t, 0.11f), t => 0.55f + 0.45f * Wave(t, 0.07f, 1.3f), random);
                    break;
                case "amb_birds":
                    Dsp.Noise(b, 0.08f, t => 0.03f, t => 1f, random);
                    for (int i = 0; i < 26; i++)
                    {
                        int start = random.Next(0, b.Length - Dsp.Rate);
                        float pitch = 2200f + (float)random.NextDouble() * 2200f;
                        int notes = random.Next(2, 6);
                        for (int n = 0; n < notes; n++)
                        {
                            Dsp.Chirp(b, start + n * (int)(0.11f * Dsp.Rate), pitch * (1f + (float)random.NextDouble() * 0.15f), 0.08f, 0.12f);
                        }
                    }

                    break;
                case "amb_cicadas":
                    for (int i = 0; i < 4; i++)
                    {
                        int start = random.Next(0, b.Length / 2);
                        Dsp.Buzz(b, start, 4300f + i * 260f, 6f + (float)random.NextDouble() * 6f, 42f + i * 3f, 0.05f);
                    }

                    break;
                case "amb_crickets":
                    Dsp.Noise(b, 0.05f, t => 0.02f, t => 1f, random);
                    for (float t = 0f; t < Seconds + 1f; t += 0.9f + (float)random.NextDouble() * 0.5f)
                    {
                        Dsp.Buzz(b, (int)(t * Dsp.Rate), 4600f + (float)random.NextDouble() * 300f, 0.22f, 26f, 0.07f);
                    }

                    break;
                case "amb_sea":
                    Dsp.Noise(b, 0.6f, t => 0.05f + 0.05f * Wave(t, 0.125f), t => 0.3f + 0.7f * Math.Max(0f, Wave(t, 0.125f)), random);
                    break;
                case "amb_rain":
                    Dsp.Noise(b, 0.35f, t => 0.35f, t => 1f, random);
                    for (int i = 0; i < 300; i++)
                    {
                        Dsp.Drum(b, random.Next(0, b.Length - Dsp.Rate), false, 0.05f + (float)random.NextDouble() * 0.05f, random);
                    }

                    break;
                case "amb_city":
                    Dsp.Noise(b, 0.35f, t => 0.02f + 0.01f * Wave(t, 0.09f), t => 0.5f + 0.5f * Wave(t, 0.05f, 2f), random);
                    for (int i = 0; i < 5; i++)
                    {
                        // A loose shutter knocking somewhere, a far crow.
                        int start = random.Next(0, b.Length - Dsp.Rate);
                        if (i % 2 == 0)
                        {
                            Dsp.Drum(b, start, true, 0.12f, random);
                        }
                        else
                        {
                            Dsp.Chirp(b, start, 620f, 0.3f, 0.06f);
                            Dsp.Chirp(b, start + (int)(0.4f * Dsp.Rate), 590f, 0.3f, 0.05f);
                        }
                    }

                    break;
                case "amb_colosseum":
                    Dsp.Noise(b, 0.4f, t => 0.015f, t => 0.6f + 0.4f * Wave(t, 0.06f), random);
                    Dsp.Drone(b, 55f, 0.03f, 0.05f);
                    Dsp.Reverb(b, 0.5f, 2.2f);
                    break;
                default:
                    Dsp.Drone(b, 41.2f, 0.08f, 0.03f);
                    Dsp.Noise(b, 0.15f, t => 0.01f, t => 1f, random);
                    for (int i = 0; i < 9; i++)
                    {
                        Dsp.Chirp(b, random.Next(0, b.Length - Dsp.Rate), 1400f + (float)random.NextDouble() * 900f, 0.04f, 0.1f);
                    }

                    Dsp.Reverb(b, 0.6f, 2.5f);
                    break;
            }

            return Dsp.Finish(b, 0.7f, true, 2f);
        }

        // A slow wave that repeats exactly over the loop length (so loops never jump).
        private static float Wave(float t, float hz, float phase = 0f)
        {
            float cycles = Math.Max(1f, (float)Math.Round(hz * Seconds));
            return (float)Math.Sin((t / Seconds * cycles + phase) * Math.PI * 2.0);
        }
    }
}
