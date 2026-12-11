// Finds big mesh pieces with nothing under their edges (floating walls, roofs). Run in play mode with the City loaded.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Float
{
    public static string Scan(string sceneName, float minSize, int max)
    {
        var sb = new StringBuilder();
        var scene = SceneManager.GetSceneByName(sceneName);
        int total = 0, bad = 0;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var mr in root.GetComponentsInChildren<MeshRenderer>())
        {
            var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
            if (mr.bounds.size.magnitude < minSize) continue;
            var lb = mf.sharedMesh.bounds; var t = mr.transform;
            total++;
            // bottom points of the local box: 4 corners + 4 edge mids, inset a little
            var pts = new List<Vector3>();
            float y = lb.min.y;
            foreach (var fx in new[] { 0.05f, 0.5f, 0.95f })
            foreach (var fz in new[] { 0.05f, 0.5f, 0.95f })
                pts.Add(t.TransformPoint(new Vector3(Mathf.Lerp(lb.min.x, lb.max.x, fx), y, Mathf.Lerp(lb.min.z, lb.max.z, fz))));
            float best = 999f; int supported = 0;
            var terrain = Terrain.activeTerrain;
            foreach (var p in pts)
            {
                float support = terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : -999f;
                var hits = Physics.RaycastAll(p + Vector3.up * 1.0f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
                foreach (var h in hits) { if (h.collider.transform.IsChildOf(t)) continue; if (h.point.y <= p.y + 0.3f) support = Mathf.Max(support, h.point.y); }
                float g = Mathf.Max(0f, p.y - support); best = Mathf.Min(best, g); if (g < 0.6f) supported++;
            }
            if (supported == 0 && best > 0.8f && best < 15f && mr.name != "Crate" && mr.name != "Crown" && !mr.name.Contains("Leaf") && !mr.name.Contains("Branch") && !mr.name.Contains("Foliage") && (t.parent == null || (t.parent.name != "Props" && t.parent.name != "Colosseum" && t.parent.name != "House")) && (t.parent == null || t.parent.name != "Wall Block") && mr.name != "Cornice" && mr.name != "Seats" && mr.name != "Cart" && mr.name != "Barricade") { bad++; if (bad <= max) sb.AppendLine($"{mr.name} (parent {(t.parent != null ? t.parent.name : "-")}) @ {t.position:F1} size {mr.bounds.size:F1} support gap {best:F1} supported {supported}/9"); }
        }
        return $"{sceneName}: checked {total}, floating {bad}\n{sb}";
    }
}
