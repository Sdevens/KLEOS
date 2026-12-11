using System.Collections;
using System.IO;
using SurvivalGame.DevTools.QA;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Trials;
using UnityEngine;

namespace SurvivalGame.DevTools.Perf
{
    /// <summary>
    /// Automatic load-time and hitch run for development builds: start the build with <c>-kleosPerfRun</c> and it plays
    /// the hitch-prone path by itself (start-up to the title, a solo start, Trial 1, the entry window, walking into a
    /// tunnel and its hidden corridor, the City loading during Transit, the first seconds in the City), then writes
    /// <see cref="HitchProbe.Report"/> to <c>perf_build.txt</c> next to the player log and quits. Optional
    /// <c>-kleosPerfOut path</c> chooses the file. Does nothing without the argument or in release builds.
    /// </summary>
    public class PerfAutorun : MonoBehaviour
    {
        private const string Flag = "-kleosPerfRun";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (!Debug.isDebugBuild || Application.isEditor || !HasArg(Flag))
            {
                return;
            }

            GameObject go = new GameObject("Perf Autorun");
            DontDestroyOnLoad(go);
            go.AddComponent<PerfAutorun>();
        }

        private static bool HasArg(string name)
        {
            foreach (string arg in System.Environment.GetCommandLineArgs())
            {
                if (arg == name)
                {
                    return true;
                }
            }

            return false;
        }

        private static string ArgAfter(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }

            return null;
        }

        private UnityEngine.Rendering.GraphicsStateCollection _trace;

        private void Awake()
        {
            // -kleosTraceShaders <file>: record every shader and graphics state used during the run (for ShaderWarmup).
            if (ArgAfter("-kleosTraceShaders") != null)
            {
                _trace = new UnityEngine.Rendering.GraphicsStateCollection();
                _trace.BeginTrace();
            }
        }

        private IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            string output = ArgAfter("-kleosPerfOut") ?? Path.Combine(Path.GetDirectoryName(Application.consoleLogPath) ?? ".", "perf_build.txt");
            HitchProbe.Begin("Boot to title");
            float waitTitle = Time.realtimeSinceStartup + 120f;
            yield return new WaitUntil(() => QaGame.OnTitle || Time.realtimeSinceStartup > waitTitle);
            HitchProbe.Load("Boot to title (since launch)", Time.realtimeSinceStartup);
            HitchProbe.Begin("Title");
            yield return new WaitForSecondsRealtime(4f);

            float started = Time.realtimeSinceStartup;
            HitchProbe.Begin("Solo start (loading)");
            GameSession.Instance.StartSolo();
            yield return Until(() => MatchManager.Instance != null && MatchManager.Instance.State == MatchState.Countdown, 120f);
            HitchProbe.Load("Solo start to countdown", Time.realtimeSinceStartup - started);
            HitchProbe.Begin("Countdown and intro");
            yield return Until(() => QaGame.Phase == TrialPhase.Trial1, 60f);
            HitchProbe.Load("Solo start to Trial 1", Time.realtimeSinceStartup - started);
            Dev.GodMode = true;

            HitchProbe.Begin("Trial 1 (standing)");
            yield return new WaitForSecondsRealtime(8f);

            Dev.EndStep();
            yield return Until(() => QaGame.Phase == TrialPhase.Window1, 15f);
            HitchProbe.Begin("Window 1: walk into tunnel");
            Tunnel tunnel = QaGame.ReachableTunnel(TunnelGroup.CityWall, Dev.Position);
            if (tunnel != null)
            {
                Dev.TeleportTo(tunnel.transform.TransformPoint(0f, 0f, -7f), tunnel.transform.eulerAngles.y);
                yield return new WaitForSecondsRealtime(1f);
                QaWalker.Drive(true);
                yield return QaWalker.FollowTunnel(tunnel, tunnel.HallIndex, 25f, null);
                QaWalker.Stop();
                QaWalker.Drive(false);
            }

            HitchProbe.Begin("Hall (waiting)");
            yield return new WaitForSecondsRealtime(3f);

            started = Time.realtimeSinceStartup;
            HitchProbe.Begin("Transit: City loads");
            Dev.EndStep();
            yield return Until(() => QaGame.IsSceneLoaded("City") && !QaGame.IsSceneLoaded("Outskirts"), 120f);
            HitchProbe.Load("City load (Transit 1)", Time.realtimeSinceStartup - started);
            yield return new WaitForSecondsRealtime(6f);

            HitchProbe.Begin("Into the City");
            Dev.EndStep();
            yield return Until(() => QaGame.Phase == TrialPhase.Trial2, 30f);
            yield return new WaitForSecondsRealtime(4f);
            yield return MeasureDraws();
            yield return new WaitForSecondsRealtime(3f);
            HitchProbe.End();

            string text = $"KLEOS performance run (development build) {System.DateTime.Now:yyyy-MM-dd HH:mm}\n" +
                          $"{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {SystemInfo.processorType}, " +
                          $"{Screen.width}x{Screen.height}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}\n\n" +
                          "City draw stats: " + _drawStats + "\n" + HitchProbe.Report();
            File.WriteAllText(output, text);
            if (_trace != null)
            {
                _trace.EndTrace();
                bool saved = _trace.SaveToFile(ArgAfter("-kleosTraceShaders"));
                Debug.Log($"[PerfAutorun] shader trace {_trace.variantCount} variants, {_trace.totalGraphicsStateCount} states, saved {saved}");
            }

            Debug.Log("[PerfAutorun] wrote " + output);
            Application.Quit();
        }

        private string _drawStats = "not measured";

        // Average draw calls, batches, set-pass calls and triangles over 60 frames (development builds record them).
        private IEnumerator MeasureDraws()
        {
            string[] names = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count" };
            Unity.Profiling.ProfilerRecorder[] recorders = new Unity.Profiling.ProfilerRecorder[names.Length];
            double[] sums = new double[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                recorders[i] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, names[i]);
            }

            yield return null;
            for (int frame = 0; frame < 60; frame++)
            {
                yield return null;
                for (int i = 0; i < names.Length; i++)
                {
                    sums[i] += recorders[i].LastValue;
                }
            }

            System.Text.StringBuilder text = new System.Text.StringBuilder();
            for (int i = 0; i < names.Length; i++)
            {
                text.Append($"{names[i].Replace(" Count", string.Empty)} {sums[i] / 60.0:0}  ");
                recorders[i].Dispose();
            }

            _drawStats = text.ToString();
        }

        private static IEnumerator Until(System.Func<bool> condition, float seconds)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < giveUp)
            {
                yield return null;
            }
        }
    }
}
