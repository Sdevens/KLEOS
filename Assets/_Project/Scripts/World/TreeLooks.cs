using System.Collections.Generic;
using SurvivalGame.Placeholders;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>Mediterranean tree kinds drawn by <see cref="TreeLooks"/>.</summary>
    public enum TreeSpecies
    {
        Olive,
        StonePine,
        Cypress,
        Bush,
    }

    /// <summary>
    /// Stylized low-poly Mediterranean trees made in code (looks only, ART_DIRECTION.md section 3): gnarled silvery
    /// olives, umbrella-topped stone pines and dark flame-shaped cypresses, three variants each, faceted, a few big leaf
    /// clumps, colour variety baked into vertex colours and wind weight in vertex alpha (KLEOS/Stylized Lit with
    /// _VERTEX_ALBEDO and _Wind). <see cref="Dress"/> swaps a gray-box tree's look and keeps its colliders. A final
    /// model at Replace/Models/nature_tree_&lt;species&gt; replaces the stand-in (placeholder registry).
    /// </summary>
    public static class TreeLooks
    {
        private const int Variants = 3;

        private static readonly Dictionary<(TreeSpecies, int), Mesh> Meshes = new Dictionary<(TreeSpecies, int), Mesh>();
        private static Material _material;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Meshes.Clear();
            _material = null;
        }

        /// <summary>The registry id of a species' final model.</summary>
        public static string IdOf(TreeSpecies species)
        {
            switch (species)
            {
                case TreeSpecies.Olive: return "nature_tree_olive";
                case TreeSpecies.StonePine: return "nature_tree_stone_pine";
                case TreeSpecies.Cypress: return "nature_tree_cypress";
                default: return "nature_bush";
            }
        }

        /// <summary>The kind of tree that grows at a spot: pines on high ground, olives in the farmland.</summary>
        public static TreeSpecies SpeciesAt(Vector3 position)
        {
            float roll = Hash(position);
            float angle = Mathf.Repeat(Mathf.Atan2(position.x, position.z) * Mathf.Rad2Deg, 360f);
            bool farmland = Mathf.Abs(Mathf.DeltaAngle(angle, 138f)) < 45f;
            bool sanctuary = Mathf.Abs(Mathf.DeltaAngle(angle, 211f)) < 40f;
            if (position.y > 22f)
            {
                return roll < 0.7f ? TreeSpecies.StonePine : TreeSpecies.Cypress;
            }

            if (farmland)
            {
                return roll < 0.7f ? TreeSpecies.Olive : roll < 0.85f ? TreeSpecies.Cypress : TreeSpecies.StonePine;
            }

            if (sanctuary)
            {
                return roll < 0.45f ? TreeSpecies.Cypress : roll < 0.75f ? TreeSpecies.Olive : TreeSpecies.StonePine;
            }

            return roll < 0.45f ? TreeSpecies.Olive : roll < 0.8f ? TreeSpecies.StonePine : TreeSpecies.Cypress;
        }

        /// <summary>
        /// Hides the stand-in renderers under `model` and draws a tree of `species` there instead (a final model if one
        /// was dropped in). Colliders and everything else stay.
        /// </summary>
        public static GameObject Dress(Transform model, TreeSpecies species, float scale = 1f)
        {
            if (model == null || model.Find("Tree Look") != null)
            {
                return null;
            }

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
            }

            // Under a chopped tree's model the look follows the model's own fall and regrow scale, so it is set
            // in the model's frame (not compensated for the model's current scale).
            Vector3 at = model.position;
            GameObject look = Place(model, at, species, scale);
            look.transform.localPosition = Vector3.zero;
            look.transform.localRotation = Quaternion.Euler(0f, Hash(at * 3.1f) * 360f, 0f);
            look.transform.localScale = Vector3.one * scale * Mathf.Lerp(0.85f, 1.15f, Hash(at * 5.3f));
            return look;
        }

        /// <summary>Draws a tree of `species` with its foot at `foot` (world), as a child of `parent`.</summary>
        public static GameObject Place(Transform parent, Vector3 foot, TreeSpecies species, float scale = 1f)
        {
            GameObject final = Replaceable.Model(IdOf(species));
            GameObject look;
            if (final != null)
            {
                look = Object.Instantiate(final, parent, false);
                foreach (Collider collider in look.GetComponentsInChildren<Collider>(true))
                {
                    Object.Destroy(collider);
                }
            }
            else
            {
                look = new GameObject();
                look.transform.SetParent(parent, false);
                look.AddComponent<MeshFilter>().sharedMesh = MeshFor(species, Mathf.FloorToInt(Hash(foot * 1.7f) * Variants));
                MeshRenderer renderer = look.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Material();
            }

            look.name = "Tree Look";
            look.transform.position = foot;
            look.transform.rotation = Quaternion.Euler(0f, Hash(foot * 3.1f) * 360f, 0f);
            Vector3 parentScale = parent.lossyScale;
            float size = scale * Mathf.Lerp(0.85f, 1.15f, Hash(foot * 5.3f));
            look.transform.localScale = new Vector3(size / Mathf.Max(parentScale.x, 0.01f), size / Mathf.Max(parentScale.y, 0.01f),
                size / Mathf.Max(parentScale.z, 0.01f));
            return look;
        }

        public static Material Material()
        {
            if (_material != null)
            {
                return _material;
            }

            _material = StylizedShader.Make(Color.white, "Foliage (runtime)");
            _material.EnableKeyword("_VERTEX_ALBEDO");
            _material.SetFloat("_VertexAlbedo", 1f);
            StylizedShader.Tune(_material, 0.05f, 0.25f, 0.35f);
            _material.SetFloat("_Rim", 0.45f);
            _material.SetFloat("_TopLight", 0.08f);
            return _material;
        }

        public static Mesh MeshFor(TreeSpecies species, int variant)
        {
            variant = Mathf.Clamp(variant, 0, Variants - 1);
            if (Meshes.TryGetValue((species, variant), out Mesh mesh) && mesh != null)
            {
                return mesh;
            }

            Random.State saved = Random.state;
            Random.InitState(1000 + (int)species * 31 + variant * 7);
            Builder b = new Builder();
            switch (species)
            {
                case TreeSpecies.Olive: Olive(b); break;
                case TreeSpecies.StonePine: StonePine(b); break;
                case TreeSpecies.Cypress: Cypress(b); break;
                default: Bush(b); break;
            }

            Random.state = saved;
            mesh = b.ToMesh($"{species} {variant}");
            Meshes[(species, variant)] = mesh;
            return mesh;
        }

        // ---------- species ----------

        private static readonly Color Bark = new Color(0.42f, 0.33f, 0.25f);
        private static readonly Color PineBark = new Color(0.47f, 0.3f, 0.22f);
        private static readonly Color OliveLeaf = new Color(0.5f, 0.56f, 0.28f);
        private static readonly Color PineLeaf = new Color(0.3f, 0.45f, 0.17f);
        private static readonly Color CypressLeaf = new Color(0.16f, 0.29f, 0.13f);

        private static void Olive(Builder b)
        {
            // A short twisted trunk that forks, under a wide, loose, silvery crown.
            Vector3 lean = new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f));
            Vector3 fork = new Vector3(0f, 1.8f, 0f) + lean;
            b.Limb(Vector3.zero, fork, 0.32f, 0.22f, Bark);
            Vector3 left = fork + new Vector3(-0.9f, 1.3f, Random.Range(-0.5f, 0.5f));
            Vector3 right = fork + new Vector3(0.9f, 1.2f, Random.Range(-0.5f, 0.5f));
            b.Limb(fork, left, 0.2f, 0.1f, Bark);
            b.Limb(fork, right, 0.2f, 0.1f, Bark);
            int clumps = Random.Range(5, 8);
            for (int i = 0; i < clumps; i++)
            {
                float a = i * Mathf.PI * 2f / clumps + Random.Range(-0.3f, 0.3f);
                float r = Random.Range(0.6f, 1.7f);
                Vector3 c = new Vector3(Mathf.Cos(a) * r, Random.Range(3.0f, 4.1f), Mathf.Sin(a) * r) + lean;
                b.Blob(c, new Vector3(1.25f, 0.75f, 1.25f) * Random.Range(0.85f, 1.2f), Vary(OliveLeaf, 0.08f), 4.6f);
            }
        }

        private static void StonePine(Builder b)
        {
            // A tall bare trunk with a slight bend, and a flat umbrella canopy.
            float height = Random.Range(6.5f, 8f);
            Vector3 bend = new Vector3(Random.Range(-0.8f, 0.8f), height * 0.55f, Random.Range(-0.8f, 0.8f));
            Vector3 top = bend + new Vector3(Random.Range(-0.6f, 0.6f), height * 0.45f, Random.Range(-0.6f, 0.6f));
            b.Limb(Vector3.zero, bend, 0.3f, 0.24f, PineBark);
            b.Limb(bend, top, 0.24f, 0.14f, PineBark);
            int clumps = Random.Range(5, 8);
            for (int i = 0; i < clumps; i++)
            {
                float a = i * Mathf.PI * 2f / clumps + Random.Range(-0.25f, 0.25f);
                float r = i == 0 ? 0f : Random.Range(1.2f, 2.3f);
                Vector3 c = top + new Vector3(Mathf.Cos(a) * r, Random.Range(-0.2f, 0.5f) + (i == 0 ? 0.4f : 0f), Mathf.Sin(a) * r);
                b.Blob(c, new Vector3(1.7f, 0.65f, 1.7f) * Random.Range(0.85f, 1.15f), Vary(PineLeaf, 0.07f), height + 1f);
            }
        }

        private static void Cypress(Builder b)
        {
            // A narrow dark flame, built from stacked tapering clumps round a hidden trunk.
            float height = Random.Range(7f, 9.5f);
            b.Limb(Vector3.zero, Vector3.up * 1.2f, 0.22f, 0.18f, Bark);
            int layers = 6;
            for (int i = 0; i < layers; i++)
            {
                float t = i / (float)(layers - 1);
                float width = Mathf.Lerp(0.95f, 0.25f, t * t) * Random.Range(0.9f, 1.1f);
                Vector3 c = new Vector3(Random.Range(-0.08f, 0.08f), Mathf.Lerp(1.6f, height - 0.8f, t), Random.Range(-0.08f, 0.08f));
                b.Blob(c, new Vector3(width, height / layers * 0.95f, width), Vary(CypressLeaf, 0.05f), height);
            }
        }

        private static void Bush(Builder b)
        {
            int clumps = Random.Range(3, 5);
            for (int i = 0; i < clumps; i++)
            {
                Vector3 c = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.35f, 0.6f), Random.Range(-0.6f, 0.6f));
                b.Blob(c, new Vector3(0.75f, 0.55f, 0.75f) * Random.Range(0.8f, 1.2f), Vary(PineLeaf * 1.2f, 0.08f), 1.4f);
            }
        }

        private static Color Vary(Color color, float amount)
        {
            float v = 1f + Random.Range(-amount, amount);
            return new Color(color.r * v * Random.Range(0.96f, 1.04f), color.g * v, color.b * v * Random.Range(0.94f, 1.06f), 1f);
        }

        private static float Hash(Vector3 p)
        {
            float h = Mathf.Sin(Vector3.Dot(p, new Vector3(12.9898f, 78.233f, 37.719f))) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        // ---------- mesh building (flat-shaded: every triangle has its own vertices) ----------

        private sealed class Builder
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<Color> _c = new List<Color>();
            private readonly List<int> _t = new List<int>();

            /// <summary>A six-sided tapered branch from a to b. Bark never sways (alpha 0).</summary>
            public void Limb(Vector3 a, Vector3 b, float ra, float rb, Color color)
            {
                Vector3 axis = (b - a).normalized;
                Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 other = Vector3.Cross(axis, side);
                const int sides = 6;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides;
                    float a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 d0 = side * Mathf.Cos(a0) + other * Mathf.Sin(a0);
                    Vector3 d1 = side * Mathf.Cos(a1) + other * Mathf.Sin(a1);
                    Color shade = color * (0.9f + 0.1f * Mathf.Cos(a0));
                    shade.a = 0f;
                    Tri(a + d0 * ra, a + d1 * ra, b + d0 * rb, shade);
                    Tri(a + d1 * ra, b + d1 * rb, b + d0 * rb, shade);
                }
            }

            /// <summary>A lumpy faceted clump of leaves (a jittered icosahedron split once).</summary>
            public void Blob(Vector3 centre, Vector3 size, Color color, float treeHeight)
            {
                List<Vector3> points = new List<Vector3>(Icosphere.Points);
                for (int i = 0; i < points.Count; i++)
                {
                    Vector3 p = points[i] * Random.Range(0.82f, 1.1f);
                    points[i] = centre + Vector3.Scale(p, size);
                }

                int[] faces = Icosphere.Faces;
                for (int f = 0; f < faces.Length; f += 3)
                {
                    Vector3 a = points[faces[f]];
                    Vector3 b = points[faces[f + 1]];
                    Vector3 c = points[faces[f + 2]];
                    Vector3 mid = (a + b + c) / 3f;
                    // Lighter on top, darker underneath; sway grows with height in the tree.
                    float up = Mathf.Clamp01((mid.y - centre.y) / Mathf.Max(size.y, 0.01f) * 0.5f + 0.5f);
                    Color shade = color * Mathf.Lerp(0.78f, 1.12f, up) * Random.Range(0.95f, 1.05f);
                    shade.a = Mathf.Clamp01(mid.y / Mathf.Max(treeHeight, 0.1f)) * 0.9f + 0.1f;
                    Tri(a, b, c, shade);
                }
            }

            private void Tri(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c);
                _n.Add(n); _n.Add(n); _n.Add(n);
                _c.Add(color); _c.Add(color); _c.Add(color);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            }

            public Mesh ToMesh(string name)
            {
                Mesh mesh = new Mesh { name = name };
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetColors(_c);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // An icosahedron split once (42 points, 80 faces), outward-facing.
        private static class Icosphere
        {
            public static readonly List<Vector3> Points = new List<Vector3>();
            public static int[] Faces;

            static Icosphere()
            {
                float t = (1f + Mathf.Sqrt(5f)) / 2f;
                Vector3[] p =
                {
                    new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                    new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                    new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
                };
                int[] f =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
                };
                foreach (Vector3 v in p)
                {
                    Points.Add(v.normalized);
                }

                Dictionary<long, int> middles = new Dictionary<long, int>();
                List<int> faces = new List<int>();
                for (int i = 0; i < f.Length; i += 3)
                {
                    int a = Middle(f[i], f[i + 1], middles);
                    int b = Middle(f[i + 1], f[i + 2], middles);
                    int c = Middle(f[i + 2], f[i], middles);
                    faces.AddRange(new[] { f[i], a, c, f[i + 1], b, a, f[i + 2], c, b, a, b, c });
                }

                // Unity's front faces wind clockwise seen from outside: flip the standard (counter-clockwise) order.
                for (int i = 0; i < faces.Count; i += 3)
                {
                    (faces[i + 1], faces[i + 2]) = (faces[i + 2], faces[i + 1]);
                }

                Faces = faces.ToArray();
            }

            private static int Middle(int a, int b, Dictionary<long, int> cache)
            {
                long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                if (cache.TryGetValue(key, out int index))
                {
                    return index;
                }

                Points.Add(((Points[a] + Points[b]) * 0.5f).normalized);
                index = Points.Count - 1;
                cache[key] = index;
                return index;
            }
        }
    }
}
