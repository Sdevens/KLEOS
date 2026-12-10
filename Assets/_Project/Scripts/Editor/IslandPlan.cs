#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// The fixed parts of the island's layout that the terrain and the builders must agree on: where the four
    /// towns and the city districts stand (each is levelled into the ground), and the roads that join the gates
    /// and the towns (painted on the terrain and graded so they can be walked).
    ///
    /// Angles are in degrees from north (+z), turning clockwise toward east (+x), like the map sections.
    /// The towns stand in the four diagonal sections (1 NE, 3 SE, 5 SW, 7 NW). Any run of two or more
    /// neighbouring sections contains one of them, so every map-section setup has a town.
    /// </summary>
    public static class IslandPlan
    {
        /// <summary>A levelled spot for a town or a district.</summary>
        public struct Site
        {
            public string Key;
            public float Angle;
            public float Radius;
            /// <summary>Flat ground out to this distance from the centre.</summary>
            public float Flat;
            /// <summary>Then eases back into the natural ground over this distance.</summary>
            public float Blend;
            /// <summary>Raised this much above the natural ground (the temple hill).</summary>
            public float Raise;

            public Vector3 Center => Polar(Angle, Radius);
        }

        public const string Forge = "Forge";
        public const string Farm = "Farm";
        public const string Sanctuary = "Sanctuary";
        public const string Crossroads = "Crossroads";
        public const string Agora = "Agora";
        public const string Acropolis = "Acropolis";
        public const string Theater = "Theater";

        public static readonly Site[] Sites =
        {
            new Site { Key = Forge, Angle = 45f, Radius = 512f, Flat = 44f, Blend = 34f },
            new Site { Key = Farm, Angle = 138f, Radius = 508f, Flat = 46f, Blend = 34f },
            new Site { Key = Sanctuary, Angle = 211f, Radius = 476f, Flat = 32f, Blend = 22f },
            new Site { Key = Crossroads, Angle = 315f, Radius = 460f, Flat = 46f, Blend = 34f },
            new Site { Key = Agora, Angle = 45f, Radius = 282f, Flat = 46f, Blend = 26f },
            new Site { Key = Acropolis, Angle = 135f, Radius = 286f, Flat = 28f, Blend = 44f, Raise = 12f },
            new Site { Key = Theater, Angle = 225f, Radius = 300f, Flat = 42f, Blend = 24f },
        };

        public const float RoadHalfWidth = 3.5f;
        private const float RoadGradeHalf = 4.5f;
        private const float RoadGradeBlend = 9f;
        private const float RingRadius = 458f;

        private class Road
        {
            public string Name;
            public Vector3[] Points;
            /// <summary>One even slope from the first point to the last (a ramp up a hill), not following the ground.</summary>
            public bool Graded;
            public float[] Heights;
        }

        private static List<Road> _roads;
        private static float[] _siteHeights;

        public static Vector3 Polar(float angle, float radius)
        {
            float a = angle * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius);
        }

        public static Site Get(string key)
        {
            foreach (Site s in Sites)
            {
                if (s.Key == key)
                {
                    return s;
                }
            }

            throw new KeyNotFoundException(key);
        }

        /// <summary>Forget cached heights (the terrain is about to be rebuilt).</summary>
        public static void Reset()
        {
            _roads = null;
            _siteHeights = null;
        }

        // The ring road bends in round the foot of the mountain.
        private static float RingAt(float angle)
        {
            float d = Mathf.DeltaAngle(angle, 211f);
            return RingRadius - 30f * Mathf.Exp(-0.5f * (d / 12f) * (d / 12f));
        }

        /// <summary>Every road as a list of points (for the builders: shrines and herms along the way).</summary>
        public static IEnumerable<(string name, Vector3[] points)> Roads()
        {
            Build();
            foreach (Road road in _roads)
            {
                yield return (road.Name, road.Points);
            }
        }

        private static void Build()
        {
            if (_roads != null)
            {
                return;
            }

            _roads = new List<Road>();
            List<Vector3> ring = new List<Vector3>();
            for (int a = 0; a <= 360; a += 5)
            {
                ring.Add(Polar(a, RingAt(a)));
            }

            _roads.Add(new Road { Name = "Ring Road", Points = ring.ToArray() });

            // From each city gate out to the ring road.
            for (int axis = 0; axis < 4; axis++)
            {
                _roads.Add(new Road { Name = "Gate Road", Points = new[] { Polar(axis * 90f, 404f), Polar(axis * 90f, RingRadius) } });
            }

            // Spokes to the towns, and the crossroads' third road out to the cliff-top beacon.
            _roads.Add(new Road { Name = "Forge Road", Points = new[] { Polar(45f, RingRadius), Polar(45f, 490f) } });
            _roads.Add(new Road { Name = "Farm Road", Points = new[] { Polar(138f, RingRadius), Polar(138f, 486f) } });
            _roads.Add(new Road { Name = "Beacon Road", Points = new[] { Polar(315f, RingRadius), Polar(315f, 540f), Polar(318f, 572f) } });

            // Two sacred ways climb the mountain to Apollo's sanctuary, each one even slope.
            Site sanctuary = Get(Sanctuary);
            Vector3 top = sanctuary.Center;
            Vector3 fromSouth = Polar(229f, RingAt(229f));
            Vector3 fromNorth = Polar(196f, RingAt(196f));
            _roads.Add(new Road { Name = "Sacred Way", Graded = true, Points = new[] { fromSouth, Vector3.Lerp(top, fromSouth, 24f / Vector3.Distance(top, fromSouth)) } });
            _roads.Add(new Road { Name = "Sacred Way", Graded = true, Points = new[] { fromNorth, Vector3.Lerp(top, fromNorth, 24f / Vector3.Distance(top, fromNorth)) } });

            foreach (Road road in _roads)
            {
                road.Heights = new float[road.Points.Length];
                for (int i = 0; i < road.Points.Length; i++)
                {
                    road.Heights[i] = WithSites(road.Points[i].x, road.Points[i].z);
                }
            }
        }

        private static void BuildSiteHeights()
        {
            if (_siteHeights != null)
            {
                return;
            }

            _siteHeights = new float[Sites.Length];
            for (int i = 0; i < Sites.Length; i++)
            {
                // The average natural ground over the flat area, so the levelling cuts and fills about evenly.
                Vector3 c = Sites[i].Center;
                float sum = IslandBuilder.BaseLand(c.x, c.z);
                int count = 1;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = c + Polar(k * 45f, Sites[i].Flat * 0.6f);
                    sum += IslandBuilder.BaseLand(p.x, p.z);
                    count++;
                }

                _siteHeights[i] = sum / count + Sites[i].Raise;
            }
        }

        /// <summary>The level ground height of a site.</summary>
        public static float SiteHeight(string key)
        {
            BuildSiteHeights();
            for (int i = 0; i < Sites.Length; i++)
            {
                if (Sites[i].Key == key)
                {
                    return _siteHeights[i];
                }
            }

            return 0f;
        }

        private static float WithSites(float x, float z)
        {
            BuildSiteHeights();
            float h = IslandBuilder.BaseLand(x, z);
            for (int i = 0; i < Sites.Length; i++)
            {
                Vector3 c = Sites[i].Center;
                float dx = x - c.x, dz = z - c.z;
                float reach = Sites[i].Flat + Sites[i].Blend;
                float d2 = dx * dx + dz * dz;
                if (d2 > reach * reach)
                {
                    continue;
                }

                float d = Mathf.Sqrt(d2);
                float w = d <= Sites[i].Flat ? 1f : 1f - IslandBuilder.Smooth(Sites[i].Flat, reach, d);
                h = Mathf.Lerp(h, _siteHeights[i], w);
            }

            return h;
        }

        /// <summary>The finished land height: natural ground, levelled sites, graded roads.</summary>
        public static float Shape(float x, float z)
        {
            Build();
            float h = WithSites(x, z);
            if (NearestRoad(x, z, out float distance, out float roadHeight) && distance < RoadGradeHalf + RoadGradeBlend)
            {
                float w = distance <= RoadGradeHalf ? 1f : 1f - IslandBuilder.Smooth(RoadGradeHalf, RoadGradeHalf + RoadGradeBlend, distance);
                h = Mathf.Lerp(h, roadHeight, w);
            }

            return h;
        }

        /// <summary>Distance to the nearest road's middle line (a large number far from any road).</summary>
        public static float RoadDistance(float x, float z)
        {
            Build();
            return NearestRoad(x, z, out float distance, out _) ? distance : float.MaxValue;
        }

        private static bool NearestRoad(float x, float z, out float best, out float height)
        {
            best = float.MaxValue;
            height = 0f;
            bool found = false;
            Vector2 p = new Vector2(x, z);
            foreach (Road road in _roads)
            {
                float total = 0f, length = 0f;
                if (road.Graded)
                {
                    for (int i = 1; i < road.Points.Length; i++)
                    {
                        total += Vector3.Distance(road.Points[i - 1], road.Points[i]);
                    }
                }

                for (int i = 1; i < road.Points.Length; i++)
                {
                    Vector2 a = new Vector2(road.Points[i - 1].x, road.Points[i - 1].z);
                    Vector2 b = new Vector2(road.Points[i].x, road.Points[i].z);
                    Vector2 ab = b - a;
                    float segment = ab.magnitude;
                    // Quick reject: far from this segment's box.
                    if (x < Mathf.Min(a.x, b.x) - 20f || x > Mathf.Max(a.x, b.x) + 20f || z < Mathf.Min(a.y, b.y) - 20f || z > Mathf.Max(a.y, b.y) + 20f)
                    {
                        length += segment;
                        continue;
                    }

                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                    float d = (p - (a + ab * t)).magnitude;
                    if (d < best)
                    {
                        best = d;
                        found = true;
                        height = road.Graded
                            ? Mathf.Lerp(road.Heights[0], road.Heights[road.Heights.Length - 1], (length + segment * t) / total)
                            : Mathf.Lerp(road.Heights[i - 1], road.Heights[i], t);
                    }

                    length += segment;
                }
            }

            return found;
        }
    }
}
#endif
