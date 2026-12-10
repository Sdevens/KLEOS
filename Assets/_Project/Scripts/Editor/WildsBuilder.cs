#if UNITY_EDITOR
using System.Collections.Generic;
using SurvivalGame.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Frame = SurvivalGame.EditorTools.CityBuilder.Frame;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// The land between the towns: a big sight in each gate section to navigate by (the Fallen Colossus, the
    /// Oracle's Grove, the South Watchtower, the Old Aqueduct) plus Hermes' Beacon on the cliffs; small herms along
    /// the roads; hidden grottos with a chest (future puzzle and secret spots); and a last pass that fills any
    /// stretch left empty with cover (rock outcrops, olive copses, drystone walls, shepherd huts, cairns, fallen
    /// columns), so no large bare area is left.
    /// </summary>
    internal static class WildsBuilder
    {
        private const string Prefabs = "Assets/_Project/Prefabs/";
        private const float Cell = 6f;
        private const float Half = IslandBuilder.TerrainSize * 0.5f;

        private static bool[,] _used;
        private static Material _rock, _limestone, _marble, _bronze, _cypress, _thatch, _wallStone;

        public static int Filled { get; private set; }
        public static int LargestGapBefore { get; private set; }
        public static int LargestGapAfter { get; private set; }

        private static void LoadMaterials()
        {
            CityBuilder.LoadMaterials();
            _rock = IslandContentBuilder.Mat("Boulder", new Color(0.5f, 0.5f, 0.48f));
            _limestone = IslandContentBuilder.Mat("Limestone", new Color(0.78f, 0.74f, 0.64f));
            _marble = IslandContentBuilder.Mat("Marble", new Color(0.86f, 0.83f, 0.76f));
            _bronze = IslandContentBuilder.Mat("Bronze", new Color(0.55f, 0.4f, 0.2f));
            _cypress = IslandContentBuilder.Mat("Cypress", new Color(0.18f, 0.3f, 0.18f));
            _thatch = IslandContentBuilder.Mat("Thatch", new Color(0.62f, 0.52f, 0.3f));
            _wallStone = IslandContentBuilder.Mat("Fence", new Color(0.62f, 0.58f, 0.5f));
        }

        // ---------- Sights ----------

        /// <summary>The big landmarks, one per gate section, and the beacon. Built early so they get their ground.</summary>
        public static void BuildSights(Transform root)
        {
            LoadMaterials();
            if (FindNear(16f, 526f, 26f, out Vector3 p))
            {
                Colossus(Group(root, "Fallen Colossus"), p);
            }

            if (FindNear(104f, 480f, 16f, out p))
            {
                OracleGrove(Group(root, "Oracle's Grove"), p);
            }

            if (FindNear(167f, 532f, 12f, out p))
            {
                Watchtower(Group(root, "South Watchtower"), p, 20f, "The South Watchtower");
            }

            Aqueduct(Group(root, "Old Aqueduct"), 249.5f, 260f, 528f);

            Vector3 beacon = IslandPlan.Polar(318f, 574f);
            beacon.y = IslandContentBuilder.Ground(beacon);
            Beacon(Group(root, "Hermes' Beacon"), beacon);
            IslandContentBuilder.Taken.Add(new Vector4(beacon.x, beacon.z, 8f, 0f));
        }

        private static Transform Group(Transform root, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root);
            return go.transform;
        }

        // A free, gentle spot near the wanted one (the exact spot may be a slope).
        private static bool FindNear(float angle, float radius, float footprint, out Vector3 spot)
        {
            Vector3 wanted = IslandPlan.Polar(angle, radius);
            for (int i = 0; i < 400; i++)
            {
                Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle * Mathf.Min(80f, 6f + i * 0.5f);
                Vector3 p = wanted + new Vector3(offset.x, 0f, offset.y);
                p.y = IslandContentBuilder.Ground(p);
                if (IslandContentBuilder.Usable(p, 20f) && IslandContentBuilder.Free(p.x, p.z, footprint) &&
                    IslandPlan.RoadDistance(p.x, p.z) > footprint + 4f &&
                    new Vector2(p.x, p.z).magnitude + footprint < PlacementRules.PlayableRadius - 2f &&
                    PlacementRules.FootprintOk(p, footprint, 28f, Mathf.Max(PlacementRules.MaxFootprintRelief, footprint * 0.4f), out _))
                {
                    IslandContentBuilder.Taken.Add(new Vector4(p.x, p.z, footprint, 0f));
                    spot = p;
                    return true;
                }
            }

            Debug.LogWarning($"Wilds: no ground for a sight near {angle} deg, r {radius}.");
            spot = default;
            return false;
        }

        private static void Colossus(Transform t, Vector3 c)
        {
            CityDistricts.AddLandmark(t, c, "The Fallen Colossus", string.Empty, LandmarkKind.Sight, 30f);
            float yaw = Random.Range(0f, 360f);
            Frame f = new Frame { Origin = c, Yaw = yaw };

            // Plinth with the statue's legs still standing on it, broken at the knee.
            GameObject plinth = IslandContentBuilder.Grounded(t, "Colossus Plinth", c, yaw, new Vector3(9f, 3f, 9f), _marble, 0.6f);
            float top = plinth.GetComponent<Renderer>().bounds.max.y;
            Frame onTop = new Frame { Origin = new Vector3(c.x, top, c.z), Yaw = yaw };
            CityBuilder.Local(t, onTop, "Colossus Leg", new Vector3(-1.7f, 3f, 0f), new Vector3(1.8f, 6f, 2f), _bronze);
            CityBuilder.Local(t, onTop, "Colossus Leg", new Vector3(1.7f, 2.2f, 0.4f), new Vector3(1.8f, 4.4f, 2f), _bronze).transform.Rotate(6f, 0f, -4f, Space.Self);

            // The rest of it lies where it fell: torso, an arm, the great head, a shield.
            GameObject torso = IslandContentBuilder.Grounded(t, "Colossus Torso", f.Point(0f, 0f, 14f), yaw + 8f, new Vector3(7f, 3.4f, 10f), _bronze, 1f);
            torso.transform.Rotate(0f, 0f, 6f, Space.Self);
            CityBuilder.Fallen(t, f.Point(-6.5f, 0f, 17f), yaw + 70f, 9f, 1.8f, _bronze);
            Vector3 headAt = f.Point(3f, 0f, 24f);
            float headGround = IslandContentBuilder.GroundBottom(headAt, 0f, new Vector2(2.5f, 2.5f));
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Colossus Head";
            head.transform.SetParent(t);
            head.transform.position = new Vector3(headAt.x, headGround + 2.2f, headAt.z);
            head.transform.localScale = new Vector3(6.5f, 7f, 6.5f);
            head.GetComponent<Renderer>().sharedMaterial = _bronze;
            GameObject shield = CityDistricts.Disc(t, "Colossus Shield", f.Point(-8f, 0f, 4f) + Vector3.up * (IslandContentBuilder.Ground(f.Point(-8f, 0f, 4f)) + 1.4f), 6f, 0.4f, _bronze, false);
            shield.transform.rotation = Quaternion.Euler(0f, yaw + 30f, 0f) * Quaternion.Euler(64f, 0f, 0f);
            BoxCollider box = shield.AddComponent<BoxCollider>();
            box.size = new Vector3(0.8f, 2f, 0.8f);
        }

        private static void OracleGrove(Transform t, Vector3 c)
        {
            CityDistricts.AddLandmark(t, c, "The Oracle's Grove", string.Empty, LandmarkKind.Sight, 22f);

            // A ring of tall dark cypresses round the omphalos, the navel stone, with marble benches.
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = c + Quaternion.Euler(0f, i * 30f, 0f) * new Vector3(0f, 0f, 13f);
                float ground = IslandContentBuilder.GroundBottom(p, 0f, new Vector2(0.8f, 0.8f));
                float height = Random.Range(9f, 12f);
                GameObject cypress = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                cypress.name = "Cypress";
                cypress.transform.SetParent(t);
                cypress.transform.position = new Vector3(p.x, ground + height * 0.5f - 0.3f, p.z);
                cypress.transform.localScale = new Vector3(2f, height * 0.5f, 2f);
                cypress.GetComponent<Renderer>().sharedMaterial = _cypress;
            }

            IslandContentBuilder.Grounded(t, "Omphalos Base", c, 0f, new Vector3(3f, 0.8f, 3f), _marble, 0.4f);
            float baseTop = IslandContentBuilder.GroundTop(c, 0f, new Vector2(1.5f, 1.5f)) + 0.8f;
            GameObject stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            stone.name = "Omphalos";
            stone.transform.SetParent(t);
            stone.transform.position = new Vector3(c.x, baseTop + 1.2f, c.z);
            stone.transform.localScale = new Vector3(2.2f, 2.8f, 2.2f);
            stone.GetComponent<Renderer>().sharedMaterial = _limestone;
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f + 60f;
                Vector3 p = c + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 7f);
                IslandContentBuilder.Grounded(t, "Bench", p, a + 90f, new Vector3(3f, 0.5f, 0.8f), _marble, 0.3f);
            }
        }

        private static void Watchtower(Transform t, Vector3 c, float height, string name)
        {
            CityDistricts.AddLandmark(t, c, name, string.Empty, LandmarkKind.Sight, 16f);
            float yaw = Random.Range(0f, 90f);
            GameObject tower = IslandContentBuilder.Grounded(t, "Tower", c, yaw, new Vector3(6f, height, 6f), _limestone, 0.8f);
            float top = tower.GetComponent<Renderer>().bounds.max.y;
            Frame onTop = new Frame { Origin = new Vector3(c.x, top, c.z), Yaw = yaw };
            for (int i = 0; i < 4; i++)
            {
                if (i == 2)
                {
                    continue; // fallen
                }

                float x = (i % 2 == 0 ? -1f : 1f) * 2.4f, z = (i < 2 ? -1f : 1f) * 2.4f;
                CityBuilder.Local(t, onTop, "Merlon", new Vector3(x, 0.8f, z), new Vector3(1.2f, 1.6f, 1.2f), _limestone);
            }

            for (int i = 0; i < 6; i++)
            {
                Vector2 o = Random.insideUnitCircle.normalized * Random.Range(5f, 9f);
                IslandContentBuilder.Grounded(t, "Fallen Stones", c + new Vector3(o.x, 0f, o.y), Random.Range(0f, 180f), new Vector3(Random.Range(1f, 2f), 0.7f, Random.Range(1f, 2f)), _limestone, 0.3f);
            }
        }

        private static void Aqueduct(Transform t, float fromAngle, float toAngle, float radius)
        {
            Vector3 a = IslandPlan.Polar(fromAngle, radius), b = IslandPlan.Polar(toAngle, radius);
            Vector3 mid = (a + b) * 0.5f;
            mid.y = IslandContentBuilder.Ground(mid);
            CityDistricts.AddLandmark(t, mid, "The Old Aqueduct", string.Empty, LandmarkKind.Sight, 60f);
            float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
            int spans = Mathf.RoundToInt(Vector3.Distance(a, b) / 11f);
            float highest = float.MinValue;
            for (int i = 0; i <= spans; i++)
            {
                highest = Mathf.Max(highest, IslandContentBuilder.GroundTop(Vector3.Lerp(a, b, i / (float)spans), yaw, new Vector2(1.5f, 1.5f)));
            }

            // Arches: piers from the ground up to one level channel; a stretch in the middle has collapsed.
            float channelBottom = highest + 9f;
            int brokenFrom = spans / 2, brokenTo = spans / 2 + 1;
            for (int i = 0; i <= spans; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)spans);
                IslandContentBuilder.Taken.Add(new Vector4(p.x, p.z, 4f, 0f));
                if (i == brokenTo)
                {
                    IslandContentBuilder.Grounded(t, "Fallen Pier", p, yaw + 40f, new Vector3(2.4f, 1.2f, 5f), _limestone, 0.5f);
                    continue;
                }

                float groundTop = IslandContentBuilder.GroundTop(p, yaw, new Vector2(1.2f, 1.1f));
                IslandContentBuilder.Grounded(t, "Pier", p, yaw, new Vector3(2.4f, channelBottom - groundTop, 2.2f), _limestone, 0.6f);
                if (i < spans && (i < brokenFrom || i > brokenTo))
                {
                    Vector3 q = Vector3.Lerp(a, b, (i + 0.5f) / spans);
                    GameObject channel = TrialWorldBuilder.Cube(t, "Channel", new Vector3(q.x, channelBottom + 0.9f, q.z),
                        new Vector3(2.8f, 1.8f, Vector3.Distance(a, b) / spans + 2.4f), _limestone);
                    channel.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }
        }

        private static void Beacon(Transform t, Vector3 c)
        {
            CityDistricts.AddLandmark(t, c, "Hermes' Beacon", string.Empty, LandmarkKind.Sight, 14f);
            GameObject tower = IslandContentBuilder.Grounded(t, "Beacon Tower", c, 0f, new Vector3(5f, 12f, 5f), _limestone, 0.8f);
            float top = tower.GetComponent<Renderer>().bounds.max.y;
            Material embers = TownBuilder.Glow("Embers", new Color(1f, 0.42f, 0.1f), 4f);
            GameObject bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bowl.name = "Fire Bowl";
            bowl.transform.SetParent(t);
            bowl.transform.position = new Vector3(c.x, top + 0.5f, c.z);
            bowl.transform.localScale = new Vector3(3.4f, 0.5f, 3.4f);
            bowl.GetComponent<Renderer>().sharedMaterial = _bronze;
            CityDistricts.Disc(t, "Beacon Fire", new Vector3(c.x, top + 1.05f, c.z), 2.8f, 0.1f, embers, false);
            TownBuilder.Smoke(t, new Vector3(c.x, top + 1.4f, c.z), 1.2f);
            TownBuilder.Light(t, new Vector3(c.x, top + 2.5f, c.z), new Color(1f, 0.6f, 0.25f), 30f, 4f);
        }

        // ---------- Along the roads ----------

        /// <summary>Small herms beside the roads every so often: something to follow, and a little cover.</summary>
        public static int BuildRoadside(Transform root)
        {
            LoadMaterials();
            Transform t = Group(root, "Roadside Herms");
            int count = 0;
            foreach ((string name, Vector3[] points) road in IslandPlan.Roads())
            {
                float carried = 40f;
                for (int i = 1; i < road.points.Length; i++)
                {
                    Vector3 a = road.points[i - 1], b = road.points[i];
                    float length = Vector3.Distance(a, b);
                    Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized);
                    for (float d = 80f - carried; d < length; d += 80f)
                    {
                        Vector3 p = Vector3.Lerp(a, b, d / length) + side * ((count % 2 == 0 ? 1f : -1f) * 6f);
                        p.y = IslandContentBuilder.Ground(p);
                        if (new Vector2(p.x, p.z).magnitude < PlacementRules.OutskirtsInner + 4f || !IslandContentBuilder.Free(p.x, p.z, 2f) ||
                            !IslandContentBuilder.Usable(p, 30f) || InTown(p, 10f))
                        {
                            continue;
                        }

                        Transform herm = Group(t, "Roadside Herm");
                        IslandContentBuilder.Grounded(herm, "Herm Pillar", p, Random.Range(0f, 360f), new Vector3(0.55f, 1.7f, 0.55f), _limestone, 0.4f);
                        float top = IslandContentBuilder.GroundTop(p, 0f, new Vector2(0.3f, 0.3f)) + 1.7f;
                        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        head.name = "Herm Head";
                        head.transform.SetParent(herm);
                        head.transform.position = new Vector3(p.x, top + 0.25f, p.z);
                        head.transform.localScale = Vector3.one * 0.5f;
                        head.GetComponent<Renderer>().sharedMaterial = _marble;
                        IslandContentBuilder.Taken.Add(new Vector4(p.x, p.z, 2f, 0f));
                        count++;
                    }

                    carried = (carried + length) % 80f;
                }
            }

            return count;
        }

        private static bool InTown(Vector3 p, float margin)
        {
            foreach (IslandPlan.Site site in IslandPlan.Sites)
            {
                Vector3 d = p - site.Center;
                d.y = 0f;
                if (d.magnitude < site.Flat + margin)
                {
                    return true;
                }
            }

            return false;
        }

        // ---------- Hidden spots ----------

        /// <summary>
        /// Grottos: a ring of great rocks with a slab roof and a narrow way in, hidden among trees and hills, a chest
        /// at the back. Marked as secret landmarks for future puzzles. Returns how many were built.
        /// </summary>
        public static int BuildHiddenSpots(Scene scene, Transform root, int wanted)
        {
            LoadMaterials();
            Transform t = Group(root, "Hidden Spots");
            GameObject chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "LootChest.prefab");
            int built = 0, slice = 0, tries = 0;
            while (slice < wanted)
            {
                // Spread round the island: one per 360/wanted slice, in turn (a slice with no good ground is skipped).
                if (++tries > 1500)
                {
                    slice++;
                    tries = 0;
                    continue;
                }

                float sliceSize = 360f / wanted;
                float angle = slice * sliceSize + Random.Range(0f, sliceSize);
                Vector3 p = IslandPlan.Polar(angle, Mathf.Sqrt(Random.Range(Sq(PlacementRules.OutskirtsInner + 15f), Sq(PlacementRules.PlayableRadius - 14f))));
                p.y = IslandContentBuilder.Ground(p);

                // Hidden: in a forest or high in the hills, away from roads and towns.
                float forest = IslandBuilder.Fbm(p.x * 0.012f, p.z * 0.012f, 77f);
                if ((forest < 0.45f && p.y < 10f) || !IslandContentBuilder.Usable(p, 22f) || !IslandContentBuilder.Free(p.x, p.z, 9f) ||
                    IslandPlan.RoadDistance(p.x, p.z) < 25f || InTown(p, 25f) ||
                    !PlacementRules.FootprintOk(p, 6f, 26f, 2.6f, out _))
                {
                    continue;
                }

                slice++;
                tries = 0;
                IslandContentBuilder.Taken.Add(new Vector4(p.x, p.z, 9f, 0f));
                IslandContentBuilder.LevelPad(p, 0f, 5f, 0f, new Vector2(4.6f, 4.6f));
                p.y = IslandContentBuilder.Ground(p);
                built++;
                Transform grotto = Group(t, "Grotto " + built);
                Grotto(grotto, p, Random.Range(0f, 360f), scene, chestPrefab);
            }

            return built;
        }

        private static float Sq(float x)
        {
            return x * x;
        }

        private static void Grotto(Transform t, Vector3 c, float yaw, Scene scene, GameObject chestPrefab)
        {
            CityDistricts.AddLandmark(t, c, "Hidden Grotto", string.Empty, LandmarkKind.Secret, 5f);
            Frame f = new Frame { Origin = c, Yaw = yaw };
            float rockTop = float.MinValue;
            // Seven rocks close the ring; the eighth place, at the front (local -z), is the narrow way in.
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                if (i == 4)
                {
                    continue;
                }

                float width = i == 3 || i == 5 ? 3f : 5.6f;
                Vector3 p = c + Quaternion.Euler(0f, yaw + a, 0f) * new Vector3(0f, 0f, 3.9f);
                GameObject rock = IslandContentBuilder.Grounded(t, "Grotto Rock", p, yaw + a, new Vector3(width, 3.6f, 2.4f), _rock, 0.6f);
                rockTop = Mathf.Max(rockTop, rock.GetComponent<Renderer>().bounds.max.y);
            }

            GameObject roof = TrialWorldBuilder.Cube(t, "Grotto Roof", new Vector3(c.x, rockTop + 0.4f, c.z), new Vector3(10f, 1f, 10f), _rock);
            roof.transform.rotation = Quaternion.Euler(Random.Range(-4f, 4f), yaw, Random.Range(-4f, 4f));

            // Bushes either side of the entrance, which faces the local -z side between the two front rocks.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = c + Quaternion.Euler(0f, yaw + 180f + side * 38f, 0f) * new Vector3(0f, 0f, 6.4f);
                TownBuilder.Tree(t, p, 0.4f, 2.6f, CityBuilder._olive);
            }

            GameObject chest = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab, scene);
            chest.name = "Grotto Chest";
            chest.transform.SetParent(t);
            Vector3 spot = f.Point(0f, 0f, 1.4f);
            chest.transform.SetPositionAndRotation(new Vector3(spot.x, IslandContentBuilder.Ground(spot), spot.z), Quaternion.Euler(0f, yaw + 180f, 0f));
        }

        // ---------- Filling the gaps ----------

        /// <summary>Marks what already stands (trees, boulders, everything claimed) so the filler knows where is empty.</summary>
        public static void BeginOccupancy(IEnumerable<Vector3> trees, IEnumerable<Vector3> boulders)
        {
            int n = Mathf.CeilToInt(IslandBuilder.TerrainSize / Cell);
            _used = new bool[n, n];
            foreach (Vector4 taken in IslandContentBuilder.Taken)
            {
                // Gate approaches are kept clear of big buildings only; small cover may stand there.
                if (taken.w < 0.5f)
                {
                    Mark(new Vector3(taken.x, 0f, taken.y), taken.z);
                }
            }

            foreach (Vector3 p in trees)
            {
                Mark(p, 3f);
            }

            foreach (Vector3 p in boulders)
            {
                Mark(p, 3f);
            }
        }

        private static void Mark(Vector3 p, float radius)
        {
            int n = _used.GetLength(0);
            int x0 = Mathf.Max(0, Mathf.FloorToInt((p.x - radius + Half) / Cell)), x1 = Mathf.Min(n - 1, Mathf.FloorToInt((p.x + radius + Half) / Cell));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((p.z - radius + Half) / Cell)), z1 = Mathf.Min(n - 1, Mathf.FloorToInt((p.z + radius + Half) / Cell));
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    float cx = x * Cell - Half + Cell * 0.5f - p.x, cz = z * Cell - Half + Cell * 0.5f - p.z;
                    if (cx * cx + cz * cz <= (radius + Cell * 0.7f) * (radius + Cell * 0.7f))
                    {
                        _used[x, z] = true;
                    }
                }
            }
        }

        // Distance to the nearest marked cell, up to `limit`.
        private static float Clearance(Vector3 p, float limit)
        {
            int n = _used.GetLength(0);
            int cx = Mathf.FloorToInt((p.x + Half) / Cell), cz = Mathf.FloorToInt((p.z + Half) / Cell);
            int reach = Mathf.CeilToInt(limit / Cell);
            float best = limit;
            for (int x = Mathf.Max(0, cx - reach); x <= Mathf.Min(n - 1, cx + reach); x++)
            {
                for (int z = Mathf.Max(0, cz - reach); z <= Mathf.Min(n - 1, cz + reach); z++)
                {
                    if (!_used[x, z])
                    {
                        continue;
                    }

                    float dx = x * Cell - Half + Cell * 0.5f - p.x, dz = z * Cell - Half + Cell * 0.5f - p.z;
                    best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
                }
            }

            return best;
        }

        private static bool Fillable(Vector3 p)
        {
            float r = new Vector2(p.x, p.z).magnitude;
            return r > PlacementRules.OutskirtsInner + 6f && r < PlacementRules.PlayableRadius - 8f &&
                IslandContentBuilder.Usable(p, 26f) && IslandPlan.RoadDistance(p.x, p.z) > 10f && !InTown(p, 6f);
        }

        /// <summary>
        /// Walks a grid over the Outskirts; wherever nothing stands within `emptyRadius`, puts down a small feature
        /// that gives cover or something to look at. Measures the largest empty stretch before and after.
        /// </summary>
        public static void FillGaps(Transform root, float emptyRadius)
        {
            LoadMaterials();
            Transform t = Group(root, "Wild Features");
            LargestGapBefore = Mathf.RoundToInt(LargestGap());
            Filled = 0;
            const float step = 14f;
            for (float x = -PlacementRules.PlayableRadius; x <= PlacementRules.PlayableRadius; x += step)
            {
                for (float z = -PlacementRules.PlayableRadius; z <= PlacementRules.PlayableRadius; z += step)
                {
                    Vector3 p = new Vector3(x + Random.Range(-4f, 4f), 0f, z + Random.Range(-4f, 4f));
                    p.y = IslandContentBuilder.Ground(p);
                    if (!Fillable(p) || Clearance(p, emptyRadius) < emptyRadius)
                    {
                        continue;
                    }

                    Feature(t, p);
                    Mark(p, 11f);
                    Filled++;
                }
            }

            LargestGapAfter = Mathf.RoundToInt(LargestGap());
        }

        private static float LargestGap()
        {
            float largest = 0f;
            for (float x = -PlacementRules.PlayableRadius; x <= PlacementRules.PlayableRadius; x += 10f)
            {
                for (float z = -PlacementRules.PlayableRadius; z <= PlacementRules.PlayableRadius; z += 10f)
                {
                    Vector3 p = new Vector3(x, 0f, z);
                    p.y = IslandContentBuilder.Ground(p);
                    if (Fillable(p))
                    {
                        largest = Mathf.Max(largest, Clearance(p, 120f));
                    }
                }
            }

            return largest;
        }

        private static void Feature(Transform root, Vector3 p)
        {
            float roll = Random.value;
            float yaw = Random.Range(0f, 360f);
            Frame f = new Frame { Origin = p, Yaw = yaw };
            if (roll < 0.3f)
            {
                Transform t = Group(root, "Rock Outcrop");
                int rocks = Random.Range(3, 6);
                for (int i = 0; i < rocks; i++)
                {
                    Vector2 o = Random.insideUnitCircle * 4.5f;
                    IslandContentBuilder.Grounded(t, "Outcrop Rock", p + new Vector3(o.x, 0f, o.y), Random.Range(0f, 360f),
                        new Vector3(Random.Range(2f, 4.2f), Random.Range(1.4f, 3.6f), Random.Range(2f, 4f)), _rock, 0.8f);
                }
            }
            else if (roll < 0.5f)
            {
                Transform t = Group(root, "Olive Copse");
                int trees = Random.Range(3, 6);
                for (int i = 0; i < trees; i++)
                {
                    Vector2 o = Random.insideUnitCircle * 6f;
                    TownBuilder.Tree(t, p + new Vector3(o.x, 0f, o.y), Random.Range(1.5f, 2.3f), Random.Range(2.8f, 3.8f), CityBuilder._olive);
                }
            }
            else if (roll < 0.7f)
            {
                Transform t = Group(root, "Drystone Wall");
                int pieces = Random.Range(4, 8);
                Vector3 at = p;
                float heading = yaw;
                for (int i = 0; i < pieces; i++)
                {
                    if (Random.value > 0.15f)
                    {
                        IslandContentBuilder.Grounded(t, "Wall Piece", at, heading, new Vector3(4.2f, Random.Range(0.9f, 1.3f), 0.7f), _wallStone, 0.4f);
                    }

                    heading += Random.Range(-14f, 14f);
                    at += Quaternion.Euler(0f, heading, 0f) * new Vector3(4f, 0f, 0f);
                    at.y = IslandContentBuilder.Ground(at);
                }
            }
            else if (roll < 0.8f)
            {
                Transform t = Group(root, "Shepherd Hut");
                IslandContentBuilder.LevelPad(p, yaw, 4f, 0.6f, new Vector2(2.4f, 2.4f));
                f.Origin.y = IslandContentBuilder.Ground(p);
                TownBuilder.Shed(t, f, 4.2f, 4.2f, 2.8f, _wallStone, _thatch);
            }
            else if (roll < 0.9f)
            {
                Transform t = Group(root, "Cairn");
                float size = Random.Range(1.6f, 2.2f);
                float y = IslandContentBuilder.GroundTop(p, yaw, new Vector2(size, size) * 0.5f);
                IslandContentBuilder.Grounded(t, "Cairn Stone", p, yaw, new Vector3(size, 0.8f, size), _rock, 0.4f);
                for (int i = 1; i < 4; i++)
                {
                    float s = size * (1f - i * 0.22f);
                    GameObject stone = TrialWorldBuilder.Cube(t, "Cairn Stone", new Vector3(p.x, y + 0.8f * i + 0.35f, p.z), new Vector3(s, 0.7f, s), _rock);
                    stone.transform.rotation = Quaternion.Euler(0f, yaw + i * 27f, 0f);
                }
            }
            else
            {
                Transform t = Group(root, "Fallen Columns");
                IslandContentBuilder.Grounded(t, "Column Base", p, yaw, new Vector3(1.8f, 0.6f, 1.8f), _marble, 0.4f);
                CityBuilder.Fallen(t, f.Point(2.5f, 0f, 1f), yaw + Random.Range(-30f, 30f), Random.Range(4f, 6f), 1.1f, _marble);
                CityBuilder.Fallen(t, f.Point(-2f, 0f, 3.5f), yaw + 90f + Random.Range(-30f, 30f), Random.Range(3f, 5f), 1.1f, _marble);
            }
        }
    }
}
#endif
