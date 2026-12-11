using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// Builds the "shells": a cheap picture of the City scene and of the Outskirts scene, made by merging every large
    /// piece of the scene into one mesh per material (no colliders, no scripts, no shadows cast). The game shows a
    /// shell only where the real scene is not loaded (the intro fly-over and the full map), so the whole island
    /// always looks complete. Output: Resources/Shell/City.prefab and Outskirts.prefab. Run after any world rebuild
    /// (KLEOS > Art > Build Scene Shells).
    /// </summary>
    public static class SceneShellBuilder
    {
        private const string Folder = "Assets/_Project/Resources/Shell";
        private const int TriangleBudget = 220000;

        [MenuItem("KLEOS/Art/Build Scene Shells")]
        public static void BuildAll()
        {
            Build("City");
            Build("Outskirts");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static string Build(string sceneName)
        {
            string path = "Assets/_Project/Scenes/" + sceneName + ".unity";
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                List<MeshRenderer> all = new List<MeshRenderer>();
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
                    {
                        MeshFilter filter = renderer.GetComponent<MeshFilter>();
                        if (renderer.enabled && filter != null && filter.sharedMesh != null && !IsSkipped(renderer.transform))
                        {
                            all.Add(renderer);
                        }
                    }
                }

                // Keep the biggest pieces that fit the triangle budget.
                float minSize = 1.5f;
                List<MeshRenderer> kept = all;
                for (; minSize < 40f; minSize += 0.5f)
                {
                    kept = all.FindAll(r => r.bounds.size.magnitude >= minSize);
                    long triangles = 0;
                    foreach (MeshRenderer r in kept)
                    {
                        triangles += r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
                    }

                    if (triangles <= TriangleBudget)
                    {
                        break;
                    }
                }

                System.IO.Directory.CreateDirectory(Folder);
                Dictionary<Material, List<CombineInstance>> groups = new Dictionary<Material, List<CombineInstance>>();
                foreach (MeshRenderer renderer in kept)
                {
                    Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    Material[] materials = renderer.sharedMaterials;
                    for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                    {
                        if (materials[sub] == null)
                        {
                            continue;
                        }

                        if (!groups.TryGetValue(materials[sub], out List<CombineInstance> list))
                        {
                            list = new List<CombineInstance>();
                            groups[materials[sub]] = list;
                        }

                        list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = renderer.transform.localToWorldMatrix });
                    }
                }

                GameObject shell = new GameObject(sceneName + " Shell");
                int index = 0;
                foreach (KeyValuePair<Material, List<CombineInstance>> group in groups)
                {
                    Mesh combined = new Mesh { name = sceneName + " Shell " + index, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    combined.CombineMeshes(group.Value.ToArray(), true, true);
                    combined.RecalculateBounds();
                    string meshPath = $"{Folder}/{sceneName}_Shell_{index}.asset";
                    AssetDatabase.CreateAsset(combined, meshPath);

                    GameObject part = new GameObject(group.Key.name);
                    part.transform.SetParent(shell.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = combined;
                    MeshRenderer renderer = part.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = group.Key;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    index++;
                }

                string prefabPath = $"{Folder}/{sceneName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(shell, prefabPath);
                Object.DestroyImmediate(shell);
                return $"{sceneName}: {kept.Count} of {all.Count} pieces (size >= {minSize} m) in {index} meshes";
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        // Things that are not scenery: ladders, spawn markers, pickups, anything under them.
        private static bool IsSkipped(Transform t)
        {
            for (Transform walker = t; walker != null; walker = walker.parent)
            {
                string n = walker.name;
                if (!walker.gameObject.activeSelf || n == "Ladders" || n == "Spawn Zones" || n == "Material Patches" ||
                    n == "Material Pickups" || n == "Navigation")
                {
                    return true;
                }
            }

            return false;
        }
    }
}
