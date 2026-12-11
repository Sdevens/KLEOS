using System.Linq;
using UnityEngine;
public static class Clips
{
    public static string List()
    {
        var all = Resources.LoadAll<AnimationClip>("Characters/StandIn/UAL1_Standard");
        return string.Join(", ", all.Select(c => { var n = c.name; int b = n.LastIndexOf('|'); return (b >= 0 ? n.Substring(b + 1) : n) + $"({c.length:0.0}{(c.isLooping ? ",L" : "")})"; }));
    }
}
