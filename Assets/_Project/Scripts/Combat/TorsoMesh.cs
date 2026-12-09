using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Builds the human-shaped torso mesh: hips, a narrow waist, a broad chest, sloping shoulders and a
    /// short neck, with a body that is wider than it is deep. It replaces the Unity capsule (a pill) that
    /// the torso used to be. The mesh fills the same box as that capsule did (2 m tall and 1 m wide at
    /// scale 1), so <c>PlayerController.ApplyHeight</c> sizes it the same way: the X and Z scale is the
    /// full chest width in meters and the Y scale is half the torso height.
    /// </summary>
    public static class TorsoMesh
    {
        /// <summary>How deep the torso is compared with how wide it is at the chest. Used to fit clothes.</summary>
        public const float ChestDepthRatio = 0.62f;

        // Control points from the hips (-1) up to the neck (+1): width as a share of the chest width,
        // and depth as a share of that width.
        private static readonly float[] Heights = { -1.00f, -0.88f, -0.60f, -0.10f, 0.30f, 0.62f, 0.80f, 0.90f, 0.97f, 1.00f };
        private static readonly float[] Widths = { 0.48f, 0.76f, 0.72f, 0.62f, 0.88f, 1.00f, 0.96f, 0.56f, 0.26f, 0.24f };
        private static readonly float[] Depths = { 0.60f, 0.72f, 0.74f, 0.70f, 0.64f, 0.62f, 0.60f, 0.62f, 0.80f, 0.80f };

        private const int Sides = 16;
        private const int StepsPerSection = 5;

        private static Mesh _cached;

        /// <summary>The shared torso mesh (built once).</summary>
        public static Mesh Get()
        {
            if (_cached == null)
            {
                _cached = Build();
            }

            return _cached;
        }

        /// <summary>The width of the torso at a height, as a share of the chest width (1 at the chest). t runs -1 to 1.</summary>
        public static float WidthAt(float t)
        {
            return Sample(Widths, t);
        }

        private static float Sample(float[] values, float t)
        {
            t = Mathf.Clamp(t, Heights[0], Heights[Heights.Length - 1]);
            for (int i = 0; i < Heights.Length - 1; i++)
            {
                if (t <= Heights[i + 1])
                {
                    float f = Mathf.InverseLerp(Heights[i], Heights[i + 1], t);
                    return Mathf.Lerp(values[i], values[i + 1], Mathf.SmoothStep(0f, 1f, f));
                }
            }

            return values[values.Length - 1];
        }

        private static Mesh Build()
        {
            int sections = Heights.Length - 1;
            int rings = sections * StepsPerSection + 1;

            // Rings of vertices, plus a closed bottom and top.
            int columns = Sides + 1;
            Vector3[] vertices = new Vector3[rings * columns + 2];
            int[] triangles = new int[((rings - 1) * Sides * 2 + Sides * 2) * 3];

            for (int ring = 0; ring < rings; ring++)
            {
                float section = ring / (float)StepsPerSection;
                int index = Mathf.Min(Mathf.FloorToInt(section), sections - 1);
                float f = Mathf.SmoothStep(0f, 1f, section - index);
                float t = Mathf.Lerp(Heights[index], Heights[index + 1], section - index);
                float width = Mathf.Lerp(Widths[index], Widths[index + 1], f) * 0.5f;
                float depth = width * Mathf.Lerp(Depths[index], Depths[index + 1], f);
                for (int s = 0; s < columns; s++)
                {
                    float angle = s / (float)Sides * Mathf.PI * 2f;
                    vertices[ring * columns + s] = new Vector3(Mathf.Sin(angle) * width, t, Mathf.Cos(angle) * depth);
                }
            }

            int bottom = rings * columns;
            int top = bottom + 1;
            vertices[bottom] = new Vector3(0f, Heights[0], 0f);
            vertices[top] = new Vector3(0f, Heights[Heights.Length - 1], 0f);

            int tri = 0;
            for (int ring = 0; ring < rings - 1; ring++)
            {
                for (int s = 0; s < Sides; s++)
                {
                    int a = ring * columns + s;
                    int b = a + 1;
                    int c = a + columns;
                    int d = c + 1;
                    triangles[tri++] = a; triangles[tri++] = b; triangles[tri++] = c;
                    triangles[tri++] = b; triangles[tri++] = d; triangles[tri++] = c;
                }
            }

            for (int s = 0; s < Sides; s++)
            {
                int first = s;
                int last = (rings - 1) * columns + s;
                triangles[tri++] = bottom; triangles[tri++] = first; triangles[tri++] = first + 1;
                triangles[tri++] = top; triangles[tri++] = last + 1; triangles[tri++] = last;
            }

            Mesh mesh = new Mesh { name = "Human Torso" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
