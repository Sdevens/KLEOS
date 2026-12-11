// Close-up checks of the character body: Body.Practice() starts practice; Body.Look(path, yaw, distance, height) renders
// a temporary camera aimed at the local player.
using System.Threading.Tasks;
using UnityEngine;

public static class Body
{
    public static async Task<string> Practice()
    {
        SurvivalGame.Menus.GameSession.Instance.StartPractice();
        for (int i = 0; i < 200 && SurvivalGame.DevTools.Dev.Player == null; i++) await Task.Delay(100);
        await Task.Delay(2000);
        var p = SurvivalGame.DevTools.Dev.Player;
        if (p == null) return "no player";
        var hb = p.GetComponent<SurvivalGame.Combat.HumanoidBody>();
        return hb == null ? "no HumanoidBody" : hb.Root == null ? "body not built" : "ok " + hb.Root.lossyScale;
    }

    public static string Look(string path, float yaw, float distance, float height)
    {
        var p = SurvivalGame.DevTools.Dev.Player.transform;
        var go = new GameObject("Body Cam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 35f;
        Vector3 target = p.position + Vector3.up * 1.0f;
        Vector3 dir = Quaternion.Euler(0f, p.eulerAngles.y + yaw, 0f) * Vector3.forward;
        go.transform.position = target + dir * distance + Vector3.up * (height - 1f);
        go.transform.LookAt(target);
        var rt = new RenderTexture(900, 900, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(900, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        return path;
    }
}

public static class BodyMove
{
    // Runs forward (shift) for a moment and shoots mid-stride from the side; crouch=true crouches first.
    public static async Task<string> Run(string path, bool sprint, bool crouch, float yaw)
    {
        var player = SurvivalGame.DevTools.Dev.Player;
        var controls = player.GetComponent<SurvivalGame.Player.PlayerControls>();
        controls.TestDriven = true;
        if (crouch) { controls.Crouch.Hold(true); await Task.Delay(150); controls.Crouch.Hold(false); await Task.Delay(600); }
        controls.Sprint.Hold(sprint);
        controls.TestMove = new Vector2(0f, 1f);
        await Task.Delay(1300);
        string r = Body.Look(path, yaw, 3.6f, 1.2f);
        controls.TestMove = Vector2.zero;
        controls.Sprint.Hold(false);
        if (crouch) { controls.Crouch.Hold(true); await Task.Delay(150); controls.Crouch.Hold(false); }
        await Task.Delay(500);
        controls.TestDriven = false;
        return r;
    }
}

public static class MobShot
{
    // Spawns one mob of a kind 4 m ahead (frozen in place by god mode on you) and renders it from the front.
    public static async Task<string> Take(string kind, string path, float distance, float aim)
    {
        var at = SurvivalGame.DevTools.Dev.SpotAhead(4f);
        var mob = SurvivalGame.DevTools.Dev.SpawnMob(kind, at);
        if (mob == null) return "no mob " + kind;
        await Task.Delay(600);
        var go = new GameObject("Mob Cam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 35f;
        var t = mob.transform;
        Vector3 target = t.position + Vector3.up * aim;
        go.transform.position = target + t.forward * distance + t.right * (distance * 0.35f) + Vector3.up * 0.4f;
        go.transform.LookAt(target);
        var rt = new RenderTexture(900, 900, 24);
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(900, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.Destroy(mob.gameObject);
        return path;
    }
}
