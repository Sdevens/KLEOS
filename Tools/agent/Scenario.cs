// Agent play-mode scenarios for profiling (run with `unity command script run --file Tools/agent/Scenario.cs --entry Scenario.<Method>`
// while the Editor is in Play Mode). Each returns what it measured.
using System.Diagnostics;
using System.Threading.Tasks;
using SurvivalGame.DevTools;
using SurvivalGame.DevTools.QA;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Trials;
using UnityEngine;

public static class Scenario
{
    private static async Task<bool> Until(System.Func<bool> condition, float seconds)
    {
        Stopwatch clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.Elapsed.TotalSeconds > seconds)
            {
                return false;
            }

            await Task.Delay(50);
        }

        return true;
    }

    /// <summary>From the title screen: Play > Solo until the round is playing. Times each part.</summary>
    public static async Task<string> StartSolo()
    {
        if (!await Until(() => QaGame.OnTitle, 60f))
        {
            return "title never showed";
        }

        Stopwatch clock = Stopwatch.StartNew();
        GameSession.Instance.StartSolo();
        bool counting = await Until(() => MatchManager.Instance != null && MatchManager.Instance.IsSpawned &&
                                          MatchManager.Instance.State == MatchState.Countdown, 120f);
        double toCountdown = clock.Elapsed.TotalSeconds;
        bool playing = await Until(() => MatchManager.Instance != null && MatchManager.Instance.State == MatchState.Playing, 60f);
        return $"countdown {counting} after {toCountdown:0.00} s, playing {playing} after {clock.Elapsed.TotalSeconds:0.00} s";
    }

    /// <summary>Puts the player 7 m in front of the nearest reachable city-wall tunnel and walks in to the end of the long leg.</summary>
    public static async Task<string> WalkIntoTunnel()
    {
        Tunnel tunnel = QaGame.ReachableTunnel(TunnelGroup.CityWall, Dev.Position);
        if (tunnel == null)
        {
            return "no tunnel";
        }

        Dev.GodMode = true;
        Dev.TeleportTo(tunnel.transform.TransformPoint(0f, 0f, -7f), tunnel.transform.eulerAngles.y);
        await Task.Delay(1500);
        QaWalker.Drive(true);
        int deepest = 0;
        MenuManager.Instance.StartCoroutine(QaWalker.FollowTunnel(tunnel, tunnel.HallIndex, 25f, space => deepest = Mathf.Max(deepest, space)));
        await Task.Delay(14000);
        QaWalker.Stop();
        QaWalker.Drive(false);
        return $"deepest space {deepest}, now {tunnel.SpaceOf(Dev.Position)}, mode {tunnel.Mode}";
    }

    /// <summary>Ends steps until the City is loaded (Transit1), timing the load.</summary>
    public static async Task<string> LoadCity()
    {
        Dev.GodMode = true;
        Stopwatch clock = Stopwatch.StartNew();
        Dev.EndStep();
        await Until(() => QaGame.Phase == TrialPhase.Window1, 10f);
        Dev.EndStep();
        bool loaded = await Until(() => QaGame.IsSceneLoaded("City") && !QaGame.IsSceneLoaded("Outskirts"), 120f);
        return $"city loaded {loaded} after {clock.Elapsed.TotalSeconds:0.00} s, phase {QaGame.Phase}";
    }

    public static string Phase()
    {
        return $"phase {QaGame.Phase}, playing {Application.isPlaying}, fps {1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0}";
    }
}
