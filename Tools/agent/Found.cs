using UnityEngine;
using System.Text;
public static class Found {
  public static string Run() {
    var t = Terrain.activeTerrain; var sb = new StringBuilder(); int n=0, bad=0;
    foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)) {
      var nm = mr.name; if (nm != "Foundation" && nm != "Base" && nm != "Stoa Base") continue;
      n++; var b = mr.bounds; float worst = 0;
      for (int i=0;i<5;i++){ Vector3 p = i==4? b.center : new Vector3(i%2==0?b.min.x:b.max.x,0,i<2?b.min.z:b.max.z);
        if(i==4||true){ float g = b.min.y - (t.SampleHeight(new Vector3(p.x,0,p.z)) + t.transform.position.y); if (g>worst) worst=g; } }
      if (worst > 0.35f) { bad++; if (bad<=40) sb.AppendLine($"{mr.transform.parent?.name}/{nm} @ {b.center:F0} gap {worst:F2}"); }
    }
    return $"checked {n}, gaps>0.35: {bad}\n" + sb;
  }
}
