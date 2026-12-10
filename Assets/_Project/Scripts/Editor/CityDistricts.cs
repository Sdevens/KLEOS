#if UNITY_EDITOR
using System.Collections.Generic;
using SurvivalGame.World;
using UnityEngine;
using Frame = SurvivalGame.EditorTools.CityBuilder.Frame;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// The city's districts, each on its own diagonal avenue, so a longer Trial 2 has distinct places to fight
    /// over: the Agora (market square, north-east), the Acropolis (temple hill, south-east), the Theater
    /// (south-west) and the Potters' Quarter (the dense houses of the north-west). Built before the houses,
    /// which then fill the rest of the streets. Every district carries a <see cref="Landmark"/>.
    /// </summary>
    internal static class CityDistricts
    {
        private static Material _bronze, _kiln;

        /// <summary>Builds every district and returns the spots for chests that must be placed.</summary>
        public static List<Frame> Build(Transform city)
        {
            _bronze = IslandContentBuilder.Mat("Bronze", new Color(0.55f, 0.4f, 0.2f));
            _kiln = IslandContentBuilder.Mat("KilnClay", new Color(0.58f, 0.36f, 0.24f));
            GameObject root = new GameObject("Districts");
            root.transform.SetParent(city);
            List<Frame> chests = new List<Frame>();

            Agora(Group(root, "Agora"), chests);
            Acropolis(Group(root, "Acropolis"), chests);
            Theater(Group(root, "Theater"), chests);
            PottersQuarter(Group(root, "Potters Quarter"), chests);
            return chests;
        }

        private static Transform Group(GameObject root, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform);
            return go.transform;
        }

        // A frame on a levelled site: x across, z outward from the city centre.
        private static Frame SiteFrame(string key, float extraY = 0f)
        {
            IslandPlan.Site site = IslandPlan.Get(key);
            Vector3 c = site.Center;
            c.y = IslandContentBuilder.Ground(c) + extraY;
            return new Frame { Origin = c, Yaw = site.Angle };
        }

        private static void Claim(string key, float radius)
        {
            Vector3 c = IslandPlan.Get(key).Center;
            IslandContentBuilder.Taken.Add(new Vector4(c.x, c.z, radius, 0f));
        }

        internal static void AddLandmark(Transform parent, Vector3 at, string name, string subtitle, LandmarkKind kind, float radius)
        {
            GameObject go = new GameObject(name + " (Landmark)");
            go.transform.SetParent(parent);
            go.transform.position = at;
            go.AddComponent<Landmark>().Setup(name, subtitle, kind, radius);
        }

        // ---------- Agora ----------

        private static void Agora(Transform parent, List<Frame> chests)
        {
            Claim(IslandPlan.Agora, 50f);
            Frame f = SiteFrame(IslandPlan.Agora);
            AddLandmark(parent, f.Origin, "The Agora", "The market square of the old city", LandmarkKind.District, 58f);

            // Paving over the whole square.
            GameObject paving = IslandContentBuilder.Grounded(parent, "Agora Paving", f.Origin, f.Yaw, new Vector3(70f, 0.15f, 64f), CityBuilder._stone, 0.3f);
            float floor = paving.GetComponent<Renderer>().bounds.max.y;
            Frame top = new Frame { Origin = new Vector3(f.Origin.x, floor, f.Origin.z), Yaw = f.Yaw };

            // Long stoas down both sides, facing in.
            CityBuilder.Stoa(parent, new Frame { Origin = f.Point(-40f, 0f, 2f), Yaw = f.Yaw - 90f });
            CityBuilder.Stoa(parent, new Frame { Origin = f.Point(40f, 0f, 2f), Yaw = f.Yaw + 90f });

            // The council house closes the far end; a chest inside.
            chests.Add(CityBuilder.House(parent, f.Point(0f, 0f, 40f), f.Yaw, 22f, 13f, 1, CityBuilder._marble));

            // A fountain and the founder's statue in the middle: the agora's landmark, seen down the avenue.
            Disc(parent, "Fountain Basin", top.Point(0f, 0.45f, 0f), 9f, 0.9f, CityBuilder._marble, true);
            Disc(parent, "Fountain Water", top.Point(0f, 0.92f, 0f), 7.6f, 0.05f, CityBuilder._clothBlue, false);
            CityBuilder.Local(parent, top, "Statue Plinth", new Vector3(0f, 2.2f, 0f), new Vector3(2.6f, 3.4f, 2.6f), CityBuilder._marble);
            Figure(parent, top.Point(0f, 3.9f, 0f), f.Yaw + 180f, 2.4f, CityBuilder._plaster);

            // Two rows of market stalls, and goods left lying.
            CityBuilder.MarketSquare(parent, new Frame { Origin = top.Point(0f, 0f, -16f), Yaw = f.Yaw });
            CityBuilder.MarketSquare(parent, new Frame { Origin = top.Point(0f, 0f, 18f), Yaw = f.Yaw });
            CityBuilder.Cart(parent, top.Point(-20f, 0f, -26f), f.Yaw + 30f);
            CityBuilder.Cart(parent, top.Point(22f, 0f, 26f), f.Yaw - 60f);
            chests.Add(new Frame { Origin = top.Point(-12f, 0f, 6f), Yaw = f.Yaw + 90f });
            chests.Add(new Frame { Origin = top.Point(14f, 0f, -4f), Yaw = f.Yaw - 90f });
        }

        // ---------- Acropolis ----------

        private static void Acropolis(Transform parent, List<Frame> chests)
        {
            Claim(IslandPlan.Acropolis, 56f);
            Frame f = SiteFrame(IslandPlan.Acropolis);
            AddLandmark(parent, f.Origin, "The Acropolis", "The temple hill above the city", LandmarkKind.District, 62f);

            // The great temple on the summit, its door toward the avenue that climbs the hill.
            CityBuilder.Temple(parent, new Frame { Origin = f.Point(0f, 0f, 4f), Yaw = f.Yaw });

            // A tall bronze guardian beside it: seen from anywhere in the city.
            Vector3 plinth = f.Point(-17f, 0f, -16f);
            GameObject stand = IslandContentBuilder.Grounded(parent, "Guardian Plinth", plinth, f.Yaw, new Vector3(4.5f, 4f, 4.5f), CityBuilder._marble, 0.6f);
            Figure(parent, new Vector3(plinth.x, stand.GetComponent<Renderer>().bounds.max.y, plinth.z), f.Yaw + 180f, 5.5f, _bronze);

            // A broken marble parapet round the summit (cover with gaps), and a gateway of columns where the avenue arrives.
            for (int i = 0; i < 20; i++)
            {
                float a = i * 18f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < 25f || Mathf.Abs(Mathf.DeltaAngle(a, 0f)) < 45f || Random.value < 0.3f)
                {
                    continue;
                }

                Vector3 p = f.Origin + Quaternion.Euler(0f, f.Yaw + a, 0f) * new Vector3(0f, 0f, 27f);
                IslandContentBuilder.Grounded(parent, "Parapet", p, f.Yaw + a + 90f, new Vector3(7f, Random.Range(0.8f, 1.3f), 0.6f), CityBuilder._marble, 0.4f);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < 3; row++)
                {
                    CityBuilder.Column(parent, f.Point(side * (4f + row * 0.1f), 0f, -36f - row * 5f), 7f, 1.3f, CityBuilder._marble);
                }
            }

            foreach (Vector2 spot in new[] { new Vector2(-20f, -4f), new Vector2(19f, 8f) })
            {
                Vector3 p = f.Point(spot.x, 0f, spot.y);
                p.y = IslandContentBuilder.Ground(p);
                chests.Add(new Frame { Origin = p, Yaw = f.Yaw + 180f });
            }
        }

        // ---------- Theater ----------

        private static void Theater(Transform parent, List<Frame> chests)
        {
            Claim(IslandPlan.Theater, 48f);
            Frame f = SiteFrame(IslandPlan.Theater);
            AddLandmark(parent, f.Origin, "The Theater", "Tiers of stone where the city once watched its plays", LandmarkKind.District, 55f);

            // The orchestra (the round stage floor) sits toward the city; the seats rise behind it, outward.
            Vector3 orchestra = f.Point(0f, 0f, -8f);
            Frame o = new Frame { Origin = orchestra, Yaw = f.Yaw };
            Disc(parent, "Orchestra", orchestra + Vector3.up * 0.04f, 20f, 0.08f, CityBuilder._sand, false);
            CityBuilder.Local(parent, o, "Thymele Altar", new Vector3(0f, 0.6f, 0f), new Vector3(1.4f, 1.2f, 1.4f), CityBuilder._marble);

            // Twelve tiers of seats in a half ring, each a step up, with two aisle ramps to climb them.
            const int tiers = 12;
            const float firstRadius = 13f, depth = 1.7f, rise = 0.6f;
            float[] aisles = { -42f, 42f };
            for (int tier = 0; tier < tiers; tier++)
            {
                float inner = firstRadius + tier * depth;
                float mid = inner + depth * 0.5f;
                for (float a = -96f; a < 96f; a += 8f)
                {
                    float centre = a + 4f;
                    bool inAisle = false;
                    foreach (float aisle in aisles)
                    {
                        inAisle |= Mathf.Abs(centre - aisle) < 6f;
                    }

                    if (inAisle)
                    {
                        continue;
                    }

                    Quaternion turn = Quaternion.Euler(0f, f.Yaw + centre, 0f);
                    Vector3 p = orchestra + turn * new Vector3(0f, 0f, mid);
                    float chord = 2f * mid * Mathf.Sin(4.4f * Mathf.Deg2Rad);
                    float height = (tier + 1) * rise;
                    float low = IslandContentBuilder.GroundBottom(p, f.Yaw + centre, new Vector2(chord * 0.5f, depth * 0.5f)) - 0.4f;
                    float topY = orchestra.y + height;
                    GameObject seat = TrialWorldBuilder.Cube(parent, "Seats", new Vector3(p.x, (low + topY) * 0.5f, p.z), new Vector3(chord, topY - low, depth + 0.05f), CityBuilder._stone);
                    seat.transform.rotation = turn;
                }
            }

            float outer = firstRadius + tiers * depth;
            foreach (float aisle in aisles)
            {
                Quaternion turn = Quaternion.Euler(0f, f.Yaw + aisle, 0f);
                float run = outer - firstRadius + 1.5f;
                float total = tiers * rise;
                float length = Mathf.Sqrt(run * run + total * total);
                float tilt = Mathf.Atan2(total, run) * Mathf.Rad2Deg;
                Vector3 mid = orchestra + turn * new Vector3(0f, 0f, firstRadius - 1.5f + run * 0.5f) + Vector3.up * (total * 0.5f - 0.15f);
                GameObject ramp = TrialWorldBuilder.Cube(parent, "Aisle Stairs", mid, new Vector3(2.2f, 0.3f, length), CityBuilder._marble);
                ramp.transform.rotation = turn * Quaternion.Euler(-tilt, 0f, 0f);
            }

            // The stage building (skene) behind the orchestra, toward the city: a long hall with three doors.
            chests.Add(CityBuilder.House(parent, f.Point(0f, 0f, -26f), f.Yaw + 180f, 28f, 8f, 1, CityBuilder._ochre));
            for (int i = -2; i <= 2; i++)
            {
                CityBuilder.Column(parent, f.Point(i * 6f, 0f, -21.2f), 5f, 0.9f, CityBuilder._marble);
            }

            chests.Add(new Frame { Origin = new Vector3(orchestra.x, IslandContentBuilder.Ground(orchestra), orchestra.z) + Quaternion.Euler(0f, f.Yaw, 0f) * new Vector3(6f, 0f, -2f), Yaw = f.Yaw + 90f });
        }

        // ---------- Potters' Quarter ----------

        private static void PottersQuarter(Transform parent, List<Frame> chests)
        {
            // The houses of the north-west are left dense; a small square of kilns marks the heart of the quarter.
            Vector3 c = IslandPlan.Polar(315f, 262f);
            c.y = IslandContentBuilder.Ground(c);
            IslandContentBuilder.Taken.Add(new Vector4(c.x, c.z, 15f, 0f));
            AddLandmark(parent, c, "The Potters' Quarter", "Narrow streets of houses and workshops", LandmarkKind.District, 90f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = c + Quaternion.Euler(0f, 315f + i * 90f + 45f, 0f) * new Vector3(0f, 0f, 8f);
                GameObject kiln = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                kiln.name = "Kiln";
                kiln.transform.SetParent(parent);
                float ground = IslandContentBuilder.GroundBottom(p, 0f, new Vector2(1.8f, 1.8f));
                kiln.transform.position = new Vector3(p.x, ground + 1.3f, p.z);
                kiln.transform.localScale = new Vector3(3.6f, 1.6f, 3.6f);
                kiln.GetComponent<Renderer>().sharedMaterial = _kiln;
                CityBuilder.Amphorae(parent, p + Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(2.6f, 0f, 0f), 3);
            }

            chests.Add(new Frame { Origin = c, Yaw = 315f });
        }

        // ---------- Pieces ----------

        /// <summary>A flat round slab (basin, stage floor). Visual-only ones lose their collider.</summary>
        internal static GameObject Disc(Transform parent, string name, Vector3 center, float diameter, float height, Material material, bool solid)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = name;
            disc.transform.SetParent(parent);
            disc.transform.position = center;
            disc.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            disc.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            if (solid)
            {
                // A cylinder's own collider is a capsule; a box fits a low basin better.
                BoxCollider box = disc.AddComponent<BoxCollider>();
                box.size = new Vector3(0.8f, 2f, 0.8f);
            }

            return disc;
        }

        /// <summary>A gray-box statue: legs, body, head and a spear, standing on `foot`, about 4 x `scale` m tall.</summary>
        internal static void Figure(Transform parent, Vector3 foot, float yaw, float scale, Material material)
        {
            GameObject figure = new GameObject("Statue");
            figure.transform.SetParent(parent);
            figure.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            Part(figure.transform, "Legs", PrimitiveType.Cube, new Vector3(0f, 0.8f, 0f), new Vector3(0.7f, 1.6f, 0.45f), scale, material);
            Part(figure.transform, "Body", PrimitiveType.Cube, new Vector3(0f, 2.15f, 0f), new Vector3(0.95f, 1.1f, 0.55f), scale, material);
            Part(figure.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 3.0f, 0f), new Vector3(0.55f, 0.6f, 0.55f), scale, material);
            Part(figure.transform, "Arm", PrimitiveType.Cube, new Vector3(0.6f, 2.5f, 0f), new Vector3(0.22f, 0.22f, 1.0f), scale, material);
            Part(figure.transform, "Spear", PrimitiveType.Cylinder, new Vector3(0.65f, 2.2f, 0.45f), new Vector3(0.1f, 1.9f, 0.1f), scale, material);
        }

        private static void Part(Transform figure, string name, PrimitiveType type, Vector3 local, Vector3 size, float scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(figure, false);
            part.transform.localPosition = local * scale;
            part.transform.localScale = size * scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
#endif
