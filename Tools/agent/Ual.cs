using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class Ual
{
    const string Path = "Assets/_Project/Art/Characters/StandIn/UAL1_Standard.fbx";

    public static string Inspect()
    {
        AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceSynchronousImport);
        var sb = new StringBuilder();
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        if (go == null) return "not loaded";
        var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (var s in smrs) sb.AppendLine($"SMR {s.name} verts={s.sharedMesh.vertexCount} bounds={s.sharedMesh.bounds} mats={string.Join(",", s.sharedMaterials.Select(m => m ? m.name : "null"))}");
        var r = go.GetComponentsInChildren<Renderer>(true);
        var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds);
        sb.AppendLine($"bounds {b}");
        var bones = go.GetComponentsInChildren<Transform>(true).Select(t => t.name);
        sb.AppendLine("bones: " + string.Join(" ", bones.Take(80)));
        var clips = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToArray();
        sb.AppendLine($"clips {clips.Length}: " + string.Join(", ", clips.Select(c => $"{c.name}({c.length:0.00})")));
        return sb.ToString();
    }
}
