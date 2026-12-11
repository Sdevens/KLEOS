using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using SurvivalGame.DevTools;
using SurvivalGame.DevTools.QA;
using SurvivalGame.Menus;
using SurvivalGame.Trials;
using UnityEngine;

public class FrameLog : MonoBehaviour
{
    public static FrameLog I;
    public List<string> Rows = new List<string>();
    public float Worst;
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        var p = Dev.Player != null ? Dev.Player.transform.position : Vector3.zero;
        string ph = QaGame.Phase.ToString();
        Rows.Add($"{Time.unscaledTime:F2}|{dt * 1000:F0}|{ph}|{p.x:F1},{p.y:F1},{p.z:F1}|city={(QaGame.IsSceneLoaded("City") ? 1 : 0)} out={(QaGame.IsSceneLoaded("Outskirts") ? 1 : 0)}");
        if (dt > Worst) Worst = dt;
    }
}

public static class TunnelRepro
{
    public static async Task<string> Run()
    {
        var go = new GameObject("FrameLog"); FrameLog.I = go.AddComponent<FrameLog>();
        Dev.GodMode = true;
        Dev.EndStep();                       // Trial 1 -> window
        for (int i = 0; i < 100 && QaGame.Phase != TrialPhase.Window1; i++) await Task.Delay(100);
        Tunnel tunnel = QaGame.ReachableTunnel(TunnelGroup.CityWall, Dev.Position);
        Dev.TeleportTo(tunnel.transform.TransformPoint(0f, 0f, -7f), tunnel.transform.eulerAngles.y);
        await Task.Delay(1500);
        QaWalker.Drive(true);
        MenuManager.Instance.StartCoroutine(QaWalker.FollowTunnel(tunnel, tunnel.HallIndex, 25f, space => { }));
        await Task.Delay(30000);
        QaWalker.Stop(); QaWalker.Drive(false);
        var log = FrameLog.I; var sb = new StringBuilder();
        foreach (var r in log.Rows) { var parts = r.Split('|'); if (float.Parse(parts[1]) >= 40) sb.AppendLine(r); }
        sb.AppendLine("--- phase changes");
        string last = ""; foreach (var r in log.Rows) { var parts = r.Split('|'); if (parts[2] != last) { last = parts[2]; sb.AppendLine(r); } }
        Object.Destroy(go);
        return $"frames {log.Rows.Count} worst {log.Worst * 1000:F0} ms\n" + sb;
    }

    public static string Report(float over)
    {
        var sb = new StringBuilder();
        foreach (var r in FrameLog.I.Rows)
        {
            var parts = r.Split('|');
            if (float.Parse(parts[1]) >= over) sb.AppendLine(r);
        }
        return $"frames {FrameLog.I.Rows.Count} worst {FrameLog.I.Worst * 1000:F0} ms\n" + sb;
    }

    public static string Track(int from, int count)
    {
        var sb = new StringBuilder();
        for (int i = from; i < Mathf.Min(FrameLog.I.Rows.Count, from + count); i++) sb.AppendLine(FrameLog.I.Rows[i]);
        return sb.ToString();
    }
}
