using UnityEngine;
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
