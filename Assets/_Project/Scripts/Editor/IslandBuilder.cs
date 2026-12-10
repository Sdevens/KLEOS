#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using SurvivalGame.Trials;
using SurvivalGame.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// Builds the round island in the main scene: terrain (a flat city plateau, hills, a small mountain, cliffs
    /// of 20 to 145 m that drop to a beach), the ocean, an invisible wall along the cliff tops, the city wall.
    /// </summary>
    public static class IslandBuilder
    {
        // Layout, from the middle outward (all in meters).
        public const float ArenaRadius = 75f;          // the colosseum floor
        public const float ColosseumOuter = 125f;      // outer face of the colosseum wall (50 m thick)
        public const float ColosseumHeight = 50f;
        public const float CityWallInner = 376f;       // streets run from the colosseum to here (250 m)
        public const float WallThickness = 24f;
        public const float CityRadius = 400f;          // outer face of the city wall
        public const float WallHeight = 34f;
        public const float ColosseumThickness = 50f;   // the colosseum wall, from the arena edge (75 m) to its outer face (125 m)
        public const float SeaY = -75f;
        public const float TerrainSize = 1400f;
        public const float TerrainHeight = 260f;
        public const float TerrainY = -95f;
        private const int Resolution = 1025;
        private const float EdgeWallRadius = 603f;
        private const string TerrainDataPath = "Assets/_Project/Data/IslandTerrain.asset";
        private const string LayerFolder = "Assets/_Project/Materials/Terrain";

        // ---------- The shape of the ground ----------

        public static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static float Fbm(float x, float z, float seed)
        {
            float value = 0f, amplitude = 0.5f, frequency = 1f;
            for (int i = 0; i < 4; i++)
            {
                value += amplitude * Mathf.PerlinNoise(x * frequency + seed, z * frequency + seed * 1.7f);
                frequency *= 2f;
                amplitude *= 0.5f;
            }

            return Mathf.Clamp01(value / 0.9375f);
        }

        // Smooth around the circle: the same noise seen from any angle, so the cliffs join up.
        private static float AroundCircle(float theta, float seed, float scale)
        {
            return Fbm(Mathf.Cos(theta) * scale, Mathf.Sin(theta) * scale, seed);
        }

        public static float EdgeRadius(float theta)
        {
            return 612f + 8f * AroundCircle(theta, 55f, 1.3f);
        }

        // How tall the cliff is at this angle: mostly 25 to 70 m, with a few towering stretches.
        private static float CliffHeight(float theta)
        {
            // Broad, slow changes: a long low stretch, a long high stretch, so the climb to the rim is walkable.
            float n = Mathf.PerlinNoise(Mathf.Cos(theta) * 0.7f + 12f, Mathf.Sin(theta) * 0.7f + 12f) * 0.92f +
                Mathf.PerlinNoise(Mathf.Cos(theta) * 1.6f + 40f, Mathf.Sin(theta) * 1.6f + 40f) * 0.08f;
            n = Mathf.Clamp01((n - 0.25f) / 0.5f);
            return 20f + 125f * Mathf.Pow(n, 1.4f);
        }

        private static float Bump(float x, float z, float angleDegrees, float distance, float sigma, float height)
        {
            float a = angleDegrees * Mathf.Deg2Rad;
            float dx = x - Mathf.Sin(a) * distance, dz = z - Mathf.Cos(a) * distance;
            return height * Mathf.Exp(-(dx * dx + dz * dz) / (2f * sigma * sigma));
        }

        // 1 along the four main avenues (where the gatehouses are), 0 away from them: the ground is
        // levelled there so every tunnel starts and ends on flat ground.
        private static float AvenueMask(float x, float z, float from, float to, float fadeFrom, float fadeTo)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float lateral = Mathf.Min(Mathf.Abs(x), Mathf.Abs(z));
            return (1f - Smooth(46f, 76f, lateral)) * Smooth(from, to, r) * (1f - Smooth(fadeFrom, fadeTo, r));
        }

        // Height above the colosseum floor (which is 0) before the cliffs cut in, before the town sites are
        // levelled and the roads graded (IslandPlan.Shape does that).
        public static float BaseLand(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float theta = Mathf.Atan2(x, z);
            float outside = Smooth(404f, 450f, r);

            // The city: gently rolling, a few meters up and down, flat around the colosseum.
            float height = (Fbm(x * 0.011f, z * 0.011f, 19f) - 0.5f) * 2f * 4f * Smooth(135f, 210f, r) * (1f - outside);
            height += (Fbm(x * 0.05f, z * 0.05f, 5f) - 0.5f) * 1.2f * Smooth(135f, 210f, r) * (1f - outside);

            // The outskirts: broad swells, small bumps, a mountain, knolls and hollows.
            height += (Fbm(x * 0.0045f, z * 0.0045f, 31f) - 0.5f) * 2f * 11f * outside;
            height += (Fbm(x * 0.03f, z * 0.03f, 8f) - 0.5f) * 3f * outside;
            height += Bump(x, z, 205f, 520f, 105f, 62f) * (0.8f + 0.4f * Fbm(x * 0.02f, z * 0.02f, 3f)) * outside;
            height += Bump(x, z, 40f, 480f, 70f, 24f) * outside;
            height += Bump(x, z, 120f, 505f, 75f, 30f) * outside;
            height += Bump(x, z, 282f, 470f, 60f, 18f) * outside;
            height += Bump(x, z, 335f, 520f, 80f, 27f) * outside;
            height += Bump(x, z, 5f, 545f, 55f, 20f) * outside;
            height += Bump(x, z, 235f, 560f, 60f, 22f) * outside;
            height += Bump(x, z, 80f, 470f, 70f, -7f) * outside;
            height += Bump(x, z, 160f, 450f, 65f, -6f) * outside;
            height += Bump(x, z, 250f, 490f, 70f, -8f) * outside;

            // The land climbs toward tall cliffs and dips toward low ones.
            float rim = CliffHeight(theta) - (0f - SeaY);
            height += rim * Smooth(455f, 608f, r);

            // Level ground along the four avenues, at the colosseum gates and the city gates.
            float mask = Mathf.Max(AvenueMask(x, z, 90f, 118f, 215f, 245f), AvenueMask(x, z, 340f, 372f, 520f, 570f));
            return height * (1f - mask);
        }

        public static float WorldHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float theta = Mathf.Atan2(x, z);
            float edge = EdgeRadius(theta);
            if (r <= edge)
            {
                return IslandPlan.Shape(x, z);
            }

            float topX = Mathf.Sin(theta) * edge, topZ = Mathf.Cos(theta) * edge;
            float top = IslandPlan.Shape(topX, topZ);
            float cliff = Smooth(edge, edge + 10f, r);
            float beach = Mathf.Lerp(SeaY + 2f, SeaY - 15f, Mathf.Clamp01((r - edge - 10f) / 50f));
            return Mathf.Lerp(top, beach, cliff);
        }

        // ---------- Building ----------

        public static void BuildIsland()
        {
            Scene core = EditorSceneManager.OpenScene("Assets/_Project/Scenes/TestMap.unity", OpenSceneMode.Single);
            SceneManager.SetActiveScene(core);
            IslandPlan.Reset();

            foreach (string old in new[] { "Ground", "Boundary", "City Wall", "Island", "World" })
            {
                GameObject go = GameObject.Find(old);
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            GameObject island = new GameObject("Island");
            BuildTerrain(island.transform);
            BuildOcean(island.transform);
            BuildEdgeWall(island.transform);
            BuildCityWall();

            GameObject world = new GameObject("World");
            world.AddComponent<WorldLayout>();

            Save(core);
        }

        private static void BuildTerrain(Transform parent)
        {
            float[,] heights = new float[Resolution, Resolution];
            float[,] world = new float[Resolution, Resolution];
            float step = TerrainSize / (Resolution - 1);
            for (int iz = 0; iz < Resolution; iz++)
            {
                for (int ix = 0; ix < Resolution; ix++)
                {
                    float h = WorldHeight(-TerrainSize * 0.5f + ix * step, -TerrainSize * 0.5f + iz * step);
                    world[iz, ix] = h;
                    heights[iz, ix] = Mathf.Clamp01((h - TerrainY) / TerrainHeight);
                }
            }

            TerrainData data = new TerrainData();
            data.heightmapResolution = Resolution;
            data.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
            data.SetHeights(0, 0, heights);
            if (File.Exists(TerrainDataPath))
            {
                AssetDatabase.DeleteAsset(TerrainDataPath);
            }

            // The asset must exist before layers are assigned, or the paint weights are not saved.
            AssetDatabase.CreateAsset(data, TerrainDataPath);
            data.terrainLayers = new[]
            {
                MakeLayer("Grass", new Color(0.30f, 0.45f, 0.20f), new Color(0.38f, 0.55f, 0.25f)),
                MakeLayer("Rock", new Color(0.42f, 0.40f, 0.38f), new Color(0.55f, 0.52f, 0.48f)),
                MakeLayer("Sand", new Color(0.80f, 0.72f, 0.52f), new Color(0.88f, 0.80f, 0.60f)),
                MakeLayer("Road", new Color(0.56f, 0.49f, 0.38f), new Color(0.66f, 0.59f, 0.46f)),
            };

            int res = 1024;
            data.alphamapResolution = res;
            float[,,] map = new float[res, res, 4];
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float nx = x / (float)(res - 1), nz = z / (float)(res - 1);
                    float h = world[Mathf.RoundToInt(nz * (Resolution - 1)), Mathf.RoundToInt(nx * (Resolution - 1))];
                    float steep = data.GetSteepness(nx, nz);
                    float sand = 1f - Smooth(SeaY + 2f, SeaY + 6f, h);
                    float rock = Smooth(32f, 44f, steep) * (1f - sand);
                    // Roads: a dusty track, painted over everything but the beach.
                    float wx = -TerrainSize * 0.5f + nx * TerrainSize, wz = -TerrainSize * 0.5f + nz * TerrainSize;
                    float road = (1f - Smooth(IslandPlan.RoadHalfWidth - 1f, IslandPlan.RoadHalfWidth + 1.2f, IslandPlan.RoadDistance(wx, wz))) * (1f - sand);
                    rock *= 1f - road;
                    float grass = Mathf.Max(0f, 1f - sand - rock - road);
                    float total = sand + rock + grass + road;
                    map[z, x, 0] = grass / total;
                    map[z, x, 1] = rock / total;
                    map[z, x, 2] = sand / total;
                    map[z, x, 3] = road / total;
                }
            }

            data.SetAlphamaps(0, 0, map);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            GameObject terrain = Terrain.CreateTerrainGameObject(data);
            terrain.name = "Island Terrain";
            terrain.transform.SetParent(parent);
            terrain.transform.position = new Vector3(-TerrainSize * 0.5f, TerrainY, -TerrainSize * 0.5f);
            Terrain component = terrain.GetComponent<Terrain>();
            component.heightmapPixelError = 6f;
        }

        private static TerrainLayer MakeLayer(string name, Color a, Color b)
        {
            Directory.CreateDirectory(LayerFolder);
            string texturePath = $"{LayerFolder}/{name}.png";
            Texture2D texture = new Texture2D(128, 128);
            for (int y = 0; y < 128; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.7f + Mathf.PerlinNoise(x * 0.5f, y * 0.5f) * 0.3f;
                    texture.SetPixel(x, y, Color.Lerp(a, b, n));
                }
            }

            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);

            string layerPath = $"{LayerFolder}/{name}.terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, layerPath);
            }

            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            layer.tileSize = new Vector2(12f, 12f);
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static void BuildOcean(Transform parent)
        {
            GameObject ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "Ocean";
            ocean.transform.SetParent(parent);
            ocean.transform.position = new Vector3(0f, SeaY, 0f);
            ocean.transform.localScale = new Vector3(500f, 1f, 500f);
            Object.DestroyImmediate(ocean.GetComponent<Collider>());

            string path = "Assets/_Project/Materials/Ocean.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.08f, 0.32f, 0.5f) };
                material.SetFloat("_Smoothness", 0.9f);
                AssetDatabase.CreateAsset(material, path);
            }

            ocean.GetComponent<Renderer>().sharedMaterial = material;
        }

        // Nobody can reach the cliff edge: a tall invisible wall runs round the island just inside it.
        private static void BuildEdgeWall(Transform parent)
        {
            GameObject wall = new GameObject("Island Edge");
            wall.transform.SetParent(parent);
            const int count = 480;
            for (int i = 0; i < count; i++)
            {
                float angle = i * 360f / count;
                float rad = angle * Mathf.Deg2Rad;
                GameObject piece = new GameObject("Edge " + i);
                piece.transform.SetParent(wall.transform);
                piece.transform.position = new Vector3(Mathf.Sin(rad) * EdgeWallRadius, 40f, Mathf.Cos(rad) * EdgeWallRadius);
                piece.transform.rotation = Quaternion.Euler(0f, angle, 0f);
                piece.AddComponent<BoxCollider>().size = new Vector3(9f, 500f, 2f);
            }
        }

        // The tall outer wall of the city: pieces that follow the ground, with the four gatehouses.
        private static void BuildCityWall()
        {
            Material stone = TrialWorldBuilder.GetStone();
            GameObject wall = new GameObject("City Wall");
            float middle = CityRadius - WallThickness * 0.5f;
            const int segments = 192;
            float chord = 2f * Mathf.PI * middle / segments + 0.8f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * 360f / segments;
                float nearest = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 90f) * 90f));
                // Over a gate the wall starts above the gate block, so it carries on unbroken.
                bool overGate = Mathf.Sin(nearest * Mathf.Deg2Rad) * middle < TrialWorldBuilder.TunnelBlockHalfWidth - 3f;

                float rad = angle * Mathf.Deg2Rad;
                Vector3 center = new Vector3(Mathf.Sin(rad) * middle, 0f, Mathf.Cos(rad) * middle);
                Vector3 along = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad)) * (chord * 0.5f);
                Vector3 across = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * (WallThickness * 0.5f);
                float low = float.MaxValue, high = float.MinValue;
                foreach (Vector3 offset in new[] { Vector3.zero, along, -along, across, -across, along + across, -along - across })
                {
                    float h = WorldHeight(center.x + offset.x, center.z + offset.z);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }

                float bottom = overGate ? TrialWorldBuilder.GateHeight : low - 3f, topY = high + WallHeight;
                GameObject piece = TrialWorldBuilder.Cube(wall.transform, "Wall", new Vector3(center.x, (bottom + topY) * 0.5f, center.z),
                    new Vector3(chord, topY - bottom, WallThickness + 0.5f), stone);
                piece.transform.rotation = Quaternion.Euler(0f, angle, 0f);
            }

            BuildGateFillers(wall.transform, stone);

            // Each gate fills the wall's thickness: a doorway on the outer face (r = 400), the exit on the inner face.
            float gate = CityRadius;
            TrialWorldBuilder.PlaceGate(wall.transform, "Tunnel N", new Vector3(0f, 0f, gate), 180f, TunnelGroup.CityWall, 0);
            TrialWorldBuilder.PlaceGate(wall.transform, "Tunnel S", new Vector3(0f, 0f, -gate), 0f, TunnelGroup.CityWall, 1);
            TrialWorldBuilder.PlaceGate(wall.transform, "Tunnel E", new Vector3(gate, 0f, 0f), 270f, TunnelGroup.CityWall, 2);
            TrialWorldBuilder.PlaceGate(wall.transform, "Tunnel W", new Vector3(-gate, 0f, 0f), 90f, TunnelGroup.CityWall, 3);
        }

        /// <summary>
        /// A raised wall piece over a gate reaches past the side of the gate block, which left a strip on each side
        /// with neither gate nor wall under it: an opening straight through the wall. This fills it from the ground
        /// to the raised wall (only outside the block, so the hidden nooks inside it stay clear).
        /// </summary>
        public static void BuildGateFillers(Transform parent, Material stone)
        {
            float middle = CityRadius - WallThickness * 0.5f;
            foreach (float gateAngle in new[] { 0f, 90f, 180f, 270f })
            {
                float rad = gateAngle * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 lateral = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                foreach (float side in new[] { -1f, 1f })
                {
                    float from = TrialWorldBuilder.TunnelBlockHalfWidth - 0.2f;
                    const float width = 6f;
                    Vector3 center = radial * middle + lateral * (side * (from + width * 0.5f));
                    float low = float.MaxValue;
                    foreach (float r in new[] { -0.5f, 0f, 0.5f })
                    {
                        foreach (float l in new[] { -0.5f, 0.5f })
                        {
                            Vector3 p = center + radial * (r * WallThickness) + lateral * (l * width);
                            low = Mathf.Min(low, WorldHeight(p.x, p.z));
                        }
                    }

                    float bottom = low - 3f, top = TrialWorldBuilder.GateHeight + 1f;
                    GameObject filler = TrialWorldBuilder.Cube(parent, "Wall Beside Gate",
                        new Vector3(center.x, (bottom + top) * 0.5f, center.z), new Vector3(width, top - bottom, WallThickness + 0.5f), stone);
                    filler.transform.rotation = Quaternion.Euler(0f, gateAngle, 0f);
                }
            }
        }

        // Network objects made by script have no unique id until their scene is checked; do it before saving.
        public static void Save(Scene scene)
        {
            var validate = typeof(Unity.Netcode.NetworkObject).GetMethod("OnValidate",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Unity.Netcode.NetworkObject network in root.GetComponentsInChildren<Unity.Netcode.NetworkObject>(true))
                {
                    validate?.Invoke(network, null);
                    EditorUtility.SetDirty(network);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
