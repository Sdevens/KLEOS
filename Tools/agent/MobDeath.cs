using System.Threading.Tasks;
using UnityEngine;
using SurvivalGame.DevTools;
public static class MobDeath
{
    static Texture2D Shot(Transform t, float size)
    {
        var go = new GameObject("Mob Cam"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 35f;
        Vector3 target = t.position + Vector3.up * 0.8f;
        go.transform.position = target + t.right * 4.5f + t.forward * 1.2f + Vector3.up * 0.8f; go.transform.LookAt(target);
        var rt = new RenderTexture(450, 450, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(450, 450, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 450, 450), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go); return tex;
    }
    public static async Task<string> Run(string kind, string path)
    {
        var mob = Dev.SpawnMob(kind, Dev.SpotAhead(5f));
        if (mob == null) return "no mob";
        await Task.Delay(800);
        var sheet = new Texture2D(450 * 4, 450, TextureFormat.RGB24, false);
        float[] times = { 0f, 0.4f, 1.0f, 3.2f };
        var h = mob.GetComponent<SurvivalGame.Combat.Health>();
        for (int i = 0; i < times.Length; i++)
        {
            if (i == 1) h.Kill();
            if (i > 0) await Task.Delay((int)((times[i] - times[i - 1]) * 1000));
            var tx = Shot(mob.transform, 450); sheet.SetPixels(i * 450, 0, 450, 450, tx.GetPixels()); Object.DestroyImmediate(tx);
        }
        System.IO.File.WriteAllBytes(path, sheet.EncodeToPNG());
        return "ok";
    }
}
public static class SoloStart
{
    public static async Task<string> Go()
    {
        SurvivalGame.Menus.GameSession.Instance.StartSolo();
        for (int i = 0; i < 300 && Dev.Player == null; i++) await Task.Delay(100);
        await Task.Delay(4000);
        return Dev.Player == null ? "no player" : "solo ok " + (SurvivalGame.AI.MobSpawnManager.Instance != null);
    }
}
