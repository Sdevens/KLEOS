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

        private static readonly List<Vector4> Taken = new List<Vector4>();
        private static Terrain _terrain;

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

            Material wood = Mat("Fence", new Color(0.45f, 0.32f, 0.2f));
            Material crop = Mat("Crop", new Color(0.35f, 0.55f, 0.2f));
            Material barn = Mat("Barn", new Color(0.55f, 0.2f, 0.15f));
            Material stone = TrialWorldBuilder.GetStone();
            Material rock = Mat("Boulder", new Color(0.5f, 0.5f, 0.48f));

            GameObject props = new GameObject("Props");
            GameObject treesRoot = new GameObject("Trees");
            GameObject armories = new GameObject("Armories");
            GameObject patches = new GameObject("Material Patches");
            List<SpawnZone> farmZones = new List<SpawnZone>(), townZones = new List<SpawnZone>(),
                armoryZones = new List<SpawnZone>(), forestZones = new List<SpawnZone>(), plainsZones = new List<SpawnZone>();

            // Armories first, so they get good flat spots.
            GameObject armoryPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Armory.prefab");
            GameObject chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "ArmoryChest.prefab");
            for (int i = 0; i < 9; i++)
            {
                if (!TrySpot(115f, 270f, 5f, 16f, out Vector3 p))
                {
                    continue;
                }

                Quaternion facing = Quaternion.LookRotation(-new Vector3(p.x, 0f, p.z)) * Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f);
                GameObject armory = (GameObject)PrefabUtility.InstantiatePrefab(armoryPrefab, scene);
                armory.name = "Armory " + (i + 1);
                armory.transform.SetParent(armories.transform);
                armory.transform.SetPositionAndRotation(p, facing);
                GameObject chest = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab, scene);
                chest.name = "Armory " + (i + 1) + " Chest";
                chest.transform.SetParent(armories.transform);
                Vector3 chestSpot = armory.transform.TransformPoint(0.14f, 0f, 5.23f);
                chest.transform.SetPositionAndRotation(new Vector3(chestSpot.x, Ground(chestSpot), chestSpot.z), facing);
                armoryZones.Add(Patch(patches.transform, "Armory Patch " + (i + 1), p, 14f));
            }

            for (int i = 0; i < 9; i++)
            {
                if (TrySpot(120f, 275f, 8f, 28f, out Vector3 p))
                {
                    BuildFarm(props.transform, p, Random.Range(0f, 360f), wood, crop, barn);
                    farmZones.Add(Patch(patches.transform, "Farm Patch " + (i + 1), p, 24f));
                }
            }

            for (int i = 0; i < 7; i++)
            {
                if (TrySpot(120f, 275f, 12f, 24f, out Vector3 p))
                {
                    BuildRuinedTown(props.transform, p, stone);
                    townZones.Add(Patch(patches.transform, "Ruined Town Patch " + (i + 1), p, 26f));
                }
            }

            // Forests grow where the forest noise is high, lone trees stand on the plains.
            GameObject treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Tree.prefab");
            HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
            int forestTrees = 0, loneTrees = 0;
            for (int attempt = 0; attempt < 40000 && (forestTrees < 540 || loneTrees < 70); attempt++)
            {
                Vector3 p = RandomLand(112f, 288f);
                float n = IslandBuilder.Fbm(p.x * 0.012f, p.z * 0.012f, 77f);
                bool forest = n > 0.56f;
                if ((forest && forestTrees >= 540) || (!forest && (loneTrees >= 70 || n > 0.45f || Random.value > 0.03f)))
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

            for (int i = 0; i < 7; i++)
            {
                Vector3 p = FindWhere(112f, 285f, 30f, n => n > 0.62f);
                if (p != Vector3.zero)
                {
                    forestZones.Add(Patch(patches.transform, "Forest Patch " + (i + 1), p, 40f));
                }

                p = FindWhere(112f, 285f, 10f, n => n < 0.42f);
                if (p != Vector3.zero)
                {
                    plainsZones.Add(Patch(patches.transform, "Plains Patch " + (i + 1), p, 45f));
                }
            }

            // Boulders everywhere, more on the high ground.
            for (int i = 0; i < 170; i++)
            {
                Vector3 p = RandomLand(110f, 288f);
                if (!Usable(p, 40f) || !Free(p.x, p.z, 0f))
                {
                    continue;
                }

                GameObject boulder = TrialWorldBuilder.Cube(props.transform, "Boulder", p + Vector3.up * 0.5f,
                    new Vector3(Random.Range(1.2f, 3.5f), Random.Range(1f, 3f), Random.Range(1.2f, 3.5f)), rock);
                boulder.transform.rotation = Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0f, 360f), Random.Range(-10f, 10f));
            }

            // Zones: one big land zone for mobs and the satyr, small patches for what lies on the ground.
            GameObject zones = new GameObject("Spawn Zones");
            MobBrain spartoi = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Spartoi.prefab").GetComponent<MobBrain>();
            RingZone(zones.transform, "Land", 110f, 288f, TrialStage.Outskirts, 1f, spartoi, true);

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

        private static void BuildFarm(Transform parent, Vector3 p, float yaw, Material wood, Material crop, Material barn)
        {
            GameObject farm = new GameObject("Farm");
            farm.transform.SetParent(parent);
            farm.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            for (float x = -18f; x <= 18f; x += 4f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (!(side < 0 && Mathf.Abs(x) < 3f))
                    {
                        TrialWorldBuilder.Cube(farm.transform, "Post", new Vector3(x, 0.6f, side * 13f), new Vector3(0.3f, 1.2f, 0.3f), wood);
                    }
                }
            }

            for (float z = -13f; z <= 13f; z += 4f)
            {
                TrialWorldBuilder.Cube(farm.transform, "Post", new Vector3(-18f, 0.6f, z), new Vector3(0.3f, 1.2f, 0.3f), wood);
                TrialWorldBuilder.Cube(farm.transform, "Post", new Vector3(18f, 0.6f, z), new Vector3(0.3f, 1.2f, 0.3f), wood);
            }

            for (float z = -10.5f; z <= 10.5f; z += 2.6f)
            {
                GameObject row = TrialWorldBuilder.Cube(farm.transform, "Crop Row", new Vector3(0f, 0.3f, z), new Vector3(28f, 0.6f, 0.9f), crop);
                Object.DestroyImmediate(row.GetComponent<Collider>());
            }

            TrialWorldBuilder.Cube(farm.transform, "Barn", new Vector3(24f, 2.5f, 0f), new Vector3(8f, 5f, 7f), barn);
            TrialWorldBuilder.Cube(farm.transform, "Barn Roof", new Vector3(24f, 5.3f, 0f), new Vector3(9f, 0.6f, 8f), wood);
        }

        private static void BuildRuinedTown(Transform parent, Vector3 p, Material stone)
        {
            GameObject town = new GameObject("Ruined Town");
            town.transform.SetParent(parent);
            town.transform.position = p;
            for (int i = 0; i < 14; i++)
            {
                Vector2 o = Random.insideUnitCircle * 18f;
                Vector3 world = p + new Vector3(o.x, 0f, o.y);
                float h = Random.Range(1.5f, 4.5f);
                GameObject wall = TrialWorldBuilder.Cube(town.transform, "Broken Wall", new Vector3(world.x, Ground(world) + h * 0.5f, world.z),
                    new Vector3(Random.Range(3f, 9f), h, 0.7f), stone);
                wall.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 180f), 0f);
            }

            for (int i = 0; i < 5; i++)
            {
                Vector2 o = Random.insideUnitCircle * 16f;
                Vector3 world = p + new Vector3(o.x, 0f, o.y);
                float h = Random.Range(2f, 6f);
                GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                column.name = "Broken Column";
                column.transform.SetParent(town.transform);
                column.transform.position = new Vector3(world.x, Ground(world) + h * 0.5f, world.z);
                column.transform.localScale = new Vector3(1.1f, h * 0.5f, 1.1f);
                column.GetComponent<Renderer>().sharedMaterial = stone;
            }

            for (int i = 0; i < 8; i++)
            {
                Vector2 o = Random.insideUnitCircle * 20f;
                Vector3 world = p + new Vector3(o.x, 0f, o.y);
                TrialWorldBuilder.Cube(town.transform, "Rubble", new Vector3(world.x, Ground(world) + 0.3f, world.z),
                    new Vector3(Random.Range(0.8f, 2f), 0.6f, Random.Range(0.8f, 2f)), stone);
            }
        }

        // ---------- City ----------

        public static void BuildCity()
        {
            Scene core = EditorSceneManager.OpenScene(Scenes + "TestMap.unity", OpenSceneMode.Single);
            Scene scene = EditorSceneManager.OpenScene(Scenes + "City.unity", OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            _terrain = Terrain.activeTerrain;
            Taken.Clear();
            Random.InitState(4242);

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

            Material stone = TrialWorldBuilder.GetStone();
            Material marble = Mat("Marble", new Color(0.86f, 0.83f, 0.76f));
            Material plaster = Mat("Plaster", new Color(0.9f, 0.88f, 0.82f));
            Material terracotta = Mat("Terracotta", new Color(0.62f, 0.32f, 0.2f));

            BuildColosseum(stone);
            Taken.Add(new Vector4(0f, 0f, 32f, 0f));

            // Temples first, then the stoa, then houses fill the gaps.
            GameObject temples = new GameObject("Temples");
            foreach (float angle in new[] { 45f, 165f, 285f })
            {
                float rad = angle * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(rad) * 62f, 0f, Mathf.Cos(rad) * 62f);
                BuildTemple(temples.transform, p, angle + 180f, marble);
                Taken.Add(new Vector4(p.x, p.z, 17f, 0f));
            }

            GameObject stoa = new GameObject("Stoa");
            Vector3 stoaPos = new Vector3(-58f, 0f, 0f);
            stoa.transform.position = stoaPos;
            TrialWorldBuilder.Cube(stoa.transform, "Back Wall", new Vector3(-3f, 3f, 0f), new Vector3(1f, 6f, 30f), plaster);
            for (int i = 0; i < 12; i++)
            {
                Column(stoa.transform, new Vector3(2f, 0f, -16.5f + i * 3f), 6f, marble);
            }

            TrialWorldBuilder.Cube(stoa.transform, "Roof", new Vector3(-0.5f, 6.4f, 0f), new Vector3(9f, 0.8f, 34f), terracotta);
            Taken.Add(new Vector4(stoaPos.x, stoaPos.z, 20f, 0f));

            GameObject houses = new GameObject("Houses");
            int made = 0;
            for (int attempt = 0; attempt < 3000 && made < 70; attempt++)
            {
                float angle = Random.Range(0f, 360f), r = Random.Range(34f, 82f);
                Vector3 p = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * r, 0f, Mathf.Cos(angle * Mathf.Deg2Rad) * r);
                Vector3 size = new Vector3(Random.Range(5f, 9f), Random.Range(3.2f, 4.6f), Random.Range(5f, 9f));
                float reach = Mathf.Max(size.x, size.z) * 0.75f + 1f;
                if (Mathf.Abs(p.x) < 9f + reach || Mathf.Abs(p.z) < 9f + reach || !Free(p.x, p.z, reach))
                {
                    continue;
                }

                Taken.Add(new Vector4(p.x, p.z, reach + 1.5f, 0f));
                Quaternion yaw = Quaternion.Euler(0f, angle + Random.Range(-15f, 15f), 0f);
                GameObject house = TrialWorldBuilder.Cube(houses.transform, "House", p + Vector3.up * size.y * 0.5f, size, plaster);
                house.transform.rotation = yaw;
                GameObject roof = TrialWorldBuilder.Cube(houses.transform, "Roof", p + Vector3.up * (size.y + 0.2f),
                    new Vector3(size.x + 0.6f, 0.4f, size.z + 0.6f), terracotta);
                roof.transform.rotation = yaw;
                made++;
            }

            // Columns line the four roads.
            GameObject roads = new GameObject("Road Columns");
            for (int axis = 0; axis < 4; axis++)
            {
                Quaternion turn = Quaternion.Euler(0f, axis * 90f, 0f);
                for (float d = 32f; d <= 86f; d += 9f)
                {
                    foreach (float side in new[] { -9f, 9f })
                    {
                        Column(roads.transform, turn * new Vector3(side, 0f, d), Random.value < 0.3f ? Random.Range(2f, 4f) : 6f, marble);
                    }
                }
            }

            // Chests in the streets.
            GameObject chests = new GameObject("Chests");
            GameObject chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "LootChest.prefab");
            int chestCount = 0;
            for (int attempt = 0; attempt < 400 && chestCount < 14; attempt++)
            {
                float angle = Random.Range(0f, 360f), r = Random.Range(34f, 82f);
                Vector3 p = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * r, 0f, Mathf.Cos(angle * Mathf.Deg2Rad) * r);
                if (!Free(p.x, p.z, 2f))
                {
                    continue;
                }

                Taken.Add(new Vector4(p.x, p.z, 3f, 0f));
                GameObject chest = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab, scene);
                chest.transform.SetParent(chests.transform);
                chest.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-new Vector3(p.x, 0f, p.z)));
                chestCount++;
            }

            // Zones and materials.
            GameObject zones = new GameObject("Spawn Zones");
            MobBrain spartoi = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Spartoi.prefab").GetComponent<MobBrain>();
            RingZone(zones.transform, "City Streets", 30f, 84f, TrialStage.City, 1.25f, spartoi, false);
            RingZone(zones.transform, "Colosseum Arena", 0f, 11f, TrialStage.Colosseum, 1.3f, spartoi, false);

            GameObject patches = new GameObject("Material Patches");
            List<(string, SpawnZone)> spots = new List<(string, SpawnZone)>();
            for (int i = 0; i < 4; i++)
            {
                float angle = 20f + i * 90f + Random.Range(-15f, 15f);
                Vector3 p = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * 56f, 0f, Mathf.Cos(angle * Mathf.Deg2Rad) * 56f);
                SpawnZone patch = Patch(patches.transform, "City Patch " + (i + 1), p, 16f);
                spots.Add(("MetalScrap", patch));
                spots.Add(("String", patch));
                spots.Add(("Herb", patch));
            }

            MaterialSpawner spawner = new GameObject("Material Pickups").AddComponent<MaterialSpawner>();
            FillSpawner(spawner, spots);

            if (navigation == null)
            {
                navigation = new GameObject("Navigation");
                navigation.AddComponent<NavMeshSurface>();
            }

            NavMeshSurface surface = navigation.GetComponent<NavMeshSurface>();
            surface.navMeshData = null;
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(0f, 0f, 0f);
            surface.size = new Vector3(IslandBuilder.CityRadius * 2f + 10f, 40f, IslandBuilder.CityRadius * 2f + 10f);

            SceneManager.SetActiveScene(core);
            IslandBuilder.Save(scene);
            Debug.Log($"City: {made} houses, {chestCount} chests.");
        }

        private static void BuildColosseum(Material stone)
        {
            const float outer = 24.5f, thickness = 12f, height = 6f;
            GameObject colosseum = new GameObject("Colosseum");
            float corner = outer - thickness;
            float blockCenter = (outer + corner) * 0.5f;
            foreach (float sx in new[] { 1f, -1f })
            {
                foreach (float sz in new[] { 1f, -1f })
                {
                    TrialWorldBuilder.Cube(colosseum.transform, "Corner Block", new Vector3(sx * blockCenter, height * 0.5f, sz * blockCenter),
                        new Vector3(thickness, height, thickness), stone);
                    GameObject wedge = TrialWorldBuilder.Cube(colosseum.transform, "Arena Wedge", new Vector3(sx * 9.8f, height * 0.5f, sz * 9.8f),
                        new Vector3(8f, height, 2f), stone);
                    wedge.transform.rotation = Quaternion.Euler(0f, sx * sz > 0f ? 45f : -45f, 0f);
                }
            }

            TrialWorldBuilder.PlaceGate(colosseum.transform, "Colosseum Tunnel N", new Vector3(0f, 0f, outer), 180f, TunnelGroup.Colosseum);
            TrialWorldBuilder.PlaceGate(colosseum.transform, "Colosseum Tunnel S", new Vector3(0f, 0f, -outer), 0f, TunnelGroup.Colosseum);
            TrialWorldBuilder.PlaceGate(colosseum.transform, "Colosseum Tunnel E", new Vector3(outer, 0f, 0f), 270f, TunnelGroup.Colosseum);
            TrialWorldBuilder.PlaceGate(colosseum.transform, "Colosseum Tunnel W", new Vector3(-outer, 0f, 0f), 90f, TunnelGroup.Colosseum);
        }

        private static void BuildTemple(Transform parent, Vector3 p, float yaw, Material marble)
        {
            GameObject temple = new GameObject("Temple");
            temple.transform.SetParent(parent);
            temple.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            TrialWorldBuilder.Cube(temple.transform, "Platform", new Vector3(0f, 0.6f, 0f), new Vector3(15f, 1.2f, 26f), marble);
            TrialWorldBuilder.Cube(temple.transform, "Step", new Vector3(0f, 0.3f, 0f), new Vector3(17f, 0.6f, 28f), marble);
            for (int i = 0; i < 8; i++)
            {
                Column(temple.transform, new Vector3(-5.5f, 1.2f, -9.5f + i * 2.7f), 6.4f, marble);
                Column(temple.transform, new Vector3(5.5f, 1.2f, -9.5f + i * 2.7f), 6.4f, marble);
            }

            TrialWorldBuilder.Cube(temple.transform, "Roof", new Vector3(0f, 8.2f, 0f), new Vector3(14f, 1.2f, 24f), marble);
        }

        // A column standing with its foot at the given point.
        private static void Column(Transform parent, Vector3 foot, float height, Material marble)
        {
            GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            column.name = "Column";
            column.transform.SetParent(parent, false);
            column.transform.localPosition = foot + Vector3.up * height * 0.5f;
            column.transform.localScale = new Vector3(1.2f, height * 0.5f, 1.2f);
            column.GetComponent<Renderer>().sharedMaterial = marble;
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

        private static float Ground(Vector3 p)
        {
            return _terrain.SampleHeight(p) + _terrain.transform.position.y;
        }

        private static float Slope(Vector3 p)
        {
            Vector3 local = p - _terrain.transform.position;
            Vector3 size = _terrain.terrainData.size;
            return _terrain.terrainData.GetSteepness(local.x / size.x, local.z / size.z);
        }

        private static Vector3 RandomLand(float min, float max)
        {
            float angle = Random.value * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Mathf.Lerp(min * min, max * max, Random.value));
            Vector3 p = new Vector3(Mathf.Sin(angle) * r, 0f, Mathf.Cos(angle) * r);
            p.y = Ground(p);
            return p;
        }

        private static bool Usable(Vector3 p, float maxSlope)
        {
            return p.y > -35f && p.y < 70f && Slope(p) <= maxSlope;
        }

        private static bool Free(float x, float z, float radius)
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

        private static bool TrySpot(float min, float max, float maxSlope, float radius, out Vector3 spot)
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

        private static Vector3 FindWhere(float min, float max, float maxSlope, System.Predicate<float> forestNoise)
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

        private static Material Mat(string name, Color color)
        {
            string path = $"Assets/_Project/Materials/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        private static SpawnZone Patch(Transform parent, string name, Vector3 position, float radius)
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

        private static void RingZone(Transform parent, string name, float inner, float outer, TrialStage stage,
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

        private static void FillSpawner(MaterialSpawner spawner, List<(string, SpawnZone)> spots)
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
