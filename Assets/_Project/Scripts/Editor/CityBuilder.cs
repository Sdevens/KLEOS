#if UNITY_EDITOR
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Trials;
using SurvivalGame.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// Builds the City scene: the colosseum in the middle (150 m arena, 50 m thick and tall tiered wall),
    /// and around it a ring of an abandoned ancient Greek city: avenues, a civic quarter with temples and
    /// stoas, and hundreds of houses you can walk into, some with two or three floors and stairs.
    /// </summary>
    internal static class CityBuilder
    {
        private const string Scenes = "Assets/_Project/Scenes/";
        private const string Prefabs = "Assets/_Project/Prefabs/";
        private const float FloorHeight = 4.2f;

        internal static Material _stone, _marble, _plaster, _ochre, _terracotta, _wood, _dark, _sand, _clothRed, _clothBlue, _olive;
        private static Transform _props;

        // A spot and a way to face: lets a building be described in its own terms (x across, z outward).
        internal struct Frame
        {
            public Vector3 Origin;
            public float Yaw;

            public Vector3 Point(float x, float y, float z)
            {
                return Origin + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(x, y, z);
            }
        }

        public static void Build()
        {
            Scene core = EditorSceneManager.OpenScene(Scenes + "TestMap.unity", OpenSceneMode.Single);
            Scene scene = EditorSceneManager.OpenScene(Scenes + "City.unity", OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            IslandContentBuilder._terrain = Terrain.activeTerrain;
            IslandContentBuilder.Taken.Clear();
            IslandContentBuilder.BeginPads();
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

            LoadMaterials();

            GameObject city = new GameObject("City");
            _props = new GameObject("Props").transform;
            _props.SetParent(city.transform);

            BuildColosseum(city.transform);
            IslandContentBuilder.Taken.Add(new Vector4(0f, 0f, 150f, 0f));
            // Keep the exits of the city gates clear of buildings.
            for (int axis = 0; axis < 4; axis++)
            {
                Quaternion turn = Quaternion.Euler(0f, axis * 90f, 0f);
                foreach (float side in new[] { -32f, 32f })
                {
                    Vector3 exit = turn * new Vector3(side, 0f, 362f);
                    IslandContentBuilder.Taken.Add(new Vector4(exit.x, exit.z, 16f, 0f));
                }
            }

            List<Frame> chestSpots = new List<Frame>();
            BuildCivicQuarter(city.transform);
            BuildAvenueColumns(city.transform);
            // The districts claim their ground before the houses fill the rest; their chests are always placed.
            List<Frame> districtChests = CityDistricts.Build(city.transform);
            int houses = BuildHouses(city.transform, chestSpots);
            ScatterProps();
            // Chests: in the buildings, a few per street ring.
            GameObject chests = new GameObject("Chests");
            chests.transform.SetParent(city.transform);
            GameObject chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "LootChest.prefab");
            int chestCount = 0;
            for (int i = chestSpots.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                Frame swap = chestSpots[i];
                chestSpots[i] = chestSpots[j];
                chestSpots[j] = swap;
            }

            foreach (Frame spot in districtChests)
            {
                GameObject chest = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab, scene);
                chest.transform.SetParent(chests.transform);
                chest.transform.SetPositionAndRotation(spot.Origin, Quaternion.Euler(0f, spot.Yaw, 0f));
                chestCount++;
            }

            // A longer Trial 2 needs a little more to find.
            for (int i = 0; i < chestSpots.Count && chestCount < 56; i++)
            {
                GameObject chest = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab, scene);
                chest.transform.SetParent(chests.transform);
                chest.transform.SetPositionAndRotation(chestSpots[i].Origin, Quaternion.Euler(0f, chestSpots[i].Yaw, 0f));
                chestCount++;
            }

            // Mobs and materials.
            GameObject zones = new GameObject("Spawn Zones");
            MobBrain spartoi = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Spartoi.prefab").GetComponent<MobBrain>();
            IslandContentBuilder.RingZone(zones.transform, "City Streets", 135f, 372f, TrialStage.City, 1.25f, spartoi, false);
            IslandContentBuilder.RingZone(zones.transform, "Colosseum Arena", 0f, 62f, TrialStage.Colosseum, 1.3f, spartoi, false);

            GameObject patches = new GameObject("Material Patches");
            List<(string, SpawnZone)> spots = new List<(string, SpawnZone)>();
            for (int i = 0; i < 14; i++)
            {
                float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad, r = Random.Range(160f, 360f);
                Vector3 p = new Vector3(Mathf.Sin(angle) * r, 0f, Mathf.Cos(angle) * r);
                SpawnZone patch = IslandContentBuilder.Patch(patches.transform, "City Patch " + (i + 1), p, 18f);
                spots.Add(("MetalScrap", patch));
                spots.Add((i % 2 == 0 ? "String" : "Herb", patch));
            }

            MaterialSpawner spawner = new GameObject("Material Pickups").AddComponent<MaterialSpawner>();
            IslandContentBuilder.FillSpawner(spawner, spots);

            TownBuilder.NoNavigationOnTops(city.transform);
            MakeStatic(city);

            if (navigation == null)
            {
                navigation = new GameObject("Navigation");
                navigation.AddComponent<NavMeshSurface>();
            }

            NavMeshSurface surface = navigation.GetComponent<NavMeshSurface>();
            surface.navMeshData = null;
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(0f, 20f, 0f);
            surface.size = new Vector3(IslandBuilder.CityRadius * 2f + 40f, 120f, IslandBuilder.CityRadius * 2f + 40f);

            SceneManager.SetActiveScene(core);
            IslandContentBuilder.EndPads();
            IslandBuilder.Save(scene);
            Debug.Log($"City: {houses} buildings, {chestCount} chests.");
        }

        /// <summary>Loads (or makes) every material the city and town builders use.</summary>
        internal static void LoadMaterials()
        {
            _stone = TrialWorldBuilder.GetStone();
            _marble = IslandContentBuilder.Mat("Marble", new Color(0.86f, 0.83f, 0.76f));
            _plaster = IslandContentBuilder.Mat("Plaster", new Color(0.9f, 0.88f, 0.82f));
            _ochre = IslandContentBuilder.Mat("Ochre", new Color(0.82f, 0.68f, 0.45f));
            _terracotta = IslandContentBuilder.Mat("Terracotta", new Color(0.62f, 0.32f, 0.2f));
            _wood = IslandContentBuilder.Mat("Wood", new Color(0.4f, 0.28f, 0.17f));
            _dark = IslandContentBuilder.Mat("Shadow", new Color(0.18f, 0.16f, 0.15f));
            _sand = IslandContentBuilder.Mat("ArenaSand", new Color(0.8f, 0.7f, 0.5f));
            _clothRed = IslandContentBuilder.Mat("ClothRed", new Color(0.65f, 0.2f, 0.18f));
            _clothBlue = IslandContentBuilder.Mat("ClothBlue", new Color(0.2f, 0.38f, 0.58f));
            _olive = IslandContentBuilder.Mat("OliveLeaves", new Color(0.4f, 0.48f, 0.3f));
        }

        // ---------- Colosseum ----------

        // How far a point on a ring is from the nearest of the four main axes (the gatehouses sit on them).
        private static bool NearGate(float angle, float radius)
        {
            float nearest = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 90f) * 90f));
            return Mathf.Sin(nearest * Mathf.Deg2Rad) * radius < TrialWorldBuilder.TunnelBlockHalfWidth - 3f;
        }

        private static void BuildColosseum(Transform parent)
        {
            GameObject colosseum = new GameObject("Colosseum");
            colosseum.transform.SetParent(parent);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Arena Sand";
            floor.transform.SetParent(colosseum.transform);
            floor.transform.position = new Vector3(0f, IslandContentBuilder.Ground(Vector3.zero) + 0.03f, 0f);
            floor.transform.localScale = new Vector3(IslandBuilder.ArenaRadius * 2f - 2f, 0.03f, IslandBuilder.ArenaRadius * 2f - 2f);
            floor.GetComponent<Renderer>().sharedMaterial = _sand;
            Object.DestroyImmediate(floor.GetComponent<Collider>());

            const int segments = 64;
            float step = 360f / segments;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * step;
                // Podium, seating tiers and the outer wall. Over a passage the stone starts above the gate block, so the
                // stands run on unbroken above every doorway.
                bool atGate = NearGate(angle, 77f);
                if (!atGate)
                {
                    RingBlock(colosseum.transform, "Podium", angle, 75f, 78.5f, 4f, _marble, segments);
                }

                for (int tier = 0; tier < 7; tier++)
                {
                    float inner = 78.5f + tier * 4f;
                    float top = 5f + tier * 5f;
                    if (NearGate(angle, inner + 2f))
                    {
                        if (top > GateTop + 0.5f)
                        {
                            RingBlock(colosseum.transform, "Seats", angle, inner, inner + 4f, top, tier % 2 == 0 ? _plaster : _marble, segments, GateTop);
                        }
                    }
                    else
                    {
                        RingBlock(colosseum.transform, "Seats", angle, inner, inner + 4f, top, tier % 2 == 0 ? _plaster : _marble, segments);
                    }
                }

                bool wallGate = NearGate(angle, 120f);
                RingBlock(colosseum.transform, "Outer Wall", angle, 106.5f, 125f, IslandBuilder.ColosseumHeight, _stone, segments,
                    wallGate ? GateTop : -2f);

                float chord = 2f * Mathf.PI * 125f / segments;
                foreach (float y in new[] { 6.5f, 22.5f, 38.5f })
                {
                    // The doorway stays clear of the lowest row of arches.
                    if (wallGate && y < 10f)
                    {
                        continue;
                    }

                    Quaternion yaw = Quaternion.Euler(0f, angle, 0f);
                    Vector3 position = yaw * new Vector3(0f, y, 125.05f);
                    GameObject arch = TrialWorldBuilder.Cube(colosseum.transform, "Arch", position, new Vector3(chord * 0.5f, 9f, 0.6f), _dark);
                    arch.transform.rotation = yaw;
                    Object.DestroyImmediate(arch.GetComponent<Collider>());
                }

                foreach (float y in new[] { 16.5f, 33.5f, 50.6f })
                {
                    Quaternion yaw = Quaternion.Euler(0f, angle, 0f);
                    GameObject cornice = TrialWorldBuilder.Cube(colosseum.transform, "Cornice", yaw * new Vector3(0f, y, 125.6f), new Vector3(chord + 0.4f, 1.4f, 2.4f), _marble);
                    cornice.transform.rotation = yaw;
                }

                Quaternion pierYaw = Quaternion.Euler(0f, angle + step * 0.5f, 0f);
                GameObject pier = TrialWorldBuilder.Cube(colosseum.transform, "Pier", pierYaw * new Vector3(0f, 25f, 125.4f), new Vector3(1.8f, 50f, 1.4f), _marble);
                pier.transform.rotation = pierYaw;
            }

            // The four gates: one on each side, filling the colosseum wall (doorway on the outer face at 125 m,
            // exit onto the arena at 75 m).
            float gate = 75f + IslandBuilder.ColosseumThickness;
            TrialWorldBuilder.PlaceGate(colosseum.transform, "Colosseum Tunnel N", new Vector3(0f, 0f, gate), 180f, TunnelGroup.Colosseum, 0);
            TrialWorldBuilder.PlaceGate(colosseum.transform, "Colosseum Tunnel S", new Vector3(0f, 0f, -gate), 0f, TunnelGroup.Colosseum, 1);
            TrialWorldBuilder.PlaceGate(colosseum.transform, "Colosseum Tunnel E", new Vector3(gate, 0f, 0f), 270f, TunnelGroup.Colosseum, 2);
            TrialWorldBuilder.PlaceGate(colosseum.transform, "Colosseum Tunnel W", new Vector3(-gate, 0f, 0f), 90f, TunnelGroup.Colosseum, 3);

            // Broken columns standing in the sand: cover for the last fight.
            for (int i = 0; i < 10; i++)
            {
                float angle = (i * 36f + Random.Range(-8f, 8f)) * Mathf.Deg2Rad, r = Random.Range(22f, 54f);
                Vector3 p = new Vector3(Mathf.Sin(angle) * r, 0f, Mathf.Cos(angle) * r);
                float height = Random.Range(2.5f, 5f);
                Column(colosseum.transform, p, height, 1.6f, _marble);
            }
        }

        // Where the gate blocks end and the stands carry on above them.
        private const float GateTop = TrialWorldBuilder.GateHeight;

        private static void RingBlock(Transform parent, string name, float angle, float inner, float outer, float height,
            Material material, int segments, float bottom = -2f)
        {
            float middle = (inner + outer) * 0.5f;
            float chord = 2f * Mathf.PI * middle / segments + 0.6f;
            Quaternion yaw = Quaternion.Euler(0f, angle, 0f);
            GameObject block = TrialWorldBuilder.Cube(parent, name, yaw * new Vector3(0f, (height + bottom) * 0.5f, middle),
                new Vector3(chord, height - bottom, outer - inner), material);
            block.transform.rotation = yaw;
        }

        // ---------- Civic quarter ----------

        private static void BuildCivicQuarter(Transform parent)
        {
            GameObject civic = new GameObject("Civic Quarter");
            civic.transform.SetParent(parent);

            // A ring of victory columns around the colosseum, some toppled.
            for (int i = 0; i < 24; i++)
            {
                float angle = i * 15f;
                if (NearGate(angle, 140f))
                {
                    continue;
                }

                Vector3 p = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 140f);
                if (Random.value < 0.25f)
                {
                    Fallen(civic.transform, p, angle + 90f + Random.Range(-20f, 20f), Random.Range(6f, 9f), 1.4f, _marble);
                }
                else
                {
                    Column(civic.transform, p, Random.Range(8f, 12f), 1.8f, _marble);
                }
            }

            // Four temples between the avenues, four stoas with market squares in front of them.
            for (int k = 0; k < 8; k++)
            {
                float angle = k * 45f + 22.5f;
                Frame frame = new Frame { Origin = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, k % 2 == 0 ? 190f : 188f), Yaw = angle };
                if (k % 2 == 0)
                {
                    Temple(civic.transform, frame);
                    IslandContentBuilder.Taken.Add(new Vector4(frame.Origin.x, frame.Origin.z, 28f, 0f));
                }
                else
                {
                    Stoa(civic.transform, frame);
                    IslandContentBuilder.Taken.Add(new Vector4(frame.Origin.x, frame.Origin.z, 34f, 0f));
                    MarketSquare(civic.transform, new Frame { Origin = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 168f), Yaw = angle });
                }
            }
        }

        internal static void Temple(Transform parent, Frame f)
        {
            GameObject temple = new GameObject("Temple");
            temple.transform.SetParent(parent);
            float width = 22f, length = 40f;
            float floorY = IslandContentBuilder.GroundTop(f.Origin, f.Yaw, new Vector2((width + 5f) * 0.5f, (length + 5f) * 0.5f)) + 1.6f;
            Frame top = new Frame { Origin = new Vector3(f.Origin.x, floorY, f.Origin.z), Yaw = f.Yaw };

            // Stepped base reaching down to the lowest ground.
            for (int step = 0; step < 3; step++)
            {
                IslandContentBuilder.Grounded(temple.transform, "Step", f.Origin, f.Yaw,
                    new Vector3(width + 5f - step * 1.6f, 0.6f + step * 0.5f, length + 5f - step * 1.6f), _marble, 2f);
            }

            // Deep, so it meets the steps below on any slope (no gap under the columns).
            Local(temple.transform, top, "Platform", new Vector3(0f, -1.1f, 0f), new Vector3(width + 1f, 2.2f, length + 1f), _marble);

            // Colonnade all round, and a walled room (the cella) in the middle you can walk into.
            for (int i = 0; i < 9; i++)
            {
                float z = -length * 0.5f + 1.5f + i * ((length - 3f) / 8f);
                ColumnLocal(temple.transform, top, new Vector3(-width * 0.5f + 1.2f, 0f, z), 9f);
                ColumnLocal(temple.transform, top, new Vector3(width * 0.5f - 1.2f, 0f, z), 9f);
            }

            for (int i = 1; i < 4; i++)
            {
                float x = -width * 0.5f + 1.2f + i * ((width - 2.4f) / 4f);
                ColumnLocal(temple.transform, top, new Vector3(x, 0f, -length * 0.5f + 1.5f), 9f);
                ColumnLocal(temple.transform, top, new Vector3(x, 0f, length * 0.5f - 1.5f), 9f);
            }

            float roomW = 12f, roomD = 24f, wallH = 8.5f;
            WallLine(temple.transform, top, new Vector2(0f, roomD * 0.5f), roomW + 0.5f, true, 0f, wallH, null, _marble, 0.7f);
            WallLine(temple.transform, top, new Vector2(-roomW * 0.5f, 0f), roomD, false, 0f, wallH, null, _marble, 0.7f);
            WallLine(temple.transform, top, new Vector2(roomW * 0.5f, 0f), roomD, false, 0f, wallH, null, _marble, 0.7f);
            WallLine(temple.transform, top, new Vector2(0f, -roomD * 0.5f), roomW + 0.5f, true, 0f, wallH,
                new List<Vector4> { new Vector4(0f, 4.2f, 0f, 6f) }, _marble, 0.7f);

            // Roof: two sloped slabs, and a statue base inside.
            float rise = 4f;
            float slope = Mathf.Atan2(rise, width * 0.5f) * Mathf.Rad2Deg;
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject slab = TrialWorldBuilder.Cube(temple.transform, "Roof", top.Point(side * width * 0.25f, 9f + rise * 0.5f + 0.4f, 0f),
                    new Vector3(width * 0.55f, 0.8f, length + 1f), _terracotta);
                slab.transform.rotation = Quaternion.Euler(0f, f.Yaw, 0f) * Quaternion.Euler(0f, 0f, -side * slope);
            }

            Local(temple.transform, top, "Statue Base", new Vector3(0f, 1.2f, 6f), new Vector3(3f, 2.4f, 3f), _marble);
            Local(temple.transform, top, "Statue", new Vector3(0f, 4.2f, 6f), new Vector3(1.4f, 3.6f, 1.4f), _plaster);
            AddChestSpot(top, new Vector3(-3.5f, 0f, 9f), f.Yaw);
        }

        private static readonly List<Frame> TempleChests = new List<Frame>();

        private static void AddChestSpot(Frame frame, Vector3 local, float yaw)
        {
            TempleChests.Add(new Frame { Origin = frame.Point(local.x, local.y, local.z), Yaw = yaw });
        }

        internal static void Stoa(Transform parent, Frame f)
        {
            GameObject stoa = new GameObject("Stoa");
            stoa.transform.SetParent(parent);
            float length = 56f, depth = 11f;
            float floorY = IslandContentBuilder.GroundTop(f.Origin, f.Yaw, new Vector2((length + 2f) * 0.5f, (depth + 2f) * 0.5f)) + 0.8f;
            Frame top = new Frame { Origin = new Vector3(f.Origin.x, floorY, f.Origin.z), Yaw = f.Yaw };
            IslandContentBuilder.Grounded(stoa.transform, "Stoa Base", f.Origin, f.Yaw, new Vector3(length + 2f, 0.8f, depth + 2f), _marble, 2f);

            // A back wall with shop doorways, a row of columns along the front, a roof on top.
            List<Vector4> doors = new List<Vector4>();
            for (int i = 0; i < 6; i++)
            {
                doors.Add(new Vector4(-length * 0.5f + 5f + i * ((length - 10f) / 5f), 2.4f, 0f, 3.4f));
            }

            WallLine(stoa.transform, top, new Vector2(0f, depth * 0.5f - 0.4f), length, true, 0f, 7f, doors, _plaster, 0.8f);
            for (int i = 0; i < 15; i++)
            {
                float x = -length * 0.5f + 1f + i * ((length - 2f) / 14f);
                if (Random.value < 0.12f)
                {
                    continue;
                }

                ColumnLocal(stoa.transform, top, new Vector3(x, 0f, -depth * 0.5f + 0.8f), 7f);
            }

            Local(stoa.transform, top, "Stoa Roof", new Vector3(0f, 7.4f, 0f), new Vector3(length + 1f, 0.8f, depth + 1f), _terracotta);
            AddChestSpot(top, new Vector3(Random.Range(-18f, 18f), 0f, depth * 0.5f - 1.6f), f.Yaw + 180f);
        }

        internal static void MarketSquare(Transform parent, Frame f)
        {
            GameObject market = new GameObject("Market");
            market.transform.SetParent(parent);
            for (int i = 0; i < 6; i++)
            {
                Vector3 local = new Vector3(Random.Range(-24f, 24f), 0f, Random.Range(-10f, 10f));
                Vector3 p = f.Point(local.x, 0f, local.z);
                float yaw = f.Yaw + Random.Range(-25f, 25f);
                float baseY = IslandContentBuilder.GroundTop(p, yaw, new Vector2(3.5f, 2.5f));
                IslandContentBuilder.Grounded(market.transform, "Stall Counter", p, yaw, new Vector3(3f, 1f, 1.2f), _wood, 0.5f);
                Material cloth = Random.value < 0.5f ? _clothRed : _clothBlue;
                float postTop = float.MinValue;
                for (int post = -1; post <= 1; post += 2)
                {
                    Vector3 pp = p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(post * 1.4f, 0f, 0.8f);
                    GameObject postBlock = IslandContentBuilder.Grounded(market.transform, "Stall Post", pp, yaw, new Vector3(0.2f, 2.3f, 0.2f), _wood, 0.4f);
                    postTop = Mathf.Max(postTop, postBlock.GetComponent<Renderer>().bounds.max.y);
                }

                // The cloth lies flat on the two posts (its centre line is over them), so it touches both.
                GameObject awning = TrialWorldBuilder.Cube(market.transform, "Awning", new Vector3(p.x, postTop + 0.075f, p.z) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 0.4f), new Vector3(3.6f, 0.15f, 2.4f), cloth);
                awning.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                Amphorae(market.transform, p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -1.6f), Random.Range(1, 4));
            }
        }

        // ---------- Avenues and houses ----------

        private static void BuildAvenueColumns(Transform parent)
        {
            GameObject columns = new GameObject("Avenue Columns");
            columns.transform.SetParent(parent);
            for (int axis = 0; axis < 4; axis++)
            {
                Quaternion turn = Quaternion.Euler(0f, axis * 90f, 0f);
                for (float d = 176f; d <= 366f; d += 15f)
                {
                    foreach (float side in new[] { -16f, 16f })
                    {
                        Vector3 p = turn * new Vector3(side, 0f, d);
                        float roll = Random.value;
                        if (roll < 0.15f)
                        {
                            Fallen(columns.transform, p, axis * 90f + Random.Range(-60f, 60f), Random.Range(5f, 8f), 1.1f, _marble);
                        }
                        else
                        {
                            Column(columns.transform, p, roll < 0.35f ? Random.Range(2.5f, 5f) : 7f, 1.2f, _marble);
                        }
                    }
                }
            }
        }

        private static int BuildHouses(Transform parent, List<Frame> chestSpots)
        {
            GameObject houses = new GameObject("Buildings");
            houses.transform.SetParent(parent);
            chestSpots.AddRange(TempleChests);
            TempleChests.Clear();

            // Rows of lots between the ring streets: middle radius, depth, how tall buildings tend to be.
            float[][] bands =
            {
                new[] { 170f, 15f, 1.6f },
                new[] { 212f, 14f, 1.8f },
                new[] { 246f, 14f, 2f },
                new[] { 270f, 14f, 2.2f },
                new[] { 307f, 14f, 2.3f },
                new[] { 329f, 14f, 2.6f },
                new[] { 361f, 14f, 3f },
            };

            int count = 0;
            foreach (float[] band in bands)
            {
                float rm = band[0], depthAvail = band[1];
                for (int wedge = 0; wedge < 8; wedge++)
                {
                    float halfA = wedge % 2 == 0 ? 17f : 12f;
                    float halfB = (wedge + 1) % 2 == 0 ? 17f : 12f;
                    float a0 = wedge * 45f + Mathf.Asin(halfA / rm) * Mathf.Rad2Deg;
                    float a1 = (wedge + 1) * 45f - Mathf.Asin(halfB / rm) * Mathf.Rad2Deg;
                    float arc = (a1 - a0) * Mathf.Deg2Rad * rm;
                    int lots = Mathf.Max(1, Mathf.FloorToInt(arc / 17f));
                    float lotAngle = (a1 - a0) / lots;
                    for (int lot = 0; lot < lots; lot++)
                    {
                        float angle = a0 + (lot + 0.5f) * lotAngle;
                        float lotWidth = lotAngle * Mathf.Deg2Rad * rm - 2.5f;
                        angle += Random.Range(-0.6f, 0.6f);
                        Vector3 p = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, rm + Random.Range(-1.5f, 1.5f));
                        angle += Random.Range(-4f, 4f);
                        if (!IslandContentBuilder.Free(p.x, p.z, 6.5f))
                        {
                            continue;
                        }

                        float width = Mathf.Clamp(lotWidth * Random.Range(0.7f, 1f), 7f, 16f);
                        float depth = Mathf.Clamp(depthAvail * Random.Range(0.7f, 1f), 9f, 15f);

                        // A building must stay clear of the city wall and the colosseum (placement rule).
                        float reach = new Vector2(p.x, p.z).magnitude + Mathf.Sqrt(width * width + depth * depth) * 0.5f + 5f;
                        float nearest = new Vector2(p.x, p.z).magnitude - Mathf.Sqrt(width * width + depth * depth) * 0.5f - 1f;
                        if (reach > PlacementRules.CityOuterLimit || nearest < PlacementRules.CityInnerLimit)
                        {
                            continue;
                        }

                        IslandContentBuilder.Taken.Add(new Vector4(p.x, p.z, 6f, 0f));
                        float roll = Random.value;
                        if (roll < 0.1f)
                        {
                            Ruin(houses.transform, p, angle, width, depth);
                        }
                        else if (roll < 0.17f)
                        {
                            Garden(houses.transform, p, angle, width, depth);
                        }
                        else
                        {
                            int floors = Mathf.Clamp(Mathf.RoundToInt(band[2] + Random.Range(-1.4f, 0.9f)), 1, 3);
                            Frame inside = House(houses.transform, p, angle, width, depth, floors);
                            chestSpots.Add(inside);
                            count++;
                        }
                    }
                }
            }

            return count;
        }

        // A house you can walk into: walls with a door and windows, floors joined by ramps, a roof, a few things left behind.
        // Returns a spot inside where a chest can stand.
        internal static Frame House(Transform parent, Vector3 center, float yaw, float w, float d, int floors, Material wallMaterial = null)
        {
            GameObject house = new GameObject("House");
            house.transform.SetParent(parent);

            // Level the ground under the house so its floor sits flush and the door is a plain step, not a wall.
            IslandContentBuilder.LevelPad(center, yaw, 6f, 1.2f, new Vector2((w + 0.8f) * 0.5f, (d + 0.8f) * 0.5f));
            Material walls = wallMaterial != null ? wallMaterial : Random.value < 0.55f ? _plaster : _ochre;
            Vector2 span = new Vector2(w + 0.8f, d + 0.8f);
            float floorY = IslandContentBuilder.FootprintRange(center, yaw, span * 0.5f).y + 0.25f;
            Frame f = new Frame { Origin = new Vector3(center.x, floorY, center.z), Yaw = yaw };
            IslandContentBuilder.Grounded(house.transform, "Foundation", center, yaw, new Vector3(w + 0.8f, 0.25f, d + 0.8f), _stone, 2.5f);

            float doorX = w * 0.12f;
            for (int floor = 0; floor < floors; floor++)
            {
                float y0 = floor * FloorHeight;
                List<Vector4> front = new List<Vector4>();
                if (floor == 0)
                {
                    front.Add(new Vector4(doorX, 2.2f, 0f, 3.2f));
                }
                else
                {
                    front.Add(new Vector4(-w * 0.28f, 1.3f, 1.1f, 2.6f));
                    front.Add(new Vector4(w * 0.28f, 1.3f, 1.1f, 2.6f));
                }

                List<Vector4> back = new List<Vector4> { new Vector4(Random.Range(-w * 0.2f, w * 0.2f), 1.3f, 1.1f, 2.6f) };
                List<Vector4> sides = new List<Vector4> { new Vector4(0f, 1.2f, 1.1f, 2.5f) };
                WallLine(house.transform, f, new Vector2(0f, -d * 0.5f), w + 0.5f, true, y0, FloorHeight, front, walls, 0.5f);
                WallLine(house.transform, f, new Vector2(0f, d * 0.5f), w + 0.5f, true, y0, FloorHeight, back, walls, 0.5f);
                WallLine(house.transform, f, new Vector2(-w * 0.5f, 0f), d - 0.5f, false, y0, FloorHeight, sides, walls, 0.5f);
                WallLine(house.transform, f, new Vector2(w * 0.5f, 0f), d - 0.5f, false, y0, FloorHeight, sides, walls, 0.5f);

                if (floor > 0)
                {
                    Slab(house.transform, f, floor, w, d);
                }

                if (floor < floors - 1)
                {
                    Ramp(house.transform, f, floor, w, d);
                }

                Clutter(house.transform, f, y0, w, d, floor);
            }

            // Roof.
            float topY = floors * FloorHeight;
            if (Random.value < 0.55f)
            {
                float rise = w * 0.5f * 0.4f;
                float slope = Mathf.Atan2(rise, w * 0.5f) * Mathf.Rad2Deg;
                Local(house.transform, f, "Attic", new Vector3(0f, topY + rise * 0.3f, 0f), new Vector3(w, rise * 0.6f, d), walls);
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject slab = TrialWorldBuilder.Cube(house.transform, "Roof", f.Point(side * w * 0.25f, topY + rise * 0.55f + 0.2f, 0f),
                        new Vector3(w * 0.6f, 0.4f, d + 1f), _terracotta);
                    slab.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, -side * slope);
                }
            }
            else
            {
                Local(house.transform, f, "Roof", new Vector3(0f, topY + 0.2f, 0f), new Vector3(w + 0.8f, 0.5f, d + 0.8f), walls);
                if (Random.value < 0.5f)
                {
                    WallLine(house.transform, f, new Vector2(0f, -d * 0.5f - 0.2f), w + 0.8f, true, topY + 0.4f, 0.6f, null, walls, 0.3f);
                    WallLine(house.transform, f, new Vector2(0f, d * 0.5f + 0.2f), w + 0.8f, true, topY + 0.4f, 0.6f, null, walls, 0.3f);
                }
            }

            // A door left standing open, now and then.
            if (Random.value < 0.4f)
            {
                GameObject door = TrialWorldBuilder.Cube(house.transform, "Open Door", f.Point(doorX - 1.0f, 1.5f, -d * 0.5f - 0.55f), new Vector3(0.1f, 3f, 1.1f), _wood);
                door.transform.rotation = Quaternion.Euler(0f, yaw + 70f, 0f);
            }

            return new Frame { Origin = f.Point(w * 0.3f, 0f, d * 0.28f), Yaw = yaw + 200f };
        }

        // Wall made of solid pieces with gaps. Openings are (center along the wall, width, bottom, top).
        internal static void WallLine(Transform parent, Frame f, Vector2 center, float length, bool alongX, float y0, float height,
            List<Vector4> openings, Material material, float thickness)
        {
            float cursor = -length * 0.5f;
            List<Vector4> sorted = openings != null ? new List<Vector4>(openings) : new List<Vector4>();
            sorted.Sort((a, b) => a.x.CompareTo(b.x));
            foreach (Vector4 opening in sorted)
            {
                float from = opening.x - opening.y * 0.5f, to = opening.x + opening.y * 0.5f;
                WallPiece(parent, f, center, alongX, cursor, from, y0, height, thickness, material);
                if (opening.z > 0.05f)
                {
                    WallPiece(parent, f, center, alongX, from, to, y0, opening.z, thickness, material);
                }

                if (opening.w < height - 0.05f)
                {
                    WallPiece(parent, f, center, alongX, from, to, y0 + opening.w, height - opening.w, thickness, material);
                }

                cursor = to;
            }

            WallPiece(parent, f, center, alongX, cursor, length * 0.5f, y0, height, thickness, material);
        }

        private static void WallPiece(Transform parent, Frame f, Vector2 center, bool alongX, float from, float to,
            float y0, float height, float thickness, Material material)
        {
            float length = to - from;
            if (length < 0.05f || height < 0.05f)
            {
                return;
            }

            float mid = (from + to) * 0.5f;
            Vector3 local = alongX ? new Vector3(center.x + mid, y0 + height * 0.5f, center.y) : new Vector3(center.x, y0 + height * 0.5f, center.y + mid);
            Vector3 size = alongX ? new Vector3(length, height, thickness) : new Vector3(thickness, height, length);
            Local(parent, f, "Wall", local, size, material);
        }

        // A floor above the ground floor with a hole where the ramp below comes up.
        private static void Slab(Transform parent, Frame f, int floor, float w, float d)
        {
            float y = floor * FloorHeight - 0.18f;
            RampSpec r = RampFor(floor - 1, w, d);
            float x0 = -w * 0.5f + 0.25f, x1 = w * 0.5f - 0.25f, z0 = -d * 0.5f + 0.25f, z1 = d * 0.5f - 0.25f;
            // Strip with the hole: everything on the other side of the ramp, plus the bits before and beyond it.
            float holeX0 = r.Side < 0f ? x0 : x1 - 2.1f, holeX1 = r.Side < 0f ? x0 + 2.1f : x1;
            float restX0 = r.Side < 0f ? holeX1 : x0, restX1 = r.Side < 0f ? x1 : holeX0;
            Local(parent, f, "Floor", new Vector3((restX0 + restX1) * 0.5f, y, (z0 + z1) * 0.5f), new Vector3(restX1 - restX0, 0.36f, z1 - z0), _wood);
            float holeZ0 = Mathf.Min(r.ZStart, r.ZEnd) - 0.2f, holeZ1 = Mathf.Max(r.ZStart, r.ZEnd);
            if (holeZ0 > z0)
            {
                Local(parent, f, "Floor", new Vector3((holeX0 + holeX1) * 0.5f, y, (z0 + holeZ0) * 0.5f), new Vector3(holeX1 - holeX0, 0.36f, holeZ0 - z0), _wood);
            }

            if (holeZ1 < z1)
            {
                Local(parent, f, "Floor", new Vector3((holeX0 + holeX1) * 0.5f, y, (holeZ1 + z1) * 0.5f), new Vector3(holeX1 - holeX0, 0.36f, z1 - holeZ1), _wood);
            }
        }

        private struct RampSpec
        {
            public float Side;
            public float ZStart;
            public float ZEnd;
        }

        // Floors alternate: up the left wall front to back, then up the right wall back to front.
        private static RampSpec RampFor(int floor, float w, float d)
        {
            float run = FloorHeight / Mathf.Tan(33f * Mathf.Deg2Rad);
            bool left = floor % 2 == 0;
            float start = left ? -d * 0.5f + 0.9f : d * 0.5f - 0.9f;
            float end = left ? start + run : start - run;
            return new RampSpec { Side = left ? -1f : 1f, ZStart = start, ZEnd = end };
        }

        private static void Ramp(Transform parent, Frame f, int floor, float w, float d)
        {
            RampSpec r = RampFor(floor, w, d);
            float run = Mathf.Abs(r.ZEnd - r.ZStart);
            float length = Mathf.Sqrt(run * run + FloorHeight * FloorHeight);
            float angle = Mathf.Atan2(FloorHeight, run) * Mathf.Rad2Deg;
            float x = r.Side * (w * 0.5f - 1.3f);
            float zMid = (r.ZStart + r.ZEnd) * 0.5f;
            float y = floor * FloorHeight + FloorHeight * 0.5f - 0.15f;
            GameObject ramp = TrialWorldBuilder.Cube(parent, "Stairs", f.Point(x, y, zMid), new Vector3(1.7f, 0.3f, length), _wood);
            float direction = r.ZEnd > r.ZStart ? -1f : 1f;
            ramp.transform.rotation = Quaternion.Euler(0f, f.Yaw, 0f) * Quaternion.Euler(direction * angle, 0f, 0f);
        }

        private static void Clutter(Transform parent, Frame f, float y0, float w, float d, int floor)
        {
            int items = Random.Range(1, 4);
            for (int i = 0; i < items; i++)
            {
                float x = Random.Range(-w * 0.5f + 3f, w * 0.5f - 1.2f);
                float z = Random.Range(-d * 0.5f + 1.6f, d * 0.5f - 1.2f);
                if (floor == 0 && x < -w * 0.5f + 2.4f)
                {
                    continue;
                }

                // Keep clear of the spot where the house's chest stands (placement rule: chests are never inside furniture).
                if (floor == 0 && Mathf.Abs(x - w * 0.3f) < 1.8f && Mathf.Abs(z - d * 0.28f) < 1.8f)
                {
                    continue;
                }

                float roll = Random.value;
                if (roll < 0.3f)
                {
                    Local(parent, f, "Table", new Vector3(x, y0 + 0.4f, z), new Vector3(1.4f, 0.8f, 0.8f), _wood).transform.Rotate(0f, Random.Range(0f, 90f), 0f, Space.Self);
                }
                else if (roll < 0.5f)
                {
                    GameObject stool = Local(parent, f, "Overturned Stool", new Vector3(x, y0 + 0.3f, z), new Vector3(0.5f, 0.5f, 0.5f), _wood);
                    stool.transform.rotation = Quaternion.Euler(Random.Range(30f, 80f), Random.Range(0f, 360f), 0f);
                }
                else if (roll < 0.75f)
                {
                    Amphorae(parent, f.Point(x, y0 + 0.2f, z), Random.Range(1, 3), true);
                }
                else
                {
                    Local(parent, f, "Bed", new Vector3(x, y0 + 0.3f, z), new Vector3(1.0f, 0.6f, 2.0f), Random.value < 0.5f ? _clothRed : _clothBlue);
                }
            }
        }

        private static void Ruin(Transform parent, Vector3 center, float yaw, float w, float d)
        {
            GameObject ruin = new GameObject("Ruined House");
            ruin.transform.SetParent(parent);
            IslandContentBuilder.LevelPad(center, yaw, 6f, 1.2f, new Vector2((w + 0.6f) * 0.5f, (d + 0.6f) * 0.5f));
            Frame f = new Frame { Origin = new Vector3(center.x, IslandContentBuilder.FootprintRange(center, yaw, new Vector2(w * 0.5f, d * 0.5f)).y + 0.1f, center.z), Yaw = yaw };
            IslandContentBuilder.Grounded(ruin.transform, "Foundation", center, yaw, new Vector3(w + 0.6f, 0.1f, d + 0.6f), _stone, 2.5f);
            // At least one side is always missing, so a ruin is never a sealed room (placement rule: everything is reachable).
            int gap = Random.Range(0, 4);
            for (int side = 0; side < 4; side++)
            {
                if (side == gap || Random.value < 0.25f)
                {
                    continue;
                }

                bool alongX = side < 2;
                float sign = side % 2 == 0 ? 1f : -1f;
                Vector2 c = alongX ? new Vector2(0f, sign * d * 0.5f) : new Vector2(sign * w * 0.5f, 0f);
                float height = Random.Range(0.8f, 3.8f);
                WallLine(ruin.transform, f, c, alongX ? w : d, alongX, 0f, height, null, Random.value < 0.5f ? _plaster : _ochre, 0.5f);
            }

            for (int i = 0; i < 6; i++)
            {
                Vector3 p = f.Point(Random.Range(-w * 0.4f, w * 0.4f), 0.25f, Random.Range(-d * 0.4f, d * 0.4f));
                GameObject rubble = TrialWorldBuilder.Cube(ruin.transform, "Rubble", p, new Vector3(Random.Range(0.6f, 1.6f), 0.5f, Random.Range(0.6f, 1.6f)), _stone);
                rubble.transform.rotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), Random.Range(-15f, 15f));
            }
        }

        internal static void Garden(Transform parent, Vector3 center, float yaw, float w, float d)
        {
            GameObject garden = new GameObject("Garden");
            garden.transform.SetParent(parent);
            int trees = Random.Range(2, 5);
            for (int i = 0; i < trees; i++)
            {
                Vector3 p = center + Quaternion.Euler(0f, yaw, 0f) * new Vector3(Random.Range(-w * 0.4f, w * 0.4f), 0f, Random.Range(-d * 0.4f, d * 0.4f));
                float ground = IslandContentBuilder.Ground(p);
                GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "Olive Trunk";
                trunk.transform.SetParent(garden.transform);
                trunk.transform.position = new Vector3(p.x, ground + 1.2f, p.z);
                trunk.transform.localScale = new Vector3(0.5f, 1.3f, 0.5f);
                trunk.GetComponent<Renderer>().sharedMaterial = _wood;
                GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                crown.name = "Olive Crown";
                crown.transform.SetParent(garden.transform);
                crown.transform.position = new Vector3(p.x, ground + 3.2f, p.z);
                crown.transform.localScale = new Vector3(3.6f, 2.6f, 3.6f);
                crown.GetComponent<Renderer>().sharedMaterial = _olive;
            }

            IslandContentBuilder.Grounded(garden.transform, "Garden Wall", center + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -d * 0.5f), yaw,
                new Vector3(w, 0.9f, 0.5f), _stone, 0.5f);
        }

        // ---------- Things left lying about ----------

        private static void ScatterProps()
        {
            for (int i = 0; i < 260; i++)
            {
                float angle = Random.Range(0f, 360f), r = Random.Range(128f, 372f);
                Vector3 p = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, r);
                if (!IslandContentBuilder.Free(p.x, p.z, 1.5f))
                {
                    continue;
                }

                float roll = Random.value;
                if (roll < 0.3f)
                {
                    Amphorae(_props, p, Random.Range(1, 4));
                }
                else if (roll < 0.55f)
                {
                    GameObject crate = IslandContentBuilder.Grounded(_props, "Crate", p, Random.Range(0f, 360f), new Vector3(1.1f, 1f, 1.1f), _wood, 0.3f);
                    crate.transform.Rotate(0f, 0f, Random.Range(-6f, 6f), Space.Self);
                }
                else if (roll < 0.8f)
                {
                    Cart(_props, p, Random.Range(0f, 360f));
                }
                else
                {
                    GameObject ash = IslandContentBuilder.Grounded(_props, "Cold Campfire", p, 0f, new Vector3(1.4f, 0.12f, 1.4f), _dark, 0.2f);
                    Object.DestroyImmediate(ash.GetComponent<Collider>());
                }
            }

            // Hasty barricades across the plaza near the colosseum.
            for (int i = 0; i < 18; i++)
            {
                float angle = i * 20f + Random.Range(-4f, 4f);
                if (NearGate(angle, 148f))
                {
                    continue;
                }

                Vector3 p = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 150f);
                IslandContentBuilder.Grounded(_props, "Barricade", p, angle + 90f + Random.Range(-15f, 15f), new Vector3(4f, 1.4f, 0.5f), _wood, 0.4f);
            }
        }

        internal static void Amphorae(Transform parent, Vector3 p, int count, bool exactHeight = false)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 q = p + new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.8f, 0.8f));
                float ground = exactHeight ? q.y : IslandContentBuilder.Ground(q);
                GameObject jar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                jar.name = "Amphora";
                jar.transform.SetParent(parent);
                bool fallen = Random.value < 0.3f;
                jar.transform.position = new Vector3(q.x, ground + (fallen ? 0.3f : 0.5f), q.z);
                jar.transform.localScale = new Vector3(0.55f, 0.5f, 0.55f);
                jar.transform.rotation = fallen ? Quaternion.Euler(90f, Random.Range(0f, 360f), 0f) : Quaternion.identity;
                jar.GetComponent<Renderer>().sharedMaterial = _terracotta;
            }
        }

        internal static void Cart(Transform parent, Vector3 p, float yaw)
        {
            IslandContentBuilder.Grounded(parent, "Cart", p, yaw, new Vector3(1.6f, 0.6f, 2.6f), _wood, 0.2f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = "Wheel";
                wheel.transform.SetParent(parent);
                wheel.transform.position = p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(side * 0.95f, 0f, 0f) + Vector3.up * (IslandContentBuilder.Ground(p) + 0.45f);
                wheel.transform.rotation = Quaternion.Euler(0f, yaw, 90f);
                wheel.transform.localScale = new Vector3(1.1f, 0.08f, 1.1f);
                wheel.GetComponent<Renderer>().sharedMaterial = _wood;
            }
        }

        // ---------- Pieces ----------

        // A box described in a building's own frame.
        internal static GameObject Local(Transform parent, Frame f, string name, Vector3 center, Vector3 size, Material material)
        {
            GameObject box = TrialWorldBuilder.Cube(parent, name, f.Point(center.x, center.y, center.z), size, material);
            box.transform.rotation = Quaternion.Euler(0f, f.Yaw, 0f);
            return box;
        }

        internal static void ColumnLocal(Transform parent, Frame f, Vector3 local, float height)
        {
            Column(parent, f.Point(local.x, local.y, local.z) - Vector3.up * local.y, height, 1.4f, _marble, f.Origin.y + local.y);
        }

        // A column standing on the ground (or on a given floor height).
        internal static void Column(Transform parent, Vector3 foot, float height, float diameter, Material material, float floorY = float.NaN)
        {
            float ground = float.IsNaN(floorY) ? IslandContentBuilder.GroundTop(foot, 0f, new Vector2(diameter, diameter)) : floorY;
            float low = float.IsNaN(floorY) ? IslandContentBuilder.GroundBottom(foot, 0f, new Vector2(diameter, diameter)) - 0.3f : floorY - 0.2f;
            float total = ground + height - low;
            GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            column.name = "Column";
            column.transform.SetParent(parent);
            column.transform.position = new Vector3(foot.x, low + total * 0.5f, foot.z);
            column.transform.localScale = new Vector3(diameter, total * 0.5f, diameter);
            column.GetComponent<Renderer>().sharedMaterial = material;
        }

        internal static void Fallen(Transform parent, Vector3 foot, float yaw, float length, float diameter, Material material)
        {
            float ground = IslandContentBuilder.Ground(foot);
            GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            column.name = "Fallen Column";
            column.transform.SetParent(parent);
            column.transform.position = new Vector3(foot.x, ground + diameter * 0.45f, foot.z);
            column.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, 90f);
            column.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
            column.GetComponent<Renderer>().sharedMaterial = material;
        }

        internal static void MakeStatic(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            }
        }
    }
}
#endif
