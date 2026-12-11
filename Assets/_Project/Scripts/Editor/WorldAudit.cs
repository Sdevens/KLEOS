#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using SurvivalGame.AI;
using SurvivalGame.Trials;
using SurvivalGame.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// Walks through TestMap, Outskirts and City and checks that everything placed on the island is where
    /// it should be: inside the playable ring, standing on the ground (not floating or buried), on ground
    /// gentle enough to build on, and reachable on foot (a complete NavMesh path from where players
    /// arrive). Covers structures, chests, loot spots, mob zones, trees, boulders and the player start ring.
    /// Menu: KLEOS / Audit World. The builders run it when they finish, using the same
    /// <see cref="PlacementRules"/> they place by.
    /// </summary>
    public static class WorldAudit
    {
        private const string Scenes = "Assets/_Project/Scenes/";

        private class Issue
        {
            public string Category;
            public string Name;
            public string Message;
            public Vector3 Position;

            // Set when removing this structure is the safe fix (the audit may delete it when asked to).
            public Transform Removable;
        }

        private static readonly List<Issue> Issues = new List<Issue>();
        private static NavGraph _nav;
        private static readonly Dictionary<string, int> Checked = new Dictionary<string, int>();

        [MenuItem("KLEOS/Audit World")]
        public static void RunFromMenu()
        {
            Debug.Log(Run());
        }

        /// <summary>How many structures the last fixing run took out.</summary>
        public static int RemovedCount { get; private set; }

        /// <summary>Opens the three scenes, checks everything and returns a readable report.</summary>
        public static string Run()
        {
            return Run(false);
        }

        /// <summary>
        /// Checks everything. With `fix`, any house, chest, farm, town, prop, boulder or tree that breaks a rule
        /// (outside the map, unreachable, inside furniture...) is deleted from its scene and the scene is saved,
        /// so a bad random placement can never ship. The NavMesh must then be baked again.
        /// </summary>
        public static string Run(bool fix)
        {
            RemovedCount = 0;
            Issues.Clear();
            Checked.Clear();
            EditorSceneManager.OpenScene(Scenes + "TestMap.unity", OpenSceneMode.Single);
            Scene outskirts = EditorSceneManager.OpenScene(Scenes + "Outskirts.unity", OpenSceneMode.Additive);
            Scene city = EditorSceneManager.OpenScene(Scenes + "City.unity", OpenSceneMode.Additive);
            IslandContentBuilder._terrain = Terrain.activeTerrain;
            Physics.SyncTransforms();
            _nav = new NavGraph();

            List<Vector3> wallMouths = new List<Vector3>();
            List<Vector3> cityEntries = new List<Vector3>();
            List<Vector3> arenaEntries = new List<Vector3>();
            foreach (Tunnel tunnel in Object.FindObjectsByType<Tunnel>(FindObjectsSortMode.None))
            {
                bool isWall = tunnel.gameObject.scene.name == "TestMap";
                if (isWall)
                {
                    wallMouths.Add(tunnel.MouthPoint);

                    // The far exit is to either side of the mouth's axis, depending on the match.
                    cityEntries.Add(tunnel.ExitOutside);
                    cityEntries.Add(Mirror(tunnel, tunnel.ExitOutside));
                }
                else
                {
                    arenaEntries.Add(tunnel.ExitOutside);
                    arenaEntries.Add(Mirror(tunnel, tunnel.ExitOutside));
                }
            }

            AuditSpawnRing(wallMouths);
            AuditOutskirts(outskirts, wallMouths);
            AuditCity(city, cityEntries, arenaEntries);
            AuditWallSightLines("City wall", IslandBuilder.CityRadius + 30f, IslandBuilder.CityRadius - IslandBuilder.WallThickness - 30f, 30f);
            AuditWallSightLines("Colosseum wall", 140f, 60f, 46f);
            string report = Report();
            if (fix)
            {
                HashSet<Transform> removed = new HashSet<Transform>();
                foreach (Issue issue in Issues)
                {
                    if (issue.Removable != null && removed.Add(issue.Removable))
                    {
                        Debug.Log($"World audit removed {issue.Removable.name} at {issue.Position}: {issue.Message}");
                        Object.DestroyImmediate(issue.Removable.gameObject);
                    }
                }

                RemovedCount = removed.Count;
                if (removed.Count > 0)
                {
                    EditorSceneManager.MarkSceneDirty(outskirts);
                    EditorSceneManager.MarkSceneDirty(city);
                    EditorSceneManager.SaveScene(outskirts);
                    EditorSceneManager.SaveScene(city);
                }
            }

            return report;
        }

        // ---------- Walls ----------

        /// <summary>
        /// The city wall and the colosseum must hide what is behind them: the only way through is a tunnel doorway,
        /// and a doorway leads into a bent nook, not a straight hole. Lines are cast straight across the wall every
        /// 0.1 degrees, from just above the ground up to `height`; a line that touches nothing is a see-through gap.
        /// </summary>
        private static void AuditWallSightLines(string kind, float outer, float inner, float height)
        {
            int mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Character", "Ignore Raycast");
            float lastGap = -10f;
            for (int step = 0; step < 3600; step++)
            {
                float angle = step * 0.1f;
                float rad = angle * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 outside = dir * outer, inside = dir * inner;
                // The lower side: a roof or a raised street on one side must not lift the lines over a gap.
                float ground = Mathf.Min(GroundAt(outside), GroundAt(inside));
                Count(kind);
                for (float y = 0.5f; y <= height; y += 1.5f)
                {
                    Vector3 a = outside + Vector3.up * (ground + y), b = inside + Vector3.up * (ground + y);
                    if (Physics.Linecast(a, b, mask, QueryTriggerInteraction.Ignore) || Physics.Linecast(b, a, mask, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }

                    // One problem per opening, not one per line through it.
                    if (angle - lastGap > 1f)
                    {
                        Add(kind, $"Gap at {angle:0.0} deg", $"see-through opening {y:0.0} m above the ground: nothing blocks the view across the wall",
                            (outside + inside) * 0.5f + Vector3.up * (ground + y));
                    }

                    lastGap = angle;
                    break;
                }
            }
        }

        private static float GroundAt(Vector3 point)
        {
            return Physics.Raycast(point + Vector3.up * 300f, Vector3.down, out RaycastHit hit, 600f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
        }

        // ---------- Outskirts ----------

        private static void AuditOutskirts(Scene scene, List<Vector3> sources)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                switch (root.name)
                {
                    case "Props":
                        foreach (Transform child in root.transform)
                        {
                            bool isBoulder = child.name.StartsWith("Boulder");
                            CheckStructure(child.name.StartsWith("Farm") ? "Farm" : isBoulder ? "Boulder" : "Ruined Town",
                                child, isBoulder ? 400f : 412f, PlacementRules.PlayableRadius, isBoulder ? 1.2f : PlacementRules.MaxFloat,
                                sources, !isBoulder, !isBoulder);
                        }

                        break;
                    case "Trees":
                        foreach (Transform child in root.transform)
                        {
                            CheckTree(child, sources);
                        }

                        break;
                    case "Armories":
                        foreach (Transform child in root.transform)
                        {
                            if (child.name.EndsWith("Chest"))
                            {
                                CheckChest("Armory chest", child, sources);
                            }
                            else if (!child.name.Contains("Platform"))
                            {
                                // The armory stands on its platform, which is what touches the ground.
                                Transform platform = root.transform.Find("Armory Platform " + child.name.Substring("Armory ".Length));
                                CheckStructure("Armory", child, 412f, PlacementRules.PlayableRadius,
                                    PlacementRules.MaxFloat, sources, false, true, platform);
                            }
                        }

                        break;
                    case "Material Patches":
                        foreach (Transform child in root.transform)
                        {
                            CheckZoneSpot("Loot patch", child, sources);
                        }

                        break;
                    case "Spawn Zones":
                        foreach (SpawnZone zone in root.GetComponentsInChildren<SpawnZone>())
                        {
                            CheckMobZone(zone, sources);
                        }

                        break;
                    case "Towns":
                        foreach (Transform town in root.transform)
                        {
                            AuditTown(town, sources);
                        }

                        break;
                    case "Wilds":
                        AuditWilds(root.transform, sources);
                        break;
                }
            }
        }

        // A god town: every building on the ground and reachable, the chests, the town centre and its shrine spot.
        private static void AuditTown(Transform town, List<Vector3> sources)
        {
            foreach (Transform child in town)
            {
                if (child.GetComponent<SurvivalGame.Loot.LootChest>() != null)
                {
                    CheckChest("Town chest", child, sources);
                }
                else if (child.GetComponent<ShrineSpot>() != null)
                {
                    Count("Shrine spot");
                    CheckReach("Shrine spot", town.name + " " + child.name, child.position, sources, 3f);
                }
                else if (child.GetComponent<Landmark>() != null)
                {
                    Count("Town");
                    CheckReach("Town", town.name, child.position, sources, 4f);
                }
                else
                {
                    CheckStructure("Town building", child, PlacementRules.OutskirtsInner, PlacementRules.PlayableRadius,
                        1.2f, sources, true, false);
                }
            }
        }

        private static void AuditWilds(Transform wilds, List<Vector3> sources)
        {
            foreach (Transform group in wilds)
            {
                switch (group.name)
                {
                    case "Hidden Spots":
                        foreach (Transform grotto in group)
                        {
                            foreach (Transform part in grotto)
                            {
                                if (part.GetComponent<SurvivalGame.Loot.LootChest>() != null)
                                {
                                    CheckChest("Grotto chest", part, sources);
                                }
                                else if (part.GetComponent<Landmark>() != null)
                                {
                                    // The inside of the grotto must be walkable and joined to the island.
                                    Count("Hidden grotto");
                                    CheckReach("Hidden grotto", grotto.name, part.position + Vector3.up * 0.3f, sources, 2.5f);
                                }
                            }
                        }

                        break;
                    case "Roadside Herms":
                    case "Wild Features":
                        foreach (Transform feature in group)
                        {
                            CheckStructure("Wild feature", feature, 400f, PlacementRules.PlayableRadius, 1.2f, sources, false, false);
                        }

                        break;
                    default:
                        // A big sight (colossus, grove, watchtower, aqueduct, beacon).
                        CheckStructure("Sight", group, PlacementRules.OutskirtsInner, PlacementRules.PlayableRadius, 1.2f, sources, true, false);
                        break;
                }
            }
        }

        // ---------- City ----------

        private static void AuditCity(Scene scene, List<Vector3> cityEntries, List<Vector3> arenaEntries)
        {
            List<Vector3> all = new List<Vector3>(cityEntries);
            all.AddRange(arenaEntries);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "City")
                {
                    foreach (Transform section in root.transform)
                    {
                        foreach (Transform child in section)
                        {
                            switch (section.name)
                            {
                                case "Buildings":
                                    CheckStructure("City house", child, PlacementRules.CityInnerLimit,
                                        PlacementRules.CityOuterLimit, PlacementRules.MaxFloat, cityEntries, true, false);
                                    break;
                                case "Civic Quarter":
                                    CheckStructure("Civic", child, IslandBuilder.ColosseumOuter, IslandBuilder.CityWallInner,
                                        PlacementRules.MaxFloat, cityEntries, false, false);
                                    break;
                                case "Chests":
                                    CheckChest("City chest", child, Flat(child.position) < 110f ? arenaEntries : cityEntries);
                                    break;
                                case "Props":
                                    CheckStructure("City prop", child, IslandBuilder.ColosseumOuter,
                                        IslandBuilder.CityWallInner, 1.2f, cityEntries, false, false);
                                    break;
                                case "Districts":
                                    CheckStructure("District", child, IslandBuilder.ColosseumOuter, IslandBuilder.CityWallInner,
                                        1.2f, cityEntries, false, false);
                                    foreach (Landmark place in child.GetComponentsInChildren<Landmark>())
                                    {
                                        Count("District centre");
                                        CheckReach("District centre", place.DisplayName, place.transform.position, cityEntries, 6f);
                                    }

                                    break;
                            }
                        }
                    }
                }
                else if (root.name == "Material Patches")
                {
                    foreach (Transform child in root.transform)
                    {
                        CheckZoneSpot("City loot patch", child, cityEntries);
                    }
                }
                else if (root.name == "Spawn Zones")
                {
                    foreach (SpawnZone zone in root.GetComponentsInChildren<SpawnZone>())
                    {
                        CheckMobZone(zone, zone.name.Contains("Colosseum") ? arenaEntries : cityEntries);
                    }
                }
            }
        }

        // ---------- Player start ring ----------

        private static void AuditSpawnRing(List<Vector3> sources)
        {
            WorldLayout layout = Object.FindFirstObjectByType<WorldLayout>();
            if (layout == null)
            {
                Add("Spawn", "World", "no WorldLayout in the main scene", Vector3.zero);
                return;
            }

            for (int angle = 0; angle < 360; angle += 5)
            {
                if (!WorldLayout.TryGetSpawn(angle / 5, 72, 0f, out Vector3 position, out _))
                {
                    continue;
                }

                string name = "Start ring " + angle + " deg";
                Count("Player start");
                if (!PlacementRules.InPlayableRing(position))
                {
                    Add("Player start", name, "outside the playable ring", position);
                    continue;
                }

                if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                {
                    Add("Player start", name, "not on the NavMesh (nothing walkable within 2.5 m)", position);
                    continue;
                }

                if (!Complete(sources, hit.position))
                {
                    Add("Player start", name, "cut off from the rest of the island on foot", position);
                }

                if (Physics.CheckCapsule(position + Vector3.up * 0.6f, position + Vector3.up * 1.4f, 0.5f, ~0,
                        QueryTriggerInteraction.Ignore) && !IsOnlyTerrain(position))
                {
                    Add("Player start", name, "stands inside a solid object", position);
                }
            }
        }

        // ---------- Checks ----------

        private static void CheckStructure(string kind, Transform item, float minRadius, float maxRadius, float maxFloat,
            List<Vector3> sources, bool needsNavigation, bool useTerrainRules = true, Transform also = null)
        {
            Count(kind);
            Bounds b = BoundsOf(item);
            if (also != null)
            {
                b.Encapsulate(BoundsOf(also));
            }

            if (b.size == Vector3.zero)
            {
                Add(kind, item.name, "has no visible parts", item.position, Removable(kind, item));
                return;
            }

            // Horizontal limits, measured on every piece (a turned house's bounding box would overstate its reach).
            float farthest = 0f, nearest = float.MaxValue;
            foreach (Renderer piece in Solid(item))
            {
                Bounds pb = piece.bounds;
                for (int corner = 0; corner < 4; corner++)
                {
                    float x = (corner & 1) == 0 ? pb.min.x : pb.max.x, z = (corner & 2) == 0 ? pb.min.z : pb.max.z;
                    float r = new Vector2(x, z).magnitude;
                    farthest = Mathf.Max(farthest, r);
                    nearest = Mathf.Min(nearest, r);
                }
            }

            if (farthest > maxRadius)
            {
                Add(kind, item.name, $"reaches r={farthest:0} but the playable area ends at {maxRadius:0}", b.center, Removable(kind, item));
            }

            if (nearest < minRadius - 0.5f && kind != "City prop")
            {
                Add(kind, item.name, $"reaches in to r={nearest:0}, inside the {minRadius:0} m limit", b.center, Removable(kind, item));
            }

            // Ground: how high and how level it is under the footprint, and whether the structure floats or is buried.
            float low = float.MaxValue, high = float.MinValue, steepest = 0f;
            for (int ix = 0; ix <= 4; ix++)
            {
                for (int iz = 0; iz <= 4; iz++)
                {
                    Vector3 p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, ix / 4f), 0f, Mathf.Lerp(b.min.z, b.max.z, iz / 4f));
                    float h = IslandContentBuilder.Ground(p);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                    steepest = Mathf.Max(steepest, IslandContentBuilder.Slope(p));
                }
            }

            if (useTerrainRules && (low < PlacementRules.LowestGround || high > PlacementRules.HighestGround))
            {
                Add(kind, item.name, $"stands on ground {low:0} to {high:0} m (allowed {PlacementRules.LowestGround:0} to {PlacementRules.HighestGround:0})", b.center, Removable(kind, item));
            }

            if (kind == "Town building" || kind == "Sight" || kind == "Wild feature")
            {
                // Spread-out groups (a town wall, an orchard, an aqueduct): the ground under each piece is what matters.
                steepest = 0f;
                foreach (Renderer piece in Solid(item))
                {
                    if (piece.bounds.size.x * piece.bounds.size.z > 4f)
                    {
                        steepest = Mathf.Max(steepest, IslandContentBuilder.Slope(piece.bounds.center));
                    }
                }
            }

            if (steepest > PlacementRules.WalkableSlope - 5f && b.size.x * b.size.z > 40f)
            {
                Add(kind, item.name, $"stands on a {steepest:0} degree slope", b.center, Removable(kind, item));
            }

            // Floating: at least one piece must touch the ground it stands on (not just the lowest ground of the whole bounds).
            float lowestGap = float.MaxValue;
            foreach (Renderer piece in Solid(item))
            {
                Bounds pb = piece.bounds;
                float under = float.MaxValue;
                for (int ix = 0; ix <= 2; ix++)
                {
                    for (int iz = 0; iz <= 2; iz++)
                    {
                        Vector3 q = new Vector3(Mathf.Lerp(pb.min.x, pb.max.x, ix / 2f), 0f, Mathf.Lerp(pb.min.z, pb.max.z, iz / 2f));
                        under = Mathf.Min(under, IslandContentBuilder.Ground(q));
                    }
                }

                lowestGap = Mathf.Min(lowestGap, pb.min.y - under);
            }

            if (lowestGap > maxFloat + 0.01f && lowestGap < float.MaxValue)
            {
                Add(kind, item.name, $"floats: its lowest piece is {lowestGap:0.0} m above the ground under it", b.center, Removable(kind, item));
            }

            // Hanging walls: every piece that starts at the structure's base (walls, floors, plinths) must reach the
            // ground along its whole footprint, measured on the visible mesh in its own frame (a structure on a slope
            // used to pass because one uphill corner touched while the downhill walls hung in the air). Report only:
            // the fix belongs in the builder, so nothing is deleted for this.
            foreach (Renderer piece in Solid(item))
            {
                if (piece.bounds.min.y > b.min.y + 0.5f || piece.bounds.size.y < 0.25f && piece.bounds.size.x * piece.bounds.size.z < 1f)
                {
                    continue;
                }

                float hang = HangingGap(piece);
                if (hang > maxFloat + 0.01f)
                {
                    Add(kind, item.name, $"'{piece.name}' does not reach the ground: {hang:0.0} m gap under it", piece.bounds.center, null);
                }
            }

            float middle = IslandContentBuilder.Ground(b.center);
            if (b.max.y < middle - 0.5f)
            {
                Add(kind, item.name, $"is buried: its top is {middle - b.max.y:0.0} m below the ground", b.center, Removable(kind, item));
            }

            if (needsNavigation)
            {
                // The ground floor (or the ground, for open structures), not the middle of the bounds, which may be in mid-air.
                Vector3 floor = new Vector3(b.center.x, IslandContentBuilder.Ground(b.center) + 0.3f, b.center.z);
                bool isHouse = kind.EndsWith("house");
                if (isHouse)
                {
                    CheckReach(kind, item.name, floor, sources, 2f, Removable(kind, item));
                }
                else
                {
                    CheckReachBeside(kind, item.name, floor, Mathf.Max(b.extents.x, b.extents.z) + 1.5f, sources, Removable(kind, item));
                }
            }
        }

        private static void CheckTree(Transform tree, List<Vector3> sources)
        {
            Count("Tree");
            Vector3 p = tree.position;
            if (!PlacementRules.InPlayableRing(p, 2f))
            {
                Add("Tree", tree.name, $"outside the playable ring (r={new Vector2(p.x, p.z).magnitude:0})", p, tree);
                return;
            }

            float ground = IslandContentBuilder.Ground(p);
            if (Mathf.Abs(p.y - ground) > 0.6f)
            {
                Add("Tree", tree.name, $"is {p.y - ground:0.0} m off the ground", p, tree);
            }
        }

        private static void CheckChest(string kind, Transform chest, List<Vector3> sources)
        {
            Count(kind);
            Vector3 p = chest.position;
            if (!PlacementRules.InPlayableRing(p, 2f))
            {
                Add(kind, chest.name, "outside the playable ring", p, Removable(kind, chest));
            }

            // Standing on something solid, not hovering or sunk into it.
            RaycastHit hit = default;
            bool found = false;
            foreach (RaycastHit candidate in Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!candidate.transform.IsChildOf(chest) && (!found || candidate.point.y > hit.point.y))
                {
                    hit = candidate;
                    found = true;
                }
            }

            if (found)
            {
                float gap = p.y - hit.point.y;
                if (gap > 0.35f)
                {
                    Add(kind, chest.name, $"hovers {gap:0.0} m above the floor", p, Removable(kind, chest));
                }
                else if (gap < -0.4f)
                {
                    Add(kind, chest.name, $"is sunk {-gap:0.0} m into the floor", p, Removable(kind, chest));
                }
            }
            else
            {
                Add(kind, chest.name, "has no floor under it", p, Removable(kind, chest));
            }

            // Not stuck inside a wall: its middle must be free of solid colliders other than its own.
            Collider[] around = Physics.OverlapSphere(p + Vector3.up * 0.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider c in around)
            {
                if (!c.transform.IsChildOf(chest) && !(c is TerrainCollider))
                {
                    Add(kind, chest.name, $"is inside '{c.name}'", p, Removable(kind, chest));
                    break;
                }
            }

            CheckReachBeside(kind, chest.name, p, 1.4f, sources, Removable(kind, chest));
        }

        private static void CheckZoneSpot(string kind, Transform spot, List<Vector3> sources)
        {
            Count(kind);
            SpawnZone zone = spot.GetComponent<SpawnZone>();
            float radius = zone != null ? zone.Size.x * 0.5f : 10f;
            Vector3 p = spot.position;
            p.y = IslandContentBuilder.Ground(p);
            if (!PlacementRules.InPlayableRing(p, radius * 0.5f))
            {
                Add(kind, spot.name, $"zone (radius {radius:0}) sticks out past the playable ring", p);
            }

            CheckReach(kind, spot.name, p, sources, radius);
        }

        private static void CheckMobZone(SpawnZone zone, List<Vector3> sources)
        {
            Count("Mob zone");
            if (!zone.HasMobs)
            {
                return;
            }

            // Sample the zone the way the spawner does, and count the spots a mob could not walk out of.
            int bad = 0, total = 150, offLand = 0;
            for (int i = 0; i < total; i++)
            {
                if (!zone.TryRandomPoint(out Vector3 p))
                {
                    continue;
                }

                if (!PlacementRules.InPlayableRing(p))
                {
                    offLand++;
                }

                if (!Complete(sources, p))
                {
                    bad++;
                }
            }

            if (bad > 0 || offLand > 0)
            {
                Add("Mob zone", zone.name, $"{bad} of {total} spawn points are cut off on foot, {offLand} are past the playable ring", zone.transform.position);
            }
        }

        // The nearest walkable point must be close, and a complete path must lead there from where players arrive.
        private static bool _lastReachFailed;

        private static void CheckReach(string kind, string name, Vector3 where, List<Vector3> sources, float tolerance, Transform removable = null)
        {
            _lastReachFailed = true;
            if (!NavMesh.SamplePosition(where, out NavMeshHit hit, tolerance, NavMesh.AllAreas))
            {
                Add(kind, name, $"nothing walkable within {tolerance:0} m (not on the NavMesh)", where, removable);
                return;
            }

            if (!Complete(sources, hit.position))
            {
                Add(kind, name, $"cannot be reached on foot: the walkable ground at ({hit.position.x:0},{hit.position.y:0.0},{hit.position.z:0}) is not joined to where players arrive", where, removable);
                return;
            }

            _lastReachFailed = false;
        }

        // Reachable if the spot itself or any spot round it at `distance` (where a player would stand to use it) is.
        // The walkable surface nearest a chest or a plinth can be its own small top, which proves nothing.
        private static void CheckReachBeside(string kind, string name, Vector3 where, float distance, List<Vector3> sources, Transform removable)
        {
            for (int i = -1; i < 12; i++)
            {
                Vector3 p = i < 0 ? where : where + Quaternion.Euler(0f, i * 30f, 0f) * new Vector3(0f, 0f, distance);
                if (i >= 0)
                {
                    p.y = Mathf.Max(where.y, IslandContentBuilder.Ground(p)) + 0.3f;
                }

                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - p.y) < 1f && Complete(sources, hit.position))
                {
                    return;
                }
            }

            CheckReach(kind, name, where, sources, Mathf.Max(1.5f, distance + 4f), removable);
            if (!_lastReachFailed)
            {
                // The wide check found a joined surface but nothing round the spot itself is: still a problem.
                Add(kind, name, "nothing walkable and joined to the island right beside it", where, removable);
            }
        }

        // True when the point is on the part of the NavMesh that one of the arrival points is on: walkable all the way.
        // (Unity's own path query gives "partial" for long or crowded routes, so the mesh is split into connected
        // pieces instead, and a piece counts if an arrival point stands on it.)
        private static bool Complete(List<Vector3> sources, Vector3 target)
        {
            int piece = _nav.PieceAt(target, 1.5f);
            if (piece < 0)
            {
                return false;
            }

            foreach (Vector3 source in sources)
            {
                if (_nav.PieceAt(source, 6f) == piece)
                {
                    return true;
                }
            }

            return false;
        }

        // ---------- Helpers ----------

        // What may be deleted to fix a problem: houses, city props, farms, ruined towns, boulders and city chests.
        // Armories, civic buildings and the arena are reported but never removed.
        private static Transform Removable(string kind, Transform item)
        {
            switch (kind)
            {
                case "City house":
                case "City prop":
                case "City chest":
                case "Farm":
                case "Ruined Town":
                case "Boulder":
                case "Wild feature":
                    return item;
                default:
                    return null;
            }
        }

        private static bool IsOnlyTerrain(Vector3 position)
        {
            Collider[] hits = Physics.OverlapCapsule(position + Vector3.up * 0.6f, position + Vector3.up * 1.4f, 0.5f, ~0,
                QueryTriggerInteraction.Ignore);
            foreach (Collider c in hits)
            {
                if (!(c is TerrainCollider))
                {
                    return false;
                }
            }

            return true;
        }

        // The whole NavMesh cut into connected pieces, so "can I walk from there to here" is a lookup.
        private class NavGraph
        {
            private const float Cell = 8f;

            private readonly Vector3[] _vertices;
            private readonly int[] _indices;
            private readonly int[] _piece;
            private readonly Dictionary<Vector2Int, List<int>> _grid = new Dictionary<Vector2Int, List<int>>();

            public NavGraph()
            {
                NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
                _vertices = mesh.vertices;
                _indices = mesh.indices;

                // Vertices that sit within a few centimeters of each other are the same corner (tile borders).
                int[] parent = new int[_vertices.Length];
                for (int i = 0; i < parent.Length; i++)
                {
                    parent[i] = i;
                }

                Dictionary<Vector3Int, List<int>> corners = new Dictionary<Vector3Int, List<int>>();
                for (int i = 0; i < _vertices.Length; i++)
                {
                    Vector3Int key = new Vector3Int(Mathf.FloorToInt(_vertices[i].x * 10f),
                        Mathf.FloorToInt(_vertices[i].y * 10f), Mathf.FloorToInt(_vertices[i].z * 10f));
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                if (corners.TryGetValue(key + new Vector3Int(dx, dy, dz), out List<int> near))
                                {
                                    foreach (int j in near)
                                    {
                                        if ((_vertices[j] - _vertices[i]).sqrMagnitude < 0.0025f)
                                        {
                                            Union(parent, i, j);
                                        }
                                    }
                                }
                            }
                        }
                    }

                    if (!corners.TryGetValue(key, out List<int> list))
                    {
                        corners[key] = list = new List<int>();
                    }

                    list.Add(i);
                }

                for (int t = 0; t + 2 < _indices.Length; t += 3)
                {
                    Union(parent, _indices[t], _indices[t + 1]);
                    Union(parent, _indices[t], _indices[t + 2]);
                }

                _piece = new int[_vertices.Length];
                for (int i = 0; i < _piece.Length; i++)
                {
                    _piece[i] = Find(parent, i);
                }

                for (int t = 0; t + 2 < _indices.Length; t += 3)
                {
                    Vector3 a = _vertices[_indices[t]], b = _vertices[_indices[t + 1]], c = _vertices[_indices[t + 2]];
                    float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                    float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                    for (int cx = Mathf.FloorToInt(minX / Cell); cx <= Mathf.FloorToInt(maxX / Cell); cx++)
                    {
                        for (int cz = Mathf.FloorToInt(minZ / Cell); cz <= Mathf.FloorToInt(maxZ / Cell); cz++)
                        {
                            Vector2Int key = new Vector2Int(cx, cz);
                            if (!_grid.TryGetValue(key, out List<int> list))
                            {
                                _grid[key] = list = new List<int>();
                            }

                            list.Add(t);
                        }
                    }
                }
            }

            /// <summary>The connected piece of NavMesh under or nearest to a point (within the tolerance), or -1.</summary>
            public int PieceAt(Vector3 point, float tolerance)
            {
                if (!NavMesh.SamplePosition(point, out NavMeshHit hit, tolerance, NavMesh.AllAreas))
                {
                    return -1;
                }

                Vector3 p = hit.position;
                int best = -1;
                float bestError = float.MaxValue;
                Vector2Int key = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
                if (!_grid.TryGetValue(key, out List<int> triangles))
                {
                    return -1;
                }

                foreach (int t in triangles)
                {
                    Vector3 a = _vertices[_indices[t]], b = _vertices[_indices[t + 1]], c = _vertices[_indices[t + 2]];
                    float error = Mathf.Abs(HeightIn(a, b, c, p));
                    if (error < bestError)
                    {
                        bestError = error;
                        best = _piece[_indices[t]];
                    }
                }

                // The triangles sit a little off the walkable surface on slopes; when nothing is within 1.5 m, take
                // the nearest triangle that contains the point.
                return bestError < 8f ? best : -1;
            }

            // Vertical gap between a point and the triangle above or below it; huge if the point is outside.
            private static float HeightIn(Vector3 a, Vector3 b, Vector3 c, Vector3 p)
            {
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-6f)
                {
                    return float.MaxValue;
                }

                float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d;
                float v = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d;
                float w = 1f - u - v;
                const float slack = -0.02f;
                if (u < slack || v < slack || w < slack)
                {
                    return float.MaxValue;
                }

                return p.y - (u * a.y + v * b.y + w * c.y);
            }

            private static int Find(int[] parent, int x)
            {
                while (parent[x] != x)
                {
                    parent[x] = parent[parent[x]];
                    x = parent[x];
                }

                return x;
            }

            private static void Union(int[] parent, int a, int b)
            {
                int ra = Find(parent, a), rb = Find(parent, b);
                if (ra != rb)
                {
                    parent[rb] = ra;
                }
            }
        }

        private static Vector3 Mirror(Tunnel tunnel, Vector3 point)
        {
            Vector3 local = tunnel.transform.InverseTransformPoint(point);
            local.x = -local.x;
            return tunnel.transform.TransformPoint(local);
        }

        // The pieces of a structure that have a real shape: smoke, lines and other effects are left out (a particle
        // system's bounds sit at the world origin until it plays).
        /// <summary>The biggest gap between a piece's visible underside and the ground, over a 3 x 3 grid of its footprint.</summary>
        public static float HangingGap(Renderer piece)
        {
            Bounds local = piece.localBounds;
            Transform t = piece.transform;

            // The piece's own axis that points most up (a fallen column or a wheel is turned on its side).
            Vector3[] axes = { t.right, t.up, t.forward };
            int upAxis = 0;
            for (int i = 1; i < 3; i++)
            {
                if (Mathf.Abs(axes[i].y) > Mathf.Abs(axes[upAxis].y))
                {
                    upAxis = i;
                }
            }

            int a = (upAxis + 1) % 3, c = (upAxis + 2) % 3;
            bool downIsMin = axes[upAxis].y > 0f;
            float worst = 0f;
            for (int ia = 0; ia <= 2; ia++)
            {
                for (int ic = 0; ic <= 2; ic++)
                {
                    // Pull the samples 5 % in from the edges so a piece flush against a slope is not judged by a sliver.
                    Vector3 point = Vector3.zero;
                    point[a] = Mathf.Lerp(local.min[a], local.max[a], Mathf.Lerp(0.05f, 0.95f, ia / 2f));
                    point[c] = Mathf.Lerp(local.min[c], local.max[c], Mathf.Lerp(0.05f, 0.95f, ic / 2f));
                    point[upAxis] = downIsMin ? local.min[upAxis] : local.max[upAxis];
                    Vector3 world = t.TransformPoint(point);
                    worst = Mathf.Max(worst, world.y - IslandContentBuilder.Ground(world));
                }
            }

            return worst;
        }

        private static List<Renderer> Solid(Transform item)
        {
            List<Renderer> pieces = new List<Renderer>();
            foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>())
            {
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                {
                    pieces.Add(renderer);
                }
            }

            return pieces;
        }

        private static Bounds BoundsOf(Transform item)
        {
            Bounds bounds = default;
            bool first = true;
            foreach (Renderer renderer in Solid(item))
            {
                if (first)
                {
                    bounds = renderer.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            if (first)
            {
                foreach (Collider collider in item.GetComponentsInChildren<Collider>())
                {
                    if (first)
                    {
                        bounds = collider.bounds;
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(collider.bounds);
                    }
                }
            }

            return bounds;
        }

        private static float Flat(Vector3 v)
        {
            return new Vector2(v.x, v.z).magnitude;
        }

        private static void Count(string category)
        {
            Checked[category] = Checked.TryGetValue(category, out int n) ? n + 1 : 1;
        }

        private static void Add(string category, string name, string message, Vector3 position, Transform removable = null)
        {
            Issues.Add(new Issue { Category = category, Name = name, Message = message, Position = position, Removable = removable });
        }

        /// <summary>How many problems the last run found.</summary>
        public static int IssueCount => Issues.Count;

        private static string Report()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== World audit ===");
            foreach (KeyValuePair<string, int> kv in Checked)
            {
                int bad = Issues.FindAll(i => i.Category == kv.Key).Count;
                sb.AppendLine($"{kv.Key}: {kv.Value} checked, {bad} problems");
            }

            sb.AppendLine($"Total problems: {Issues.Count}");
            foreach (Issue issue in Issues)
            {
                sb.AppendLine($"[{issue.Category}] {issue.Name}: {issue.Message} @ ({issue.Position.x:0},{issue.Position.y:0},{issue.Position.z:0})");
            }

            // Also kept in a file, so a long report can be read in full.
            System.IO.File.WriteAllText("Logs/WorldAudit.txt", sb.ToString());
            return sb.ToString();
        }
    }
}
#endif
