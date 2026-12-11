using System.Linq;
using System.Text;
using UnityEngine;
public static class Inspect
{
    public static string Body()
    {
        var p = SurvivalGame.DevTools.Dev.Player;
        var hb = p.GetComponent<SurvivalGame.Combat.HumanoidBody>();
        var sb = new StringBuilder();
        sb.AppendLine("HeadWidth " + hb.HeadWidth);
        var rig = p.GetComponent<SurvivalGame.Combat.CharacterRig>();
        var head = rig.Head;
        sb.AppendLine("rig.Head pos " + head.position + " world scale " + head.lossyScale);
        foreach (Transform c in head) { sb.AppendLine($" child {c.name} lp={c.localPosition} ls={c.localScale}  kids={c.childCount}"); if (c.name.Contains("Helmet")) foreach (Transform g in c) sb.AppendLine($"   {g.name} lp={g.localPosition} ls={g.localScale}"); }
        var hbone = hb.Root.GetComponentsInChildren<Transform>().First(t => t.name == "Head");
        sb.AppendLine("bone pos " + hbone.position + " scale " + hbone.lossyScale);
        return sb.ToString();
    }
}
