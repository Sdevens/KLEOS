using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// Collects the architecture kit's geometry for one scene and merges it into one mesh per material per map cell
    /// (<see cref="CellSize"/> m), so hundreds of capitals, merlons and gables cost a handful of draw calls and are
    /// still culled by area. Looks only: no colliders, nothing on the NavMesh.
    /// </summary>
    public sealed class KitBatch
    {
        public const float CellSize = 96f;

        private readonly Dictionary<(Material, int, int), KitMesh> _meshes = new Dictionary<(Material, int, int), KitMesh>();

        public int Parts { get; private set; }

        /// <summary>The mesh being filled for this material around this point (add raw shapes to it).</summary>
        public KitMesh At(Material material, Vector3 point)
        {
            (Material, int, int) key = (material, Mathf.FloorToInt(point.x / CellSize), Mathf.FloorToInt(point.z / CellSize));
            if (!_meshes.TryGetValue(key, out KitMesh mesh))
            {
                _meshes[key] = mesh = new KitMesh();
            }

            Parts++;
            return mesh;
        }

        /// <summary>Places a cached kit part.</summary>
        public void Add(KitMesh part, Matrix4x4 transform, Material material, Color tint)
        {
            At(material, transform.GetColumn(3)).Append(part, transform, tint);
        }

        /// <summary>Builds the merged meshes under a new root in <paramref name="scene"/> (so they unload with it).</summary>
        public GameObject Build(Scene scene, string name)
        {
            GameObject root = new GameObject(name);
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(root, scene);
            }

            int index = 0;
            foreach (KeyValuePair<(Material, int, int), KitMesh> pair in _meshes)
            {
                if (pair.Value.VertexCount == 0)
                {
                    continue;
                }

                GameObject piece = new GameObject($"{pair.Key.Item1.name} {pair.Key.Item2},{pair.Key.Item3}");
                piece.transform.SetParent(root.transform, false);
                piece.AddComponent<MeshFilter>().sharedMesh = pair.Value.ToMesh($"Kit {index++}");
                MeshRenderer renderer = piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = pair.Key.Item1;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }

            _meshes.Clear();
            return root;
        }
    }
}
