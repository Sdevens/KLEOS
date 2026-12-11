using System.Threading.Tasks;
using UnityEngine;
using SurvivalGame.DevTools;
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
