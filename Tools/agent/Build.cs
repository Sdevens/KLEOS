// Development build for profiling: `unity command script run --file Tools/agent/Build.cs --entry Build.Dev --timeout 3600`.
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class Build
{
    public static string Dev()
    {
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = "Builds/Dev/KLEOS.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary s = report.summary;
        return $"{s.result} in {s.totalTime.TotalMinutes:0.0} min, {s.totalSize / (1024 * 1024)} MB, errors {s.totalErrors}, warnings {s.totalWarnings}";
    }

    public static string StaticBatching(bool on)
    {
        PlayerSettings.SetStaticBatchingForPlatform(BuildTarget.StandaloneWindows64, on);
        return "static batching " + on;
    }
}
