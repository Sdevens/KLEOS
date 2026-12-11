using System;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// Plain sample maths for the generated stand-in music and ambience (no Unity calls, so it can run on a worker
    /// thread): plucked strings (Karplus-Strong), drums, horns, drones, filters, a small reverb, loop seams.
    /// </summary>
    public static class Dsp
    {
        public const int Rate = 22050;
        private const float Tau = (float)(Math.PI * 2.0);

        public static float Note(float root, int semitones)
        {
            return root * (float)Math.Pow(2.0, semitones / 12.0);
        }

        /// <summary>A plucked string (lyre, kithara) added into the buffer.</summary>
        public static void Pluck(float[] buffer, int start, float frequency, float seconds, float amp, Random random, float brightness = 0.5f)
        {
            int period = Math.Max(2, (int)(Rate / frequency));
            float[] ring = new float[period];
            for (int i = 0; i < period; i++)
            {
                ring[i] = (float)(random.NextDouble() * 2.0 - 1.0);
            }

            int length = Math.Min(buffer.Length - start, (int)(seconds * Rate));
            float decay = 0.994f + brightness * 0.0045f;
            float last = 0f;
            for (int i = 0; i < length; i++)
            {
                int k = i % period;
                float next = ring[(k + 1) % period];
                float value = (ring[k] + next) * 0.5f * decay;
                ring[k] = value;
                last = last * 0.3f + value * 0.7f;
                float fade = i > length - 400 ? (length - i) / 400f : 1f;
                buffer[start + i] += last * amp * fade;
            }
        }

        /// <summary>A frame drum: a low tuned thump (deep) or a slap of noise (bright).</summary>
        public static void Drum(float[] buffer, int start, bool deep, float amp, Random random)
        {
            int length = Math.Min(buffer.Length - start, (int)(Rate * (deep ? 0.5f : 0.18f)));
            float phase = 0f, noise = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float value;
                if (deep)
                {
                    float frequency = 46f + 50f * (float)Math.Exp(-t * 25f);
                    phase += frequency / Rate;
                    value = (float)Math.Sin(phase * Tau) * (float)Math.Exp(-t * 7f) + (float)(random.NextDouble() * 2.0 - 1.0) * (float)Math.Exp(-t * 60f) * 0.3f;
                }
                else
                {
                    noise = noise * 0.4f + (float)(random.NextDouble() * 2.0 - 1.0) * 0.6f;
                    value = noise * (float)Math.Exp(-t * 30f);
                }

                buffer[start + i] += value * amp;
            }
        }

        /// <summary>A bronze horn (salpinx): a soft saw through a closing filter with a slow attack.</summary>
        public static void Horn(float[] buffer, int start, float frequency, float seconds, float amp)
        {
            int length = Math.Min(buffer.Length - start, (int)(seconds * Rate));
            float phase = 0f, low = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                phase += frequency * (1f + 0.004f * (float)Math.Sin(t * 30f)) / Rate;
                float saw = (phase - (float)Math.Floor(phase)) * 2f - 1f;
                float env = Math.Min(1f, t / 0.12f) * Math.Min(1f, (seconds - t) / 0.25f);
                float cutoff = 0.08f + 0.12f * env;
                low += (saw - low) * cutoff;
                buffer[start + i] += low * env * amp;
            }
        }

        /// <summary>A held drone of a fundamental and its fifth with a slow swell.</summary>
        public static void Drone(float[] buffer, float frequency, float amp, float swell = 0.1f)
        {
            float p1 = 0f, p2 = 0f, p3 = 0f;
            for (int i = 0; i < buffer.Length; i++)
            {
                float t = i / (float)Rate;
                p1 += frequency / Rate;
                p2 += frequency * 1.5f / Rate;
                p3 += frequency * 2.003f / Rate;
                float lfo = 0.75f + 0.25f * (float)Math.Sin(t * swell * Tau);
                buffer[i] += ((float)Math.Sin(p1 * Tau) * 0.6f + (float)Math.Sin(p2 * Tau) * 0.25f + (float)Math.Sin(p3 * Tau) * 0.15f) * amp * lfo;
            }
        }

        /// <summary>Brown-ish noise (wind, sea) with a moving one-pole filter.</summary>
        public static void Noise(float[] buffer, float amp, Func<float, float> brightnessAt, Func<float, float> levelAt, Random random)
        {
            float low = 0f, lower = 0f;
            for (int i = 0; i < buffer.Length; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                float k = brightnessAt(t);
                low += (white - low) * k;
                lower += (low - lower) * k;
                buffer[i] += lower * amp * levelAt(t) * 3f;
            }
        }

        /// <summary>A bird chirp: a quick rising and falling whistle.</summary>
        public static void Chirp(float[] buffer, int start, float frequency, float seconds, float amp)
        {
            int length = Math.Min(buffer.Length - start, (int)(seconds * Rate));
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float x = i / (float)length;
                float f = frequency * (1f + 0.35f * (float)Math.Sin(x * Math.PI) + 0.08f * (float)Math.Sin(x * 40f));
                phase += f / Rate;
                buffer[start + i] += (float)Math.Sin(phase * Tau) * (float)Math.Sin(x * Math.PI) * amp;
            }
        }

        /// <summary>An insect pulse train (cicada buzz, cricket chirp).</summary>
        public static void Buzz(float[] buffer, int start, float frequency, float seconds, float pulseRate, float amp)
        {
            int length = Math.Min(buffer.Length - start, (int)(seconds * Rate));
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                phase += frequency / Rate;
                float pulse = Math.Max(0f, (float)Math.Sin(t * pulseRate * Tau));
                float env = (float)Math.Sin(Math.PI * i / length);
                buffer[start + i] += (float)Math.Sin(phase * Tau) * pulse * pulse * env * amp;
            }
        }

        /// <summary>A small room/hall: three feedback echoes mixed in.</summary>
        public static void Reverb(float[] buffer, float mix, float size = 1f)
        {
            int[] delays = { (int)(0.113f * size * Rate), (int)(0.171f * size * Rate), (int)(0.241f * size * Rate) };
            float[] wet = new float[buffer.Length];
            foreach (int delay in delays)
            {
                for (int i = delay; i < buffer.Length; i++)
                {
                    wet[i] += (buffer[i - delay] + wet[i - delay] * 0.55f) * 0.33f;
                }
            }

            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] += wet[i] * mix;
            }
        }

        /// <summary>Peak to <paramref name="peak"/> and a crossfaded seam so the clip loops without a click.</summary>
        public static float[] Finish(float[] buffer, float peak, bool loop, float seam = 1f)
        {
            float max = 0.0001f;
            foreach (float v in buffer)
            {
                max = Math.Max(max, Math.Abs(v));
            }

            float gain = peak / max;
            int fade = Math.Min(buffer.Length / 4, (int)(seam * Rate));
            if (!loop)
            {
                for (int i = 0; i < buffer.Length; i++)
                {
                    buffer[i] *= gain * Math.Min(1f, (buffer.Length - i) / (float)fade);
                }

                return buffer;
            }

            // The tail is folded over the start, then cut off.
            float[] result = new float[buffer.Length - fade];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = buffer[i] * gain;
            }

            for (int i = 0; i < fade; i++)
            {
                float x = i / (float)fade;
                result[i] = result[i] * x + buffer[result.Length + i] * gain * (1f - x);
            }

            return result;
        }
    }
}
