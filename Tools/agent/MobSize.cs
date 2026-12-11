using UnityEngine;
public static class MobSize
{
    public static string Of(string kind)
    {
        var prefab = Resources.Load<GameObject>("Mobs/" + kind);
        if (prefab == null) return "none";
        var cap = prefab.GetComponent<CapsuleCollider>();
        var model = prefab.transform.Find("Model");
        string s = $"capsule h={cap?.height} r={cap?.radius} rootScale={prefab.transform.localScale} modelScale={model?.localScale}\n";
        foreach (var r in model.GetComponentsInChildren<Renderer>(true)) s += $"{r.name} b.max.y={r.bounds.max.y:0.00} b.min.y={r.bounds.min.y:0.00}\n";
        return s;
    }
}
