using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using SurvivalGame.Placeholders;
using UnityEditor;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > Placeholders: the registry window (every stand-in, where its final file goes, the spec and a generator
    /// prompt), a list of what is still a placeholder, PLACEHOLDERS.md, and a check that every id the code uses is in
    /// the registry. Replacements are found by file: anything at the registered path (any extension, or a folder of
    /// variations for sounds) counts as replaced.
    /// </summary>
    public class PlaceholderWindow : EditorWindow
    {
        private const string ReplaceRoot = "Assets/_Project/Resources/Replace";
        private const string MarkdownPath = "PLACEHOLDERS.md";

        // Ids are lower case with one of these prefixes, so string literals in code can be found.
        private static readonly Regex IdInCode = new Regex(
            "\"((?:sfx|music|amb|voice|char|mob|anim|prop|nature|tex|vfx|icon|ui|logo|font)_[a-z0-9_]+)\"");

        private List<PlaceholderEntry> _entries = new List<PlaceholderEntry>();
        private readonly HashSet<string> _open = new HashSet<string>();
        private Vector2 _scroll;
        private string _filter = string.Empty;
        private int _category;
        private bool _onlyPlaceholders = true;

        [MenuItem("KLEOS/Placeholders/Registry Window")]
        public static void Open()
        {
            GetWindow<PlaceholderWindow>("Placeholders").Reload();
        }

        [MenuItem("KLEOS/Placeholders/List What Is Still Placeholder")]
        public static void ListRemaining()
        {
            List<PlaceholderEntry> entries = PlaceholderRegistry.Load();
            StringBuilder text = new StringBuilder();
            int left = 0;
            foreach (IGrouping<string, PlaceholderEntry> group in entries.GroupBy(e => e.Category).OrderBy(g => CategoryOrder(g.Key)))
            {
                List<PlaceholderEntry> remaining = group.Where(e => !IsReplaced(e)).OrderByDescending(e => e.Impact).ToList();
                left += remaining.Count;
                text.AppendLine($"{group.Key}: {remaining.Count} of {group.Count()} still placeholder");
                foreach (PlaceholderEntry entry in remaining.Take(8))
                {
                    text.AppendLine($"    [{entry.Impact}] {entry.Id}  ->  {entry.Path}");
                }
            }

            Debug.Log($"[Placeholders] {left} of {entries.Count} still placeholder.\n{text}");
        }

        [MenuItem("KLEOS/Placeholders/Generate PLACEHOLDERS.md")]
        public static void GenerateMarkdown()
        {
            File.WriteAllText(MarkdownPath, BuildMarkdown(PlaceholderRegistry.Load()));
            Debug.Log("[Placeholders] Wrote " + Path.GetFullPath(MarkdownPath));
        }

        [MenuItem("KLEOS/Placeholders/Check Registry")]
        public static void CheckMenu()
        {
            List<string> problems = Check();
            if (problems.Count == 0)
            {
                Debug.Log("[Placeholders] Registry check passed: every id in code is registered, paths follow the rules.");
            }
            else
            {
                Debug.LogWarning("[Placeholders] Registry problems:\n" + string.Join("\n", problems));
            }
        }

        /// <summary>
        /// Ids used in code but not registered, duplicates, and paths that don't follow Replace/&lt;Folder&gt;/&lt;id&gt;.
        /// The QA suite runs this too.
        /// </summary>
        public static List<string> Check()
        {
            List<string> problems = new List<string>();
            List<PlaceholderEntry> entries = PlaceholderRegistry.Load();
            if (entries.Count == 0)
            {
                problems.Add("registry is empty or missing: " + PlaceholderRegistry.FilePath);
                return problems;
            }

            HashSet<string> ids = new HashSet<string>();
            foreach (PlaceholderEntry entry in entries)
            {
                if (!ids.Add(entry.Id))
                {
                    problems.Add("duplicate id " + entry.Id);
                }

                if (!PlaceholderRegistry.Categories.Contains(entry.Category))
                {
                    problems.Add($"{entry.Id}: unknown category '{entry.Category}'");
                }

                string expected = $"{ReplaceRoot}/{PlaceholderRegistry.FolderOf(entry.Category)}/{entry.Id}";
                if (!entry.Path.StartsWith(expected) && !entry.Path.StartsWith("Assets/_Project/Resources/Narration"))
                {
                    problems.Add($"{entry.Id}: path should start with {expected}");
                }
            }

            foreach (string file in Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                foreach (System.Text.RegularExpressions.Match match in IdInCode.Matches(File.ReadAllText(file)))
                {
                    string id = match.Groups[1].Value;
                    // A prefix ending in "_" builds ids in code (tex_surface_ + name): at least one must be registered.
                    if (id.EndsWith("_") ? !ids.Any(known => known.StartsWith(id)) : !ids.Contains(id))
                    {
                        problems.Add($"{id} used in {Path.GetFileName(file)} but not in the registry");
                    }
                }
            }

            return problems.Distinct().ToList();
        }

        /// <summary>True when a final file exists at the entry's place (any extension, or a non-empty folder).</summary>
        public static bool IsReplaced(PlaceholderEntry entry)
        {
            if (entry.Path.StartsWith("Assets/_Project/Resources/Narration"))
            {
                return false;
            }

            string folder = $"{ReplaceRoot}/{PlaceholderRegistry.FolderOf(entry.Category)}";
            if (!Directory.Exists(folder))
            {
                return false;
            }

            if (Directory.Exists(Path.Combine(folder, entry.Id)) &&
                Directory.GetFiles(Path.Combine(folder, entry.Id)).Any(f => !f.EndsWith(".meta")))
            {
                return true;
            }

            return Directory.GetFiles(folder, entry.Id + ".*").Any(f => !f.EndsWith(".meta"));
        }

        private static int CategoryOrder(string category)
        {
            int index = System.Array.IndexOf(PlaceholderRegistry.Categories, category);
            return index < 0 ? 99 : index;
        }

        private static string BuildMarkdown(List<PlaceholderEntry> entries)
        {
            StringBuilder md = new StringBuilder();
            List<PlaceholderEntry> remaining = entries.Where(e => !IsReplaced(e)).ToList();
            md.AppendLine("# KLEOS placeholders");
            md.AppendLine();
            md.AppendLine("Generated by KLEOS > Placeholders > Generate PLACEHOLDERS.md from");
            md.AppendLine($"`{PlaceholderRegistry.FilePath}`. Do not edit by hand: edit the registry and regenerate.");
            md.AppendLine();
            md.AppendLine("**How to replace one:** make the final file to the spec, save it at the path given (keep the id as the");
            md.AppendLine("file name; any of the listed extensions). The game picks it up on the next play, no code change. For");
            md.AppendLine("sounds, a folder with that id holding several files is a set of variations (one picked at random).");
            md.AppendLine("Impact 5 = seen or heard all the time (replace first) ... 1 = rarely noticed.");
            md.AppendLine();
            md.AppendLine($"**{remaining.Count} of {entries.Count} still placeholder.**");
            md.AppendLine();
            md.AppendLine("| Category | Still placeholder | Total |");
            md.AppendLine("|---|---|---|");
            foreach (IGrouping<string, PlaceholderEntry> group in entries.GroupBy(e => e.Category).OrderBy(g => CategoryOrder(g.Key)))
            {
                md.AppendLine($"| {group.Key} | {group.Count(e => !IsReplaced(e))} | {group.Count()} |");
            }

            md.AppendLine();
            md.AppendLine("## Replace these first");
            md.AppendLine();
            int rank = 0;
            foreach (PlaceholderEntry entry in remaining.OrderByDescending(e => e.Impact).ThenBy(e => CategoryOrder(e.Category)).Take(20))
            {
                md.AppendLine($"{++rank}. **{entry.Id}** ({entry.Category}): {entry.UsedIn}");
            }

            foreach (IGrouping<string, PlaceholderEntry> group in entries.GroupBy(e => e.Category).OrderBy(g => CategoryOrder(g.Key)))
            {
                md.AppendLine();
                md.AppendLine($"## {group.Key}");
                foreach (PlaceholderEntry entry in group.OrderByDescending(e => e.Impact).ThenBy(e => e.Id))
                {
                    md.AppendLine();
                    md.AppendLine($"### {entry.Id}{(IsReplaced(entry) ? " (replaced)" : string.Empty)}");
                    md.AppendLine($"- **Impact:** {entry.Impact}");
                    md.AppendLine($"- **Used in:** {entry.UsedIn}");
                    md.AppendLine($"- **Drop the final file at:** `{entry.Path}`");
                    md.AppendLine($"- **Stand-in now:** {entry.StandIn}");
                    md.AppendLine($"- **Spec:** {entry.Spec}");
                    if (!string.IsNullOrEmpty(entry.Prompt))
                    {
                        md.AppendLine($"- **Prompt:** {entry.Prompt}");
                    }
                }
            }

            return md.ToString();
        }

        private void Reload()
        {
            _entries = PlaceholderRegistry.Load();
        }

        private void OnEnable()
        {
            Reload();
        }

        private void OnGUI()
        {
            string[] categories = new[] { "All categories" }.Concat(PlaceholderRegistry.Categories).ToArray();
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(60)))
                {
                    Reload();
                }

                _category = EditorGUILayout.Popup(_category, categories, EditorStyles.toolbarPopup, GUILayout.Width(150));
                _onlyPlaceholders = GUILayout.Toggle(_onlyPlaceholders, "Only still placeholder", EditorStyles.toolbarButton, GUILayout.Width(150));
                _filter = EditorGUILayout.TextField(_filter, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("PLACEHOLDERS.md", EditorStyles.toolbarButton, GUILayout.Width(120)))
                {
                    GenerateMarkdown();
                }

                if (GUILayout.Button("Check", EditorStyles.toolbarButton, GUILayout.Width(50)))
                {
                    CheckMenu();
                }
            }

            int left = _entries.Count(e => !IsReplaced(e));
            EditorGUILayout.LabelField($"{left} of {_entries.Count} still placeholder. Edit the list in {PlaceholderRegistry.FilePath}.", EditorStyles.miniLabel);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (PlaceholderEntry entry in _entries.OrderByDescending(e => e.Impact).ThenBy(e => CategoryOrder(e.Category)).ThenBy(e => e.Id))
            {
                bool replaced = IsReplaced(entry);
                if (_onlyPlaceholders && replaced ||
                    _category > 0 && entry.Category != categories[_category] ||
                    _filter.Length > 0 && (entry.Id + entry.UsedIn + entry.StandIn).IndexOf(_filter, System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                bool open = _open.Contains(entry.Id);
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool now = EditorGUILayout.Foldout(open, $"{(replaced ? "DONE" : "TODO")}  [{entry.Impact}]  {entry.Id}", true);
                    if (now != open)
                    {
                        if (now) _open.Add(entry.Id); else _open.Remove(entry.Id);
                    }

                    GUILayout.Label(entry.Category, EditorStyles.miniLabel, GUILayout.Width(110));
                }

                if (!open)
                {
                    continue;
                }

                EditorGUI.indentLevel++;
                Field("Used in", entry.UsedIn);
                Field("Drop file at", entry.Path);
                Field("Stand-in", entry.StandIn);
                Field("Spec", entry.Spec);
                Field("Prompt", entry.Prompt);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(30);
                    if (GUILayout.Button("Copy prompt", GUILayout.Width(100)))
                    {
                        EditorGUIUtility.systemCopyBuffer = entry.Prompt;
                    }

                    if (GUILayout.Button("Copy path", GUILayout.Width(100)))
                    {
                        EditorGUIUtility.systemCopyBuffer = entry.Path;
                    }

                    if (GUILayout.Button("Show folder", GUILayout.Width(100)))
                    {
                        string folder = $"{ReplaceRoot}/{PlaceholderRegistry.FolderOf(entry.Category)}";
                        Directory.CreateDirectory(folder);
                        EditorUtility.RevealInFinder(folder);
                    }
                }

                EditorGUI.indentLevel--;
                EditorGUILayout.Space(4);
            }

            EditorGUILayout.EndScrollView();
        }

        private static void Field(string label, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(value, EditorStyles.wordWrappedLabel,
                GUILayout.Height(EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(value), 520) + 4));
        }
    }
}
