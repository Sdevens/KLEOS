using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > Art > Style Item Icons. The item icons are renders of the real 3D models (`Data/Icons`); this gives them the
    /// house icon look (ART_DIRECTION.md: flat, two-tone, heavy outline, read at 48 px): the shading is folded into two
    /// tones per colour, the model is shrunk a little to leave room, and a dark ink outline is drawn around it. The
    /// sigil and blessing runes (`*Icon.png`, drawn by MagicBuilder) are left alone. The untouched renders are kept in `Data/Icons/Source~` (Unity ignores folders ending in ~) and are always the input,
    /// so running it again gives the same result; file names and GUIDs stay, so every item keeps its icon.
    /// </summary>
    public static class IconStyler
    {
        private const string Folder = "Assets/_Project/Data/Icons";
        private const string SourceFolder = Folder + "/Source~";
        private const float Fit = 0.86f;
        private const int OutlinePixels = 9;
        private static readonly Color Ink = new Color(0.09f, 0.07f, 0.06f, 1f);

        [MenuItem("KLEOS/Art/Style Item Icons")]
        public static void RunFromMenu()
        {
            Debug.Log(Run());
        }

        public static string Run()
        {
            Directory.CreateDirectory(SourceFolder);
            int done = 0;
            foreach (string path in Directory.GetFiles(Folder, "*.png"))
            {
                string name = Path.GetFileName(path);
                if (name.EndsWith("Icon.png"))
                {
                    // Sigil and blessing runes are drawn by MagicBuilder, not rendered from a model: left as they are.
                    continue;
                }

                string source = Path.Combine(SourceFolder, name);
                if (!File.Exists(source))
                {
                    File.Copy(path, source);
                }

                Texture2D input = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                input.LoadImage(File.ReadAllBytes(source));
                Texture2D output = Style(input);
                File.WriteAllBytes(path, output.EncodeToPNG());
                Object.DestroyImmediate(input);
                Object.DestroyImmediate(output);
                done++;
            }

            AssetDatabase.Refresh();
            return $"Styled {done} icons (sources kept in {SourceFolder})";
        }

        private static Texture2D Style(Texture2D input)
        {
            int w = input.width, h = input.height;
            Color[] src = input.GetPixels();

            // 1. Shrink into the middle so the outline fits (bilinear sample).
            Color[] fitted = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = ((x + 0.5f) / w - 0.5f) / Fit + 0.5f;
                    float v = ((y + 0.5f) / h - 0.5f) / Fit + 0.5f;
                    fitted[y * w + x] = u < 0f || u > 1f || v < 0f || v > 1f ? Color.clear : input.GetPixelBilinear(u, v);
                }
            }

            // 2. Two tones: each opaque pixel keeps its hue, its brightness snaps to the mean of the light or dark half.
            List<float> lums = new List<float>();
            foreach (Color c in fitted)
            {
                if (c.a > 0.5f)
                {
                    lums.Add(Luma(c));
                }
            }

            lums.Sort();
            float median = lums.Count > 0 ? lums[lums.Count / 2] : 0.5f;
            float light = 0f, dark = 0f;
            int nLight = 0, nDark = 0;
            foreach (float l in lums)
            {
                if (l >= median)
                {
                    light += l;
                    nLight++;
                }
                else
                {
                    dark += l;
                    nDark++;
                }
            }

            light = nLight > 0 ? light / nLight : median;
            dark = nDark > 0 ? dark / nDark : median * 0.75f;
            dark = Mathf.Min(dark, light * 0.78f);
            for (int i = 0; i < fitted.Length; i++)
            {
                Color c = fitted[i];
                if (c.a <= 0.01f)
                {
                    continue;
                }

                float l = Mathf.Max(Luma(c), 0.001f);
                // Soften the band edge over a small range so the step does not alias.
                float blend = Mathf.InverseLerp(median - 0.03f, median + 0.03f, l);
                float target = Mathf.Lerp(dark, light, blend);
                Color toned = c * (target / l);
                toned.a = c.a;
                fitted[i] = new Color(Mathf.Clamp01(toned.r), Mathf.Clamp01(toned.g), Mathf.Clamp01(toned.b), c.a);
            }

            // 3. Heavy ink outline: distance to the nearest opaque pixel within OutlinePixels.
            Color[] result = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = fitted[y * w + x];
                    float near = 0f;
                    if (c.a < 0.99f)
                    {
                        for (int dy = -OutlinePixels; dy <= OutlinePixels && near < 1f; dy++)
                        {
                            int yy = y + dy;
                            if (yy < 0 || yy >= h)
                            {
                                continue;
                            }

                            for (int dx = -OutlinePixels; dx <= OutlinePixels; dx++)
                            {
                                int xx = x + dx;
                                if (xx < 0 || xx >= w)
                                {
                                    continue;
                                }

                                float d = Mathf.Sqrt(dx * dx + dy * dy);
                                if (d > OutlinePixels + 0.5f)
                                {
                                    continue;
                                }

                                float a = fitted[yy * w + xx].a * Mathf.Clamp01(OutlinePixels + 0.5f - d);
                                near = Mathf.Max(near, a);
                            }
                        }
                    }

                    // The model over the outline.
                    Color ink = new Color(Ink.r, Ink.g, Ink.b, near);
                    result[y * w + x] = Over(c, ink);
                }
            }

            Texture2D output = new Texture2D(w, h, TextureFormat.RGBA32, false);
            output.SetPixels(result);
            output.Apply();
            return output;
        }

        private static float Luma(Color c)
        {
            return c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
        }

        private static Color Over(Color top, Color bottom)
        {
            float a = top.a + bottom.a * (1f - top.a);
            if (a <= 0.0001f)
            {
                return Color.clear;
            }

            Color c = (top * top.a + bottom * bottom.a * (1f - top.a)) / a;
            c.a = a;
            return c;
        }
    }
}
