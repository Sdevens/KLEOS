using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SurvivalGame.DevTools.QA;
using SurvivalGame.Menus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > QA: runs the automated QA suite. Editor-side checks first (every menu text key exists; optionally the
    /// world audit), then play mode on TestMap, where <see cref="QaRunner"/> runs every stage and writes
    /// Logs/QA/qa_report.txt, then play mode stops.
    /// </summary>
    public static class QaMenu
    {
        public const string EditorChecksKey = "KleosQaEditorChecks";
        private const string TestMap = "Assets/_Project/Scenes/TestMap.unity";

        [MenuItem("KLEOS/QA/Run Full Suite")]
        public static void RunSuite()
        {
            Start(false, string.Empty);
        }

        [MenuItem("KLEOS/QA/Run Full Suite + World Audit")]
        public static void RunSuiteWithAudit()
        {
            Start(true, string.Empty);
        }

        /// <summary>For scripts: only the stages whose names contain `only` (empty: all).</summary>
        public static void RunStages(string only)
        {
            Start(false, only);
        }

        /// <summary>Renders the look book (fixed views at every time of day) into Overhaul/&lt;label&gt;.</summary>
        public static void RunLookBook(string label)
        {
            UnityEngine.PlayerPrefs.SetString(QaLookStage.LabelKey, string.IsNullOrEmpty(label) ? "Latest" : label);
            UnityEngine.PlayerPrefs.Save();
            Start(false, "Look book");
        }

        [MenuItem("KLEOS/QA/Look Book (screenshots at every time of day)")]
        public static void RunLookBookMenu()
        {
            RunLookBook("Latest");
        }

        /// <summary>Measures frame time at fixed places with shadows and grass turned down one at a time.</summary>
        public static void RunPerformance(string label)
        {
            UnityEngine.PlayerPrefs.SetString(QaPerfStage.LabelKey, string.IsNullOrEmpty(label) ? "Latest" : label);
            UnityEngine.PlayerPrefs.Save();
            Start(false, "Performance");
        }

        [MenuItem("KLEOS/QA/Performance (frame time, shadows and grass cost)")]
        public static void RunPerformanceMenu()
        {
            RunPerformance("Latest");
        }

        [MenuItem("KLEOS/QA/Open Report Folder")]
        public static void OpenFolder()
        {
            Directory.CreateDirectory(QaRunner.Folder);
            EditorUtility.RevealInFinder(QaRunner.ReportPath);
        }

        private static void Start(bool audit, string only)
        {
            if (EditorApplication.isPlaying)
            {
                QaRunner.Run(only.Length > 0 ? only : null);
                return;
            }

            List<string> lines = new List<string>();
            CheckTextKeys(lines);
            List<string> registry = PlaceholderWindow.Check();
            lines.Add($"{(registry.Count == 0 ? "PASS" : "FAIL")}|Placeholder registry: every id in code is registered|" +
                      (registry.Count == 0 ? "ok" : string.Join("; ", registry.Take(12))));
            SessionState.SetString(QaRunner.AuditKey, string.Empty);
            if (audit)
            {
                string report = SurvivalGame.EditorTools.WorldAudit.Run(false);
                int issues = SurvivalGame.EditorTools.WorldAudit.IssueCount;
                lines.Add($"{(issues == 0 ? "PASS" : "FAIL")}|World audit: no placement problems|{issues} problems (Logs/WorldAudit.txt)");
                SessionState.SetString(QaRunner.AuditKey, issues == 0 ? "no placement problems" : $"{issues} placement problems, see Logs/WorldAudit.txt");
            }

            // The audit leaves the Outskirts and City open in the editor; play needs TestMap alone.
            if (EditorSceneManager.GetActiveScene().path != TestMap || EditorSceneManager.sceneCount > 1)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                EditorSceneManager.OpenScene(TestMap, OpenSceneMode.Single);
            }

            SessionState.SetString(EditorChecksKey, string.Join("\n", lines));
            SessionState.SetString("KleosQaOnly", only);
            SessionState.SetBool(QaRunner.PendingKey, true);
            SessionState.SetBool(QaRunner.ExitKey, true);
            EditorApplication.isPlaying = true;
        }

        /// <summary>
        /// The quick checks that need no play mode (seconds): menu text keys, the placeholder registry, and every sound id
        /// played in code exists in the sound bank. One line per check, "PASS|name|detail" or "FAIL|name|detail". Used
        /// by the agent Stop hook (Tools/agent/stop_check.py).
        /// </summary>
        public static string SmokeCheck()
        {
            List<string> lines = new List<string>();
            CheckTextKeys(lines);
            List<string> registry = PlaceholderWindow.Check();
            lines.Add($"{(registry.Count == 0 ? "PASS" : "FAIL")}|Placeholder registry: every id in code is registered|" +
                      (registry.Count == 0 ? "ok" : string.Join("; ", registry.Take(12))));
            Regex play = new Regex("Sfx\\.(?:Play|Play2D|TryPlay)\\(\"([a-z0-9_]+)\"");
            List<string> unknown = new List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "_Project", "Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                foreach (System.Text.RegularExpressions.Match match in play.Matches(File.ReadAllText(file)))
                {
                    string id = match.Groups[1].Value;
                    if (SurvivalGame.Audio.SoundBank.Get(id) == null && !unknown.Contains(id))
                    {
                        unknown.Add(id);
                    }
                }
            }

            lines.Add($"{(unknown.Count == 0 ? "PASS" : "FAIL")}|Every sound played in code is in the sound bank|" +
                      (unknown.Count == 0 ? "ok" : string.Join(", ", unknown)));
            // UI art (Step 3): the OFL stand-in fonts load and the code-drawn skin sprites build.
            bool fonts = SurvivalGame.Menus.UiKit.Font != null && SurvivalGame.Menus.UiKit.Font.name != "LegacyRuntime"
                         && SurvivalGame.Menus.UiKit.TitleFont != null && SurvivalGame.Menus.UiKit.TitleFont.name != "LegacyRuntime";
            bool skin = SurvivalGame.Menus.UiSkin.Frame != null && SurvivalGame.Menus.UiSkin.PanelFill != null
                        && SurvivalGame.Menus.UiSkin.Button != null && SurvivalGame.Menus.UiSkin.Slot != null;
            lines.Add($"{(fonts && skin ? "PASS" : "FAIL")}|UI skin: fonts and panel sprites load|" +
                      $"body {SurvivalGame.Menus.UiKit.Font?.name}, title {SurvivalGame.Menus.UiKit.TitleFont?.name}, sprites {(skin ? "ok" : "missing")}");
            return string.Join("\n", lines);
        }

        // Every key passed to Loc.T or Loc.F in the scripts must have its text (a missing one shows the key on screen).
        private static void CheckTextKeys(List<string> lines)
        {
            Regex call = new Regex("Loc\\.[TF]\\(\"([^\"]+)\"");
            List<string> missing = new List<string>();
            int count = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "_Project", "Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                foreach (System.Text.RegularExpressions.Match match in call.Matches(File.ReadAllText(file)))
                {
                    count++;
                    string key = match.Groups[1].Value;
                    if (Loc.T(key) == key && !missing.Contains(key))
                    {
                        missing.Add(key);
                    }
                }
            }

            lines.Add($"{(missing.Count == 0 ? "PASS" : "FAIL")}|Every menu text key has its text|" +
                      (missing.Count == 0 ? $"{count} uses" : "missing: " + string.Join(", ", missing)));
        }
    }
}
