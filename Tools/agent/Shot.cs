// Renders the main camera to a PNG (no HUD) for visual checks: Shot.Take(path).
using UnityEngine;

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

public static class View
{
    // Stand at angle/radius on the island map, look toward the target angle/radius; pixel error set on the terrain.
    public static async System.Threading.Tasks.Task<string> From(float angle, float radius, float lookAngle, float lookRadius, float pixelError, string path)
    {
        Vector3 at = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * radius, 0f, Mathf.Cos(angle * Mathf.Deg2Rad) * radius);
        Vector3 look = new Vector3(Mathf.Sin(lookAngle * Mathf.Deg2Rad) * lookRadius, 0f, Mathf.Cos(lookAngle * Mathf.Deg2Rad) * lookRadius);
        at = SurvivalGame.DevTools.Dev.GroundNear(at);
        Vector3 d = look - at;
        SurvivalGame.DevTools.Dev.TeleportTo(at, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        foreach (Terrain t in Terrain.activeTerrains) t.heightmapPixelError = pixelError;
        SurvivalGame.DevTools.Dev.SetTimeOfDay(0.2f);
        await System.Threading.Tasks.Task.Delay(2500);
        return Shot.Take(path);
    }
}
