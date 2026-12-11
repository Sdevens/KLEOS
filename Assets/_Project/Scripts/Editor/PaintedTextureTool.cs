using System.IO;
using UnityEditor;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > Art > Paint Terrain Textures: makes the stand-in painted textures (tileable, soft, low contrast, big
    /// shapes; ART_DIRECTION.md section 3) into <c>Resources/Art/Terrain/</c>: grass (near-neutral, the terrain shader
    /// tints it lush or dry), earth, faceted limestone rock and rippled sand. Final textures replace them through the
    /// placeholder registry (tex_terrain_*), no need to rerun this.
    /// </summary>
    public static class PaintedTextureTool
    {
        public const string Folder = "Assets/_Project/Resources/Art/Terrain";
        public const string SurfaceFolder = "Assets/_Project/Resources/Art/Surfaces";
        private const int Size = 512;

        [MenuItem("KLEOS/Art/Paint Terrain Textures")]
        public static void PaintAll()
        {
            Directory.CreateDirectory(Folder);
            Save("grass", Grass);
            Save("earth", Earth);
            Save("rock", Rock);
            Save("sand", Sand);
            AssetDatabase.Refresh();
            Debug.Log("[Art] Painted terrain textures written to " + Folder);
        }

        /// <summary>
        /// The building surfaces (KLEOS/Stylized Lit's world-space pattern): neutral grey around 0.5, the material
        /// colour comes from the material. One tile = <c>_WorldTile</c> metres (StylizedShadingTool sets it).
        /// </summary>
        [MenuItem("KLEOS/Art/Paint Building Surfaces")]
        public static void PaintSurfaces()
        {
            Directory.CreateDirectory(SurfaceFolder);
            SaveSurface("ashlar", Ashlar);
            SaveSurface("marble", MarbleSurface);
            SaveSurface("plaster", PlasterSurface);
            SaveSurface("roof_tiles", RoofTiles);
            SaveSurface("thatch", Thatch);
            SaveSurface("planks", Planks);
            SaveSurface("mudbrick", Mudbrick);
            SaveSurface("paving", Paving);
            SaveSurface("rough_stone", RoughStone);
            Save("mosaic", Mosaic, SurfaceFolder);
            AssetDatabase.Refresh();
            Debug.Log("[Art] Painted building surfaces written to " + SurfaceFolder);
        }

        private static void SaveSurface(string name, Painter painter)
        {
            // Normalise to a mean of 0.5 so the pattern never brightens or darkens a material overall.
            Color[] pixels = new Color[Size * Size];
            float sum = 0f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Color c = painter((x + 0.5f) / Size, (y + 0.5f) / Size);
                    pixels[y * Size + x] = c;
                    sum += (c.r + c.g + c.b) / 3f;
                }
            }

            float gain = 0.5f / Mathf.Max(sum / pixels.Length, 0.01f);
            Save(name, (u, v) =>
            {
                int x = Mathf.Clamp((int)(u * Size), 0, Size - 1);
                int y = Mathf.Clamp((int)(v * Size), 0, Size - 1);
                Color c = pixels[y * Size + x] * gain;
                return Opaque(c);
            }, SurfaceFolder);
        }

        // Courses of cut stone blocks (4 courses a tile), joints slightly darker, each block a touch different.
        private static Color Ashlar(float u, float v)
        {
            return Blocks(u, v, 4, 2, 0.022f, 0.1f, 0.55f);
        }

        private static Color Mudbrick(float u, float v)
        {
            return Blocks(u, v, 8, 4, 0.035f, 0.13f, 0.5f) * new Color(1.02f, 1f, 0.97f);
        }

        private static Color Blocks(float u, float v, int courses, int perCourse, float joint, float variety, float jointDark)
        {
            int row = Mathf.FloorToInt(v * courses);
            float shift = Hash(row, 3, 997) * 0.8f;
            float x = u * perCourse + shift;
            int col = Mathf.FloorToInt(x);
            float fx = x - col;
            float fy = v * courses - row;
            int colWrapped = ((col % perCourse) + perCourse) % perCourse;
            float id = Hash(colWrapped, row, 997);
            float edge = Mathf.Min(Mathf.Min(fx, 1f - fx) / perCourse, Mathf.Min(fy, 1f - fy) / courses);
            float mortar = 1f - Mathf.Clamp01((edge - joint * 0.4f) / joint);
            float face = 1f + (id - 0.5f) * variety * 2f + (Fbm(u, v, 16, 3) - 0.5f) * 0.12f;
            // A soft bevel: block faces lighter towards their top edge.
            face *= 1f + (fy - 0.5f) * 0.05f;
            float value = Mathf.Lerp(face, jointDark, mortar);
            return new Color(value, value * 0.99f, value * 0.96f);
        }

        private static Color MarbleSurface(float u, float v)
        {
            float veins = Mathf.Abs(Mathf.Sin((u * 3f + v * 2f + Fbm(u, v, 4, 4) * 3.5f) * Mathf.PI));
            float vein = Mathf.Pow(1f - veins, 14f);
            Color c = Blocks(u, v, 2, 1, 0.008f, 0.04f, 0.8f);
            float value = 1f - vein * 0.18f + (Fbm(u, v, 8, 3) - 0.5f) * 0.05f;
            return c * value;
        }

        private static Color PlasterSurface(float u, float v)
        {
            float mottle = (Fbm(u, v, 4, 4) - 0.5f) * 0.14f;
            float wear = Mathf.Clamp01((Fbm(u + 0.3f, v, 8, 3) - 0.68f) * 6f);
            float value = 1f + mottle - wear * 0.18f;
            Color c = new Color(value, value * 0.99f, value * 0.95f);
            // Bare stone peeks through where it has flaked.
            return Color.Lerp(c, Blocks(u, v, 6, 3, 0.03f, 0.1f, 0.6f) * 0.85f, wear * 0.5f);
        }

        // Rows of curved pan tiles (8 a tile across, 6 rows), dark shadow under each row.
        private static Color RoofTiles(float u, float v)
        {
            float x = u * 8f;
            float y = v * 6f;
            int row = Mathf.FloorToInt(y);
            float fx = x - Mathf.Floor(x + (row % 2) * 0.5f);
            float fy = y - row;
            float curve = Mathf.Sin(Mathf.Clamp01(fx) * Mathf.PI);
            float shadow = Mathf.Clamp01((fy - 0.82f) * 6f);
            float id = Hash(Mathf.FloorToInt(x + (row % 2) * 0.5f) % 8, row, 991);
            float value = (0.72f + curve * 0.32f + (id - 0.5f) * 0.14f) * (1f - shadow * 0.45f) * (0.9f + fy * 0.12f);
            return new Color(value, value * 0.97f, value * 0.95f);
        }

        // Straw: fine streaks running down, in bundles.
        private static Color Thatch(float u, float v)
        {
            float streak = NoiseA(u, v, 128, 8) * 0.6f + NoiseA(u, v, 64, 8) * 0.4f;
            float bundles = Mathf.Sin(v * 6f * Mathf.PI * 2f) * 0.5f + 0.5f;
            float value = 0.7f + streak * 0.45f - Mathf.Pow(bundles, 6f) * 0.15f;
            return new Color(value, value * 0.98f, value * 0.9f);
        }

        private static Color Planks(float u, float v)
        {
            int plank = Mathf.FloorToInt(v * 6f);
            float fy = v * 6f - plank;
            float grain = NoiseA(u, v, 6, 96) * 0.6f + NoiseA(u + plank * 0.37f, v, 3, 48) * 0.4f;
            float seam = 1f - Mathf.Clamp01(Mathf.Min(fy, 1f - fy) * 30f);
            float value = 0.85f + (Hash(plank, 1, 993) - 0.5f) * 0.18f + (grain - 0.5f) * 0.22f - seam * 0.35f;
            return new Color(value, value * 0.97f, value * 0.93f);
        }

        // Irregular flagstones (Voronoi), grass-dark joints.
        private static Color Paving(float u, float v)
        {
            (float d1, float d2, float id) = Voronoi(u, v, 5);
            float joint = 1f - Mathf.Clamp01((d2 - d1) * 14f);
            float value = 0.9f + (id - 0.5f) * 0.2f + (Fbm(u, v, 16, 3) - 0.5f) * 0.1f;
            value = Mathf.Lerp(value, 0.45f, joint);
            return new Color(value, value, value * 0.97f);
        }

        private static Color RoughStone(float u, float v)
        {
            (float d1, float d2, float id) = Voronoi(u, v, 6);
            float joint = 1f - Mathf.Clamp01((d2 - d1) * 9f);
            float value = 0.85f + (id - 0.5f) * 0.3f + (Fbm(u, v, 12, 3) - 0.5f) * 0.15f;
            value = Mathf.Lerp(value, 0.5f, joint * 0.8f);
            return new Color(value, value * 0.98f, value * 0.95f);
        }

        // A floor mosaic tile (4 m): tesserae with grout, a meander border, a rosette in the middle and small blue
        // diamonds in the cream field. Full colour (used as a base map, not a pattern).
        private static readonly string[] Meander =
        {
            "########",
            "........",
            "######.#",
            "#....#.#",
            "#.##.#.#",
            "#.#..#.#",
            "#.####.#",
            "........",
        };

        private static Color Mosaic(float u, float v)
        {
            const int cells = 64;
            int ix = Mathf.Clamp((int)(u * cells), 0, cells - 1), iy = Mathf.Clamp((int)(v * cells), 0, cells - 1);
            float fx = u * cells - ix, fy = v * cells - iy;
            Color cream = new Color(0.86f, 0.8f, 0.66f), dark = new Color(0.25f, 0.17f, 0.14f), red = new Color(0.66f, 0.28f, 0.18f);
            Color ochre = new Color(0.82f, 0.6f, 0.26f), blue = new Color(0.25f, 0.4f, 0.55f), gold = new Color(0.9f, 0.74f, 0.36f);
            Color color = cream;
            int band = Mathf.Min(Mathf.Min(ix, iy), Mathf.Min(cells - 1 - ix, cells - 1 - iy));
            if (band < 8)
            {
                int along = band == iy || band == cells - 1 - iy ? ix : iy;
                color = Meander[band][along % 8] == '#' ? dark : cream;
            }
            else
            {
                float cx = (ix + 0.5f) / cells - 0.5f, cy = (iy + 0.5f) / cells - 0.5f;
                float r = Mathf.Sqrt(cx * cx + cy * cy), angle = Mathf.Atan2(cy, cx);
                float petal = 0.27f * (0.55f + 0.45f * Mathf.Abs(Mathf.Cos(angle * 4f)));
                if (r < 0.06f)
                {
                    color = gold;
                }
                else if (r < petal)
                {
                    color = r < petal - 0.035f ? red : dark;
                }
                else if (r > 0.31f && r < 0.335f)
                {
                    color = ochre;
                }
                else if (band > 10 && (ix + iy) % 8 == 0 && (ix - iy + 64) % 8 == 0)
                {
                    color = blue;
                }
            }

            color *= 0.94f + Hash(ix, iy, cells) * 0.12f;
            bool grout = fx < 0.12f || fy < 0.12f;
            return Opaque(grout ? color * 0.45f : color);
        }

        private delegate Color Painter(float u, float v);

        private static void Save(string name, Painter painter, string folder = Folder)
        {
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGB24, true);
            Color[] pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    pixels[y * Size + x] = painter((x + 0.5f) / Size, (y + 0.5f) / Size);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            string path = $"{folder}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 4;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }
        }

        // Near-neutral grass: soft clumps and short brush strokes; the shader brings the colour.
        private static Color Grass(float u, float v)
        {
            float clumps = Fbm(u, v, 6, 4) - 0.5f;
            float strokes = Stroke(u, v, 64, 0.6f) - 0.5f;
            float fine = Noise(u, v, 128) - 0.5f;
            float value = 0.52f + clumps * 0.16f + strokes * 0.1f + fine * 0.05f;
            Color warm = new Color(1.04f, 1.0f, 0.86f);
            Color cool = new Color(0.9f, 1.0f, 1.04f);
            return Tint(value, Color.Lerp(cool, warm, Mathf.Clamp01(0.5f + strokes * 1.5f + clumps)));
        }

        // Path earth: warm brown with pebbles and wheel-worn streaks.
        private static Color Earth(float u, float v)
        {
            Color baseColor = Hex(0xB48C5F);
            float patches = Fbm(u, v, 5, 4) - 0.5f;
            (float d1, float d2, float id) = Voronoi(u, v, 28);
            float pebble = Mathf.Clamp01((d2 - d1) * 6f) * (id > 0.8f ? 1f : 0f);
            Color color = baseColor * (1f + patches * 0.22f + (Noise(u, v, 96) - 0.5f) * 0.06f);
            color = Color.Lerp(color, id > 0.9f ? Hex(0xC9AE86) : Hex(0x98764F), pebble * 0.45f);
            return Opaque(color);
        }

        // Limestone: flat facets with soft bevels and dark cracks between them.
        private static Color Rock(float u, float v)
        {
            (float d1, float d2, float id) = Voronoi(u, v, 7);
            float facet = Mathf.Lerp(0.93f, 1.06f, id);
            float bevel = Mathf.Clamp01((d2 - d1) * 5f);
            float crack = 1f - Mathf.Clamp01((d2 - d1) * 28f);
            Color stone = Color.Lerp(Hex(0x9C8E79), Hex(0xC2B6A0), id);
            float grain = (Fbm(u, v, 12, 3) - 0.5f) * 0.12f;
            Color color = stone * (facet * (0.92f + bevel * 0.1f) + grain);
            color = Color.Lerp(color, Hex(0x7A6E60), crack * 0.35f);
            return Opaque(color);
        }

        // Beach sand: pale, with wind ripples and specks.
        private static Color Sand(float u, float v)
        {
            float warp = Fbm(u, v, 4, 3) * 6f;
            float ripple = Mathf.Sin((v * 22f + warp) * Mathf.PI * 2f) * 0.5f + 0.5f;
            Color color = Hex(0xEAD7A6) * (0.95f + ripple * 0.07f + (Fbm(u, v, 8, 3) - 0.5f) * 0.1f);
            float speck = Noise(u, v, 256);
            if (speck > 0.93f) color = Color.Lerp(color, Hex(0xB59A72), 0.4f);
            return Opaque(color);
        }

        // ---------- tileable noise ----------

        private static float Hash(int x, int y, int period)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        private static float Noise(float u, float v, int period)
        {
            float x = u * period;
            float y = v * period;
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(ix, iy, period), Hash(ix + 1, iy, period), fx);
            float b = Mathf.Lerp(Hash(ix, iy + 1, period), Hash(ix + 1, iy + 1, period), fx);
            return Mathf.Lerp(a, b, fy);
        }

        // Noise stretched differently across and along (tileable when both periods are whole numbers).
        private static float NoiseA(float u, float v, int periodX, int periodY)
        {
            float x = u * periodX;
            float y = v * periodY;
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(HashXY(ix, iy, periodX, periodY), HashXY(ix + 1, iy, periodX, periodY), fx);
            float b = Mathf.Lerp(HashXY(ix, iy + 1, periodX, periodY), HashXY(ix + 1, iy + 1, periodX, periodY), fx);
            return Mathf.Lerp(a, b, fy);
        }

        private static float HashXY(int x, int y, int periodX, int periodY)
        {
            x = ((x % periodX) + periodX) % periodX;
            y = ((y % periodY) + periodY) % periodY;
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        private static float Fbm(float u, float v, int period, int octaves)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise(u, v, period) * amplitude;
                total += amplitude;
                period *= 2;
                amplitude *= 0.5f;
            }

            return sum / total;
        }

        // Short brush strokes: noise stretched along a direction that changes slowly.
        private static float Stroke(float u, float v, int period, float stretch)
        {
            float angle = Noise(u, v, 4) * Mathf.PI;
            float cu = Mathf.Cos(angle);
            float su = Mathf.Sin(angle);
            float along = (u * cu + v * su);
            float across = (-u * su + v * cu);
            // Blend two samples so stretching stays tileable enough at this low strength.
            return Mathf.Lerp(Noise(u, v, period), Noise(along * stretch + across, across * 4f + along, period), 0.5f);
        }

        private static (float, float, float) Voronoi(float u, float v, int cells)
        {
            float x = u * cells;
            float y = v * cells;
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float d1 = 9f, d2 = 9f, id = 0f;
            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    int cx = ix + ox;
                    int cy = iy + oy;
                    float px = cx + Hash(cx, cy, cells);
                    float py = cy + Hash(cx + 91, cy + 37, cells);
                    float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    if (d < d1)
                    {
                        d2 = d1;
                        d1 = d;
                        id = Hash(cx + 13, cy + 71, cells);
                    }
                    else if (d < d2)
                    {
                        d2 = d;
                    }
                }
            }

            return (d1, d2, id);
        }

        private static Color Tint(float value, Color tint)
        {
            return Opaque(new Color(value * tint.r, value * tint.g, value * tint.b));
        }

        private static Color Opaque(Color c)
        {
            return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }
}
