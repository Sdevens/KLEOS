using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > Art > Plant Grass and Flowers: paints grass clumps, tall dry grass and wildflowers into the island
    /// terrain's detail layers (looks only: details have no colliders and are not on the NavMesh). Each region has its
    /// own mix (ART_DIRECTION.md, VISUAL_AUDIO_PLAN.md phase 2): golden fields and poppies round Sitaria, lavender and
    /// daisies at Phoibeion, sparse and dry round the forge town Kaminos, daisies and cornflowers round Triodos. Nothing
    /// grows on roads, sand, rock, steep slopes, inside the city wall or under anything built (checked by casting down
    /// against the Outskirts scene, opened for the purpose). Rerun after IslandBuilder.BuildIsland (it makes a new
    /// terrain) and after BuildOutskirts. Meshes and prefabs go to Assets/_Project/Art/Nature.
    /// </summary>
    public static class NaturePlanter
    {
        private const string ArtFolder = "Assets/_Project/Art/Nature";
        private const string OutskirtsScene = "Assets/_Project/Scenes/Outskirts.unity";
        private const int DetailResolution = 1024;
        private const float InnerRadius = 412f;
        private const float OuterRadius = 600f;

        private enum Kind { Grass, TallGrass, Poppy, Daisy, Lavender, Chamomile, Cornflower }

        private static readonly Color Stem = new Color(0.36f, 0.5f, 0.24f);

        [MenuItem("KLEOS/Art/Plant Grass and Flowers")]
        public static void Plant()
        {
            Terrain terrain = Object.FindAnyObjectByType<Terrain>();
            if (terrain == null)
            {
                Debug.LogError("[Art] No terrain open: open Scenes/TestMap first.");
                return;
            }

            bool openedOutskirts = false;
            Scene outskirts = SceneManager.GetSceneByPath(OutskirtsScene);
            if (!outskirts.isLoaded)
            {
                outskirts = EditorSceneManager.OpenScene(OutskirtsScene, OpenSceneMode.Additive);
                openedOutskirts = true;
            }

            try
            {
                Physics.SyncTransforms();
                CollectFlatPieces(outskirts);
                PlantInto(terrain);
            }
            finally
            {
                if (openedOutskirts)
                {
                    EditorSceneManager.CloseScene(outskirts, true);
                }
            }
        }

        private static void PlantInto(Terrain terrain)
        {
            TerrainData data = terrain.terrainData;
            Directory.CreateDirectory(ArtFolder);
            Material grassMaterial = MaterialAsset("Grass", false);
            Material flowerMaterial = MaterialAsset("Wildflowers", true);
            Kind[] kinds = (Kind[])System.Enum.GetValues(typeof(Kind));
            DetailPrototype[] prototypes = new DetailPrototype[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
            {
                bool flower = kinds[i] != Kind.Grass && kinds[i] != Kind.TallGrass;
                GameObject prefab = PrefabAsset(kinds[i].ToString(), BuildMesh(kinds[i]), flower ? flowerMaterial : grassMaterial);
                prototypes[i] = new DetailPrototype
                {
                    prototype = prefab,
                    usePrototypeMesh = true,
                    useInstancing = true,
                    renderMode = DetailRenderMode.VertexLit,
                    minWidth = 0.8f,
                    maxWidth = 1.25f,
                    minHeight = 0.8f,
                    maxHeight = 1.3f,
                    noiseSpread = 0.3f,
                    healthyColor = Color.white,
                    dryColor = Color.white,
                    alignToGround = 0.3f,
                    density = 1f,
                };
            }

            data.SetDetailResolution(DetailResolution, 32);
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            data.detailPrototypes = prototypes;

            int[][,] layers = new int[kinds.Length][,];
            for (int i = 0; i < kinds.Length; i++)
            {
                layers[i] = new int[DetailResolution, DetailResolution];
            }

            Vector3 origin = terrain.transform.position;
            Vector3 size = data.size;
            int alphaRes = data.alphamapResolution;
            float[,,] alpha = data.GetAlphamaps(0, 0, alphaRes, alphaRes);
            int planted = 0;
            for (int y = 0; y < DetailResolution; y++)
            {
                for (int x = 0; x < DetailResolution; x++)
                {
                    float u = (x + 0.5f) / DetailResolution;
                    float v = (y + 0.5f) / DetailResolution;
                    float wx = origin.x + u * size.x;
                    float wz = origin.z + v * size.z;
                    float r = Mathf.Sqrt(wx * wx + wz * wz);
                    if (r < InnerRadius || r > OuterRadius)
                    {
                        continue;
                    }

                    int ax = Mathf.Clamp((int)(u * alphaRes), 0, alphaRes - 1);
                    int ay = Mathf.Clamp((int)(v * alphaRes), 0, alphaRes - 1);
                    float grassW = alpha[ay, ax, 0];
                    float rockW = alpha[ay, ax, 1];
                    float sandW = alpha.GetLength(2) > 2 ? alpha[ay, ax, 2] : 0f;
                    float roadW = alpha.GetLength(2) > 3 ? alpha[ay, ax, 3] : 0f;
                    if (grassW < 0.4f || rockW > 0.4f || sandW > 0.3f || roadW > 0.15f || data.GetSteepness(u, v) > 28f)
                    {
                        continue;
                    }

                    float height = data.GetInterpolatedHeight(u, v) + origin.y;
                    if (Physics.Raycast(new Vector3(wx, height + 40f, wz), Vector3.down, out RaycastHit hit, 45f, ~0, QueryTriggerInteraction.Ignore) &&
                        !(hit.collider is TerrainCollider))
                    {
                        continue;
                    }

                    if (OnFlatPiece(wx, wz))
                    {
                        continue;
                    }

                    float angle = Mathf.Atan2(wx, wz) * Mathf.Rad2Deg;
                    angle = angle < 0f ? angle + 360f : angle;
                    float fields = Region(angle, 138f, 45f);
                    float forge = Region(angle, 45f, 40f);
                    float sanctuary = Region(angle, 211f, 40f);
                    float market = Region(angle, 315f, 45f);
                    float macro = Mathf.PerlinNoise(wx / 70f + 31f, wz / 70f + 7f);
                    float dry = Mathf.Clamp01(macro * 0.55f - 0.15f + fields * 0.55f + forge * 0.45f + market * 0.2f - sanctuary * 0.25f);
                    float clumps = Mathf.PerlinNoise(wx / 9f, wz / 9f);
                    float rnd = Hash(x, y);

                    int grass = Mathf.RoundToInt(grassW * (1.2f + 2.6f * clumps) * (1f - forge * 0.5f));
                    layers[(int)Kind.Grass][y, x] = grass;
                    if (dry > 0.45f && rnd < dry * 0.8f)
                    {
                        layers[(int)Kind.TallGrass][y, x] = rnd < dry * 0.4f ? 2 : 1;
                    }

                    // Flowers grow in drifts, mixed by region.
                    float drift = Mathf.PerlinNoise(wx / 16f + 100f, wz / 16f + 50f);
                    float scatter = Hash(x + 7, y + 3);
                    if (drift > 0.6f - fields * 0.08f - sanctuary * 0.08f || scatter < 0.025f)
                    {
                        Kind flower = PickFlower(fields, forge, sanctuary, market, Hash(x + 19, y + 11));
                        if (forge < 0.5f || scatter < 0.3f)
                        {
                            layers[(int)flower][y, x] = drift > 0.7f ? 2 : 1;
                        }
                    }

                    planted++;
                }
            }

            for (int i = 0; i < kinds.Length; i++)
            {
                data.SetDetailLayer(0, 0, i, layers[i]);
            }

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Art] Planted grass and flowers on {planted} cells of {data.name}.");
        }

        // Paving, threshing floors and other low slabs without colliders: a raycast can't see them, so their
        // footprints are kept in a 10 m grid and grass skips them.
        private const float FlatCell = 10f;
        private static readonly Dictionary<Vector2Int, List<Bounds>> FlatPieces = new Dictionary<Vector2Int, List<Bounds>>();

        private static void CollectFlatPieces(Scene scene)
        {
            FlatPieces.Clear();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    Bounds b = renderer.bounds;
                    if (renderer.GetComponent<Collider>() != null || b.size.y > 1.5f || b.size.x > 80f || b.size.z > 80f ||
                        renderer.GetComponentInParent<World.ChoppableTree>() != null)
                    {
                        continue;
                    }

                    b.Expand(new Vector3(0.4f, 0f, 0.4f));
                    for (int x = Mathf.FloorToInt(b.min.x / FlatCell); x <= Mathf.FloorToInt(b.max.x / FlatCell); x++)
                    {
                        for (int z = Mathf.FloorToInt(b.min.z / FlatCell); z <= Mathf.FloorToInt(b.max.z / FlatCell); z++)
                        {
                            Vector2Int key = new Vector2Int(x, z);
                            if (!FlatPieces.TryGetValue(key, out List<Bounds> list))
                            {
                                FlatPieces[key] = list = new List<Bounds>();
                            }

                            list.Add(b);
                        }
                    }
                }
            }
        }

        private static bool OnFlatPiece(float x, float z)
        {
            if (!FlatPieces.TryGetValue(new Vector2Int(Mathf.FloorToInt(x / FlatCell), Mathf.FloorToInt(z / FlatCell)), out List<Bounds> list))
            {
                return false;
            }

            foreach (Bounds b in list)
            {
                if (x >= b.min.x && x <= b.max.x && z >= b.min.z && z <= b.max.z)
                {
                    return true;
                }
            }

            return false;
        }

        private static Kind PickFlower(float fields, float forge, float sanctuary, float market, float roll)
        {
            if (fields > 0.3f) return roll < 0.55f ? Kind.Poppy : roll < 0.85f ? Kind.Chamomile : Kind.Cornflower;
            if (sanctuary > 0.3f) return roll < 0.55f ? Kind.Lavender : roll < 0.85f ? Kind.Daisy : Kind.Chamomile;
            if (forge > 0.3f) return roll < 0.7f ? Kind.Chamomile : Kind.Poppy;
            if (market > 0.3f) return roll < 0.45f ? Kind.Daisy : roll < 0.8f ? Kind.Cornflower : Kind.Poppy;
            return roll < 0.25f ? Kind.Poppy : roll < 0.5f ? Kind.Daisy : roll < 0.7f ? Kind.Chamomile : roll < 0.85f ? Kind.Lavender : Kind.Cornflower;
        }

        private static float Region(float angle, float centre, float width)
        {
            float d = Mathf.Abs(Mathf.Repeat(angle - centre + 540f, 360f) - 180f);
            return Mathf.Clamp01(1f - d / width);
        }

        private static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        // ---------- meshes ----------

        private static Mesh BuildMesh(Kind kind)
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();
            Random.State saved = Random.state;
            Random.InitState(kind.GetHashCode() + 17);
            switch (kind)
            {
                case Kind.Grass:
                    for (int i = 0; i < 9; i++) Blade(v, c, t, Random.insideUnitCircle * 0.28f, Random.Range(0.28f, 0.55f), Random.Range(0.045f, 0.07f), Color.white);
                    break;
                case Kind.TallGrass:
                    for (int i = 0; i < 12; i++) Blade(v, c, t, Random.insideUnitCircle * 0.35f, Random.Range(0.55f, 0.95f), Random.Range(0.035f, 0.055f), Color.white);
                    break;
                default:
                    Color petal = kind switch
                    {
                        Kind.Poppy => new Color(0.85f, 0.27f, 0.23f),
                        Kind.Daisy => new Color(0.96f, 0.93f, 0.86f),
                        Kind.Lavender => new Color(0.61f, 0.53f, 0.79f),
                        Kind.Chamomile => new Color(0.95f, 0.78f, 0.29f),
                        _ => new Color(0.31f, 0.47f, 0.77f),
                    };
                    int count = Random.Range(3, 6);
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 at = Random.insideUnitCircle * 0.25f;
                        float h = Random.Range(0.3f, 0.5f);
                        Blade(v, c, t, at, h, 0.025f, Stem);
                        if (kind == Kind.Lavender) Spike(v, c, t, new Vector3(at.x, h, at.y), petal);
                        else Head(v, c, t, new Vector3(at.x, h, at.y), kind == Kind.Poppy ? 0.07f : 0.055f, petal,
                            kind == Kind.Daisy ? new Color(0.95f, 0.78f, 0.29f) : petal * 0.7f);
                    }

                    for (int i = 0; i < 4; i++) Blade(v, c, t, Random.insideUnitCircle * 0.25f, Random.Range(0.2f, 0.35f), 0.05f, Stem);
                    break;
            }

            Random.state = saved;
            Mesh mesh = new Mesh { name = kind + " Clump" };
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            Vector3[] normals = new Vector3[v.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        // A curved blade: two segments narrowing to a point; vertex alpha = height share (for the wind).
        private static void Blade(List<Vector3> v, List<Color> c, List<int> t, Vector2 at, float height, float width, Color color)
        {
            float yaw = Random.Range(0f, Mathf.PI * 2f);
            Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * width * 0.5f;
            Vector3 lean = new Vector3(Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw)) * Random.Range(0.05f, 0.18f) * height;
            Vector3 root = new Vector3(at.x, 0f, at.y);
            Vector3 mid = root + Vector3.up * height * 0.55f + lean * 0.4f;
            Vector3 tip = root + Vector3.up * height + lean;
            int b = v.Count;
            v.Add(root - side); v.Add(root + side); v.Add(mid - side * 0.7f); v.Add(mid + side * 0.7f); v.Add(tip);
            c.Add(Alpha(color, 0f)); c.Add(Alpha(color, 0f)); c.Add(Alpha(color, 0.55f)); c.Add(Alpha(color, 0.55f)); c.Add(Alpha(color, 1f));
            t.Add(b); t.Add(b + 2); t.Add(b + 1);
            t.Add(b + 1); t.Add(b + 2); t.Add(b + 3);
            t.Add(b + 2); t.Add(b + 4); t.Add(b + 3);
        }

        // A flat round flower head of six petals round a centre.
        private static void Head(List<Vector3> v, List<Color> c, List<int> t, Vector3 at, float radius, Color petal, Color centre)
        {
            int b = v.Count;
            v.Add(at + Vector3.up * 0.01f);
            c.Add(Alpha(centre, 1f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                v.Add(at + new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)) * radius);
                c.Add(Alpha(petal, 1f));
            }

            for (int i = 0; i < 6; i++)
            {
                t.Add(b); t.Add(b + 1 + (i + 1) % 6); t.Add(b + 1 + i);
            }
        }

        // Lavender: a column of small purple diamonds up the stem top.
        private static void Spike(List<Vector3> v, List<Color> c, List<int> t, Vector3 at, Color petal)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = at + Vector3.down * (i * 0.035f);
                float s = 0.025f - i * 0.003f;
                int b = v.Count;
                v.Add(p + Vector3.up * s); v.Add(p + Vector3.left * s); v.Add(p + Vector3.down * s); v.Add(p + Vector3.right * s);
                for (int k = 0; k < 4; k++) c.Add(Alpha(petal * (1f - i * 0.06f), 1f));
                t.Add(b); t.Add(b + 3); t.Add(b + 1); t.Add(b + 1); t.Add(b + 3); t.Add(b + 2);
            }
        }

        private static Color Alpha(Color color, float a)
        {
            return new Color(color.r, color.g, color.b, a);
        }

        // ---------- assets ----------

        private static Material MaterialAsset(string name, bool vertexAlbedo)
        {
            string path = $"{ArtFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("KLEOS/Grass"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = Shader.Find("KLEOS/Grass");
            material.enableInstancing = true;
            material.SetFloat("_VertexAlbedo", vertexAlbedo ? 1f : 0f);
            if (vertexAlbedo) material.EnableKeyword("_VERTEX_ALBEDO"); else material.DisableKeyword("_VERTEX_ALBEDO");
            material.SetFloat("_Sway", vertexAlbedo ? 0.9f : 1.2f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject PrefabAsset(string name, Mesh mesh, Material material)
        {
            string meshPath = $"{ArtFolder}/{name}Mesh.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                mesh = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
            }

            GameObject go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{ArtFolder}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
