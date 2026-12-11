using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// Runs the automated QA suite in play mode: every stage in <see cref="QaPlan"/> in order, each with a real-time
    /// limit, catching console errors and exceptions per stage, then writes the report (Logs/QA/qa_report.txt in the
    /// project, with screenshots in Logs/QA/shots). Started from KLEOS > QA > Run Full Suite, from the F1 panel, or by
    /// code with <see cref="Run"/>. Editor and development builds only.
    /// </summary>
    public class QaRunner : MonoBehaviour
    {
#if UNITY_EDITOR
        /// <summary>Set by the editor menu before entering play mode: start the suite once the title screen is up.</summary>
        public const string PendingKey = "KleosQaPending";

        /// <summary>Set by the editor menu: leave play mode when the suite is done.</summary>
        public const string ExitKey = "KleosQaExitAfter";

        /// <summary>Set by the editor menu: the world audit's result line, put at the top of the report.</summary>
        public const string AuditKey = "KleosQaWorldAudit";
#endif

        private static QaRunner _instance;
        private readonly List<QaResult> _results = new List<QaResult>();
        private readonly List<string> _errors = new List<string>();
        private string _currentStage = string.Empty;
        private int _stageErrors;
        private bool _stageCrashed;
        private string _only;

        public static bool IsRunning => _instance != null && _instance._running;

        /// <summary>The stage running now and how far the suite is, for the F1 panel.</summary>
        public static string Status { get; private set; } = string.Empty;

        /// <summary>The last finished run's summary line ("62 passed, 0 failed ...").</summary>
        public static string LastSummary { get; private set; } = string.Empty;

        /// <summary>Where the reports go.</summary>
        public static string Folder => Application.isEditor
            ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "QA"))
            : Path.Combine(Application.persistentDataPath, "QA");

        public static string ReportPath => Path.Combine(Folder, "qa_report.txt");

        private bool _running;
        private SurvivalGame.Trials.TrialPhase _lastPhase;

        /// <summary>Starts the whole suite, or only the stages whose names contain `only`. Needs the title screen.</summary>
        public static void Run(string only = null)
        {
            if (!Debug.isDebugBuild || IsRunning)
            {
                return;
            }

            if (_instance == null)
            {
                GameObject holder = new GameObject("QA Runner");
                DontDestroyOnLoad(holder);
                _instance = holder.AddComponent<QaRunner>();
            }

            _instance._only = only;
            _instance.StartCoroutine(_instance.RunAll());
        }

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfAsked()
        {
            if (UnityEditor.SessionState.GetBool(PendingKey, false))
            {
                UnityEditor.SessionState.SetBool(PendingKey, false);
                Run(UnityEditor.SessionState.GetString("KleosQaOnly", string.Empty) is { Length: > 0 } only ? only : null);
            }
        }
#endif

        /// <summary>The F1 panel's QA section.</summary>
        public static void DrawPanel(bool host)
        {
            GUILayout.Label(IsRunning ? $"RUNNING: {Status}" : LastSummary.Length > 0 ? $"Last run: {LastSummary}" : "Not run yet in this session.");
            GUILayout.Label("Leave to the title screen first: the suite starts its own games.");
            GUI.enabled = !IsRunning;
            if (GUILayout.Button("Run the full suite (a few minutes)"))
            {
                Run();
            }

            GUI.enabled = true;
            GUILayout.Label($"Report: {ReportPath}");
        }

        private void OnEnable()
        {
            Application.logMessageReceived += Capture;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= Capture;
        }

        private void Capture(string message, string stack, LogType type)
        {
            if (!_running || type == LogType.Log || type == LogType.Warning)
            {
                return;
            }

            if (message.StartsWith("[QA]"))
            {
                return;
            }

            _stageErrors++;
            string first = stack.Split('\n')[0];
            _errors.Add($"[{_currentStage}] {type}: {message.Split('\n')[0]}" + (first.Length > 0 ? $"  at {first}" : string.Empty));
            if (type == LogType.Exception && stack.Contains("DevTools.QA."))
            {
                _stageCrashed = true;
            }
        }

        private IEnumerator RunAll()
        {
            _running = true;
            _results.Clear();
            _errors.Clear();
            float started = Time.realtimeSinceStartup;
            SurvivalGame.DevTools.Perf.HitchProbe.Clear();
            string folder = Folder;
            try
            {
                if (Directory.Exists(Path.Combine(folder, "shots")))
                {
                    Directory.Delete(Path.Combine(folder, "shots"), true);
                }

                Directory.CreateDirectory(Path.Combine(folder, "shots"));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[QA] could not clear the shots folder: " + exception.Message);
            }

            QaContext context = new QaContext(_results, folder, started);
#if UNITY_EDITOR
            // Checks the editor ran before play mode (text keys, the world audit).
            string editorChecks = UnityEditor.SessionState.GetString("KleosQaEditorChecks", string.Empty);
            UnityEditor.SessionState.SetString("KleosQaEditorChecks", string.Empty);
            context.Stage = "Editor checks";
            foreach (string line in editorChecks.Split('\n'))
            {
                string[] parts = line.Split('|');
                if (parts.Length == 3)
                {
                    context.Check(parts[1], parts[0] == "PASS", parts[2]);
                }
            }
#endif
            List<QaStage> stages = QaPlan.Stages();
            int number = 0;
            foreach (QaStage stage in stages)
            {
                number++;
                if (stage.OnlyWhenAsked && string.IsNullOrEmpty(_only))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(_only) && !Array.Exists(_only.Split('|'),
                        part => stage.Name.IndexOf(part.Trim(), StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }

                context.Stage = stage.Name;
                _currentStage = stage.Name;
                Status = $"{number}/{stages.Count} {stage.Name}";
                if (stage.NeedsEarlierStages && context.Blocked)
                {
                    context.Skip("Stage " + stage.Name, "blocked: " + context.BlockedReason);
                    continue;
                }

                _stageErrors = 0;
                _stageCrashed = false;
                float stageStart = Time.realtimeSinceStartup;
                SurvivalGame.DevTools.Perf.HitchProbe.Begin(stage.Name);
                bool done = false;
                IEnumerator body = stage.Run(context);
                Coroutine routine = StartCoroutine(Track(body, () => done = true));
                while (!done && !_stageCrashed && Time.realtimeSinceStartup - stageStart < stage.RealTimeout)
                {
                    // Every trial phase change goes in the report, with its time, to read failures against.
                    SurvivalGame.Trials.TrialPhase phase = QaGame.Phase;
                    if (phase != _lastPhase)
                    {
                        _lastPhase = phase;
                        context.Info("Phase", phase.ToString());
                    }

                    yield return null;
                }

                if (!done)
                {
                    StopCoroutine(routine);
                    context.Check($"Stage finished in time", false,
                        _stageCrashed ? "the stage threw an exception (see console errors)" : $"stopped after {stage.RealTimeout:0} s");
                    context.Blocked = true;
                    context.BlockedReason = $"{stage.Name} did not finish";
                }

                QaWalker.Drive(false);
                Dev.FlyInput = null;
                context.Check("No console errors or exceptions", _stageErrors == 0, _stageErrors == 0 ? string.Empty : $"{_stageErrors} (listed at the end)");
                context.Info("Stage time", $"{Time.realtimeSinceStartup - stageStart:0.0} s real");
                SurvivalGame.DevTools.Perf.HitchProbe.Segment frames = SurvivalGame.DevTools.Perf.HitchProbe.End();
                if (frames != null && frames.Frames.Count > 0)
                {
                    context.Info("Frames", $"median {frames.Median:0.0} ms, p99 {frames.P99:0.0}, worst {frames.Max:0}, hitches {frames.Hitches}");
                }
            }

            Dev.SetTimeScale(1f);
            QaWalker.Drive(false);
            _running = false;
            WriteReport(started);
            Status = string.Empty;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(ExitKey, false))
            {
                UnityEditor.SessionState.SetBool(ExitKey, false);
                UnityEditor.EditorApplication.isPlaying = false;
            }
#endif
        }

        // Runs a stage and calls `finished` when it ends normally.
        private static IEnumerator Track(IEnumerator body, Action finished)
        {
            yield return body;
            finished();
        }

        private void WriteReport(float started)
        {
            int pass = 0;
            int fail = 0;
            int skip = 0;
            int human = 0;
            foreach (QaResult result in _results)
            {
                pass += result.Outcome == QaOutcome.Pass ? 1 : 0;
                fail += result.Outcome == QaOutcome.Fail ? 1 : 0;
                skip += result.Outcome == QaOutcome.Skipped ? 1 : 0;
                human += result.Outcome == QaOutcome.Human ? 1 : 0;
            }

            LastSummary = $"{(fail == 0 && skip == 0 ? "PASSED" : "FAILED")}: {pass} passed, {fail} failed, {skip} skipped, " +
                          $"{_errors.Count} console errors, {Time.realtimeSinceStartup - started:0} s";
            StringBuilder text = new StringBuilder();
            text.AppendLine("KLEOS QA REPORT  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            text.AppendLine(LastSummary);
            text.AppendLine($"Screen {Screen.width} x {Screen.height}, Unity {Application.unityVersion}");
#if UNITY_EDITOR
            string audit = UnityEditor.SessionState.GetString(AuditKey, string.Empty);
            if (audit.Length > 0)
            {
                text.AppendLine("World audit: " + audit);
            }
#endif
            text.AppendLine();
            if (fail > 0)
            {
                text.AppendLine("FAILURES");
                foreach (QaResult result in _results)
                {
                    if (result.Outcome == QaOutcome.Fail)
                    {
                        text.AppendLine($"  {result.Stage}: {result}");
                    }
                }

                text.AppendLine();
            }

            string stage = null;
            foreach (QaResult result in _results)
            {
                if (result.Stage != stage)
                {
                    stage = result.Stage;
                    text.AppendLine();
                    text.AppendLine("== " + stage);
                }

                text.AppendLine("  " + result);
            }

            if (human > 0)
            {
                text.AppendLine();
                text.AppendLine("FOR A PERSON (feel, look, sound)");
                foreach (QaResult result in _results)
                {
                    if (result.Outcome == QaOutcome.Human)
                    {
                        text.AppendLine($"  {result.Name}: {result.Detail}");
                    }
                }
            }

            text.AppendLine();
            text.AppendLine($"CONSOLE ERRORS ({_errors.Count})");
            foreach (string error in _errors)
            {
                text.AppendLine("  " + error);
            }

            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(ReportPath, text.ToString());
            }
            catch (Exception exception)
            {
                Debug.LogError("[QA] could not write the report: " + exception.Message);
            }

            Debug.Log($"[QA] {LastSummary}. Report: {ReportPath}");
        }
    }
}
