#if UNITY_EDITOR
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Trials;
using SurvivalGame.World;
using Unity.AI.Navigation;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// Builds the gray-box parts of the three-trial world: the tunnel prefab, the city wall, the
    /// City scene with its colosseum, and the navigation meshes. Each step can be run again.
    /// </summary>
    public static class TrialWorldBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes/";
        private const string TunnelPath = "Assets/_Project/Prefabs/Tunnel.prefab";
        private const string StonePath = "Assets/_Project/Materials/TunnelStone.mat";
        private const float WallHeight = 6f;
        private const float Half = 50f;        // half the side of the walled city
        private const float Thickness = 12f;   // wall thickness = tunnel depth
        private const float GateHalf = 12f;    // half the width of a gatehouse
        private const float ColosseumOuter = 24.5f;

        // ---------- Tunnel prefab ----------

        // The long tunnel: a straight corridor, one turn (left or right) into a wide hall, then a straight passage
        // to the far exit. It is a big solid stone block with the passages cut into it. Local +z runs from the
        // mouth (z = 0) to the far exit (z = TunnelDepth).
        public const float TunnelDepth = 100f;
        public const float TunnelCorridor = 56f;
        public const float TunnelHallWidth = 12f;
        public const float TunnelHallLength = 34f;
        public const float TunnelBlockHalfWidth = 44f;
        public const float TunnelBlockHeight = 30f;

        public static void BuildTunnelPrefab()
        {
            Material stone = GetStone();
            GameObject root = new GameObject("Tunnel");
            root.AddComponent<NetworkObject>();
            Tunnel tunnel = root.AddComponent<Tunnel>();

            GameObject outer = Cube(root.transform, "Outer Door", new Vector3(0f, 2.5f, 0.4f), new Vector3(3.5f, 5f, 0.8f), stone);
            outer.SetActive(false);
            IgnoreForNav(outer);

            // Floor under everything, so the passages never show a gap on uneven ground.
            Cube(root.transform, "Floor", new Vector3(0f, -1.5f, TunnelDepth * 0.5f),
                new Vector3(TunnelBlockHalfWidth * 2f, 3f, TunnelDepth), stone);

            GameObject volume = new GameObject("No Walk");
            volume.transform.SetParent(root.transform, false);
            NavMeshModifierVolume nav = volume.AddComponent<NavMeshModifierVolume>();
            nav.center = new Vector3(0f, 15f, TunnelDepth * 0.5f);
            nav.size = new Vector3(TunnelBlockHalfWidth * 2f + 4f, 34f, TunnelDepth + 4f);
            nav.area = 1;

            // A stone porch in front of the mouth: columns and a lintel.
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0)
                {
                    continue;
                }

                GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                column.name = "Porch Column";
                column.transform.SetParent(root.transform, false);
                column.transform.localPosition = new Vector3(i * 5f, 7f, -1.5f);
                column.transform.localScale = new Vector3(2f, 7f, 2f);
                column.GetComponent<Renderer>().sharedMaterial = stone;
            }

            Cube(root.transform, "Porch Lintel", new Vector3(0f, 15f, -1.5f), new Vector3(26f, 2f, 4f), stone);

            GameObject left = BuildVariant(root.transform, "Left", -1f, stone, out GameObject leftPlug, out GameObject leftDoor);
            GameObject right = BuildVariant(root.transform, "Right", 1f, stone, out GameObject rightPlug, out GameObject rightDoor);
            right.SetActive(false);

            SerializedObject so = new SerializedObject(tunnel);
            so.FindProperty("_left._root").objectReferenceValue = left;
            so.FindProperty("_left._plug").objectReferenceValue = leftPlug;
            so.FindProperty("_left._innerDoor").objectReferenceValue = leftDoor;
            so.FindProperty("_right._root").objectReferenceValue = right;
            so.FindProperty("_right._plug").objectReferenceValue = rightPlug;
            so.FindProperty("_right._innerDoor").objectReferenceValue = rightDoor;
            so.FindProperty("_outerDoor").objectReferenceValue = outer;
            so.FindProperty("_corridorLength").floatValue = TunnelCorridor;
            so.FindProperty("_hallWidth").floatValue = TunnelHallWidth;
            so.FindProperty("_hallLength").floatValue = TunnelHallLength;
            so.FindProperty("_depth").floatValue = TunnelDepth;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, TunnelPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
        }

        // Solid stone with the passages cut out, for a tunnel that turns toward `side` (+1 right, -1 left).
        private static GameObject BuildVariant(Transform parent, string name, float side, Material stone,
            out GameObject plug, out GameObject innerDoor)
        {
            const float half = 1.75f;
            float b = TunnelBlockHalfWidth, top = TunnelBlockHeight;
            float hallEnd = TunnelHallLength;
            GameObject variant = new GameObject(name);
            variant.transform.SetParent(parent, false);

            float z1 = TunnelCorridor, z2 = TunnelCorridor + TunnelHallWidth;
            // z from, z to, open from x, open to x, open height.
            float[][] bands =
            {
                new[] { 0f, z1, -half, half, 5f },
                new[] { z1, z2, side > 0f ? -half : -hallEnd, side > 0f ? hallEnd : half, 8f },
                new[] { z2, TunnelDepth, side * (hallEnd - 3.5f), side * hallEnd, 5f },
            };

            foreach (float[] band in bands)
            {
                float zFrom = band[0], zTo = band[1], height = band[4];
                float a = Mathf.Min(band[2], band[3]), c = Mathf.Max(band[2], band[3]);
                float zc = (zFrom + zTo) * 0.5f, zl = zTo - zFrom;
                Cube(variant.transform, "Wall", new Vector3((-b + a) * 0.5f, top * 0.5f, zc), new Vector3(a + b, top, zl), stone);
                Cube(variant.transform, "Wall", new Vector3((c + b) * 0.5f, top * 0.5f, zc), new Vector3(b - c, top, zl), stone);
                Cube(variant.transform, "Roof", new Vector3((a + c) * 0.5f, (height + top) * 0.5f, zc), new Vector3(c - a, top - height, zl), stone);
            }

            plug = Cube(variant.transform, "Plug", new Vector3(side * 3.6f, 2.5f, (z1 + z2) * 0.5f), new Vector3(0.5f, 5f, TunnelHallWidth - 0.2f), stone);
            innerDoor = Cube(variant.transform, "Inner Door", new Vector3(side * (hallEnd - 1.75f), 2.5f, TunnelDepth - 0.25f), new Vector3(3.5f, 5f, 0.5f), stone);
            IgnoreForNav(plug);
            IgnoreForNav(innerDoor);
            return variant;
        }

        // ---------- Core scene: city wall ----------

        // Moves the outskirts content to its own scene, trims the middle and builds the city wall.
        public static void SplitAndLayout()
        {
            Scene core = EditorSceneManager.OpenScene(ScenesFolder + "TestMap.unity", OpenSceneMode.Single);
            Material stone = GetStone();

            // Clear the middle, where the city goes.
            foreach (string group in new[] { "Trees", "Fields Props", "Ruins Props" })
            {
                GameObject parent = GameObject.Find(group);
                List<GameObject> doomed = new List<GameObject>();
                foreach (Transform child in parent.transform)
                {
                    Vector3 p = child.position;
                    if (Mathf.Abs(p.x) <= Half + 3f && Mathf.Abs(p.z) <= Half + 3f)
                    {
                        doomed.Add(child.gameObject);
                    }
                }

                foreach (GameObject go in doomed)
                {
                    Object.DestroyImmediate(go);
                }
            }

            // Zones: forest and fields shrink to the side strips, the old ruins zone becomes the north and south strips.
            SetFloor("Forest Floor", new Vector3(-75f, 0.01f, 0f), new Vector3(50f, 0.02f, 200f));
            SetFloor("Fields Floor", new Vector3(75f, 0.01f, 0f), new Vector3(50f, 0.02f, 200f));
            GameObject northFloor = GameObject.Find("Ruins Floor");
            northFloor.name = "North Floor";
            SetFloor("North Floor", new Vector3(0f, 0.01f, 75f), new Vector3(100f, 0.02f, 50f));
            GameObject southFloor = Object.Instantiate(northFloor, northFloor.transform.parent);
            southFloor.name = "South Floor";
            southFloor.transform.position = new Vector3(0f, 0.01f, -75f);

            SetZone("Forest", new Vector3(-75f, 0f, 0f), new Vector2(50f, 200f), true);
            SetZone("Fields", new Vector3(75f, 0f, 0f), new Vector2(50f, 200f), true);
            GameObject north = GameObject.Find("Ruins");
            north.name = "North";
            SetZone("North", new Vector3(0f, 0f, 75f), new Vector2(100f, 50f), false);
            GameObject south = Object.Instantiate(north, north.transform.parent);
            south.name = "South";
            SetZone("South", new Vector3(0f, 0f, -75f), new Vector2(100f, 50f), false);

            // The city's inside is not walkable in the Outskirts mesh.
            GameObject noWalk = new GameObject("City Interior No Walk");
            NavMeshModifierVolume volume = noWalk.AddComponent<NavMeshModifierVolume>();
            volume.center = new Vector3(0f, 3f, 0f);
            volume.size = new Vector3((Half - Thickness) * 2f, 8f, (Half - Thickness) * 2f);
            volume.area = 1;

            // The city wall stays in this scene for the whole match.
            GameObject wall = new GameObject("City Wall");
            float inner = Half - Thickness;
            float slab = Half - GateHalf;
            float slabCenter = (Half + GateHalf) * 0.5f;
            foreach (float sz in new[] { 1f, -1f })
            {
                foreach (float sx in new[] { 1f, -1f })
                {
                    Cube(wall.transform, "Wall Slab", new Vector3(sx * slabCenter, WallHeight * 0.5f, sz * (Half - Thickness * 0.5f)),
                        new Vector3(slab, WallHeight, Thickness), stone);
                    float zc = (inner + GateHalf) * 0.5f;
                    Cube(wall.transform, "Wall Slab", new Vector3(sx * (Half - Thickness * 0.5f), WallHeight * 0.5f, sz * zc),
                        new Vector3(Thickness, WallHeight, inner - GateHalf), stone);
                }
            }

            PlaceGate(wall.transform, "Tunnel N", new Vector3(0f, 0f, Half), 180f, TunnelGroup.CityWall);
            PlaceGate(wall.transform, "Tunnel S", new Vector3(0f, 0f, -Half), 0f, TunnelGroup.CityWall);
            PlaceGate(wall.transform, "Tunnel E", new Vector3(Half, 0f, 0f), 270f, TunnelGroup.CityWall);
            PlaceGate(wall.transform, "Tunnel W", new Vector3(-Half, 0f, 0f), 90f, TunnelGroup.CityWall);

            // Match manager: more than one seat can start, and the trial manager sits beside it.
            GameObject match = GameObject.Find("Match");
            if (match.GetComponent<TrialManager>() == null)
            {
                match.AddComponent<TrialManager>();
            }

            // Everything else moves to the Outskirts scene.
            Scene outskirts = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            foreach (string name in new[]
            {
                "Zone Floors", "Spawn Zones", "Armories", "Trees", "Fields Props", "Ruins Props",
                "Material Pickups", "Navigation", "City Interior No Walk",
            })
            {
                GameObject go = GameObject.Find(name);
                if (go != null)
                {
                    SceneManager.MoveGameObjectToScene(go, outskirts);
                }
            }

            EditorSceneManager.SaveScene(outskirts, ScenesFolder + "Outskirts.unity");
            EditorSceneManager.SaveScene(core);
            AddToBuildSettings("Outskirts", "City");
        }

        private static void SetFloor(string name, Vector3 position, Vector3 scale)
        {
            GameObject floor = GameObject.Find(name);
            floor.transform.position = position;
            floor.transform.localScale = scale;
        }

        private static void SetZone(string name, Vector3 position, Vector2 size, bool satyrs)
        {
            GameObject zone = GameObject.Find(name);
            zone.transform.position = position;
            SerializedObject so = new SerializedObject(zone.GetComponent<SpawnZone>());
            so.FindProperty("_size").vector2Value = size;
            so.FindProperty("_satyrsAllowed").boolValue = satyrs;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- City scene ----------

        public static void BuildCityScene()
        {
            Scene core = EditorSceneManager.OpenScene(ScenesFolder + "TestMap.unity", OpenSceneMode.Single);
            Scene outskirts = EditorSceneManager.OpenScene(ScenesFolder + "Outskirts.unity", OpenSceneMode.Additive);
            Scene city = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(city);
            Material stone = GetStone();

            GameObject colosseum = new GameObject("Colosseum");
            float corner = ColosseumOuter - Thickness;
            float blockCenter = (ColosseumOuter + corner) * 0.5f;
            foreach (float sx in new[] { 1f, -1f })
            {
                foreach (float sz in new[] { 1f, -1f })
                {
                    Cube(colosseum.transform, "Corner Block", new Vector3(sx * blockCenter, WallHeight * 0.5f, sz * blockCenter),
                        new Vector3(Thickness, WallHeight, Thickness), stone);

                    // Cuts the arena's corners, so it is eight-sided instead of square.
                    GameObject wedge = Cube(colosseum.transform, "Arena Wedge", new Vector3(sx * 9.8f, WallHeight * 0.5f, sz * 9.8f),
                        new Vector3(8f, WallHeight, 2f), stone);
                    wedge.transform.rotation = Quaternion.Euler(0f, sx * sz > 0f ? 45f : -45f, 0f);
                }
            }

            PlaceGate(colosseum.transform, "Colosseum Tunnel N", new Vector3(0f, 0f, ColosseumOuter), 180f, TunnelGroup.Colosseum);
            PlaceGate(colosseum.transform, "Colosseum Tunnel S", new Vector3(0f, 0f, -ColosseumOuter), 0f, TunnelGroup.Colosseum);
            PlaceGate(colosseum.transform, "Colosseum Tunnel E", new Vector3(ColosseumOuter, 0f, 0f), 270f, TunnelGroup.Colosseum);
            PlaceGate(colosseum.transform, "Colosseum Tunnel W", new Vector3(-ColosseumOuter, 0f, 0f), 90f, TunnelGroup.Colosseum);

            // Streets and buildings: boxes scattered around, with the lanes in line with the gates kept clear.
            GameObject buildings = new GameObject("Buildings");
            Random.State saved = Random.state;
            Random.InitState(7);
            for (int i = 0, made = 0; i < 400 && made < 34; i++)
            {
                Vector3 size = new Vector3(Random.Range(3f, 8f), Random.Range(3f, 5.5f), Random.Range(3f, 8f));
                Vector3 p = new Vector3(Random.Range(-35f, 35f), 0f, Random.Range(-35f, 35f));
                bool insideColosseum = Mathf.Abs(p.x) < ColosseumOuter + 4f + size.x * 0.5f &&
                    Mathf.Abs(p.z) < ColosseumOuter + 4f + size.z * 0.5f;
                bool inLane = Mathf.Abs(p.x) < 9f + size.x * 0.5f || Mathf.Abs(p.z) < 9f + size.z * 0.5f;
                bool nearWall = Mathf.Max(Mathf.Abs(p.x) + size.x * 0.5f, Mathf.Abs(p.z) + size.z * 0.5f) > Half - Thickness - 1.5f;
                if (insideColosseum || inLane || nearWall)
                {
                    continue;
                }

                GameObject box = Cube(buildings.transform, "Building", p + Vector3.up * size.y * 0.5f, size, stone);
                box.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 90f), 0f);
                made++;
            }

            // Chests along the streets.
            GameObject chests = new GameObject("Chests");
            GameObject chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/LootChest.prefab");
            Vector3[] chestSpots =
            {
                new Vector3(-32f, 0f, -14f), new Vector3(32f, 0f, 14f), new Vector3(-14f, 0f, 32f), new Vector3(14f, 0f, -32f),
                new Vector3(-32f, 0f, 20f), new Vector3(32f, 0f, -20f), new Vector3(20f, 0f, 32f), new Vector3(-20f, 0f, -32f),
            };
            foreach (Vector3 spot in chestSpots)
            {
                GameObject chest = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab, city);
                chest.transform.SetParent(chests.transform);
                chest.transform.position = spot;
                chest.transform.rotation = Quaternion.LookRotation(-new Vector3(spot.x, 0f, spot.z));
            }

            // Mobs: a little tougher than outside.
            MobBrain spartoi = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Spartoi.prefab").GetComponent<MobBrain>();
            GameObject zones = new GameObject("Spawn Zones");
            SpawnZone streets = MakeZone(zones.transform, "City Streets", Vector2.zero, new Vector2(70f, 70f), TrialStage.City, 1.25f, spartoi);
            MakeZone(zones.transform, "Colosseum Arena", Vector2.zero, new Vector2(22f, 22f), TrialStage.Colosseum, 1.3f, spartoi);

            // Materials, copied from the Outskirts spawner and pointed at the City zone.
            MaterialSpawner source = Object.FindAnyObjectByType<MaterialSpawner>();
            GameObject piles = new GameObject("Material Pickups");
            MaterialSpawner copy = piles.AddComponent<MaterialSpawner>();
            EditorUtility.CopySerialized(source, copy);
            SerializedObject copySo = new SerializedObject(copy);
            SerializedProperty spots = copySo.FindProperty("_spots");
            for (int i = 0; i < spots.arraySize; i++)
            {
                SerializedProperty spot = spots.GetArrayElementAtIndex(i);
                spot.FindPropertyRelative("_zone").objectReferenceValue = streets;
                spot.FindPropertyRelative("_piles").intValue = 4;
            }

            copySo.ApplyModifiedPropertiesWithoutUndo();

            // Navigation: same settings as the Outskirts surface, but only around the city.
            NavMeshSurface outSurface = Object.FindAnyObjectByType<NavMeshSurface>();
            GameObject nav = new GameObject("Navigation");
            NavMeshSurface surface = nav.AddComponent<NavMeshSurface>();
            EditorUtility.CopySerialized(outSurface, surface);
            surface.navMeshData = null;
            surface.collectObjects = CollectObjects.Volume;
            surface.center = Vector3.zero;
            surface.size = new Vector3(Half * 2f, 12f, Half * 2f);

            Random.state = saved;
            EditorSceneManager.SaveScene(city, ScenesFolder + "City.unity");
            EditorSceneManager.CloseScene(city, true);
            EditorSceneManager.CloseScene(outskirts, true);
            Debug.Log("City built.");
        }

        internal static SpawnZone MakeZone(Transform parent, string name, Vector2 position, Vector2 size,
            TrialStage stage, float toughness, MobBrain mob)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(position.x, 0f, position.y);
            SpawnZone zone = go.AddComponent<SpawnZone>();
            SerializedObject so = new SerializedObject(zone);
            so.FindProperty("_size").vector2Value = size;
            so.FindProperty("_density").floatValue = 1f;
            so.FindProperty("_stages").intValue = (int)stage;
            so.FindProperty("_toughness").floatValue = toughness;
            SerializedProperty mobs = so.FindProperty("_allowedMobs");
            mobs.arraySize = 1;
            mobs.GetArrayElementAtIndex(0).FindPropertyRelative("_prefab").objectReferenceValue = mob;
            mobs.GetArrayElementAtIndex(0).FindPropertyRelative("_weight").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return zone;
        }

        // ---------- Navigation ----------

        public static void BakeNavigation()
        {
            Scene core = EditorSceneManager.OpenScene(ScenesFolder + "TestMap.unity", OpenSceneMode.Single);

            Scene outskirts = EditorSceneManager.OpenScene(ScenesFolder + "Outskirts.unity", OpenSceneMode.Additive);
            BakeSurface(outskirts, "Assets/_Project/Data/OutskirtsNavMesh.asset");
            EditorSceneManager.SaveScene(outskirts);
            EditorSceneManager.CloseScene(outskirts, true);

            Scene city = EditorSceneManager.OpenScene(ScenesFolder + "City.unity", OpenSceneMode.Additive);
            BakeSurface(city, "Assets/_Project/Data/CityNavMesh.asset");
            EditorSceneManager.SaveScene(city);
            EditorSceneManager.CloseScene(city, true);
            Debug.Log("Navigation baked. Core scene " + core.name);
        }

        private static void BakeSurface(Scene scene, string assetPath)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                NavMeshSurface surface = root.GetComponent<NavMeshSurface>();
                if (surface == null)
                {
                    continue;
                }

                surface.collectObjects = surface.collectObjects == CollectObjects.Volume ? CollectObjects.Volume : CollectObjects.All;
                surface.BuildNavMesh();
                if (AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath) != null)
                {
                    AssetDatabase.DeleteAsset(assetPath);
                }

                AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
                EditorUtility.SetDirty(surface);
            }
        }

        // ---------- Helpers ----------

        internal static void PlaceGate(Transform parent, string name, Vector3 position, float yaw, TunnelGroup group)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TunnelPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
            instance.name = name;
            instance.transform.SetParent(parent);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            SerializedObject so = new SerializedObject(instance.GetComponent<Tunnel>());
            so.FindProperty("_group").enumValueIndex = (int)group;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static GameObject Cube(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = center;
            cube.transform.localScale = size;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            return cube;
        }

        internal static void IgnoreForNav(GameObject go)
        {
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        }

        internal static Material GetStone()
        {
            Material stone = AssetDatabase.LoadAssetAtPath<Material>(StonePath);
            if (stone == null)
            {
                stone = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.42f, 0.4f, 0.38f) };
                AssetDatabase.CreateAsset(stone, StonePath);
            }

            return stone;
        }

        internal static void AddToBuildSettings(params string[] sceneNames)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (string sceneName in sceneNames)
            {
                string path = ScenesFolder + sceneName + ".unity";
                if (System.IO.File.Exists(path) && !scenes.Exists(s => s.path == path))
                {
                    scenes.Add(new EditorBuildSettingsScene(path, true));
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        public static void AddCityToBuildSettings()
        {
            AddToBuildSettings("Outskirts", "City");
        }
    }
}
#endif
