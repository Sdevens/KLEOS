using UnityEngine;
public static class Layers
{
    public static string Go()
    {
        string s = "";
        for (int i = 0; i < 32; i++) { var n = LayerMask.LayerToName(i); if (n != "") s += i + ":" + n + " "; }
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.name.ToLower().Contains("sea") || r.name.ToLower().Contains("water") || r.name.ToLower().Contains("ocean")) s += "\n" + r.name + " layer=" + LayerMask.LayerToName(r.gameObject.layer) + " shader=" + r.sharedMaterial?.shader.name + " pos=" + r.transform.position + " b=" + r.bounds.size;
        return s;
    }
}
