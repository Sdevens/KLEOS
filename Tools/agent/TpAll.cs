using SurvivalGame.DevTools;
using System.Threading.Tasks;
using UnityEngine;
public static class Tp
{
    public static async Task<string> To(string place, string miniPath, string shotPath, float tod)
    {
        if (!Dev.TeleportTo(place)) return "no place";
        Dev.SetTimeOfDay(tod);
        await Task.Delay(3000);
        string r = Mini.Dump(miniPath);
        Shot.Take(shotPath);
        return r;
    }
}
public static class Mini
{
    public static string Dump(string path)
    {
        var mm = Object.FindFirstObjectByType<SurvivalGame.UI.Minimap>(FindObjectsInactive.Include);
        if (mm == null) return "no minimap";
        var f = typeof(SurvivalGame.UI.Minimap).GetField("_mapCamera", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var cam = (Camera)f.GetValue(mm);
        var rt = cam.targetTexture;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = null;
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        return $"ok cam enabled={cam.enabled} at {cam.transform.position} size {cam.orthographicSize} panelActive={mm.transform.GetChild(0).gameObject.activeSelf}";
    }
}

public static class Shot
{
    public static string Take(string path)
    {
        Camera cam = Camera.main;
        RenderTexture rt = new RenderTexture(1600, 900, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(rt);
        return path;
    }

    public static string Places()
    {
        var names = new System.Collections.Generic.List<string>();
        foreach (var p in SurvivalGame.DevTools.Dev.Places()) names.Add(p.Name);
        return string.Join(", ", names);
    }
}

