using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// Drop-in replacement for <c>GameObject.CreatePrimitive</c> at run time. CreatePrimitive fetches Unity's built-in
    /// mesh and material each call, and while a scene is loading in the background that fetch waits for the whole load
    /// to finish (Loading.LockPersistentManager): a background load became a 650 ms freeze. The meshes and the default
    /// material are taken once, before the first scene loads, and every object is built from them; the result is the
    /// same object CreatePrimitive makes (same name, mesh, material and collider).
    /// </summary>
    public static class Primitives
    {
        private static readonly Dictionary<PrimitiveType, Mesh> Meshes = new Dictionary<PrimitiveType, Mesh>();
        private static Material _defaultMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Warm()
        {
            foreach (PrimitiveType type in new[]
                     {
                         PrimitiveType.Cube, PrimitiveType.Sphere, PrimitiveType.Capsule, PrimitiveType.Cylinder,
                         PrimitiveType.Plane, PrimitiveType.Quad,
                     })
            {
                MeshOf(type);
            }
        }

        public static Mesh MeshOf(PrimitiveType type)
        {
            if (Meshes.TryGetValue(type, out Mesh mesh) && mesh != null)
            {
                return mesh;
            }

            GameObject probe = GameObject.CreatePrimitive(type);
            mesh = probe.GetComponent<MeshFilter>().sharedMesh;
            if (_defaultMaterial == null)
            {
                _defaultMaterial = probe.GetComponent<MeshRenderer>().sharedMaterial;
            }

            Meshes[type] = mesh;
            Object.DestroyImmediate(probe);
            return mesh;
        }

        /// <summary>Same as GameObject.CreatePrimitive(type), without touching the asset loader.</summary>
        public static GameObject Create(PrimitiveType type)
        {
            Mesh mesh = MeshOf(type);
            GameObject go = new GameObject(type.ToString());
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = _defaultMaterial;
            switch (type)
            {
                case PrimitiveType.Cube:
                    go.AddComponent<BoxCollider>();
                    break;
                case PrimitiveType.Sphere:
                    go.AddComponent<SphereCollider>();
                    break;
                case PrimitiveType.Capsule:
                    go.AddComponent<CapsuleCollider>();
                    break;
                case PrimitiveType.Cylinder:
                    CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
                    capsule.height = 2f;
                    capsule.radius = 0.5f;
                    break;
                default:
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    break;
            }

            return go;
        }
    }
}
