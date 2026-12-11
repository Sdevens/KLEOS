// Play-mode checks of the bean: Bean.Practice() starts practice; Bean.Views(path) renders front/side/back; Bean.Strip(...) a frame sequence.
// Run with: unity command script run --file Tools/agent/Bean.cs --entry Bean.<Method> (Editor in Play Mode)
using System.Collections.Generic;
using System.Threading.Tasks;
using SurvivalGame.DevTools;
using UnityEngine;

public static class Bean
{
    public static async Task<string> Practice()
    {
        SurvivalGame.Menus.GameSession.Instance.StartPractice();
        for (int i = 0; i < 200 && Dev.Player == null; i++) await Task.Delay(100);
        await Task.Delay(2500);
        var p = Dev.Player;
        if (p == null) return "no player";
        var v = p.GetComponent<SurvivalGame.Characters.CharacterVisuals>();
        return v == null ? "no CharacterVisuals" : $"assembled={v.IsAssembled} onlyBean={v.HasOnlyTheBean} pos={p.transform.position}";
    }

    // One camera render of the player. yaw: 0 front, 90 right side, 180 back (relative to the body's facing).
    public static Texture2D Look(float yaw, float distance = 3.4f, float height = 1.0f, int size = 420, float fov = 32f)
    {
        var p = Dev.Player.transform;
        var go = new GameObject("Bean Cam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = fov;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
        Vector3 target = p.position + Vector3.up * 0.95f;
        Vector3 dir = Quaternion.Euler(0f, p.eulerAngles.y + yaw, 0f) * Vector3.forward;
        go.transform.position = target + dir * distance + Vector3.up * (height - 0.95f);
        go.transform.LookAt(target);
        var rt = new RenderTexture(size, size, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
        return tex;
    }

    public static string Save(List<Texture2D> tiles, int columns, string path)
    {
        int size = tiles[0].width;
        int rows = (tiles.Count + columns - 1) / columns;
        var sheet = new Texture2D(size * columns, size * rows, TextureFormat.RGB24, false);
        for (int i = 0; i < tiles.Count; i++)
        {
            int cx = (i % columns) * size, cy = (rows - 1 - i / columns) * size;
            sheet.SetPixels(cx, cy, size, size, tiles[i].GetPixels());
            Object.DestroyImmediate(tiles[i]);
        }
        sheet.Apply();
        System.IO.File.WriteAllBytes(path, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        return path;
    }

    // Front, side and back of the character as it is right now.
    public static string Views(string path)
    {
        return Save(new List<Texture2D> { Look(0f), Look(90f), Look(180f) }, 3, path);
    }

    // `count` frames `interval` ms apart from one angle.
    public static async Task<string> Strip(string path, float yaw, int count, int interval, int columns = 6, float distance = 3.4f)
    {
        var tiles = new List<Texture2D>();
        for (int i = 0; i < count; i++)
        {
            tiles.Add(Look(yaw, distance, 1.0f, 300));
            await Task.Delay(interval);
        }
        return Save(tiles, columns, path);
    }

    public static async Task<string> Drive(string path, string what, float yaw, int count = 12, int interval = 60)
    {
        var player = Dev.Player;
        var c = player.GetComponent<SurvivalGame.Player.PlayerControls>();
        c.TestDriven = true;
        switch (what)
        {
            case "walk": c.TestMove = new Vector2(0, 1); break;
            case "run": c.TestMove = new Vector2(0, 1); c.Sprint.Hold(true); break;
            case "sprint": c.TestMove = new Vector2(0, 1); c.Sprint.Hold(true); await Task.Delay(100); c.Sprint.Hold(false); c.AutoSprint.Hold(true); break;
        }
        await Task.Delay(900);
        string r = await Strip(path, yaw, count, interval);
        c.TestMove = Vector2.zero; c.Sprint.Hold(false); c.AutoSprint.Hold(false);
        await Task.Delay(300);
        c.TestDriven = false;
        return r;
    }
}

public static class BeanGear
{
    public static string Armor(bool on)
    {
        var inv = Dev.Player.GetComponent<SurvivalGame.Inventory.PlayerInventory>();
        if (on)
        {
            foreach (string n in new[] { "Leather Helmet", "Leather Chestplate", "Leather Leggings", "Leather Boots" }) Dev.Give(n);
            return "given";
        }
        foreach (SurvivalGame.Inventory.ArmorSlot s in new[] { SurvivalGame.Inventory.ArmorSlot.Helmet, SurvivalGame.Inventory.ArmorSlot.Chest, SurvivalGame.Inventory.ArmorSlot.Legs, SurvivalGame.Inventory.ArmorSlot.Boots })
            inv.RemoveArmor(s);
        return "removed";
    }
}

public static class BeanTests
{
    public static string Arena()
    {
        Dev.GodMode = true;
        return Dev.TeleportTo("Colosseum arena (middle)") ? "ok " + Dev.Position : "no place";
    }

    // items: "Short Sword+Dagger" (all given after emptying the loadout); button: attack | kick | axe | heavy
    public static async Task<string> Weapon(string items, string path, float yaw, string button)
    {
        var p = Dev.Player;
        var inv = p.GetComponent<SurvivalGame.Inventory.PlayerInventory>();
        var hotbar = p.GetComponent<SurvivalGame.Inventory.PlayerHotbar>();
        for (int i = 0; i < 5; i++) inv.Unequip(i);
        await Task.Delay(300);
        foreach (string item in items.Split('+')) { Dev.Give(item); await Task.Delay(250); }
        int slot = -1;
        for (int i = 0; i < 5; i++) { if (hotbar.GetWeaponInSlot(i) != null) { slot = i; break; } }
        if (button == "axe") hotbar.Select(inv.AxeSlot);
        else if (button == "bow") hotbar.Select(2);
        else if (slot >= 0) hotbar.Select(slot);
        else return "no weapon in loadout for " + items;
        await Task.Delay(1000);
        var c = p.GetComponent<SurvivalGame.Player.PlayerControls>();
        c.TestDriven = true;
        if (button == "kick") c.Kick.TapNextFrame();
        else if (button == "heavy" || button == "bow") c.Attack.Hold(true);
        else c.Attack.TapNextFrame();
        string r = await Bean.Strip(path, yaw, 12, button == "heavy" || button == "bow" ? 90 : 45);
        c.Attack.Hold(false);
        await Task.Delay(500);
        c.TestDriven = false;
        return r + " weapon " + p.GetComponent<SurvivalGame.Combat.PlayerCombat>().Weapon.name;
    }

    public static async Task<string> Hit(string path, int reaction, float yaw)
    {
        var combat = Dev.Player.GetComponent<SurvivalGame.Combat.PlayerCombat>();
        combat.React((SurvivalGame.Combat.HitReaction)reaction);
        return await Bean.Strip(path, yaw, 12, 80);
    }

    public static async Task<string> Jump(string path, float yaw)
    {
        var c = Dev.Player.GetComponent<SurvivalGame.Player.PlayerControls>();
        c.TestDriven = true;
        c.Jump.TapNextFrame();
        string r = await Bean.Strip(path, yaw, 12, 70);
        c.TestDriven = false;
        return r;
    }

    public static async Task<string> Crouch(string path, float yaw, bool moving)
    {
        var c = Dev.Player.GetComponent<SurvivalGame.Player.PlayerControls>();
        c.TestDriven = true;
        c.Crouch.Hold(true);
        if (moving) c.TestMove = new Vector2(0, 1);
        await Task.Delay(700);
        string r = await Bean.Strip(path, yaw, 6, 90, 6);
        c.TestMove = Vector2.zero;
        c.Crouch.Hold(false);
        await Task.Delay(400);
        c.TestDriven = false;
        return r;
    }

    public static async Task<string> Turn(string path, float yaw)
    {
        var c = Dev.Player.GetComponent<SurvivalGame.Player.PlayerControls>();
        c.TestDriven = true;
        c.Sprint.Hold(true);
        c.TestMove = new Vector2(0, 1);
        await Task.Delay(700);
        c.TestMove = new Vector2(1, 0);
        string r = await Bean.Strip(path, yaw, 12, 60);
        c.TestMove = Vector2.zero;
        c.Sprint.Hold(false);
        await Task.Delay(300);
        c.TestDriven = false;
        return r;
    }

    public static string Ladders()
    {
        return "ladders " + SurvivalGame.World.Ladder.All.Count;
    }
}

public static class BeanTraverse
{
    // Finds a low wall near the player, stands 4 m in front of it and runs at it; returns a frame strip of the mantle/vault.
    public static async Task<string> Mantle(string path, float yaw, string nameHas)
    {
        var p = Dev.Player.transform;
        Collider best = null; float bestD = 1e9f;
        foreach (var col in Physics.OverlapSphere(p.position, 60f))
        {
            if (col.isTrigger || col is TerrainCollider || col.GetComponentInParent<SurvivalGame.Player.PlayerController>() != null) continue;
            var b = col.bounds;
            if (!col.name.Contains(nameHas)) continue;
            float d = Vector3.Distance(p.position, b.center);
            if (d < bestD && d > 3f) { bestD = d; best = col; }
        }
        if (best == null) return "no wall";
        var bb = best.bounds;
        Vector3 toward = (bb.center - p.position); toward.y = 0f; toward.Normalize();
        // approach along the shorter horizontal axis of the wall
        Vector3 axis = bb.size.x < bb.size.z ? Vector3.right : Vector3.forward;
        if (Vector3.Dot(axis, toward) < 0f) axis = -axis;
        Vector3 start = new Vector3(bb.center.x, 0f, bb.center.z) - axis * (Mathf.Max(bb.extents.x * Mathf.Abs(axis.x), bb.extents.z * Mathf.Abs(axis.z)) + 4f);
        Dev.TeleportTo(Dev.GroundNear(start), Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg);
        await Task.Delay(800);
        var c = Dev.Player.GetComponent<SurvivalGame.Player.PlayerControls>();
        c.TestDriven = true;
        c.Sprint.Hold(true);
        c.TestMove = new Vector2(0, 1);
        await Task.Delay(350);
        string r = await Bean.Strip(path, yaw, 12, 55);
        c.TestMove = Vector2.zero; c.Sprint.Hold(false);
        await Task.Delay(300);
        c.TestDriven = false;
        var t = Dev.Player.GetComponent<SurvivalGame.Characters.CharacterVisuals>().Animator;
        return r + " wall " + best.name + " h " + (bb.max.y) + " traversal " + t.Traversal;
    }
}

public static class BeanPose
{
    // Holds a traversal pose (1 climb, 2 mantle, 3 vault) for a strip.
    public static async Task<string> Hold(string path, float yaw, int kind, float progress, float climb, bool sweep)
    {
        var a = Dev.Player.GetComponent<SurvivalGame.Characters.CharacterVisuals>().Animator;
        var tiles = new List<Texture2D>();
        for (int i = 0; i < 12; i++)
        {
            a.TestTraversal((SurvivalGame.Player.TraversalKind)kind, sweep ? i / 11f : progress, climb);
            await Task.Delay(70);
            tiles.Add(Bean.Look(yaw, 3.4f, 1.0f, 300));
        }
        a.TestTraversal(SurvivalGame.Player.TraversalKind.None, 0f, 0f);
        return Bean.Save(tiles, 6, path);
    }

    public static string Bot()
    {
        var bot = Dev.AddBot(Dev.SpotAhead(3.5f));
        return bot == null ? "no bot" : "bot " + bot.name;
    }

    public static string Mob(string kind)
    {
        var mob = Dev.SpawnMob(kind, Dev.SpotAhead(3.2f) + Vector3.right * 1.2f);
        return mob == null ? "no mob" : "mob " + mob.name;
    }

    public static string Shot(string path, float yaw, float dist)
    {
        return Bean.Save(new List<Texture2D> { Bean.Look(yaw, dist, 1.1f, 700, 40f) }, 1, path);
    }
}
