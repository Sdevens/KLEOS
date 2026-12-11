// Contact sheet of the player holding each weapon, seen from 3/4 front. Survey.Weapons(path, yaw)
using System.Threading.Tasks;
using UnityEngine;
using SurvivalGame.DevTools;
using SurvivalGame.Inventory;

public static class Survey
{
    static Texture2D Shoot(float yaw, float distance, float height, int size)
    {
        var p = Dev.Player.transform;
        var go = new GameObject("Survey Cam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 35f;
        Vector3 target = p.position + Vector3.up * 1.0f;
        Vector3 dir = Quaternion.Euler(0f, p.eulerAngles.y + yaw, 0f) * Vector3.forward;
        go.transform.position = target + dir * distance + Vector3.up * (height - 1f);
        go.transform.LookAt(target);
        var rt = new RenderTexture(size, size, 24);
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        return tex;
    }

    public static async Task<string> Weapons(string path, float yaw)
    {
        string[] names = { "Wood Axe", "Short Sword", "Bronze Sword", "Dagger", "Spear", "Staff", "Hunting Bow" };
        int size = 450, cols = 4, rows = 2;
        var sheet = new Texture2D(size * cols, size * rows, TextureFormat.RGB24, false);
        var player = Dev.Player;
        var hotbar = player.GetComponent<PlayerHotbar>();
        string log = "";
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i] == "Wood Axe") { hotbar.ToggleAxe(); }
            else
            {
                Dev.Give(names[i]);
                await Task.Delay(300);
                bool found = false;
                for (int s = 0; s < 5; s++) { hotbar.Select(s); await Task.Delay(120); if (hotbar.HeldItem != null && hotbar.HeldItem.DisplayName == names[i]) { found = true; break; } }
                log += names[i] + (found ? " ok; " : " NOTHELD; ");
            }
            await Task.Delay(900);
            var tex = Shoot(yaw, 3.2f, 1.3f, size);
            sheet.SetPixels((i % cols) * size, (rows - 1 - i / cols) * size, size, size, tex.GetPixels());
            Object.DestroyImmediate(tex);
        }
        System.IO.File.WriteAllBytes(path, sheet.EncodeToPNG());
        return log;
    }
}
