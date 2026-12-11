using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>The column orders of the kit (ART_DIRECTION.md: Doric for work and war, Ionic for gods, Corinthian for the Acropolis).</summary>
    public enum ColumnOrder
    {
        Doric,
        Ionic,
        Corinthian,
    }

    /// <summary>
    /// The Greek architecture kit: reusable low-poly parts built in code, in unit sizes (a column part is one column
    /// diameter wide), cached and placed by <see cref="ArchitectureDresser"/>. Fluted shafts (whole and broken),
    /// bases and the three capitals, amphorae, a bronze brazier and a wall torch. Final models can replace the look of a
    /// whole building later (ModelSlot); these keep the gray-box proportions and colliders.
    /// </summary>
    public static class ArchKit
    {
        public const int Flutes = 16;

        private static readonly Dictionary<string, KitMesh> Cache = new Dictionary<string, KitMesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Cache.Clear();
        }

        private static KitMesh Cached(string key, System.Action<KitMesh> build)
        {
            if (!Cache.TryGetValue(key, out KitMesh mesh))
            {
                mesh = new KitMesh();
                build(mesh);
                Cache[key] = mesh;
            }

            return mesh;
        }

        /// <summary>Height of each capital and base, in column diameters.</summary>
        public static float CapitalHeight(ColumnOrder order)
        {
            return order == ColumnOrder.Corinthian ? 1.09f : order == ColumnOrder.Ionic ? 0.46f : 0.48f;
        }

        public static float BaseHeight(ColumnOrder order)
        {
            return order == ColumnOrder.Doric ? 0f : 0.36f;
        }

        /// <summary>
        /// A fluted shaft, diameter 1 at the foot and 0.86 at the top, height 1 (scaled to the real height when placed).
        /// <paramref name="broken"/> &gt;= 0 gives a jagged broken top (variant number).
        /// </summary>
        public static KitMesh Shaft(int broken = -1)
        {
            return Cached($"shaft{broken}", b =>
            {
                System.Random random = new System.Random(broken + 7);
                int points = Flutes * 2;
                // One straight taper: a flared lower drum tilted its flat faces down and read as a dark band.
                float[] heights = { 0f, 1f };
                float[] widths = { 1f, 0.86f };
                float[] tops = new float[points + 1];
                for (int k = 0; k <= points; k++)
                {
                    tops[k] = broken < 0 ? 1f : 1f - (float)random.NextDouble() * 0.14f - (k % 5 == 0 ? 0.06f : 0f);
                }

                tops[points] = tops[0];
                for (int ring = 0; ring < heights.Length - 1; ring++)
                {
                    for (int k = 0; k < points; k++)
                    {
                        float a0 = k * Mathf.PI * 2f / points, a1 = (k + 1) * Mathf.PI * 2f / points;
                        // Alternate arris (ridge) and flute (groove) points: V-shaped flutes that read in flat light.
                        float r0 = 0.5f * (k % 2 == 0 ? 1f : 0.92f), r1 = 0.5f * ((k + 1) % 2 == 0 ? 1f : 0.92f);
                        float y0 = heights[ring];
                        float y1a = ring == heights.Length - 2 ? tops[k] : heights[ring + 1];
                        float y1b = ring == heights.Length - 2 ? tops[k + 1] : heights[ring + 1];
                        float w0 = widths[ring], w1 = widths[ring + 1];
                        Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                        Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                        Color color = Color.white * (k % 2 == 0 ? 1f : 0.93f);
                        b.Quad(d0 * r0 * w0 + Vector3.up * y0, d0 * r0 * w1 + Vector3.up * y1a,
                            d1 * r1 * w1 + Vector3.up * y1b, d1 * r1 * w0 + Vector3.up * y0, color, (d0 + d1));
                    }
                }

                // Top: flat, or a rough fresh break (lighter stone).
                Vector3 centre = Vector3.up * (broken < 0 ? 1f : 0.9f);
                for (int k = 0; k < points; k++)
                {
                    float a0 = k * Mathf.PI * 2f / points, a1 = (k + 1) * Mathf.PI * 2f / points;
                    float r0 = 0.5f * (k % 2 == 0 ? 1f : 0.92f) * 0.86f, r1 = 0.5f * ((k + 1) % 2 == 0 ? 1f : 0.92f) * 0.86f;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * r0, tops[k], Mathf.Sin(a0) * r0);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * r1, tops[k + 1], Mathf.Sin(a1) * r1);
                    b.Tri(centre, p0, p1, Color.white * (broken < 0 ? 1f : 1.08f), Vector3.up);
                }
            });
        }

        /// <summary>A column base (Ionic and Corinthian; Doric stands straight on the floor), unit diameter.</summary>
        public static KitMesh Base()
        {
            return Cached("base", b =>
            {
                b.Box(new Vector3(0f, 0.06f, 0f), new Vector3(1.32f, 0.12f, 1.32f), Quaternion.identity, Color.white * 0.86f);
                Vector2[] profile =
                {
                    new Vector2(0.62f, 0.12f), new Vector2(0.66f, 0.16f), new Vector2(0.64f, 0.21f), new Vector2(0.56f, 0.23f),
                    new Vector2(0.52f, 0.27f), new Vector2(0.57f, 0.3f), new Vector2(0.56f, 0.33f), new Vector2(0.5f, 0.36f),
                };
                b.Lathe(profile, 20, Matrix4x4.identity, Color.white * 0.88f, Color.white);
            });
        }

        public static KitMesh Capital(ColumnOrder order)
        {
            return Cached($"capital{order}", b =>
            {
                switch (order)
                {
                    case ColumnOrder.Doric:
                        b.Lathe(new[]
                        {
                            new Vector2(0.43f, 0f), new Vector2(0.43f, 0.05f), new Vector2(0.46f, 0.07f), new Vector2(0.45f, 0.1f),
                            new Vector2(0.53f, 0.18f), new Vector2(0.63f, 0.27f), new Vector2(0.69f, 0.32f),
                        }, 20, Matrix4x4.identity, Color.white * 0.95f, Color.white);
                        b.Box(new Vector3(0f, 0.4f, 0f), new Vector3(1.42f, 0.16f, 1.42f), Quaternion.identity, Color.white);
                        break;
                    case ColumnOrder.Ionic:
                        b.Lathe(new[]
                        {
                            new Vector2(0.43f, 0f), new Vector2(0.47f, 0.06f), new Vector2(0.5f, 0.12f), new Vector2(0.52f, 0.16f),
                        }, 20, Matrix4x4.identity, Color.white * 0.95f, Color.white);
                        b.Box(new Vector3(0f, 0.25f, 0f), new Vector3(1.2f, 0.2f, 0.58f), Quaternion.identity, Color.white);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            // The scrolls: short cylinders lying front to back, with a darker eye.
                            Matrix4x4 m = Matrix4x4.TRS(new Vector3(side * 0.6f, 0.22f, -0.31f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                            b.Lathe(new[] { new Vector2(0.18f, 0f), new Vector2(0.2f, 0.06f), new Vector2(0.16f, 0.31f), new Vector2(0.2f, 0.56f), new Vector2(0.18f, 0.62f) },
                                12, m, Color.white * 0.9f, Color.white * 0.9f);
                            b.Box(new Vector3(side * 0.6f, 0.22f, -0.32f), new Vector3(0.1f, 0.1f, 0.02f), Quaternion.identity, Color.white * 0.62f);
                            b.Box(new Vector3(side * 0.6f, 0.22f, 0.32f), new Vector3(0.1f, 0.1f, 0.02f), Quaternion.identity, Color.white * 0.62f);
                        }

                        b.Box(new Vector3(0f, 0.41f, 0f), new Vector3(1.3f, 0.1f, 0.86f), Quaternion.identity, Color.white);
                        break;
                    default:
                        b.Lathe(new[]
                        {
                            new Vector2(0.43f, 0f), new Vector2(0.45f, 0.3f), new Vector2(0.52f, 0.7f), new Vector2(0.6f, 0.95f),
                        }, 16, Matrix4x4.identity, Color.white * 0.85f, Color.white);
                        // Two rings of acanthus leaves curling out, then small corner scrolls under the abacus.
                        for (int ring = 0; ring < 2; ring++)
                        {
                            for (int i = 0; i < 8; i++)
                            {
                                float angle = (i + ring * 0.5f) * Mathf.PI * 2f / 8f;
                                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                                Vector3 side = Vector3.Cross(Vector3.up, dir);
                                float low = ring * 0.22f, high = low + 0.42f;
                                Vector3 foot = dir * 0.45f + Vector3.up * low;
                                Vector3 mid = dir * 0.56f + Vector3.up * (low + high) * 0.5f;
                                Vector3 tip = dir * (0.72f + ring * 0.04f) + Vector3.up * high;
                                Color leaf = Color.white * (0.9f + ring * 0.08f);
                                b.Quad(foot - side * 0.1f, mid - side * 0.13f, mid + side * 0.13f, foot + side * 0.1f, leaf, dir);
                                b.Tri(mid - side * 0.13f, tip, mid + side * 0.13f, leaf * 1.04f, dir + Vector3.up * 0.5f);
                            }
                        }

                        for (int i = 0; i < 4; i++)
                        {
                            Vector3 corner = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward * 0.66f;
                            b.Box(corner + Vector3.up * 0.88f, new Vector3(0.16f, 0.16f, 0.16f), Quaternion.Euler(0f, 45f + i * 90f, 0f), Color.white * 0.92f);
                        }

                        b.Box(new Vector3(0f, 1.02f, 0f), new Vector3(1.36f, 0.14f, 1.36f), Quaternion.identity, Color.white);
                        break;
                }
            });
        }

        /// <summary>A two-handled amphora, 1 m tall, foot at the origin.</summary>
        public static KitMesh Amphora()
        {
            return Cached("amphora", b =>
            {
                b.Lathe(new[]
                {
                    new Vector2(0.06f, 0f), new Vector2(0.11f, 0.03f), new Vector2(0.09f, 0.09f), new Vector2(0.22f, 0.22f),
                    new Vector2(0.3f, 0.4f), new Vector2(0.3f, 0.55f), new Vector2(0.24f, 0.68f), new Vector2(0.12f, 0.78f),
                    new Vector2(0.09f, 0.88f), new Vector2(0.12f, 0.94f), new Vector2(0.12f, 0.98f), new Vector2(0.09f, 1f),
                }, 12, Matrix4x4.identity, new Color(0.82f, 0.82f, 0.82f), Color.white);
                // A painted black band round the belly, as on the old jars.
                b.Lathe(new[] { new Vector2(0.305f, 0.44f), new Vector2(0.308f, 0.5f) }, 12, Matrix4x4.identity,
                    new Color(0.18f, 0.14f, 0.12f), new Color(0.18f, 0.14f, 0.12f), false);
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Box(new Vector3(side * 0.17f, 0.86f, 0f), new Vector3(0.14f, 0.04f, 0.05f), Quaternion.identity, Color.white * 0.95f);
                    b.Box(new Vector3(side * 0.24f, 0.77f, 0f), new Vector3(0.04f, 0.2f, 0.05f), Quaternion.Euler(0f, 0f, side * 10f), Color.white * 0.95f);
                }
            });
        }

        /// <summary>A bronze tripod brazier, 1.15 m tall, the bowl's ember surface at <see cref="BrazierFire"/>.</summary>
        public static KitMesh Brazier()
        {
            return Cached("brazier", b =>
            {
                for (int i = 0; i < 3; i++)
                {
                    Quaternion yaw = Quaternion.Euler(0f, i * 120f, 0f);
                    Vector3 top = yaw * new Vector3(0f, 0.86f, 0.26f), foot = yaw * new Vector3(0f, 0f, 0.48f);
                    Vector3 middle = (top + foot) * 0.5f;
                    Quaternion along = Quaternion.LookRotation(top - foot, yaw * Vector3.forward) * Quaternion.Euler(90f, 0f, 0f);
                    b.Box(middle, new Vector3(0.06f, (top - foot).magnitude, 0.06f), along, Color.white * 0.85f);
                    b.Box(foot + Vector3.up * 0.04f, new Vector3(0.12f, 0.08f, 0.14f), yaw, Color.white * 0.75f);
                }

                b.Lathe(new[] { new Vector2(0.21f, 0.33f), new Vector2(0.23f, 0.37f) }, 10, Matrix4x4.identity, Color.white * 0.8f, Color.white * 0.8f);
                b.Lathe(new[]
                {
                    new Vector2(0.08f, 0.8f), new Vector2(0.3f, 0.86f), new Vector2(0.43f, 0.98f), new Vector2(0.47f, 1.1f),
                    new Vector2(0.44f, 1.12f), new Vector2(0.4f, 1.02f),
                }, 14, Matrix4x4.identity, Color.white * 0.75f, Color.white);
            });
        }

        /// <summary>Height of the brazier's fire above its foot.</summary>
        public const float BrazierFire = 1.04f;

        /// <summary>A wall torch: iron bracket from the wall (+z out of the wall) holding a cup; fire at <see cref="TorchFire"/>.</summary>
        public static KitMesh Torch()
        {
            return Cached("torch", b =>
            {
                b.Box(new Vector3(0f, 0f, 0.02f), new Vector3(0.16f, 0.34f, 0.04f), Quaternion.identity, Color.white * 0.7f);
                b.Box(new Vector3(0f, 0.02f, 0.2f), new Vector3(0.05f, 0.05f, 0.36f), Quaternion.Euler(-18f, 0f, 0f), Color.white * 0.8f);
                b.Lathe(new[] { new Vector2(0.03f, 0f), new Vector2(0.09f, 0.08f), new Vector2(0.11f, 0.16f), new Vector2(0.09f, 0.17f) },
                    10, Matrix4x4.Translate(new Vector3(0f, 0.06f, 0.38f)), Color.white * 0.8f, Color.white);
            });
        }

        public static readonly Vector3 TorchFire = new Vector3(0f, 0.25f, 0.38f);

        /// <summary>
        /// An arched opening for a wall face, in the frame of the old flat "Arch" block (x across, y up, z out of the
        /// wall): a dark recess of width <paramref name="width"/> and height <paramref name="height"/> with a round head.
        /// </summary>
        public static KitMesh ArchRecess(float width, float height)
        {
            return Cached($"recess{width:0.0}x{height:0.0}", b =>
            {
                float radius = width * 0.5f, spring = height * 0.5f - radius;
                Color dark = Color.white * 0.55f;
                b.Quad(new Vector3(-radius, -height * 0.5f, 0f), new Vector3(-radius, spring, 0f), new Vector3(radius, spring, 0f),
                    new Vector3(radius, -height * 0.5f, 0f), dark, Vector3.forward);
                const int segments = 12;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = Mathf.PI * i / segments, a1 = Mathf.PI * (i + 1) / segments;
                    b.Tri(new Vector3(0f, spring, 0f), new Vector3(Mathf.Cos(a0) * radius, spring + Mathf.Sin(a0) * radius, 0f),
                        new Vector3(Mathf.Cos(a1) * radius, spring + Mathf.Sin(a1) * radius, 0f), dark, Vector3.forward);
                }
            });
        }

        /// <summary>The stone round an <see cref="ArchRecess"/>: voussoirs with a keystone, imposts and jambs.</summary>
        public static KitMesh ArchFrame(float width, float height)
        {
            return Cached($"frame{width:0.0}x{height:0.0}", b =>
            {
                float radius = width * 0.5f, spring = height * 0.5f - radius;
                const int stones = 9;
                const float band = 0.7f, depth = 0.35f;
                for (int i = 0; i < stones; i++)
                {
                    float a0 = Mathf.PI * i / stones + 0.01f, a1 = Mathf.PI * (i + 1) / stones - 0.01f;
                    bool key = i == stones / 2;
                    float outer = radius + band + (key ? 0.25f : 0f);
                    Vector3 i0 = new Vector3(Mathf.Cos(a0) * radius, spring + Mathf.Sin(a0) * radius, 0f);
                    Vector3 i1 = new Vector3(Mathf.Cos(a1) * radius, spring + Mathf.Sin(a1) * radius, 0f);
                    Vector3 o0 = new Vector3(Mathf.Cos(a0) * outer, spring + Mathf.Sin(a0) * outer, 0f);
                    Vector3 o1 = new Vector3(Mathf.Cos(a1) * outer, spring + Mathf.Sin(a1) * outer, 0f);
                    Vector3 z = Vector3.forward * (depth + (key ? 0.12f : 0f));
                    Color color = Color.white * (key ? 1.04f : 0.94f + (i % 2) * 0.05f);
                    Vector3 mid = (i0 + i1 + o0 + o1) * 0.25f;
                    Vector3 radial = (mid - new Vector3(0f, spring, 0f)).normalized;
                    b.Quad(i0 + z, o0 + z, o1 + z, i1 + z, color * 1.03f, Vector3.forward);
                    b.Quad(o0, o0 + z, o1 + z, o1, color, radial);
                    b.Quad(i0, i0 + z, i1 + z, i1, color * 0.8f, -radial);
                    b.Quad(i0, i0 + z, o0 + z, o0, color * 0.9f, new Vector3(Mathf.Sin(a0), -Mathf.Cos(a0), 0f));
                    b.Quad(i1, i1 + z, o1 + z, o1, color * 0.9f, new Vector3(-Mathf.Sin(a1), Mathf.Cos(a1), 0f));
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (radius + 0.3f);
                    float jambHeight = spring + height * 0.5f;
                    b.Box(new Vector3(x, -height * 0.5f + jambHeight * 0.5f, 0.12f), new Vector3(0.6f, jambHeight, 0.24f), Quaternion.identity, Color.white * 0.92f);
                    b.Box(new Vector3(side * (radius + 0.4f), spring - 0.15f, 0.2f), new Vector3(0.95f, 0.3f, 0.4f), Quaternion.identity, Color.white);
                }
            });
        }
    }
}
