using System.Threading.Tasks;
using UnityEngine;
using SurvivalGame.DevTools;
public static class Armor
{
    public static async Task<string> Wear()
    {
        foreach (var n in new[] { "Leather Helmet", "Leather Chestplate", "Leather Leggings", "Leather Boots" }) { Dev.Give(n); await Task.Delay(200); }
        await Task.Delay(1500);
        return "worn";
    }
}
