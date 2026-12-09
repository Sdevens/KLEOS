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
        public const float CityRadius = 100f;
        public const float WallThickness = 14f;
        public const float WallHeight = 26f;
        // The tunnel prefab puts its mouth 2 m past its origin, so gates sit 2 m inside the outer face.
        public const float GateOffset = 2f;
        public const float SeaY = -75f;
        public const float TerrainSize = 720f;
        public const float TerrainHeight = 260f;
        public const float TerrainY = -95f;
        private const int Resolution = 513;
        private const float EdgeWallRadius = 291f;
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
            return 296f + 6f * AroundCircle(theta, 55f, 1.3f);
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

        // Height above the city plateau (which is 0) before the cliffs cut in.
        private static float Land(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float theta = Mathf.Atan2(x, z);
            float outside = Smooth(104f, 135f, r);

            float height = (Fbm(x * 0.006f, z * 0.006f, 31f) - 0.5f) * 2f * 8f * Smooth(112f, 170f, r);
            height += (Fbm(x * 0.03f, z * 0.03f, 8f) - 0.5f) * 3f * outside;

            // A small mountain, a few knolls and a few hollows.
            height += Bump(x, z, 205f, 205f, 62f, 55f) * (0.8f + 0.4f * Fbm(x * 0.02f, z * 0.02f, 3f)) * outside;
            height += Bump(x, z, 40f, 190f, 35f, 24f) * outside;
            height += Bump(x, z, 120f, 215f, 38f, 30f) * outside;
            height += Bump(x, z, 282f, 180f, 32f, 18f) * outside;
            height += Bump(x, z, 335f, 225f, 40f, 27f) * outside;
            height += Bump(x, z, 80f, 190f, 40f, -7f) * outside;
            height += Bump(x, z, 160f, 170f, 35f, -6f) * outside;
            height += Bump(x, z, 250f, 200f, 38f, -8f) * outside;

            // The land climbs toward tall cliffs and dips toward low ones.
            float rim = CliffHeight(theta) - (0f - SeaY);
            height += rim * Smooth(115f, 290f, r);
            return height;
        }

        public static float WorldHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float theta = Mathf.Atan2(x, z);
            float edge = EdgeRadius(theta);
            if (r <= edge)
            {
                return Land(x, z);
            }

            float topX = Mathf.Sin(theta) * edge, topZ = Mathf.Cos(theta) * edge;
            float top = Land(topX, topZ);
            float cliff = Smooth(edge, edge + 10f, r);
            float beach = Mathf.Lerp(SeaY + 2f, SeaY - 15f, Mathf.Clamp01((r - edge - 10f) / 50f));
            return Mathf.Lerp(top, beach, cliff);
        }

        // ---------- Building ----------

        public static void BuildIsland()
        {
            Scene core = EditorSceneManager.OpenScene("Assets/_Project/Scenes/TestMap.unity", OpenSceneMode.Single);
            SceneManager.SetActiveScene(core);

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
            };

            int res = 512;
            data.alphamapResolution = res;
            float[,,] map = new float[res, res, 3];
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float nx = x / (float)(res - 1), nz = z / (float)(res - 1);
                    float h = world[Mathf.RoundToInt(nz * (Resolution - 1)), Mathf.RoundToInt(nx * (Resolution - 1))];
                    float steep = data.GetSteepness(nx, nz);
                    float sand = 1f - Smooth(SeaY + 2f, SeaY + 6f, h);
                    float rock = Smooth(32f, 44f, steep) * (1f - sand);
                    float grass = Mathf.Max(0f, 1f - sand - rock);
                    float total = sand + rock + grass;
                    map[z, x, 0] = grass / total;
                    map[z, x, 1] = rock / total;
                    map[z, x, 2] = sand / total;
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
            const int count = 256;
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

        private static void BuildCityWall()
        {
            Material stone = TrialWorldBuilder.GetStone();
            GameObject wall = new GameObject("City Wall");
            float middle = CityRadius - WallThickness * 0.5f;
            const int segments = 96;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * 360f / segments;
                float nearest = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 90f) * 90f));
                if (nearest < 7.4f)
                {
                    continue;
                }

                float rad = angle * Mathf.Deg2Rad;
                GameObject piece = TrialWorldBuilder.Cube(wall.transform, "Wall", new Vector3(Mathf.Sin(rad) * middle, WallHeight * 0.5f, Mathf.Cos(rad) * middle),
                    new Vector3(7.6f, WallHeight, WallThickness + 0.5f), stone);
                piece.transform.rotation = Quaternion.Euler(0f, angle, 0f);
            }

            float gate = CityRadius - GateOffset;
            TrialWorldBuilder.PlaceGate(wall.transform, "Tunnel N", new Vector3(0f, 0f, gate), 180f, TunnelGroup.CityWall);
            TrialWorldBuilder.PlaceGate(wall.transform, "Tunnel S", new Vector3(0f, 0f, -gate), 0f, TunnelGroup.CityWall);
            TrialWorldBuilder.PlaceGate(wall.transform, "Tunnel E", new Vector3(gate, 0f, 0f), 270f, TunnelGroup.CityWall);
            TrialWorldBuilder.PlaceGate(wall.transform, "Tunnel W", new Vector3(-gate, 0f, 0f), 90f, TunnelGroup.CityWall);

            // A tower block above each gate, so the wall is as tall there as everywhere else.
            for (int i = 0; i < 4; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 90f, 0f);
                float depth = WallThickness + 0.5f;
                float top = WallHeight - 6f;
                GameObject tower = TrialWorldBuilder.Cube(wall.transform, "Gate Tower",
                    turn * new Vector3(0f, 6f + top * 0.5f, CityRadius - WallThickness * 0.5f), new Vector3(25f, top, depth), stone);
                tower.transform.rotation = turn;
                Object.DestroyImmediate(tower.GetComponent<Collider>());
                tower.AddComponent<BoxCollider>();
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
