using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class ShellProbe
{
    public static string Count(string scenePath)
    {
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        var sb = new StringBuilder();
        int rend = 0, tris = 0, big = 0, withAssetMat = 0, noAsset = 0; var mats = new HashSet<Material>();
        foreach (var root in scene.GetRootGameObjects())
        {
            sb.AppendLine($"root {root.name} children {root.transform.childCount}");
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                rend++; tris += mf.sharedMesh.triangles.Length / 3;
                if (mr.bounds.size.magnitude > 4f) big++;
                foreach (var m in mr.sharedMaterials) if (m != null && mats.Add(m)) { if (AssetDatabase.Contains(m)) withAssetMat++; else noAsset++; }
            }
        }
        sb.AppendLine($"renderers {rend} tris {tris} big {big} materials {mats.Count} assetMats {withAssetMat} sceneMats {noAsset}");
        EditorSceneManager.CloseScene(scene, true);
        return sb.ToString();
    }
}
