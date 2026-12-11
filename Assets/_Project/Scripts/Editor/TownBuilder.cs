#if UNITY_EDITOR
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Loot;
using SurvivalGame.Magic;
using SurvivalGame.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Frame = SurvivalGame.EditorTools.CityBuilder.Frame;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// The four god towns of the Outskirts, one in each diagonal map section, each on its own levelled site
    /// (<see cref="IslandPlan"/>): Kaminos, the forge town of Hephaestus (north-east); Sitaria, Demeter's
    /// farming village (south-east); Phoibeion, Apollo's sanctuary on the mountain (south-west); and Triodos,
    /// Hermes' market town where three roads meet (north-west). Each has a landmark you can see from afar, a
    /// <see cref="ShrineSpot"/> for the god's future challenge, and chests with the better town loot table.
    /// Every building is its own child object, so the world audit can check each one.
    /// </summary>
    internal static class TownBuilder
    {
        private const string Prefabs = "Assets/_Project/Prefabs/";
        private const string TownLootPath = "Assets/_Project/Data/Loot/TownChestLoot.asset";

        private static Material _mudbrick, _thatch, _crop, _fieldWall, _limestone, _marble, _embers, _soot, _iron,
            _water, _gold, _laurel, _hay, _bronze;

        private static readonly List<(Frame spot, string town)> Chests = new List<(Frame, string)>();

        /// <summary>Builds all four towns under a "Towns" root and returns the material patches they add.</summary>
        public static List<(string, SpawnZone)> Build(Scene scene, Transform patches)
        {
            CityBuilder.LoadMaterials();
            _mudbrick = IslandContentBuilder.Mat("Barn", new Color(0.5f, 0.37f, 0.24f));
            _thatch = IslandContentBuilder.Mat("Thatch", new Color(0.62f, 0.52f, 0.3f));
            _crop = IslandContentBuilder.Mat("Crop", new Color(0.45f, 0.55f, 0.25f));
            _fieldWall = IslandContentBuilder.Mat("Fence", new Color(0.62f, 0.58f, 0.5f));
            _limestone = IslandContentBuilder.Mat("Limestone", new Color(0.78f, 0.74f, 0.64f));
            _marble = IslandContentBuilder.Mat("Marble", new Color(0.86f, 0.83f, 0.76f));
            _soot = IslandContentBuilder.Mat("Soot", new Color(0.22f, 0.2f, 0.19f));
            _iron = IslandContentBuilder.Mat("Iron", new Color(0.3f, 0.31f, 0.33f));
            _water = IslandContentBuilder.Mat("Water", new Color(0.2f, 0.42f, 0.58f));
            _laurel = IslandContentBuilder.Mat("Laurel", new Color(0.24f, 0.4f, 0.22f));
            _hay = IslandContentBuilder.Mat("Hay", new Color(0.82f, 0.7f, 0.38f));
            _bronze = IslandContentBuilder.Mat("Bronze", new Color(0.55f, 0.4f, 0.2f));
            _embers = Glow("Embers", new Color(1f, 0.42f, 0.1f), 4f);
            _gold = Glow("SunGold", new Color(1f, 0.78f, 0.25f), 1.6f);
            Chests.Clear();

            GameObject root = new GameObject("Towns");
            List<(string, SpawnZone)> spots = new List<(string, SpawnZone)>();

            Forge(Town(root, IslandPlan.Forge, "Kaminos", "The forge town of Hephaestus"));
            spots.AddRange(TownPatch(patches, IslandPlan.Forge, "MetalScrap", "MetalScrap", "MetalScrap", "Wood"));
            Farm(Town(root, IslandPlan.Farm, "Sitaria", "Demeter's farming village"));
            spots.AddRange(TownPatch(patches, IslandPlan.Farm, "Herb", "Herb", "String", "Feather"));
            Sanctuary(Town(root, IslandPlan.Sanctuary, "Phoibeion", "Apollo's sanctuary on the mountain"));
            spots.AddRange(TownPatch(patches, IslandPlan.Sanctuary, "Herb", "Feather", "Feather"));
            Crossroads(Town(root, IslandPlan.Crossroads, "Triodos", "Where three roads meet: Hermes' market town"));
            spots.AddRange(TownPatch(patches, IslandPlan.Crossroads, "String", "MetalScrap", "Feather"));

            PlaceChests(scene, root.transform);
            NoNavigationOnTops(root.transform);
            foreach (IslandPlan.Site site in IslandPlan.Sites)
            {
                if (site.Radius > IslandBuilder.CityRadius)
                {
                    // Nothing else is built on a town's ground.
                    IslandContentBuilder.Taken.Add(new Vector4(site.Center.x, site.Center.z, site.Flat + 8f, 0f));
                }
            }

            return spots;
        }

        // A town's root object and its frame (x across, z outward from the city), standing on the levelled ground.
        private static (Transform root, Frame frame) Town(GameObject towns, string key, string name, string subtitle)
        {
            IslandPlan.Site site = IslandPlan.Get(key);
            Vector3 c = site.Center;
            c.y = IslandContentBuilder.Ground(c);
            GameObject town = new GameObject(name);
            town.transform.SetParent(towns.transform);
            CityDistricts.AddLandmark(town.transform, c, name, subtitle, LandmarkKind.Town, site.Flat + 12f);
            return (town.transform, new Frame { Origin = c, Yaw = site.Angle });
        }

        private static Transform Building(Transform town, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(town);
            return go.transform;
        }

        private static void Shrine(Transform town, Vector3 at, God god, float radius)
        {
            GameObject go = new GameObject($"Shrine Spot ({god})");
            go.transform.SetParent(town);
            go.transform.position = at;
            go.AddComponent<ShrineSpot>().Setup(god, radius);
        }

        private static Vector3 At(Frame f, float localAngle, float radius)
        {
            return f.Origin + Quaternion.Euler(0f, f.Yaw + localAngle, 0f) * new Vector3(0f, 0f, radius);
        }

        private static void Chest(Frame spot, string town)
        {
            Chests.Add((spot, town));
        }

        // ---------- Kaminos, the forge town (Hephaestus) ----------

        private static void Forge((Transform root, Frame f) town)
        {
            Transform t = town.root;
            Frame f = town.f;

            // The plaza with the anvil altar: where Hephaestus' challenge will be held.
            Transform plaza = Building(t, "Forge Plaza");
            IslandContentBuilder.Grounded(plaza, "Plaza Paving", f.Origin, f.Yaw, new Vector3(20f, 0.12f, 20f), _soot, 0.3f);
            CityBuilder.Local(plaza, f, "Anvil Altar Base", new Vector3(0f, 0.5f, 0f), new Vector3(2.4f, 1f, 1.6f), _limestone);
            CityBuilder.Local(plaza, f, "Anvil Altar", new Vector3(0f, 1.25f, 0f), new Vector3(1.8f, 0.5f, 0.8f), _iron);
            CityBuilder.Local(plaza, f, "Altar Coals", new Vector3(0f, 0.1f, -1.6f), new Vector3(1.4f, 0.2f, 0.8f), _embers);
            Shrine(t, f.Origin, God.Hephaestus, 8f);

            // The Great Forge: a tall stone hall open to the plaza, its huge chimney smoking over the town.
            Transform hall = Building(t, "Great Forge");
            Frame g = new Frame { Origin = f.Point(0f, 0f, 19f), Yaw = f.Yaw };
            float hallFloor = Shed(hall, g, 18f, 13f, 8f, _soot, _iron);
            CityBuilder.Local(hall, g, "Great Hearth", new Vector3(0f, 1f, 4.6f), new Vector3(8f, 2f, 2.4f), _embers);
            CityBuilder.Local(hall, g, "Great Chimney", new Vector3(0f, 13f, 5.6f), new Vector3(4.6f, 26f, 4.4f), _soot);
            CityBuilder.Local(hall, g, "Bellows", new Vector3(-5.5f, 0.7f, 3.8f), new Vector3(2f, 1.4f, 1.6f), CityBuilder._wood);
            Anvil(hall, g, new Vector3(-3f, 0f, -1f));
            Anvil(hall, g, new Vector3(3.5f, 0f, 0f));
            Smoke(hall, g.Point(0f, 26.5f, 5.6f), 2.2f);
            Light(hall, g.Point(0f, 3f, 2.5f), new Color(1f, 0.55f, 0.2f), 22f, 3f);
            Chest(new Frame { Origin = OnFloor(g.Point(5.5f, 0f, 3.2f), hallFloor), Yaw = g.Yaw + 180f }, "Kaminos");

            // Six smithies round the plaza, each with its own hearth, chimney and anvil.
            float[] angles = { 62f, 108f, 148f, 212f, 252f, 298f };
            for (int i = 0; i < angles.Length; i++)
            {
                Transform smithy = Building(t, "Smithy " + (i + 1));
                Frame s = new Frame { Origin = At(f, angles[i], 27f), Yaw = f.Yaw + angles[i] };
                s.Origin.y = IslandContentBuilder.Ground(s.Origin);
                float smithyFloor = Shed(smithy, s, 9f, 7f, 4.2f, _limestone, CityBuilder._terracotta);
                CityBuilder.Local(smithy, s, "Hearth", new Vector3(2.2f, 0.8f, 2.2f), new Vector3(3f, 1.2f, 1.8f), _embers);
                CityBuilder.Local(smithy, s, "Chimney", new Vector3(2.2f, 5.2f, 2.8f), new Vector3(1.4f, 10.4f, 1.4f), _soot);
                Smoke(smithy, s.Point(2.2f, 10.6f, 2.8f), 0.9f);
                Anvil(smithy, s, new Vector3(-1.5f, 0.2f, -0.6f));
                CityBuilder.Local(smithy, s, "Quench Trough", new Vector3(-3.3f, 0.6f, 1.5f), new Vector3(0.9f, 0.8f, 2.4f), CityBuilder._wood);
                CityBuilder.Local(smithy, s, "Quench Water", new Vector3(-3.3f, 1.02f, 1.5f), new Vector3(0.7f, 0.05f, 2.2f), _water);
                if (i % 2 == 0)
                {
                    Chest(new Frame { Origin = OnFloor(s.Point(-1.2f, 0f, 2.3f), smithyFloor), Yaw = s.Yaw + 180f }, "Kaminos");
                }

                // Bars of iron stacked outside.
                CityBuilder.Local(smithy, s, "Iron Bars", new Vector3(4.2f, 0.3f, -4.4f), new Vector3(1.6f, 0.6f, 0.8f), _iron);
            }

            // A low wall round the town with three ways in, slag heaps and ore carts outside it.
            Transform wall = Building(t, "Forge Town Wall");
            for (float a = 0f; a < 360f; a += 11f)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < 14f || Mathf.Abs(Mathf.DeltaAngle(a, 80f)) < 9f || Mathf.Abs(Mathf.DeltaAngle(a, 280f)) < 9f)
                {
                    continue;
                }

                IslandContentBuilder.Grounded(wall, "Town Wall", At(f, a, 41f), f.Yaw + a + 90f, new Vector3(7.6f, 1.7f, 0.8f), _limestone, 0.5f);
            }

            Transform yard = Building(t, "Slag Yard");
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = At(f, 110f + i * 34f + Random.Range(-6f, 6f), 47f + Random.Range(-2f, 2f));
                Mound(yard, p, Random.Range(4f, 7f), Random.Range(1.8f, 3f), _soot);
            }

            CityBuilder.Cart(yard, At(f, 200f, 36f), f.Yaw + 30f);
            CityBuilder.Cart(yard, At(f, 330f, 34f), f.Yaw - 40f);
        }

        // ---------- Sitaria, the farming village (Demeter) ----------

        private static void Farm((Transform root, Frame f) town)
        {
            Transform t = town.root;
            Frame f = town.f;

            // The round threshing floor on the village green: Demeter's altar, sheaves of grain.
            Transform floor = Building(t, "Threshing Floor");
            CityDistricts.Disc(floor, "Threshing Stones", f.Origin + Vector3.up * 0.06f, 15f, 0.12f, _limestone, false);
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f;
                if (i % 4 == 2)
                {
                    continue;
                }

                IslandContentBuilder.Grounded(floor, "Kerb", At(f, a, 7.8f), f.Yaw + a + 90f, new Vector3(3f, 0.45f, 0.5f), _fieldWall, 0.3f);
            }

            CityBuilder.Local(floor, f, "Demeter's Altar", new Vector3(0f, 0.55f, 0f), new Vector3(1.6f, 1.1f, 1.6f), _limestone);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = At(f, 45f + i * 90f, 1.7f);
                Sheaf(floor, p);
            }

            Shrine(t, f.Origin, God.Demeter, 8f);

            // The Great Granary, two floors under thatch, with three tall round silos: seen from far off.
            Transform granary = Building(t, "Great Granary");
            Chest(CityBuilder.House(granary, f.Point(0f, 0f, 26f), f.Yaw, 14f, 11f, 2, _mudbrick), "Sitaria");
            for (int i = -1; i <= 1; i++)
            {
                Vector3 p = f.Point(i * 6.2f, 0f, 38f);
                Cylinder(granary, "Silo", p, 5f, 12f, _mudbrick);
                Cylinder(granary, "Silo Cap", p + Vector3.up * 12.2f, 5.6f, 0.8f, _thatch);
            }

            // Mudbrick cottages round the green, doors toward the threshing floor.
            float[] angles = { 52f, 96f, 140f, 220f, 264f, 308f };
            for (int i = 0; i < angles.Length; i++)
            {
                Transform cottage = Building(t, "Cottage " + (i + 1));
                Frame spot = CityBuilder.House(cottage, At(f, angles[i], 26f), f.Yaw + angles[i], Random.Range(8f, 10f), 8f, 1, _mudbrick);
                if (i % 3 == 0)
                {
                    Chest(spot, "Sitaria");
                }
            }

            // A well, haystacks and an animal pen.
            Transform yard = Building(t, "Village Yard");
            Cylinder(yard, "Well", f.Point(-12f, 0f, -12f), 2.4f, 1f, _fieldWall);
            CityBuilder.Local(yard, f, "Well Water", new Vector3(-12f, 1.02f, -12f), new Vector3(1.4f, 0.05f, 1.4f), _water);
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = f.Point(12f + (i % 3) * 3f, 0f, 35f + (i / 3) * 3f);
                Cylinder(yard, "Haystack", p, 2.4f, 1.8f, _hay);
            }

            Transform pen = Building(t, "Animal Pen");
            Frame penFrame = new Frame { Origin = At(f, 180f + 32f, 37f), Yaw = f.Yaw + 30f };
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float sign = side % 2 == 0 ? 1f : -1f;
                Vector3 local = alongX ? new Vector3(0f, 0f, sign * 5f) : new Vector3(sign * 6f, 0f, 0f);
                float length = alongX ? 12f : 10f;
                if (side == 1)
                {
                    // Gate gap.
                    length = 8f;
                    local.x = 2f;
                }

                IslandContentBuilder.Grounded(pen, "Pen Fence", penFrame.Point(local.x, 0f, local.z), penFrame.Yaw + (alongX ? 0f : 90f),
                    new Vector3(length, 1.1f, 0.25f), CityBuilder._wood, 0.3f);
            }

            // The old orchard, south-west of the green: rows of gnarled fruit trees inside a drystone wall, some long dead.
            Transform orchard = Building(t, "Old Orchard");
            Frame o = new Frame { Origin = f.Point(-48f, 0f, -22f), Yaw = f.Yaw };
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 5; col++)
                {
                    if (Random.value < 0.12f)
                    {
                        continue;
                    }

                    Vector3 p = o.Point(-12f + col * 6f + Random.Range(-0.6f, 0.6f), 0f, -9f + row * 6f + Random.Range(-0.6f, 0.6f));
                    Tree(orchard, p, Random.Range(1.6f, 2.4f), Random.value < 0.15f ? 0f : Random.Range(3.2f, 4.2f), CityBuilder._olive);
                }
            }

            for (float x = -15f; x < 15f; x += 5f)
            {
                IslandContentBuilder.Grounded(orchard, "Orchard Wall", o.Point(x + 2.5f, 0f, -13f), o.Yaw, new Vector3(5f, 0.9f, 0.6f), _fieldWall, 0.4f);
                if (Mathf.Abs(x + 2.5f) > 4f)
                {
                    IslandContentBuilder.Grounded(orchard, "Orchard Wall", o.Point(x + 2.5f, 0f, 13f), o.Yaw, new Vector3(5f, 0.9f, 0.6f), _fieldWall, 0.4f);
                }
            }

            // Terraced fields on the slope beyond the village: raised beds that step up the hill, crops on top.
            Transform terraces = Building(t, "Terraced Fields");
            Vector3 fields = f.Point(64f, 0f, 8f), grove = o.Origin;
            IslandContentBuilder.Taken.Add(new Vector4(fields.x, fields.z, 20f, 0f));
            IslandContentBuilder.Taken.Add(new Vector4(grove.x, grove.z, 18f, 0f));
            for (int row = 0; row < 4; row++)
            {
                for (int col = -1; col <= 1; col++)
                {
                    // On the gentle hillside east of the village, each bed a step above the last.
                    Vector3 p = f.Point(56f + row * 5.5f, 0f, -6f + col * 14f);
                    GameObject bed = IslandContentBuilder.Grounded(terraces, "Terrace", p, f.Yaw + 90f, new Vector3(12.5f, 0.6f, 4.2f), _fieldWall, 0.3f);
                    float top = bed.GetComponent<Renderer>().bounds.max.y;
                    GameObject crops = TrialWorldBuilder.Cube(terraces, "Terrace Crops", new Vector3(p.x, top + 0.2f, p.z), new Vector3(11.5f, 0.4f, 3.2f), _crop);
                    crops.transform.rotation = Quaternion.Euler(0f, f.Yaw + 90f, 0f);
                    Object.DestroyImmediate(crops.GetComponent<Collider>());
                }
            }
        }

        // ---------- Phoibeion, the hilltop sanctuary (Apollo) ----------

        private static void Sanctuary((Transform root, Frame f) town)
        {
            Transform t = town.root;
            Frame f = town.f;

            // Where the two sacred ways arrive, so the terrace wall leaves them open.
            List<float> ways = new List<float>();
            foreach ((string name, Vector3[] points) road in IslandPlan.Roads())
            {
                if (road.name == "Sacred Way")
                {
                    Vector3 d = road.points[0] - f.Origin;
                    ways.Add(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - f.Yaw);
                }
            }

            // The sun temple: a round colonnade on a stepped platform, a golden sun inside.
            Transform temple = Building(t, "Sun Temple");
            Frame c = new Frame { Origin = f.Point(0f, 0f, 3f), Yaw = f.Yaw };
            for (int step = 0; step < 3; step++)
            {
                IslandContentBuilder.Grounded(temple, "Temple Step", c.Origin, c.Yaw, new Vector3(19f - step * 1.6f, 0.4f + step * 0.4f, 19f - step * 1.6f), _marble, 1.5f);
            }

            float floorY = IslandContentBuilder.GroundTop(c.Origin, c.Yaw, new Vector2(8f, 8f)) + 1.2f;
            for (int i = 0; i < 14; i++)
            {
                Vector3 foot = c.Origin + Quaternion.Euler(0f, i * (360f / 14f), 0f) * new Vector3(0f, 0f, 7f);
                CityBuilder.Column(temple, foot, 6.5f, 1f, _marble, floorY);
            }

            CityDistricts.Disc(temple, "Temple Roof", new Vector3(c.Origin.x, floorY + 6.8f, c.Origin.z), 17f, 0.7f, _marble, false);
            Frame top = new Frame { Origin = new Vector3(c.Origin.x, floorY, c.Origin.z), Yaw = c.Yaw };
            CityBuilder.Local(temple, top, "Sun Altar", new Vector3(0f, 0.6f, 1.5f), new Vector3(1.6f, 1.2f, 1.2f), _marble);
            GameObject sun = CityDistricts.Disc(temple, "Golden Sun", top.Point(0f, 3.2f, 1.5f), 3.2f, 0.3f, _gold, false);
            sun.transform.rotation = Quaternion.Euler(0f, c.Yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
            Chest(new Frame { Origin = top.Point(-3f, 0f, -1.5f), Yaw = c.Yaw + 180f }, "Phoibeion");

            // The forecourt altar in front of the temple: where Apollo's challenge will be held.
            Transform court = Building(t, "Sun Court");
            Vector3 courtSpot = f.Point(0f, 0f, -15f);
            courtSpot.y = IslandContentBuilder.Ground(courtSpot);
            IslandContentBuilder.Grounded(court, "Court Paving", courtSpot, f.Yaw, new Vector3(16f, 0.12f, 10f), _marble, 0.3f);
            IslandContentBuilder.Grounded(court, "Court Altar", courtSpot, f.Yaw, new Vector3(2.2f, 1.1f, 1.4f), _marble, 0.3f);
            Cylinder(court, "Bronze Tripod", courtSpot + Quaternion.Euler(0f, f.Yaw, 0f) * new Vector3(2.4f, 0f, 0f), 0.9f, 1.8f, _bronze);
            Shrine(t, courtSpot, God.Apollo, 7f);

            // The Sun Column: a tall column behind the temple with a golden disc on top, seen across the island.
            Transform column = Building(t, "Sun Column");
            Vector3 foot2 = f.Point(0f, 0f, 21f);
            GameObject plinth = IslandContentBuilder.Grounded(column, "Column Plinth", foot2, f.Yaw, new Vector3(4.5f, 2.5f, 4.5f), _marble, 0.6f);
            float plinthTop = plinth.GetComponent<Renderer>().bounds.max.y;
            CityBuilder.Column(column, foot2, 20f, 1.8f, _marble, plinthTop);
            GameObject disc = CityDistricts.Disc(column, "Sun Disc", new Vector3(foot2.x, plinthTop + 23.5f, foot2.z), 6.5f, 0.4f, _gold, false);
            disc.transform.rotation = Quaternion.Euler(0f, f.Yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);

            // Two treasuries facing the court, each with a chest inside.
            for (int side = -1; side <= 1; side += 2)
            {
                Transform treasury = Building(t, side < 0 ? "West Treasury" : "East Treasury");
                Chest(CityBuilder.House(treasury, f.Point(side * 17f, 0f, -3f), f.Yaw + side * 90f, 7f, 9f, 1, _marble), "Phoibeion");
            }

            // A viewing terrace: a broken balustrade round the edge, open where the sacred ways climb in.
            Transform terrace = Building(t, "Viewing Terrace");
            for (float a = 0f; a < 360f; a += 10f)
            {
                bool open = Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < 18f;
                foreach (float way in ways)
                {
                    open |= Mathf.Abs(Mathf.DeltaAngle(a, way)) < 18f;
                }

                if (open || Random.value < 0.15f)
                {
                    continue;
                }

                IslandContentBuilder.Grounded(terrace, "Balustrade", At(f, a, 30f), f.Yaw + a + 90f, new Vector3(4.8f, 1f, 0.5f), _marble, 0.4f);
            }

            // Laurel, Apollo's tree.
            Transform grove = Building(t, "Laurel Grove");
            foreach (Vector2 p in new[] { new Vector2(-11f, 14f), new Vector2(11f, 14f), new Vector2(-24f, 6f), new Vector2(24f, 4f), new Vector2(-8f, -24f), new Vector2(8f, -24f) })
            {
                Tree(grove, f.Point(p.x, 0f, p.y), 1.8f, 3.4f, _laurel);
            }
        }

        // ---------- Triodos, the crossroads market town (Hermes) ----------

        private static void Crossroads((Transform root, Frame f) town)
        {
            Transform t = town.root;
            Frame f = town.f;

            // The herm at the meeting of the three roads: Hermes' shrine and his challenge spot.
            Transform herm = Building(t, "Herm Shrine");
            IslandContentBuilder.Grounded(herm, "Herm Step", f.Origin, f.Yaw, new Vector3(3.4f, 0.35f, 3.4f), _limestone, 0.3f);
            IslandContentBuilder.Grounded(herm, "Herm Pillar", f.Origin, f.Yaw, new Vector3(0.8f, 2.6f, 0.8f), _marble, 0.3f);
            float pillarTop = IslandContentBuilder.GroundTop(f.Origin, f.Yaw, new Vector2(0.4f, 0.4f)) + 2.6f;
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Herm Head";
            head.transform.SetParent(herm);
            head.transform.position = new Vector3(f.Origin.x, pillarTop + 0.4f, f.Origin.z);
            head.transform.localScale = new Vector3(0.7f, 0.8f, 0.7f);
            head.GetComponent<Renderer>().sharedMaterial = _marble;
            for (int i = 0; i < 4; i++)
            {
                CityBuilder.Amphorae(herm, At(f, 45f + i * 90f, 2.6f), 1);
            }

            Shrine(t, f.Origin, God.Hermes, 7f);

            // The waymarker: a tall pillar with a sign for each road and a winged bronze crown.
            Transform marker = Building(t, "Waymarker");
            Vector3 m = f.Point(9f, 0f, 9f);
            GameObject pillar = IslandContentBuilder.Grounded(marker, "Waymarker Pillar", m, f.Yaw, new Vector3(1.6f, 14f, 1.6f), _limestone, 0.6f);
            float markerTop = pillar.GetComponent<Renderer>().bounds.max.y;
            Frame mf = new Frame { Origin = new Vector3(m.x, markerTop, m.z), Yaw = f.Yaw };
            CityBuilder.Local(marker, mf, "Sign West", new Vector3(-1.9f, -3.2f, 0f), new Vector3(2.6f, 0.6f, 0.15f), CityBuilder._wood);
            CityBuilder.Local(marker, mf, "Sign East", new Vector3(1.9f, -4.2f, 0f), new Vector3(2.6f, 0.6f, 0.15f), CityBuilder._wood);
            CityBuilder.Local(marker, mf, "Sign Coast", new Vector3(0f, -5.2f, 1.9f), new Vector3(0.15f, 0.6f, 2.6f), CityBuilder._wood);
            Cylinder(marker, "Bronze Crown", new Vector3(m.x, markerTop, m.z), 2f, 0.6f, _bronze);
            CityBuilder.Local(marker, mf, "Wing Left", new Vector3(-1.4f, 1f, 0f), new Vector3(1.8f, 0.9f, 0.12f), _bronze).transform.Rotate(0f, 0f, 25f, Space.Self);
            CityBuilder.Local(marker, mf, "Wing Right", new Vector3(1.4f, 1f, 0f), new Vector3(1.8f, 0.9f, 0.12f), _bronze).transform.Rotate(0f, 0f, -25f, Space.Self);

            // Stalls along the ring road (local x) and the coast road (local +z), facing the road.
            Transform stalls = Building(t, "Market Stalls");
            for (float x = 14f; x <= 38f; x += 8f)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Stall(stalls, f.Point(-x, 0f, side * 8f), f.Yaw + (side > 0f ? 0f : 180f));
                    if (side < 0f || x > 16f)
                    {
                        Stall(stalls, f.Point(x, 0f, side * 8f), f.Yaw + (side > 0f ? 0f : 180f));
                    }
                }
            }

            for (float z = 18f; z <= 34f; z += 8f)
            {
                Stall(stalls, f.Point(-8f, 0f, z), f.Yaw + 90f);
                Stall(stalls, f.Point(8f, 0f, z + 4f), f.Yaw - 90f);
            }

            Chest(new Frame { Origin = Ground(f.Point(-22f, 0f, 11.5f)), Yaw = f.Yaw + 180f }, "Triodos");

            // The messenger's waystation: an inn and a stable round a walled yard, on the city side of the road.
            Transform inn = Building(t, "Waystation Inn");
            Chest(CityBuilder.House(inn, f.Point(0f, 0f, -34f), f.Yaw + 180f, 16f, 9f, 2, CityBuilder._ochre), "Triodos");
            Transform stable = Building(t, "Waystation Stable");
            Frame s = new Frame { Origin = Ground(f.Point(-15f, 0f, -26f)), Yaw = f.Yaw - 90f };
            float stableFloor = Shed(stable, s, 12f, 6f, 3.6f, CityBuilder._wood, _thatch);
            for (int i = 0; i < 3; i++)
            {
                Cylinder(stable, "Hay Bale", s.Point(-3.5f + i * 3.2f, 0f, 1.6f), 1.4f, 1f, _hay);
            }

            CityBuilder.Local(stable, s, "Water Trough", new Vector3(0f, 0.4f, -2.2f), new Vector3(5f, 0.8f, 0.8f), CityBuilder._wood);
            Chest(new Frame { Origin = OnFloor(s.Point(4.6f, 0f, 1.2f), stableFloor), Yaw = s.Yaw + 180f }, "Triodos");
            Transform yard = Building(t, "Waystation Yard");
            for (float z = -22f; z > -44f; z -= 5f)
            {
                IslandContentBuilder.Grounded(yard, "Yard Wall", f.Point(-21f, 0f, z - 2.5f), f.Yaw + 90f, new Vector3(5f, 1.8f, 0.6f), _limestone, 0.4f);
                IslandContentBuilder.Grounded(yard, "Yard Wall", f.Point(21f, 0f, z - 2.5f), f.Yaw + 90f, new Vector3(5f, 1.8f, 0.6f), _limestone, 0.4f);
            }

            Cylinder(yard, "Yard Well", f.Point(11f, 0f, -27f), 2.2f, 1f, _fieldWall);
            CityBuilder.Cart(yard, f.Point(6f, 0f, -22f), f.Yaw + 70f);
            CityBuilder.Cart(yard, f.Point(28f, 0f, 16f), f.Yaw - 20f);
        }

        // ---------- Pieces ----------

        private static Vector3 OnFloor(Vector3 p, float floorY)
        {
            p.y = floorY;
            return p;
        }

        /// <summary>
        /// Roofs and other tops nobody can climb to are left out of the navigation, so no mob or loot is ever put
        /// on them (a large flat roof would otherwise be a walkable island of its own).
        /// </summary>
        internal static void NoNavigationOnTops(Transform root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if ((t.name == "Roof" || t.name == "Stoa Roof" || t.name == "Temple Roof" || t.name == "Channel" || t.name == "Grotto Roof") &&
                    t.GetComponent<Unity.AI.Navigation.NavMeshModifier>() == null)
                {
                    TrialWorldBuilder.IgnoreForNav(t.gameObject);
                }
            }
        }

        private static Vector3 Ground(Vector3 p)
        {
            p.y = IslandContentBuilder.Ground(p);
            return p;
        }

        /// <summary>An open-fronted building: back and side walls, a roof, the front (-z) open. Floor at the frame.</summary>
        internal static float Shed(Transform parent, Frame f, float w, float d, float h, Material walls, Material roof)
        {
            IslandContentBuilder.Grounded(parent, "Floor", f.Origin, f.Yaw, new Vector3(w + 0.6f, 0.2f, d + 0.6f), CityBuilder._stone, 1.5f);
            float floorY = IslandContentBuilder.GroundTop(f.Origin, f.Yaw, new Vector2((w + 0.6f) * 0.5f, (d + 0.6f) * 0.5f)) + 0.2f;
            Frame top = new Frame { Origin = new Vector3(f.Origin.x, floorY, f.Origin.z), Yaw = f.Yaw };
            CityBuilder.Local(parent, top, "Back Wall", new Vector3(0f, h * 0.5f, d * 0.5f - 0.25f), new Vector3(w, h, 0.5f), walls);
            CityBuilder.Local(parent, top, "Side Wall", new Vector3(-w * 0.5f + 0.25f, h * 0.5f, 0f), new Vector3(0.5f, h, d), walls);
            CityBuilder.Local(parent, top, "Side Wall", new Vector3(w * 0.5f - 0.25f, h * 0.5f, 0f), new Vector3(0.5f, h, d), walls);
            CityBuilder.Local(parent, top, "Roof", new Vector3(0f, h + 0.2f, 0f), new Vector3(w + 0.8f, 0.4f, d + 0.8f), roof);
            return floorY;
        }

        private static void Anvil(Transform parent, Frame f, Vector3 local)
        {
            float y = IslandContentBuilder.Ground(f.Point(local.x, 0f, local.z)) - f.Origin.y + 0.2f;
            CityBuilder.Local(parent, f, "Anvil Block", new Vector3(local.x, y + 0.4f, local.z), new Vector3(0.6f, 0.8f, 0.6f), CityBuilder._wood);
            CityBuilder.Local(parent, f, "Anvil", new Vector3(local.x, y + 0.95f, local.z), new Vector3(1.2f, 0.3f, 0.5f), _iron);
        }

        /// <summary>An upright cylinder standing on the ground at `foot` (its capsule collider swapped for a box).</summary>
        internal static GameObject Cylinder(Transform parent, string name, Vector3 foot, float diameter, float height, Material material)
        {
            float low = IslandContentBuilder.GroundBottom(foot, 0f, new Vector2(diameter * 0.5f, diameter * 0.5f)) - 0.2f;
            float ground = Mathf.Max(foot.y, IslandContentBuilder.GroundTop(foot, 0f, new Vector2(diameter * 0.4f, diameter * 0.4f)));
            float topY = ground + height;
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.name = name;
            c.transform.SetParent(parent);
            c.transform.position = new Vector3(foot.x, (low + topY) * 0.5f, foot.z);
            c.transform.localScale = new Vector3(diameter, (topY - low) * 0.5f, diameter);
            c.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(c.GetComponent<Collider>());
            BoxCollider box = c.AddComponent<BoxCollider>();
            box.size = new Vector3(0.75f, 2f, 0.75f);
            return c;
        }

        /// <summary>A tree: trunk and a round crown (crown 0 = a dead tree, a bare leaning trunk).</summary>
        internal static void Tree(Transform parent, Vector3 p, float trunkHeight, float crown, Material leaves)
        {
            float ground = IslandContentBuilder.Ground(p);
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = crown > 0f ? "Trunk" : "Dead Tree";
            trunk.transform.SetParent(parent);
            trunk.transform.position = new Vector3(p.x, ground + trunkHeight * 0.5f - 0.2f, p.z);
            trunk.transform.localScale = new Vector3(0.45f, trunkHeight * 0.5f + 0.1f, 0.45f);
            if (crown <= 0f)
            {
                trunk.transform.rotation = Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(0f, 360f), Random.Range(-14f, 14f));
            }

            trunk.GetComponent<Renderer>().sharedMaterial = CityBuilder._wood;
            if (crown > 0f)
            {
                GameObject top = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                top.name = "Crown";
                top.transform.SetParent(parent);
                top.transform.position = new Vector3(p.x, ground + trunkHeight + crown * 0.3f, p.z);
                top.transform.localScale = new Vector3(crown, crown * 0.75f, crown);
                top.GetComponent<Renderer>().sharedMaterial = leaves;
            }
        }

        /// <summary>A low rounded heap half sunk into the ground (slag, rocks, earth).</summary>
        internal static void Mound(Transform parent, Vector3 p, float width, float height, Material material)
        {
            float ground = IslandContentBuilder.GroundBottom(p, 0f, new Vector2(width * 0.4f, width * 0.4f));
            GameObject mound = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mound.name = "Mound";
            mound.transform.SetParent(parent);
            mound.transform.position = new Vector3(p.x, ground, p.z);
            mound.transform.localScale = new Vector3(width, height * 2f, width * Random.Range(0.8f, 1.2f));
            mound.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            mound.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void Sheaf(Transform parent, Vector3 p)
        {
            Cylinder(parent, "Sheaf", p, 0.6f, 1.3f, _hay);
        }

        /// <summary>A market stall: counter, two posts and a cloth awning, facing `yaw`.</summary>
        internal static void Stall(Transform parent, Vector3 p, float yaw)
        {
            p.y = IslandContentBuilder.Ground(p);
            IslandContentBuilder.Grounded(parent, "Stall Counter", p, yaw, new Vector3(3f, 1f, 1.2f), CityBuilder._wood, 0.5f);
            float postTop = float.MinValue;
            for (int post = -1; post <= 1; post += 2)
            {
                Vector3 pp = p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(post * 1.4f, 0f, 0.9f);
                GameObject postBlock = IslandContentBuilder.Grounded(parent, "Stall Post", pp, yaw, new Vector3(0.2f, 2.4f, 0.2f), CityBuilder._wood, 0.4f);
                postTop = Mathf.Max(postTop, postBlock.GetComponent<Renderer>().bounds.max.y);
            }

            // The cloth lies flat on both posts so it always touches them.
            GameObject awning = TrialWorldBuilder.Cube(parent, "Awning", new Vector3(p.x, postTop + 0.075f, p.z) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 0.6f),
                new Vector3(3.6f, 0.15f, 2.4f), Random.value < 0.5f ? CityBuilder._clothRed : CityBuilder._clothBlue);
            awning.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            CityBuilder.Amphorae(parent, p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 1.7f), Random.Range(1, 3));
        }

        /// <summary>Slow grey smoke rising from a chimney (a looping particle system).</summary>
        internal static void Smoke(Transform parent, Vector3 at, float size)
        {
            GameObject go = new GameObject("Smoke");
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.startLifetime = 7f;
            main.startSpeed = 1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 1.5f, size * 3f);
            main.startColor = new Color(0.35f, 0.33f, 0.32f, 0.55f);
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 2.5f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = size * 0.4f;
            ParticleSystem.SizeOverLifetimeModule growth = ps.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = SmokeMaterial();
        }

        private static Material SmokeMaterial()
        {
            const string path = "Assets/_Project/Materials/Smoke.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                material = new Material(shader);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = 3000;
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                Texture2D dot = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
                if (dot != null)
                {
                    material.SetTexture("_BaseMap", dot);
                    material.mainTexture = dot;
                }

                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        internal static void Light(Transform parent, Vector3 at, Color color, float range, float intensity)
        {
            GameObject go = new GameObject("Forge Light");
            go.transform.SetParent(parent);
            go.transform.position = at;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        /// <summary>A lit material that glows (embers, gold).</summary>
        internal static Material Glow(string name, Color color, float strength)
        {
            Material material = IslandContentBuilder.Mat(name, color);
            SurvivalGame.World.GlowMaterial.Apply(material, color * strength);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------- Loot ----------

        private static List<(string, SpawnZone)> TownPatch(Transform patches, string key, params string[] items)
        {
            IslandPlan.Site site = IslandPlan.Get(key);
            SpawnZone zone = IslandContentBuilder.Patch(patches, "Town Patch " + key, site.Center, site.Flat * 0.75f);
            List<(string, SpawnZone)> list = new List<(string, SpawnZone)>();
            foreach (string item in items)
            {
                list.Add((item, zone));
            }

            return list;
        }

        private static void PlaceChests(Scene scene, Transform towns)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "LootChest.prefab");
            LootTable table = TownLoot();
            foreach ((Frame spot, string town) in Chests)
            {
                Transform parent = towns.Find(town);
                GameObject chest = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                chest.name = "Town Chest";
                chest.transform.SetParent(parent);
                chest.transform.SetPositionAndRotation(spot.Origin, Quaternion.Euler(0f, spot.Yaw, 0f));
                SerializedObject so = new SerializedObject(chest.GetComponent<LootChest>());
                so.FindProperty("_table").objectReferenceValue = table;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// The town chest table: the ordinary chest table with more picks, every bonus more likely, and better
        /// weapons and armor added. Made from ChestLoot the first time, then kept (tune it in the Inspector).
        /// </summary>
        private static LootTable TownLoot()
        {
            LootTable existing = AssetDatabase.LoadAssetAtPath<LootTable>(TownLootPath);
            if (existing != null)
            {
                return existing;
            }

            AssetDatabase.CopyAsset("Assets/_Project/Data/Loot/ChestLoot.asset", TownLootPath);
            LootTable table = AssetDatabase.LoadAssetAtPath<LootTable>(TownLootPath);
            SerializedObject so = new SerializedObject(table);
            so.FindProperty("_minPicks").intValue = 3;
            so.FindProperty("_maxPicks").intValue = 5;
            SerializedProperty bonuses = so.FindProperty("_bonuses");
            for (int i = 0; i < bonuses.arraySize; i++)
            {
                SerializedProperty chance = bonuses.GetArrayElementAtIndex(i).FindPropertyRelative("_chance");
                chance.floatValue = Mathf.Min(0.9f, chance.floatValue * 1.6f);
            }

            foreach ((string item, float chance) in new[] { ("ShortSword", 0.3f), ("Spear", 0.22f), ("BronzeSword", 0.12f), ("SharpenedDagger", 0.15f), ("LeatherChestplate", 0.25f), ("HealingHerbBundle", 0.5f) })
            {
                int index = bonuses.arraySize;
                bonuses.arraySize++;
                SerializedProperty entry = bonuses.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("_item").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Items/" + item + ".asset");
                entry.FindPropertyRelative("_chance").floatValue = chance;
                entry.FindPropertyRelative("_minCount").intValue = 1;
                entry.FindPropertyRelative("_maxCount").intValue = 1;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return table;
        }
    }
}
#endif
