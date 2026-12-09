#if UNITY_EDITOR
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Inventory;
using SurvivalGame.Trials;
using SurvivalGame.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalGame.EditorTools
{
    /// <summary>Fills the Outskirts scene (farms, ruined towns, ruined armories, forests, rocks) and the City scene.</summary>
    public static class IslandContentBuilder
    {
        private const string Scenes = "Assets/_Project/Scenes/";
        private const string Items = "Assets/_Project/Data/Items/";
        private const string Prefabs = "Assets/_Project/Prefabs/";

        internal static readonly List<Vector4> Taken = new List<Vector4>();
        internal static Terrain _terrain;

        // ---------- Outskirts ----------

        public static void BuildOutskirts()
        {
            Scene core = EditorSceneManager.OpenScene(Scenes + "TestMap.unity", OpenSceneMode.Single);
            Scene scene = EditorSceneManager.OpenScene(Scenes + "Outskirts.unity", OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            _terrain = Terrain.activeTerrain;
            Taken.Clear();
            Random.InitState(20261209);

            // Keep the navigation surface, drop everything else.
            GameObject navigation = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Navigation")
                {
                    navigation = root;
                }
                else
                {
                    Object.DestroyImmediate(root);
                }
            }

            Material fieldWall = Mat("Fence", new Color(0.62f, 0.58f, 0.5f));
            Material crop = Mat("Crop", new Color(0.45f, 0.55f, 0.25f));
            Material mudbrick = Mat("Barn", new Color(0.5f, 0.37f, 0.24f));
            Material thatch = Mat("Thatch", new Color(0.62f, 0.52f, 0.3f));
            Material limestone = Mat("Limestone", new Color(0.78f, 0.74f, 0.64f));
            Material marbleRuin = Mat("Marble", new Color(0.86f, 0.83f, 0.76f));
            Material rock = Mat("Boulder", new Color(0.5f, 0.5f, 0.48f));

            GameObject props = new GameObject("Props");
            GameObject treesRoot = new GameObject("Trees");
            GameObject armories = new GameObject("Armories");
            GameObject patches = new GameObject("Material Patches");
            List<SpawnZone> farmZones = new List<SpawnZone>(), townZones = new List<SpawnZone>(),
                armoryZones = new List<SpawnZone>(), forestZones = new List<SpawnZone>(), plainsZones = new List<SpawnZone>();

            // Keep the four gatehouse approaches clear.
            for (int axis = 0; axis < 4; axis++)
            {
                Vector3 dir = Quaternion.Euler(0f, axis * 90f, 0f) * Vector3.forward;
                for (float r = 400f; r < 560f; r += 25f)
                {
                    Taken.Add(new Vector4(dir.x * r, dir.z * r, 60f, 0f));
                }
            }

            // Armories first, so they get good flat spots.
            GameObject armoryPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Armory.prefab");
            GameObject chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "ArmoryChest.prefab");
            for (int i = 0; i < 18; i++)
            {
                if (!TrySpot(415f, 592f, 5f, 16f, out Vector3 p))
                {
                    continue;
                }

                Quaternion facing = Quaternion.LookRotation(-new Vector3(p.x, 0f, p.z)) * Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f);
                GameObject armory = (GameObject)PrefabUtility.InstantiatePrefab(armoryPrefab, scene);
                armory.name = "Armory " + (i + 1);
                armory.transform.SetParent(armories.transform);
                float floorY = GroundTop(p, facing.eulerAngles.y, new Vector2(12f, 12f)) + 0.1f;
                armory.transform.SetPositionAndRotation(new Vector3(p.x, floorY, p.z), facing);
                Grounded(armories.transform, "Armory Platform " + (i + 1), p, facing.eulerAngles.y, new Vector3(13f, 0.1f, 13f), TrialWorldBuilder.GetStone(), 1.5f);
                GameObject chest = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab, scene);
                chest.name = "Armory " + (i + 1) + " Chest";
                chest.transform.SetParent(armories.transform);
                Vector3 chestSpot = armory.transform.TransformPoint(0.14f, 0f, 5.23f);
                chest.transform.SetPositionAndRotation(new Vector3(chestSpot.x, floorY, chestSpot.z), facing);
                armoryZones.Add(Patch(patches.transform, "Armory Patch " + (i + 1), p, 14f));
            }

            for (int i = 0; i < 18; i++)
            {
                if (TrySpot(420f, 592f, 8f, 28f, out Vector3 p))
                {
                    BuildFarm(props.transform, p, Random.Range(0f, 360f), fieldWall, crop, mudbrick, thatch);
                    farmZones.Add(Patch(patches.transform, "Farm Patch " + (i + 1), p, 24f));
                }
            }

            for (int i = 0; i < 14; i++)
            {
                if (TrySpot(420f, 592f, 12f, 24f, out Vector3 p))
                {
                    BuildRuinedTown(props.transform, p, limestone, marbleRuin);
                    townZones.Add(Patch(patches.transform, "Ruined Town Patch " + (i + 1), p, 26f));
                }
            }

            // Forests grow where the forest noise is high, lone trees stand on the plains.
            GameObject treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Tree.prefab");
            HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
            int forestTrees = 0, loneTrees = 0;
            for (int attempt = 0; attempt < 160000 && (forestTrees < 1100 || loneTrees < 180); attempt++)
            {
                Vector3 p = RandomLand(412f, 596f);
                float n = IslandBuilder.Fbm(p.x * 0.012f, p.z * 0.012f, 77f);
                bool forest = n > 0.56f;
                if ((forest && forestTrees >= 1100) || (!forest && (loneTrees >= 180 || n > 0.45f || Random.value > 0.03f)))
                {
                    continue;
                }

                Vector2Int cell = new Vector2Int(Mathf.RoundToInt(p.x / 4.5f), Mathf.RoundToInt(p.z / 4.5f));
                if (!Usable(p, 30f) || !Free(p.x, p.z, 0f) || !cells.Add(cell))
                {
                    continue;
                }

                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab, scene);
                tree.transform.SetParent(treesRoot.transform);
                tree.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                if (forest)
                {
                    forestTrees++;
                }
                else
                {
                    loneTrees++;
                }
            }

            for (int i = 0; i < 16; i++)
            {
                Vector3 p = FindWhere(412f, 592f, 30f, n => n > 0.62f);
                if (p != Vector3.zero)
                {
                    forestZones.Add(Patch(patches.transform, "Forest Patch " + (i + 1), p, 40f));
                }

                p = FindWhere(412f, 592f, 10f, n => n < 0.42f);
                if (p != Vector3.zero)
                {
                    plainsZones.Add(Patch(patches.transform, "Plains Patch " + (i + 1), p, 45f));
                }
            }

            // Boulders everywhere, more on the high ground.
            for (int i = 0; i < 480; i++)
            {
                Vector3 p = RandomLand(410f, 596f);
                if (!Usable(p, 40f) || !Free(p.x, p.z, 0f))
                {
                    continue;
                }

                Vector3 size = new Vector3(Random.Range(1.2f, 3.5f), Random.Range(1f, 3f), Random.Range(1.2f, 3.5f));
                GameObject boulder = Grounded(props.transform, "Boulder", p, Random.Range(0f, 360f), new Vector3(size.x, size.y, size.z), rock, 0.8f);
            }

            // Zones: one big land zone for mobs and the satyr, small patches for what lies on the ground.
            GameObject zones = new GameObject("Spawn Zones");
            MobBrain spartoi = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Spartoi.prefab").GetComponent<MobBrain>();
            RingZone(zones.transform, "Land", 405f, 600f, TrialStage.Outskirts, 1f, spartoi, true);

            MaterialSpawner spawner = new GameObject("Material Pickups").AddComponent<MaterialSpawner>();
            List<(string, SpawnZone)> spots = new List<(string, SpawnZone)>();
            foreach (SpawnZone z in farmZones)
            {
                spots.Add(("String", z));
                spots.Add(("Feather", z));
                spots.Add(("Herb", z));
            }

            foreach (SpawnZone z in townZones)
            {
                spots.Add(("MetalScrap", z));
                spots.Add(("MetalScrap", z));
            }

            foreach (SpawnZone z in armoryZones)
            {
                spots.Add(("MetalScrap", z));
            }

            foreach (SpawnZone z in forestZones)
            {
                spots.Add(("Herb", z));
                spots.Add(("Feather", z));
            }

            foreach (SpawnZone z in plainsZones)
            {
                spots.Add(("Herb", z));
                spots.Add(("Feather", z));
            }

            FillSpawner(spawner, spots);

            // Navigation.
            if (navigation == null)
            {
                navigation = new GameObject("Navigation");
                navigation.AddComponent<NavMeshSurface>();
            }

            NavMeshSurface surface = navigation.GetComponent<NavMeshSurface>();
            surface.navMeshData = null;
            surface.collectObjects = CollectObjects.All;

            SceneManager.SetActiveScene(core);
            IslandBuilder.Save(scene);
            Debug.Log($"Outskirts: {forestTrees} forest trees, {loneTrees} lone trees, {farmZones.Count} farms, {townZones.Count} towns, {armoryZones.Count} armories.");
        }

        // A drystone-walled field with crop rows and a mudbrick barn, every piece following the ground.
        internal static void BuildFarm(Transform parent, Vector3 p, float yaw, Material stoneWall, Material crop, Material mudbrick, Material thatch)
        {
            GameObject farm = new GameObject("Farm");
            farm.transform.SetParent(parent);
            farm.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);

            // Low drystone wall around the field, with a gap on the south side for the gate.
            for (float x = -18f; x < 18f; x += 4f)
            {
                Vector3 mid = p + turn * new Vector3(x + 2f, 0f, 0f);
                Grounded(farm.transform, "Field Wall", p + turn * new Vector3(x + 2f, 0f, 13f), yaw, new Vector3(4f, 0.9f, 0.6f), stoneWall);
                if (Mathf.Abs(x + 2f) > 3f)
                {
                    Grounded(farm.transform, "Field Wall", mid + turn * new Vector3(0f, 0f, -13f), yaw, new Vector3(4f, 0.9f, 0.6f), stoneWall);
                }
            }

            for (float z = -13f; z < 13f; z += 4f)
            {
                Grounded(farm.transform, "Field Wall", p + turn * new Vector3(-18f, 0f, z + 2f), yaw + 90f, new Vector3(4f, 0.9f, 0.6f), stoneWall);
                Grounded(farm.transform, "Field Wall", p + turn * new Vector3(18f, 0f, z + 2f), yaw + 90f, new Vector3(4f, 0.9f, 0.6f), stoneWall);
            }

            // Crop rows in short pieces so each one lies on the slope.
            for (float z = -10.5f; z <= 10.5f; z += 2.6f)
            {
                for (float x = -14f; x < 14f; x += 4f)
                {
                    GameObject row = Grounded(farm.transform, "Crop Row", p + turn * new Vector3(x + 2f, 0f, z), yaw, new Vector3(4f, 0.4f, 0.9f), crop, 0.05f);
                    Object.DestroyImmediate(row.GetComponent<Collider>());
                }
            }

            Vector3 barn = p + turn * new Vector3(25f, 0f, 0f);
            Grounded(farm.transform, "Barn", barn, yaw, new Vector3(8f, 4f, 7f), mudbrick);
            float top = GroundTop(barn, yaw, new Vector2(4f, 3.5f)) + 4f;
            GameObject roof = TrialWorldBuilder.Cube(farm.transform, "Barn Roof", new Vector3(barn.x, top + 0.35f, barn.z), new Vector3(9.4f, 0.7f, 8.4f), thatch);
            roof.transform.rotation = turn;
        }

        // A ruined Greek town: broken limestone walls, fluted-style columns and rubble, set into the slope.
        internal static void BuildRuinedTown(Transform parent, Vector3 p, Material limestone, Material marble)
        {
            GameObject town = new GameObject("Ruined Town");
            town.transform.SetParent(parent);
            town.transform.position = p;

            // A few room outlines made of wall pieces, some of them fallen to knee height.
            for (int house = 0; house < 4; house++)
            {
                Vector2 o = Random.insideUnitCircle * 14f;
                Vector3 c = p + new Vector3(o.x, 0f, o.y);
                float yaw = Random.Range(0f, 90f);
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                float w = Random.Range(5f, 7f), d = Random.Range(5f, 7f);
                for (int side = 0; side < 4; side++)
                {
                    if (Random.value < 0.25f)
                    {
                        continue;
                    }

                    bool alongX = side < 2;
                    float sign = side % 2 == 0 ? 1f : -1f;
                    Vector3 local = alongX ? new Vector3(0f, 0f, sign * d * 0.5f) : new Vector3(sign * w * 0.5f, 0f, 0f);
                    Vector3 pos = c + turn * local;
                    Grounded(town.transform, "Broken Wall", pos, yaw + (alongX ? 0f : 90f),
                        new Vector3(alongX ? w : d, Random.Range(0.8f, 3.2f), 0.6f), limestone);
                }
            }

            // Columns still standing, a few lying down.
            for (int i = 0; i < 5; i++)
            {
                Vector2 o = Random.insideUnitCircle * 16f;
                Vector3 c = p + new Vector3(o.x, 0f, o.y);
                float h = Random.Range(2.5f, 6f);
                float baseY = GroundTop(c, 0f, new Vector2(0.6f, 0.6f));
                float lowY = GroundBottom(c, 0f, new Vector2(0.6f, 0.6f));
                GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                column.name = "Broken Column";
                column.transform.SetParent(town.transform);
                float height = h + (baseY - lowY) + 0.3f;
                column.transform.position = new Vector3(c.x, lowY - 0.3f + height * 0.5f, c.z);
                column.transform.localScale = new Vector3(1.1f, height * 0.5f, 1.1f);
                column.GetComponent<Renderer>().sharedMaterial = marble;
            }

            for (int i = 0; i < 8; i++)
            {
                Vector2 o = Random.insideUnitCircle * 20f;
                Vector3 c = p + new Vector3(o.x, 0f, o.y);
                Grounded(town.transform, "Rubble", c, Random.Range(0f, 180f), new Vector3(Random.Range(0.8f, 2f), 0.5f, Random.Range(0.8f, 2f)), limestone);
            }
        }

        // ---------- City ----------

        public static void BuildCity()
        {
            CityBuilder.Build();
        }

        // ---------- Navigation ----------

        public static void BakeNavigation()
        {
            Scene core = EditorSceneManager.OpenScene(Scenes + "TestMap.unity", OpenSceneMode.Single);
            foreach (string name in new[] { "Outskirts", "City" })
            {
                Scene scene = EditorSceneManager.OpenScene(Scenes + name + ".unity", OpenSceneMode.Additive);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    NavMeshSurface surface = root.GetComponent<NavMeshSurface>();
                    if (surface == null)
                    {
                        continue;
                    }

                    surface.BuildNavMesh();
                    string path = $"Assets/_Project/Data/{name}NavMesh.asset";
                    if (AssetDatabase.LoadAssetAtPath<NavMeshData>(path) != null)
                    {
                        AssetDatabase.DeleteAsset(path);
                    }

                    AssetDatabase.CreateAsset(surface.navMeshData, path);
                    EditorUtility.SetDirty(surface);
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                EditorSceneManager.CloseScene(scene, true);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("Navigation baked for " + core.name);
        }

        // ---------- Helpers ----------

        // Highest and lowest ground under a footprint (a small grid of samples, turned by yaw).
        internal static float GroundTop(Vector3 center, float yaw, Vector2 half)
        {
            return FootprintRange(center, yaw, half).y;
        }

        internal static float GroundBottom(Vector3 center, float yaw, Vector2 half)
        {
            return FootprintRange(center, yaw, half).x;
        }

        internal static Vector2 FootprintRange(Vector3 center, float yaw, Vector2 half)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            float low = float.MaxValue, high = float.MinValue;
            for (int ix = -2; ix <= 2; ix++)
            {
                for (int iz = -2; iz <= 2; iz++)
                {
                    Vector3 point = center + turn * new Vector3(half.x * ix * 0.5f, 0f, half.y * iz * 0.5f);
                    float h = Ground(point);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
            }

            return new Vector2(low, high);
        }

        // A block that stands on the ground wherever it is: it reaches down to the lowest ground under it
        // (so no gap on a slope) and its top is "height" above the highest ground.
        internal static GameObject Grounded(Transform parent, string name, Vector3 center, float yaw, Vector3 size, Material material, float sink = 0.4f)
        {
            Vector2 range = FootprintRange(center, yaw, new Vector2(size.x, size.z));
            float bottom = range.x - sink;
            float top = range.y + size.y;
            GameObject block = TrialWorldBuilder.Cube(parent, name, new Vector3(center.x, (bottom + top) * 0.5f, center.z),
                new Vector3(size.x, top - bottom, size.z), material);
            block.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return block;
        }

        internal static float Ground(Vector3 p)
        {
            return _terrain.SampleHeight(p) + _terrain.transform.position.y;
        }

        internal static float Slope(Vector3 p)
        {
            Vector3 local = p - _terrain.transform.position;
            Vector3 size = _terrain.terrainData.size;
            return _terrain.terrainData.GetSteepness(local.x / size.x, local.z / size.z);
        }

        internal static Vector3 RandomLand(float min, float max)
        {
            float angle = Random.value * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Mathf.Lerp(min * min, max * max, Random.value));
            Vector3 p = new Vector3(Mathf.Sin(angle) * r, 0f, Mathf.Cos(angle) * r);
            p.y = Ground(p);
            return p;
        }

        internal static bool Usable(Vector3 p, float maxSlope)
        {
            return p.y > -35f && p.y < 70f && Slope(p) <= maxSlope;
        }

        internal static bool Free(float x, float z, float radius)
        {
            foreach (Vector4 t in Taken)
            {
                float dx = t.x - x, dz = t.y - z;
                if (dx * dx + dz * dz < (t.z + radius) * (t.z + radius))
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool TrySpot(float min, float max, float maxSlope, float radius, out Vector3 spot)
        {
            for (int i = 0; i < 200; i++)
            {
                Vector3 p = RandomLand(min, max);
                if (Usable(p, maxSlope) && p.y < 40f && Free(p.x, p.z, radius))
                {
                    Taken.Add(new Vector4(p.x, p.z, radius, 0f));
                    spot = p;
                    return true;
                }
            }

            spot = default;
            return false;
        }

        internal static Vector3 FindWhere(float min, float max, float maxSlope, System.Predicate<float> forestNoise)
        {
            for (int i = 0; i < 400; i++)
            {
                Vector3 p = RandomLand(min, max);
                if (Usable(p, maxSlope) && forestNoise(IslandBuilder.Fbm(p.x * 0.012f, p.z * 0.012f, 77f)))
                {
                    return p;
                }
            }

            return Vector3.zero;
        }

        internal static Material Mat(string name, Color color)
        {
            string path = $"Assets/_Project/Materials/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            EditorUtility.SetDirty(material);

            return material;
        }

        internal static SpawnZone Patch(Transform parent, string name, Vector3 position, float radius)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(position.x, 0f, position.z);
            SpawnZone zone = go.AddComponent<SpawnZone>();
            SerializedObject so = new SerializedObject(zone);
            so.FindProperty("_radius").floatValue = radius;
            so.FindProperty("_density").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return zone;
        }

        internal static void RingZone(Transform parent, string name, float inner, float outer, TrialStage stage,
            float toughness, MobBrain mob, bool satyrs)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            SpawnZone zone = go.AddComponent<SpawnZone>();
            SerializedObject so = new SerializedObject(zone);
            so.FindProperty("_radius").floatValue = outer;
            so.FindProperty("_innerRadius").floatValue = inner;
            so.FindProperty("_density").floatValue = 1f;
            so.FindProperty("_stages").intValue = (int)stage;
            so.FindProperty("_toughness").floatValue = toughness;
            so.FindProperty("_satyrsAllowed").boolValue = satyrs;
            SerializedProperty mobs = so.FindProperty("_allowedMobs");
            mobs.arraySize = 1;
            mobs.GetArrayElementAtIndex(0).FindPropertyRelative("_prefab").objectReferenceValue = mob;
            mobs.GetArrayElementAtIndex(0).FindPropertyRelative("_weight").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void FillSpawner(MaterialSpawner spawner, List<(string, SpawnZone)> spots)
        {
            SerializedObject so = new SerializedObject(spawner);
            so.FindProperty("_database").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemDatabase>(Items + "ItemDatabase.asset");
            so.FindProperty("_pickupPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "ItemPickup.prefab").GetComponent<ItemPickup>();
            SerializedProperty array = so.FindProperty("_spots");
            array.arraySize = spots.Count;
            for (int i = 0; i < spots.Count; i++)
            {
                SerializedProperty spot = array.GetArrayElementAtIndex(i);
                spot.FindPropertyRelative("_item").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemDefinition>(Items + spots[i].Item1 + ".asset");
                spot.FindPropertyRelative("_zone").objectReferenceValue = spots[i].Item2;
                spot.FindPropertyRelative("_piles").intValue = 1;
                spot.FindPropertyRelative("_minCount").intValue = 1;
                spot.FindPropertyRelative("_maxCount").intValue = 3;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
