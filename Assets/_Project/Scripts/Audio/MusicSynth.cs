using System;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// The stand-in music, composed from code in Greek modes on lyre, frame drums, bronze horns and drones (no files).
    /// Each track is a placeholder in the registry (music_*); a dropped-in final file replaces it. Pure maths: runs on a
    /// worker thread (<see cref="MusicDirector"/> turns the samples into a clip on the main thread).
    /// </summary>
    public static class MusicSynth
    {
        public static readonly string[] Tracks =
        {
            "music_menu", "music_explore", "music_night", "music_combat", "music_labyrinth", "music_colosseum", "music_boss",
        };

        private static readonly int[] Dorian = { 0, 2, 3, 5, 7, 9, 10 };
        private static readonly int[] Phrygian = { 0, 1, 3, 5, 7, 8, 10 };
        private static readonly int[] Aeolian = { 0, 2, 3, 5, 7, 8, 10 };

        /// <summary>True for tracks that play once and then rest a while (exploring); the rest loop.</summary>
        public static bool RestsBetweenPlays(string id)
        {
            return id == "music_explore" || id == "music_night";
        }

        public static float[] Render(string id)
        {
            Random random = new Random(id.GetHashCode());
            switch (id)
            {
                case "music_menu": return Calm(random, 146.83f, Dorian, 72f, 16, 0.35f, true);
                case "music_explore": return Calm(random, 146.83f, Dorian, 84f, 24, 0.22f, false);
                case "music_night": return Night(random);
                case "music_combat": return Battle(random, 164.81f, 132f, 16, false);
                case "music_labyrinth": return Labyrinth(random);
                case "music_colosseum": return Arena(random);
                default: return Battle(random, 164.81f, 144f, 16, true);
            }
        }

        private static int Beat(float bpm, float beats)
        {
            return (int)(beats * 60f / bpm * Dsp.Rate);
        }

        private static float Degree(float root, int[] mode, int degree)
        {
            int octave = (int)Math.Floor(degree / 7.0);
            int step = ((degree % 7) + 7) % 7;
            return Dsp.Note(root, mode[step] + octave * 12);
        }

        // A lyre melody over arpeggios and a drone (title screen and exploring).
        private static float[] Calm(Random random, float root, int[] mode, float bpm, int bars, float reverb, bool loop)
        {
            float[] b = new float[Beat(bpm, bars * 4 + 4)];
            Dsp.Drone(b, root / 2f, 0.05f, 0.05f);
            int degree = 7;
            int[] chordRoots = { 0, 3, 4, 0, 5, 3, 4, 0 };
            for (int bar = 0; bar < bars; bar++)
            {
                int chord = chordRoots[bar % chordRoots.Length];
                for (int beat = 0; beat < 4; beat++)
                {
                    int start = Beat(bpm, bar * 4 + beat);
                    int[] arp = { chord, chord + 2, chord + 4, chord + 2 };
                    Dsp.Pluck(b, start, Degree(root / 2f, mode, arp[beat]), 1.6f, 0.22f, random, 0.3f);
                }

                // The tune: eighth notes walking the mode, with rests and held notes.
                for (int eighth = 0; eighth < 8; eighth++)
                {
                    if (random.NextDouble() < (eighth % 2 == 0 ? 0.25 : 0.55))
                    {
                        continue;
                    }

                    degree += random.Next(-2, 3);
                    degree = Math.Max(4, Math.Min(13, degree));
                    if (eighth == 0)
                    {
                        degree = chord + 7 + (random.NextDouble() < 0.5 ? 0 : 2);
                    }

                    Dsp.Pluck(b, Beat(bpm, bar * 4 + eighth * 0.5f), Degree(root, mode, degree), 1.2f, 0.32f, random, 0.6f);
                }
            }

            Dsp.Reverb(b, reverb, 1.2f);
            return Dsp.Finish(b, 0.75f, loop, 2f);
        }

        private static float[] Night(Random random)
        {
            const float bpm = 60f, root = 110f;
            float[] b = new float[Beat(bpm, 52)];
            Dsp.Drone(b, root / 2f, 0.07f, 0.03f);
            for (int beat = 0; beat < 48; beat += 2)
            {
                if (random.NextDouble() < 0.3)
                {
                    continue;
                }

                int degree = 7 + random.Next(0, 7);
                Dsp.Pluck(b, Beat(bpm, beat + (float)random.NextDouble() * 0.3f), Degree(root, Aeolian, degree), 2.4f, 0.28f, random, 0.2f);
                if (random.NextDouble() < 0.4)
                {
                    Dsp.Pluck(b, Beat(bpm, beat + 0.5f), Degree(root, Aeolian, degree - 2), 2f, 0.18f, random, 0.2f);
                }
            }

            Dsp.Reverb(b, 0.4f, 1.6f);
            return Dsp.Finish(b, 0.65f, false, 3f);
        }

        // Driving drums, a plucked ostinato and horn calls (fights; the boss is heavier).
        private static float[] Battle(Random random, float root, float bpm, int bars, bool boss)
        {
            float[] b = new float[Beat(bpm, bars * 4 + 2)];
            Dsp.Drone(b, root / 4f, boss ? 0.09f : 0.05f, 0.25f);
            int[] riff = { 0, 0, 1, 0, 4, 0, 1, 3 };
            for (int bar = 0; bar < bars; bar++)
            {
                for (int s = 0; s < 8; s++)
                {
                    float beat = bar * 4 + s * 0.5f;
                    Dsp.Pluck(b, Beat(bpm, beat), Degree(root / 2f, Phrygian, riff[s] + (bar % 4 == 3 ? 1 : 0)), 0.45f, 0.24f, random, 0.7f);
                }

                foreach (float hit in boss ? new[] { 0f, 0.75f, 1.5f, 2f, 2.75f, 3.5f } : new[] { 0f, 1.5f, 2f })
                {
                    Dsp.Drum(b, Beat(bpm, bar * 4 + hit), true, boss ? 0.8f : 0.6f, random);
                }

                foreach (float hit in new[] { 1f, 3f })
                {
                    Dsp.Drum(b, Beat(bpm, bar * 4 + hit), false, 0.35f, random);
                }

                if (bar % 2 == 1)
                {
                    int degree = bar % 4 == 1 ? 4 : 3;
                    Dsp.Horn(b, Beat(bpm, bar * 4 + 2), Degree(root, Phrygian, degree), 60f / bpm * 1.8f, boss ? 0.35f : 0.25f);
                }

                if (boss && bar % 4 == 0)
                {
                    Dsp.Horn(b, Beat(bpm, bar * 4), root / 2f, 60f / bpm * 3.5f, 0.4f);
                }
            }

            Dsp.Reverb(b, 0.15f, 0.8f);
            return Dsp.Finish(b, 0.8f, true, 0.4f);
        }

        // Deep beating drones, far drips of plucks, a slow drum like footsteps in stone (the hidden tunnels).
        private static float[] Labyrinth(Random random)
        {
            const float bpm = 50f, root = 65.41f;
            float[] b = new float[Beat(bpm, 34)];
            Dsp.Drone(b, root, 0.1f, 0.04f);
            Dsp.Drone(b, root * 1.0595f, 0.05f, 0.07f);
            for (int beat = 0; beat < 32; beat++)
            {
                if (beat % 4 == 0)
                {
                    Dsp.Drum(b, Beat(bpm, beat), true, 0.3f, random);
                }

                if (random.NextDouble() < 0.35)
                {
                    Dsp.Pluck(b, Beat(bpm, beat + (float)random.NextDouble()), Degree(root * 4f, Phrygian, random.Next(0, 9)), 2.5f, 0.16f, random, 0.1f);
                }
            }

            Dsp.Reverb(b, 0.55f, 2f);
            return Dsp.Finish(b, 0.65f, true, 2f);
        }

        // War drums and long horn lines (the colosseum, Trial 3).
        private static float[] Arena(Random random)
        {
            const float bpm = 110f, root = 146.83f;
            float[] b = new float[Beat(bpm, 66)];
            Dsp.Drone(b, root / 4f, 0.06f, 0.2f);
            int[] line = { 0, 2, 3, 4, 3, 2, 1, 0 };
            for (int bar = 0; bar < 16; bar++)
            {
                foreach (float hit in new[] { 0f, 1f, 2f, 2.5f, 3f })
                {
                    Dsp.Drum(b, Beat(bpm, bar * 4 + hit), hit != 2.5f, hit == 0f ? 0.75f : 0.45f, random);
                }

                Dsp.Horn(b, Beat(bpm, bar * 4), Degree(root, Aeolian, line[bar % line.Length]), 60f / bpm * 3.6f, 0.26f);
                for (int s = 0; s < 4; s++)
                {
                    Dsp.Pluck(b, Beat(bpm, bar * 4 + s), Degree(root / 2f, Aeolian, s % 2 == 0 ? 0 : 4), 0.8f, 0.18f, random, 0.6f);
                }
            }

            Dsp.Reverb(b, 0.3f, 1.4f);
            return Dsp.Finish(b, 0.8f, true, 0.6f);
        }
    }
}
