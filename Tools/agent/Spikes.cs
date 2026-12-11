// Agent profiling helpers (editor only, run with `unity command script run --file Tools/agent/Spikes.cs --entry Spikes.<Method>`).
// Begin() clears and starts the Profiler with the longest history; Report(ms) lists every recorded main-thread frame over
// `ms` with its biggest markers by self time (merged by name), plus a frame-time summary.
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

public static class Spikes
{
    public static string Begin()
    {
        System.Type settings = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.Profiling.ProfilerUserSettings");
        PropertyInfo count = settings?.GetProperty("frameCount", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (count != null && count.CanWrite)
        {
            count.SetValue(null, 2000);
        }

        ProfilerDriver.ClearAllFrames();
        ProfilerDriver.profileEditor = false;
        ProfilerDriver.enabled = true;
        Profiler.enabled = true;
        return "recording, history " + (count != null ? count.GetValue(null) : "?");
    }

    public static string Stop()
    {
        ProfilerDriver.enabled = false;
        return $"frames {ProfilerDriver.firstFrameIndex}..{ProfilerDriver.lastFrameIndex}";
    }

    public static string Report(float thresholdMs, int top)
    {
        ProfilerDriver.enabled = false;
        int first = ProfilerDriver.firstFrameIndex;
        int last = ProfilerDriver.lastFrameIndex;
        if (first < 0 || last < first)
        {
            return "no frames";
        }

        List<float> times = new List<float>();
        StringBuilder spikes = new StringBuilder();
        List<int> children = new List<int>();
        for (int frame = first; frame <= last; frame++)
        {
            using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(frame, 0,
                       HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false))
            {
                if (view == null || !view.valid)
                {
                    continue;
                }

                float ms = view.frameTimeMs;
                times.Add(ms);
                if (ms < thresholdMs)
                {
                    continue;
                }

                Dictionary<string, float> self = new Dictionary<string, float>();
                Stack<(int, string)> stack = new Stack<(int, string)>();
                stack.Push((view.GetRootItemID(), ""));
                while (stack.Count > 0)
                {
                    (int id, string parent) = stack.Pop();
                    string own = view.GetItemName(id);
                    string name = parent.Length > 0 ? parent + ">" + own : own;
                    float value = view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime);
                    self[name] = (self.TryGetValue(name, out float sum) ? sum : 0f) + value;
                    children.Clear();
                    view.GetItemChildren(id, children);
                    foreach (int child in children)
                    {
                        stack.Push((child, (parent.Length > 0 ? Tail(parent) + ">" : "") + Short(own)));
                    }
                }

                spikes.Append($"frame {frame} {ms:0.0} ms: ");
                spikes.Append(string.Join(", ", self.OrderByDescending(p => p.Value).Take(top).Select(p => $"{p.Key} {p.Value:0.0}")));
                spikes.Append('\n');
            }
        }

        times.Sort();
        string summary = times.Count == 0 ? "no data" :
            $"{times.Count} frames, median {times[times.Count / 2]:0.0} ms, p99 {times[(int)(times.Count * 0.99f)]:0.0} ms, max {times[times.Count - 1]:0.0} ms, over {thresholdMs} ms: {times.Count(t => t >= thresholdMs)}";
        return summary + "\n" + spikes;
    }

    private static string Short(string marker)
    {
        int cut = marker.LastIndexOf("::", System.StringComparison.Ordinal);
        string s = cut >= 0 ? marker.Substring(cut + 2) : marker;
        return s.Length > 48 ? s.Substring(0, 48) : s;
    }

    private static string Tail(string chain)
    {
        string[] parts = chain.Split('>');
        return string.Join(">", parts.Skip(System.Math.Max(0, parts.Length - 4)));
    }
}
