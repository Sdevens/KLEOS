using UnityEngine;
public static class Shot
{
    public static string Screen(string path) { ScreenCapture.CaptureScreenshot(path); return path; }

    // Renders the island from a fixed high point with the shells shown, to a png.
    public static string Fly(string path, float x, float y, float z, float lx, float ly, float lz, bool shell)
    {
        SurvivalGame.World.SceneShell.Show(shell);
        var go = new GameObject("Fly Cam"); var c = go.AddComponent<Camera>();
        c.farClipPlane = 4000f; c.fieldOfView = 55f;
        go.transform.position = new Vector3(x, y, z); go.transform.rotation = Quaternion.LookRotation(new Vector3(lx, ly, lz) - go.transform.position);
        var rt = new RenderTexture(1280, 720, 24); c.targetTexture = rt; c.Render();
        RenderTexture.active = rt; var tex = new Texture2D(1280, 720); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.Destroy(go); Object.Destroy(rt); Object.Destroy(tex);
        SurvivalGame.World.SceneShell.Show(false);
        return path;
    }
}
