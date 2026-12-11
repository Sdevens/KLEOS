using UnityEngine;
using System.Text;
public static class Cols {
  public static string Run(float cx, float cz, float rad) {
    var sb = new StringBuilder(); int n=0, bad=0;
    foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)) {
      if (mr.name != "Awning" && mr.name != "Stall Post") continue;
      var b = mr.bounds; if (Mathf.Abs(b.center.x-cx)>rad || Mathf.Abs(b.center.z-cz)>rad) continue;
      n++;
      float bottom = b.min.y;
      // ray from just above bottom center downward, ignoring self
      var hits = Physics.RaycastAll(new Vector3(b.center.x, bottom + 0.3f, b.center.z), Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
      float best = 99; foreach (var h in hits) { if (h.collider.transform.IsChildOf(mr.transform)) continue; best = Mathf.Min(best, h.distance - 0.3f); }
      if (best > 0.05f && best < 50f) { bad++; if (bad<30) sb.AppendLine($"{mr.transform.parent?.name} col @ {b.center:F1} bottom {bottom:F2} gap {best:F2}"); }
    }
    return $"columns {n}, floating {bad}\n"+sb;
  }
}
