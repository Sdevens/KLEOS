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

        // ---------- Tunnel prefabs ----------

        // A gate fills the wall's own thickness: a plain doorway, a short S-shaped nook inside the wall and, at the
        // inner face, the exit nook. The long labyrinth is built far below the map ("Hidden"), see TunnelLayout.
        public const float TunnelBlockHalfWidth = TunnelLayout.BlockHalfWidth;
        // The gate block only fills the passage (4.5 m) plus a thin roof; the wall or the stands carry on above it.
        public const float GateHeight = 6f;
        private const string ColosseumTunnelPath = "Assets/_Project/Prefabs/TunnelColosseum.prefab";

        public static void BuildTunnelPrefab()
        {
            BuildGate(TunnelPath, IslandBuilder.WallThickness, GateHeight, 250f);
            BuildGate(ColosseumTunnelPath, IslandBuilder.ColosseumThickness, GateHeight, 450f);
        }

        private static void BuildGate(string path, float thickness, float height, float hiddenDepth)
        {
            Material stone = GetStone();
            GameObject root = new GameObject("Tunnel");
            root.AddComponent<NetworkObject>();
            Tunnel tunnel = root.AddComponent<Tunnel>();

            GameObject outer = Cube(root.transform, "Outer Door", new Vector3(0f, 2.35f, 0.5f), new Vector3(4.2f, 4.7f, 1f), stone);
            outer.SetActive(false);
            IgnoreForNav(outer);

            GameObject left = BuildVariant(root.transform, "Left", -1f, thickness, height, hiddenDepth, stone, out Transform leftHidden, out GameObject leftDoor, out Transform leftStall);
            GameObject right = BuildVariant(root.transform, "Right", 1f, thickness, height, hiddenDepth, stone, out Transform rightHidden, out GameObject rightDoor, out Transform rightStall);
            right.SetActive(false);

            SerializedObject so = new SerializedObject(tunnel);
            so.FindProperty("_left._root").objectReferenceValue = left;
            so.FindProperty("_left._hidden").objectReferenceValue = leftHidden;
            so.FindProperty("_left._innerDoor").objectReferenceValue = leftDoor;
            so.FindProperty("_left._stall").objectReferenceValue = leftStall;
            so.FindProperty("_right._stall").objectReferenceValue = rightStall;
            so.FindProperty("_right._root").objectReferenceValue = right;
            so.FindProperty("_right._hidden").objectReferenceValue = rightHidden;
            so.FindProperty("_right._innerDoor").objectReferenceValue = rightDoor;
            so.FindProperty("_outerDoor").objectReferenceValue = outer;
            so.FindProperty("_thickness").floatValue = thickness;
            so.FindProperty("_layoutVersion").intValue = TunnelLayout.Version;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
        }

        // The stone for a gate that bends toward `side` (+1 right, -1 left).
        private static GameObject BuildVariant(Transform parent, string name, float side, float thickness, float height, float hiddenDepth,
            Material stone, out Transform hidden, out GameObject innerDoor, out Transform stall)
        {
            GameObject variant = new GameObject(name);
            variant.transform.SetParent(parent, false);
            float half = TunnelLayout.BlockHalfWidth;

            // The block in the wall: solid stone with the entrance and exit nooks cut out.
            GameObject block = new GameObject("Wall Block");
            block.transform.SetParent(variant.transform, false);
            List<TunnelLayout.Box> nooks = new List<TunnelLayout.Box>(TunnelLayout.EntranceBoxes(side));
            nooks.AddRange(TunnelLayout.ExitBoxes(side, thickness));
            BuildShell(block.transform, nooks.ToArray(), -half, half, 0f, thickness, true, height, stone);
            AddLight(block.transform, new Vector3(0f, 3.2f, 6f), 12f);
            AddLight(block.transform, new Vector3(TunnelLayout.Span * side, 3.2f, 10f), 12f);
            AddLight(block.transform, new Vector3(0f, 3.2f, thickness - 6f), 12f);
            AddLight(block.transform, new Vector3(-TunnelLayout.Span * side, 3.2f, thickness - 10f), 12f);

            GameObject volume = new GameObject("No Walk");
            volume.transform.SetParent(variant.transform, false);
            NavMeshModifierVolume nav = volume.AddComponent<NavMeshModifierVolume>();
            nav.center = new Vector3(0f, height * 0.5f, thickness * 0.5f);
            nav.size = new Vector3(half * 2f + 4f, height + 4f, thickness + 2f);
            nav.area = 1;

            // The hidden corridor: enclosed, far below, never part of the navigation mesh.
            GameObject hiddenRoot = new GameObject("Hidden");
            hiddenRoot.transform.SetParent(variant.transform, false);
            hiddenRoot.transform.localPosition = new Vector3(0f, -hiddenDepth, 0f);
            hiddenRoot.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            hidden = hiddenRoot.transform;
            BuildShell(hiddenRoot.transform, TunnelLayout.HiddenBoxes(side, thickness), -32f, 32f, -2f, TunnelLayout.HiddenMaxZ + 2f, false,
                TunnelLayout.HallHeight, stone);

            // The same lights in the entrance copy as in the real nook, so the swap shows no change.
            AddLight(hiddenRoot.transform, new Vector3(0f, 3.2f, 6f), 12f);
            AddLight(hiddenRoot.transform, new Vector3(TunnelLayout.Span * side, 3.2f, 10f), 12f);
            AddLight(hiddenRoot.transform, new Vector3(TunnelLayout.Span * side, 3.2f, TunnelLayout.CorridorEndZ - 8f), 12f);
            foreach (float x in new[] { TunnelLayout.HallToX - 4f, TunnelLayout.StallX, TunnelLayout.HallFromX + 4f })
            {
                AddLight(hiddenRoot.transform, new Vector3(x * side, 6.5f, TunnelLayout.HallZ), 16f);
            }

            AddLight(hiddenRoot.transform, new Vector3(TunnelLayout.PassageX * side, 3.2f,
                (TunnelLayout.HallZ + TunnelLayout.HallHalfDepth + TunnelLayout.PassageEndZ) * 0.5f), 12f);
            Vector2 shift = TunnelLayout.ExitCopyShift(side, thickness);
            AddLight(hiddenRoot.transform, new Vector3(0f + shift.x, 3.2f, thickness - 6f + shift.y), 12f);
            AddLight(hiddenRoot.transform, new Vector3(-TunnelLayout.Span * side + shift.x, 3.2f, thickness - 10f + shift.y), 12f);

            stall = BuildMerchantStall(hiddenRoot.transform, side, stone);

            Vector3 doorSpot = TunnelLayout.InnerDoorSpot(side);
            innerDoor = Cube(hiddenRoot.transform, "Inner Door", doorSpot, new Vector3(4.2f, 4.7f, 0.6f), stone);
            return variant;
        }

        // A placeholder black market stall in the hall: a table, an awning, a hooded figure and a sign. Returns the
        // spot players trade from.
        private static Transform BuildMerchantStall(Transform parent, float side, Material stone)
        {
            GameObject stall = new GameObject("Merchant Stall");
            stall.transform.SetParent(parent, false);
            float x = TunnelLayout.StallX * side, z = TunnelLayout.StallZ;

            Material wood = SavedMaterial("MerchantWood", new Color(0.36f, 0.24f, 0.14f), false);
            Material cloth = SavedMaterial("MerchantCloth", new Color(0.45f, 0.08f, 0.1f), false);
            Material robe = SavedMaterial("MerchantRobe", new Color(0.12f, 0.1f, 0.16f), false);

            Cube(stall.transform, "Table", new Vector3(x, 0.55f, z), new Vector3(5f, 1.1f, 1.2f), wood);
            Cube(stall.transform, "Awning", new Vector3(x, 3.4f, z + 0.5f), new Vector3(6f, 0.15f, 3.2f), cloth);
            foreach (float px in new[] { -2.7f, 2.7f })
            {
                Cube(stall.transform, "Post", new Vector3(x + px, 1.7f, z - 0.9f), new Vector3(0.18f, 3.4f, 0.18f), wood);
            }

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Merchant";
            body.transform.SetParent(stall.transform, false);
            body.transform.localPosition = new Vector3(x, 0.95f, z + 1.4f);
            body.transform.localScale = new Vector3(0.8f, 0.95f, 0.8f);
            body.GetComponent<Renderer>().sharedMaterial = robe;
            Object.DestroyImmediate(body.GetComponent<Collider>());

            GameObject hood = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hood.name = "Hood";
            hood.transform.SetParent(stall.transform, false);
            hood.transform.localPosition = new Vector3(x, 2.05f, z + 1.35f);
            hood.transform.localScale = new Vector3(0.62f, 0.7f, 0.62f);
            hood.GetComponent<Renderer>().sharedMaterial = robe;
            Object.DestroyImmediate(hood.GetComponent<Collider>());

            Material glow = SavedMaterial("MerchantGlow", new Color(1f, 0.8f, 0.3f), true);
            foreach (float ex in new[] { -0.12f, 0.12f })
            {
                GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = "Eye";
                eye.transform.SetParent(stall.transform, false);
                eye.transform.localPosition = new Vector3(x + ex, 2.08f, z + 1.05f);
                eye.transform.localScale = Vector3.one * 0.08f;
                eye.GetComponent<Renderer>().sharedMaterial = glow;
                Object.DestroyImmediate(eye.GetComponent<Collider>());
            }

            GameObject sign = new GameObject("Sign");
            sign.transform.SetParent(stall.transform, false);
            sign.transform.localPosition = new Vector3(x, 3.9f, z - 0.9f);
            TextMesh text = sign.AddComponent<TextMesh>();
            text.text = "BLACK MARKET";
            text.anchor = TextAnchor.MiddleCenter;
            text.characterSize = 0.18f;
            text.fontSize = 60;
            text.color = new Color(1f, 0.8f, 0.3f);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            sign.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            // At run time it swaps to a depth-tested material and hides when out of sight.
            sign.AddComponent<SurvivalGame.UI.WorldLabel>();

            GameObject spot = new GameObject("Trade Spot");
            spot.transform.SetParent(stall.transform, false);
            spot.transform.localPosition = new Vector3(x, 0.9f, z - 1.4f);
            return spot.transform;
        }

        private static Material SavedMaterial(string name, Color color, bool glows)
        {
            string path = "Assets/_Project/Materials/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
                if (glows)
                {
                    SurvivalGame.World.GlowMaterial.Apply(material, color * 2f);
                }

                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        private static void AddLight(Transform parent, Vector3 position, float range)
        {
            GameObject go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.6f);
            light.intensity = 2.2f;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        // Builds stone for a region on a 2 m grid: the open boxes get a floor and ceiling and everything else is wall
        // (all of it when `solid`, otherwise only the cells touching an open one). Runs of equal cells become one box.
        private static void BuildShell(Transform parent, TunnelLayout.Box[] boxes, float x0, float x1, float z0, float z1,
            bool solid, float top, Material stone)
        {
            int nx = Mathf.RoundToInt((x1 - x0) / 2f), nz = Mathf.RoundToInt((z1 - z0) / 2f);
            float[,] open = new float[nx, nz];
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nz; j++)
                {
                    float cx = x0 + i * 2f + 1f, cz = z0 + j * 2f + 1f;
                    open[i, j] = -1f;
                    foreach (TunnelLayout.Box box in boxes)
                    {
                        if (cx > box.X0 && cx < box.X1 && cz > box.Z0 && cz < box.Z1)
                        {
                            open[i, j] = Mathf.Max(open[i, j], box.Height);
                        }
                    }
                }
            }

            for (int j = 0; j < nz; j++)
            {
                // Each cell's stone for this row: floor, ceiling and wall pieces as (bottom, top) pairs.
                for (int layer = 0; layer < 3; layer++)
                {
                    int runStart = -1;
                    Vector2 runRange = default;
                    for (int i = 0; i <= nx; i++)
                    {
                        bool has = false;
                        Vector2 range = default;
                        if (i < nx)
                        {
                            float h = open[i, j];
                            if (layer == 0 && h >= 0f)
                            {
                                has = true;
                                range = new Vector2(-3f, 0f);
                            }
                            else if (layer == 1 && h >= 0f)
                            {
                                has = true;
                                range = new Vector2(h, solid ? top : h + 1.5f);
                            }
                            else if (layer == 2 && h < 0f)
                            {
                                float near = NeighbourHeight(open, i, j, nx, nz);
                                if (solid)
                                {
                                    has = true;
                                    range = new Vector2(-3f, top);
                                }
                                else if (near >= 0f)
                                {
                                    has = true;
                                    range = new Vector2(-3f, near + 1.5f);
                                }
                            }
                        }

                        if (has && runStart >= 0 && range == runRange)
                        {
                            continue;
                        }

                        if (runStart >= 0)
                        {
                            float cxs = x0 + runStart * 2f, cxe = x0 + i * 2f;
                            float zc = z0 + j * 2f + 1f;
                            Cube(parent, layer == 0 ? "Floor" : layer == 1 ? "Roof" : "Wall",
                                new Vector3((cxs + cxe) * 0.5f, (runRange.x + runRange.y) * 0.5f, zc),
                                new Vector3(cxe - cxs, runRange.y - runRange.x, 2f), stone);
                        }

                        runStart = has ? i : -1;
                        runRange = range;
                    }
                }
            }
        }

        private static float NeighbourHeight(float[,] open, int i, int j, int nx, int nz)
        {
            float best = -1f;
            for (int di = -1; di <= 1; di++)
            {
                for (int dj = -1; dj <= 1; dj++)
                {
                    int a = i + di, b = j + dj;
                    if (a >= 0 && a < nx && b >= 0 && b < nz)
                    {
                        best = Mathf.Max(best, open[a, b]);
                    }
                }
            }

            return best;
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

        internal static void PlaceGate(Transform parent, string name, Vector3 position, float yaw, TunnelGroup group, int index = 0)
        {
            string path = group == TunnelGroup.Colosseum ? ColosseumTunnelPath : TunnelPath;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
            instance.name = name;
            instance.transform.SetParent(parent);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            SerializedObject so = new SerializedObject(instance.GetComponent<Tunnel>());
            so.FindProperty("_group").enumValueIndex = (int)group;

            // Each gate has its own hidden corridor level, so no two ever overlap.
            so.FindProperty("_hiddenDepth").floatValue = (group == TunnelGroup.Colosseum ? 450f : 250f) + index * 25f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Keep the hidden corridors at their own level in the scene too, never on the ground.
            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Hidden")
                {
                    child.localPosition = new Vector3(0f, -so.FindProperty("_hiddenDepth").floatValue, 0f);
                }
            }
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
