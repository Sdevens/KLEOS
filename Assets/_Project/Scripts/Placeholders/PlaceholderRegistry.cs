using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Placeholders
{
    /// <summary>One line of the placeholder registry.</summary>
    public sealed class PlaceholderEntry
    {
        public string Id;
        public string Category;

        /// <summary>5 = replace first (seen or heard all the time) ... 1 = rarely noticed.</summary>
        public int Impact;

        public string UsedIn;

        /// <summary>Where to drop the final file, from the project folder.</summary>
        public string Path;

        public string StandIn;
        public string Spec;

        /// <summary>For sounds and music: a prompt ready to paste into a generator. Otherwise a brief.</summary>
        public string Prompt;
    }

    /// <summary>
    /// The placeholder registry: <c>Resources/Placeholders/Registry.txt</c>, one tab-separated line per placeholder
    /// (id, category, impact, used in, path, stand-in, spec, prompt; lines starting with # are comments). Read by the
    /// editor window (KLEOS > Placeholders), the generated PLACEHOLDERS.md and the QA suite.
    /// </summary>
    public static class PlaceholderRegistry
    {
        public const string ResourcePath = "Placeholders/Registry";
        public const string FilePath = "Assets/_Project/Resources/Placeholders/Registry.txt";

        /// <summary>The categories, in the order PLACEHOLDERS.md lists them.</summary>
        public static readonly string[] Categories =
        {
            "Sound effect", "Music", "Ambience", "Voice", "Character model", "Creature model", "Animation", "Prop model",
            "Nature model", "Texture", "VFX texture", "Icon", "UI art", "Logo and key art", "Font",
        };

        public static List<PlaceholderEntry> Load()
        {
            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            return file != null ? Parse(file.text) : new List<PlaceholderEntry>();
        }

        public static List<PlaceholderEntry> Parse(string text)
        {
            List<PlaceholderEntry> entries = new List<PlaceholderEntry>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#"))
                {
                    continue;
                }

                string[] cells = line.Split('\t');
                if (cells.Length < 8 || cells[0] == "id")
                {
                    continue;
                }

                int.TryParse(cells[2], out int impact);
                entries.Add(new PlaceholderEntry
                {
                    Id = cells[0].Trim(),
                    Category = cells[1].Trim(),
                    Impact = Mathf.Clamp(impact, 1, 5),
                    UsedIn = cells[3].Trim(),
                    Path = cells[4].Trim(),
                    StandIn = cells[5].Trim(),
                    Spec = cells[6].Trim(),
                    Prompt = cells[7].Trim(),
                });
            }

            return entries;
        }

        /// <summary>The folder (under Replace/) a category's files go in.</summary>
        public static string FolderOf(string category)
        {
            switch (category)
            {
                case "Sound effect":
                case "Music":
                case "Ambience":
                case "Voice":
                    return Replaceable.AudioFolder;
                case "Character model":
                case "Creature model":
                case "Prop model":
                case "Nature model":
                    return Replaceable.ModelFolder;
                case "Animation":
                    return Replaceable.AnimationFolder;
                case "Texture":
                case "VFX texture":
                    return Replaceable.TextureFolder;
                case "Font":
                    return Replaceable.FontFolder;
                default:
                    return Replaceable.UiFolder;
            }
        }
    }
}
