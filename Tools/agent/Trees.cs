// Finds trees whose lowest point hangs above the ground (run in play mode with the trial scenes loaded).
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static class Trees
{
    public static string Scan()
    {
        var sb = new StringBuilder();
        int total = 0, bad = 0;
        var seen = new HashSet<Transform>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            string n = t.name;
            string ln = n.ToLowerInvariant(); bool tree = ln.Contains("tree") || ln.Contains("cypress") || ln.Contains("olive") || ln.Contains("pine") || ln.Contains("trunk") || n.StartsWith("Tree") || n == "Trunk" || n == "Dead Tree" || n.Contains("Orchard Tree") || n.StartsWith("Dying Tree") || t.GetComponent<SurvivalGame.World.ChoppableTree>() != null;
            if (!tree || t.GetComponent<Renderer>() == null && t.childCount == 0) continue;
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            if (!seen.Add(t)) continue;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Vector3 foot = new Vector3(t.position.x, b.min.y, t.position.z);
            total++;
            if (Physics.Raycast(foot + Vector3.up * 0.5f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore))
            {
                float gap = foot.y - hit.point.y;
                if (gap > 0.35f) { bad++; sb.AppendLine($"{t.name} @ {t.position:F1} gap {gap:F2} over {hit.collider.name}"); }
            }
        }
        return $"trees {total}, floating {bad}\n{sb}";
    }
}

public static class Orchard
{
    public static string Dying()
    {
        var sb = new StringBuilder();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t.name != "Dying Tree" && t.name != "Old Orchard" && t.name != "Well Bucket") continue;
            var rs = t.GetComponentsInChildren<Renderer>(true);
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float g = Physics.Raycast(new Vector3(t.position.x, 200f, t.position.z), Vector3.down, out var h, 400f) ? h.point.y : -999;
            sb.AppendLine($"{t.name} pos {t.position:F1} active {t.gameObject.activeInHierarchy} bounds {b.min.y:F1}..{b.max.y:F1} ground {g:F1} children {t.childCount}");
        }
        return sb.ToString();
    }
}
