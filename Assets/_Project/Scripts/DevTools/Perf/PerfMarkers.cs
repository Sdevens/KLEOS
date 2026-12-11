using Unity.Profiling;

namespace SurvivalGame.DevTools.Perf
{
    /// <summary>
    /// The game's own profiler markers around work that can cost a frame (scene dressing, challenge props, loads). They
    /// show in the Profiler and let <see cref="HitchProbe"/> name the cause of a hitch, in the editor and in builds.
    /// Markers cost nothing measurable when the Profiler is off.
    /// </summary>
    public static class PerfMarkers
    {
        public static readonly ProfilerMarker SceneDress = new ProfilerMarker("KLEOS.SceneDress");
        public static readonly ProfilerMarker Architecture = new ProfilerMarker("KLEOS.Architecture");
        public static readonly ProfilerMarker Nature = new ProfilerMarker("KLEOS.Nature");
        public static readonly ProfilerMarker Surfaces = new ProfilerMarker("KLEOS.Surfaces");
        public static readonly ProfilerMarker Challenges = new ProfilerMarker("KLEOS.Challenges");
        public static readonly ProfilerMarker AudioLoad = new ProfilerMarker("KLEOS.AudioLoad");
        public static readonly ProfilerMarker TreeLooks = new ProfilerMarker("KLEOS.TreeLooks");

        public static readonly string[] Names =
        {
            "KLEOS.SceneDress", "KLEOS.Architecture", "KLEOS.Nature", "KLEOS.Surfaces", "KLEOS.Challenges", "KLEOS.AudioLoad",
            "KLEOS.TreeLooks",
        };
    }
}
