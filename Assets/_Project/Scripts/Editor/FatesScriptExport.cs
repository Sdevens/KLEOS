using System.Collections.Generic;
using System.IO;
using System.Text;
using SurvivalGame.Fates;
using UnityEditor;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > The Fates: exports the narrator script as a CSV for recording the voices (ElevenLabs or anything else),
    /// and lists which lines still have no recording.
    ///
    /// The CSV has one row per audio file to make. A line spoken by one sister is one row; a line spoken by all three
    /// is three rows (one per sister, the game overlaps them), unless you prefer to mix them yourself into
    /// Chorus/&lt;id&gt;. The "file" column is exactly where the recording goes, under
    /// Assets/_Project/Resources/Narration/ (.wav, .ogg or .mp3).
    /// </summary>
    public static class FatesScriptExport
    {
        public const string AudioFolder = "Assets/_Project/Resources/Narration";

        [MenuItem("KLEOS/The Fates/Export Voice Script (CSV)")]
        public static void Export()
        {
            List<FateLine> lines = Read();
            StringBuilder csv = new StringBuilder();
            csv.AppendLine("file,line_id,voice,audience,priority,event,text,delivery_note,recorded");
            int rows = 0;
            foreach (FateLine line in lines)
            {
                if (line.Speaker == FateSpeaker.All)
                {
                    foreach (FateSpeaker sister in new[] { FateSpeaker.Clotho, FateSpeaker.Lachesis, FateSpeaker.Atropos })
                    {
                        string note = line.Delivery + $" (Chorus: all three sisters say this together; this is {sister}'s part.)";
                        Row(csv, $"Chorus/{line.Id}_{sister}", line, sister.ToString(), note);
                        rows++;
                    }
                }
                else
                {
                    Row(csv, $"{line.Speaker}/{line.Id}", line, line.Speaker.ToString(), line.Delivery);
                    rows++;
                }
            }

            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Narration");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "FatesVoiceScript.csv");
            File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true));
            Debug.Log($"The Fates: exported {lines.Count} lines as {rows} voice files to record: {path}\n" +
                $"Put each recording at {AudioFolder}/<file column>.wav (or .ogg / .mp3).");
            EditorUtility.RevealInFinder(path);
        }

        [MenuItem("KLEOS/The Fates/List Missing Voice Files")]
        public static void ListMissing()
        {
            FatesAudio.Forget();
            List<FateLine> lines = Read();
            StringBuilder missing = new StringBuilder();
            int count = 0;
            foreach (FateLine line in lines)
            {
                if (!FatesAudio.HasAudio(line))
                {
                    count++;
                    missing.AppendLine(line.Speaker == FateSpeaker.All
                        ? $"  Chorus/{line.Id}  (or Chorus/{line.Id}_Clotho, _Lachesis, _Atropos)"
                        : $"  {line.Speaker}/{line.Id}");
                }
            }

            Debug.Log(count == 0
                ? $"The Fates: all {lines.Count} lines have a recording."
                : $"The Fates: {count} of {lines.Count} lines have no recording yet (they show subtitles with a soft cue). " +
                  $"Expected under {AudioFolder}:\n{missing}");
        }

        [MenuItem("KLEOS/The Fates/Open Narration Folder")]
        public static void OpenFolder()
        {
            EditorUtility.RevealInFinder(AudioFolder + "/FatesScript.txt");
        }

        private static List<FateLine> Read()
        {
            FatesScript.Reload();
            return new List<FateLine>(FatesScript.Lines);
        }

        private static void Row(StringBuilder csv, string file, FateLine line, string voice, string note)
        {
            csv.Append(Quote(file)).Append(',')
                .Append(Quote(line.Id)).Append(',')
                .Append(Quote(voice)).Append(',')
                .Append(Quote(line.Audience.ToString())).Append(',')
                .Append(Quote(line.Priority.ToString())).Append(',')
                .Append(Quote(line.Event)).Append(',')
                .Append(Quote(line.Text)).Append(',')
                .Append(Quote(note)).Append(',')
                .Append(FatesAudio.HasAudio(line) ? "yes" : "no")
                .AppendLine();
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
        }
    }
}
