using System.Collections;
using System.Collections.Generic;
using SurvivalGame.DevTools.Perf;
using SurvivalGame.Graphics;
using SurvivalGame.World;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// Frame-time and load-time budgets, judged from what <see cref="HitchProbe"/> recorded while the earlier stages ran
    /// (each stage is one segment; frames behind the loading screen are kept apart). The editor is 1.5 to 3 times slower
    /// than a build, so these are editor budgets meant to catch regressions (a freeze like the old 1.3 s city load); the
    /// real numbers come from a development build (<see cref="PerfAutorun"/>, `-kleosPerfRun`, see TEST_PLAN.md).
    /// </summary>
    public static class QaBudgetStage
    {
        // Editor budgets (milliseconds or seconds).
        private const float MedianFrameMs = 25f;
        private const float WorstFrameInPlayMs = 1000f;
        private const float SceneLoadSeconds = 8f;
        private const float DressSeconds = 6f;

        private static readonly string[] PlayStages =
        {
            "Solo Trial 1 world", "Solo player systems", "Window 1, tunnel, merchant", "Solo Trial 2 city",
            "Window 2, colosseum tunnel", "Solo Trial 3 Minotaur",
        };

        public static IEnumerator Run(QaContext c)
        {
            yield return null;
            Dictionary<string, HitchProbe.Segment> segments = new Dictionary<string, HitchProbe.Segment>();
            foreach (HitchProbe.Segment segment in HitchProbe.Segments)
            {
                segments[segment.Name] = segment;
            }

            if (!c.Check("The hitch probe recorded the earlier stages", segments.Count > 0, segments.Count + " segments"))
            {
                yield break;
            }

            foreach (string name in PlayStages)
            {
                if (!segments.TryGetValue(name, out HitchProbe.Segment segment) || segment.Frames.Count < 30)
                {
                    c.Skip($"Frame budget: {name}", "stage not run");
                    continue;
                }

                c.CheckRange($"Median frame in {name}", segment.Median, 0f, MedianFrameMs, " ms");
                c.CheckRange($"Worst frame in {name} (outside loading screens)", segment.Max, 0f, WorstFrameInPlayMs, " ms");
            }

            foreach (KeyValuePair<string, float> load in HitchProbe.Loads)
            {
                if (load.Key.StartsWith("Load "))
                {
                    c.CheckRange($"Load time: {load.Key.Substring(5)}", load.Value, 0f, SceneLoadSeconds, " s");
                }
                else if (load.Key.StartsWith("Dress "))
                {
                    c.CheckRange($"Dressing time: {load.Key.Substring(6)}", load.Value, 0f, DressSeconds, " s");
                }
            }

            c.Check("Scene dressing finished", !ArchitectureDresser.Busy);
            c.Check("Shader warm-up list present and warmed", ShaderWarmup.Total > 0 && ShaderWarmup.Done,
                $"{ShaderWarmup.Warmed} of {ShaderWarmup.Total} states");

            int hitches = 0;
            foreach (HitchProbe.Hitch hitch in HitchProbe.Hitches)
            {
                if (!hitch.Loading && hitch.Ms >= 250f)
                {
                    hitches++;
                    c.Info("Hitch over 250 ms", $"{hitch.Ms:0} ms in {hitch.Segment}: {hitch.Causes}");
                }
            }

            c.Info("Hitches over 250 ms outside loading screens", hitches.ToString());
            // The presets reach the pipeline and the terrain, and the player's choice comes back afterwards.
            int chosen = Menus.GameSettings.GraphicsPreset;
            Menus.GameSettings.GraphicsPreset = GraphicsQuality.Low;
            UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline =
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            float lowShadows = pipeline != null ? pipeline.shadowDistance : -1f;
            float lowGrass = UnityEngine.Terrain.activeTerrain != null ? UnityEngine.Terrain.activeTerrain.detailObjectDistance : GraphicsQuality.GrassDistance;
            Menus.GameSettings.GraphicsPreset = GraphicsQuality.Ultra;
            float ultraShadows = pipeline != null ? pipeline.shadowDistance : -1f;
            Menus.GameSettings.GraphicsPreset = chosen;
            c.Check("Low preset: short shadows and grass", lowShadows > 0f && lowShadows <= 80f && lowGrass <= 70f,
                $"shadows {lowShadows} m, grass {lowGrass} m");
            c.Check("Ultra preset: long shadows", ultraShadows >= 140f, $"shadows {ultraShadows} m");
            c.Check("The pipeline is the run-time copy (project asset untouched)", pipeline != null && pipeline.name.EndsWith("(runtime)"),
                pipeline != null ? pipeline.name : "none");
            c.Info("Graphics preset", $"{GraphicsQuality.PresetKeys[GraphicsQuality.Preset]} (shadows {GraphicsQuality.ShadowDistance} m, grass {GraphicsQuality.GrassDistance} m)");
        }
    }
}
