using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SurvivalGame.Trials;
using SurvivalGame.World;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// Frame-rate probe (KLEOS > QA > Performance): your character stands at fixed places in the Outskirts and the City
    /// at noon (plus one at night), and each place is measured with the current settings and with the expensive
    /// options turned down one at a time (shadow distance, grass distance), so the cost of each is visible. Writes
    /// Logs/QA/perf_&lt;label&gt;.txt (label from PlayerPrefs "KleosPerfLabel"). Run on its own, not in the full suite.
    /// Numbers come from the editor's play mode, so they include editor overhead: compare runs with each other, not
    /// with a player build.
    /// </summary>
    public static class QaPerfStage
    {
        public const string LabelKey = "KleosPerfLabel";
        private const int SampleFrames = 150;

        private readonly struct Setup
        {
            public Setup(string name, float shadows, float grass)
            {
                Name = name;
                Shadows = shadows;
                Grass = grass;
            }

            public string Name { get; }
            public float Shadows { get; }
            public float Grass { get; }
        }

        private readonly struct Spot
        {
            public Spot(string name, Vector3 feet, float yaw)
            {
                Name = name;
                Feet = feet;
                Yaw = yaw;
            }

            public string Name { get; }
            public Vector3 Feet { get; }
            public float Yaw { get; }
        }

        private sealed class Sample
        {
            public float AvgMs;
            public float MedianMs;
            public float WorstMs;
            public float GpuMs;
            public long Batches;
            public long SetPass;
            public long Triangles;
            public long ShadowCasters;
        }

        public static string ReportPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "QA", $"perf_{PlayerPrefs.GetString(LabelKey, "Latest")}.txt"));

        public static IEnumerator Run(QaContext c)
        {
            yield return QaGame.StartSolo(c);
            if (QaGame.Phase != TrialPhase.Trial1 || Dev.Player == null)
            {
                c.Blocked = true;
                c.BlockedReason = "the solo run did not start";
                yield break;
            }

            UniversalRenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Terrain terrain = Terrain.activeTerrain;
            float shadowsWere = pipeline != null ? pipeline.shadowDistance : 0f;
            float grassWas = terrain != null ? terrain.detailObjectDistance : 0f;
            int vsyncWas = QualitySettings.vSyncCount;
            int capWas = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Dev.GodMode = true;

            StringBuilder report = new StringBuilder();
            report.AppendLine($"KLEOS performance probe  {DateTime.Now:yyyy-MM-dd HH:mm}  label {PlayerPrefs.GetString(LabelKey, "Latest")}");
            report.AppendLine($"Screen {Screen.width} x {Screen.height}, {SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}");
            report.AppendLine($"Settings now: shadow distance {shadowsWere} m ({(pipeline != null ? pipeline.shadowCascadeCount : 0)} cascades), grass distance {grassWas} m");
            report.AppendLine("Editor play mode, vsync off, no frame cap. ms = whole frame (CPU and GPU, editor included).");
            report.AppendLine();

            Setup[] setups =
            {
                new Setup("current", shadowsWere, grassWas),
                new Setup("shadows 50 m", 50f, grassWas),
                new Setup("shadows 80 m", 80f, grassWas),
                new Setup("grass 70 m", shadowsWere, 70f),
                new Setup("grass off", shadowsWere, 0f),
                new Setup("shadows 50, grass off", 50f, 0f),
            };

            try
            {
                Dev.Storm(false);
                Dev.SetTimeOfDay(SkyClock.Noon);
                yield return c.WaitReal(1f);
                yield return Measure(c, report, OutskirtsSpots(), setups, pipeline, terrain, "noon");

                Dev.SetTimeOfDay(SkyClock.Midnight);
                yield return c.WaitReal(1f);
                List<Spot> night = OutskirtsSpots();
                yield return Measure(c, report, night.GetRange(0, Mathf.Min(2, night.Count)), setups, pipeline, terrain, "night");

                Dev.StartAtTrial(2);
                yield return c.WaitUntil(() => QaGame.Phase == TrialPhase.Trial2 && QaGame.IsSceneLoaded("City") && Dev.Player != null, 90f);
                if (c.LastWaitOk)
                {
                    Dev.GodMode = true;
                    Dev.Storm(false);
                    Dev.SetTimeOfDay(SkyClock.Noon);
                    yield return c.WaitReal(2f);
                    Setup[] citySetups = { setups[0], setups[1], setups[2] };
                    yield return Measure(c, report, CitySpots(), citySetups, pipeline, terrain, "noon");
                }
                else
                {
                    report.AppendLine("City: Trial 2 was not reached, no city numbers.");
                }
            }
            finally
            {
                if (pipeline != null)
                {
                    pipeline.shadowDistance = shadowsWere;
                }

                if (Terrain.activeTerrain != null)
                {
                    Terrain.activeTerrain.detailObjectDistance = grassWas;
                }

                QualitySettings.vSyncCount = vsyncWas;
                Application.targetFrameRate = capWas;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, report.ToString());
            c.Info("Performance report", ReportPath);
        }

        private static IEnumerator Measure(QaContext c, StringBuilder report, List<Spot> spots, Setup[] setups,
            UniversalRenderPipelineAsset pipeline, Terrain terrain, string time)
        {
            report.AppendLine($"{"place",-24} {"setup",-22} {"avg ms",7} {"fps",5} {"median",7} {"worst",7} {"gpu ms",7} {"draws",8} {"setpass",8} {"tris k",8} {"casters",8}");
            Dictionary<string, List<float>> totals = new Dictionary<string, List<float>>();
            foreach (Spot spot in spots)
            {
                Dev.TeleportTo(spot.Feet, spot.Yaw);
                yield return c.WaitReal(1.5f);
                foreach (Setup setup in setups)
                {
                    if (pipeline != null)
                    {
                        pipeline.shadowDistance = setup.Shadows;
                    }

                    Terrain active = Terrain.activeTerrain != null ? Terrain.activeTerrain : terrain;
                    if (active != null)
                    {
                        active.detailObjectDistance = setup.Grass;
                    }

                    yield return c.WaitReal(0.6f);
                    Sample sample = new Sample();
                    yield return Collect(sample);
                    string place = $"{spot.Name} ({time})";
                    report.AppendLine($"{place,-24} {setup.Name,-22} {sample.AvgMs,7:0.00} {1000f / Mathf.Max(0.01f, sample.AvgMs),5:0} {sample.MedianMs,7:0.00} {sample.WorstMs,7:0.00} {(sample.GpuMs > 0f ? sample.GpuMs.ToString("0.00") : "n/a"),7} {sample.Batches,8} {sample.SetPass,8} {sample.Triangles / 1000,8} {sample.ShadowCasters,8}");
                    if (!totals.TryGetValue(setup.Name, out List<float> list))
                    {
                        totals[setup.Name] = list = new List<float>();
                    }

                    list.Add(sample.AvgMs);
                }
            }

            report.AppendLine();
            float baseline = 0f;
            foreach (Setup setup in setups)
            {
                if (!totals.TryGetValue(setup.Name, out List<float> list) || list.Count == 0)
                {
                    continue;
                }

                float mean = 0f;
                foreach (float ms in list)
                {
                    mean += ms;
                }

                mean /= list.Count;
                if (setup.Name == "current")
                {
                    baseline = mean;
                }

                string line = $"  mean {setup.Name,-22} {mean,6:0.00} ms ({1000f / mean:0} fps){(baseline > 0f && setup.Name != "current" ? $", saves {baseline - mean:0.00} ms" : string.Empty)}";
                report.AppendLine(line);
                c.Info($"Perf {time} {setup.Name}", line.Trim());
            }

            report.AppendLine();
        }

        private static IEnumerator Collect(Sample sample)
        {
            using ProfilerRecorder batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using ProfilerRecorder setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using ProfilerRecorder triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using ProfilerRecorder casters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            List<float> frames = new List<float>(SampleFrames);
            float gpu = 0f;
            int gpuCount = 0;
            FrameTiming[] timing = new FrameTiming[1];
            yield return null;
            for (int i = 0; i < SampleFrames; i++)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0.0)
                {
                    gpu += (float)timing[0].gpuFrameTime;
                    gpuCount++;
                }
            }

            frames.Sort();
            float sum = 0f;
            foreach (float ms in frames)
            {
                sum += ms;
            }

            sample.AvgMs = sum / frames.Count;
            sample.MedianMs = frames[frames.Count / 2];
            sample.WorstMs = frames[Mathf.Min(frames.Count - 1, (int)(frames.Count * 0.99f))];
            sample.GpuMs = gpuCount > 0 ? gpu / gpuCount : 0f;
            sample.Batches = batches.LastValue;
            sample.SetPass = setPass.LastValue;
            sample.Triangles = triangles.LastValue;
            sample.ShadowCasters = casters.LastValue;
        }

        // Where a player stands and looks: open country with long views, the forest, every town, the mountain top.
        private static List<Spot> OutskirtsSpots()
        {
            List<Spot> spots = new List<Spot>();
            Vector3 meadow = Dev.GroundNear(new Vector3(0f, 0f, -520f));
            spots.Add(new Spot("meadow to wall", meadow, 0f));
            ChoppableTree tree = UnityEngine.Object.FindAnyObjectByType<ChoppableTree>();
            if (tree != null)
            {
                Vector3 at = tree.transform.position;
                Vector3 outward = new Vector3(at.x, 0f, at.z).normalized;
                Vector3 feet = Dev.GroundNear(at + outward * 14f);
                spots.Add(new Spot("forest", feet, YawTo(feet, at)));
            }

            foreach (DevPlace place in Dev.Places())
            {
                if (place.Group == DevPlaces.Towns)
                {
                    Vector3 outward = new Vector3(place.Point.x, 0f, place.Point.z).normalized;
                    Vector3 feet = Dev.GroundNear(place.Point + outward * 28f);
                    spots.Add(new Spot($"town {place.Name}", feet, YawTo(feet, place.Point)));
                }
            }

            return spots;
        }

        private static List<Spot> CitySpots()
        {
            List<Spot> spots = new List<Spot>();
            Vector3 avenue = Dev.GroundNear(new Vector3(0f, 0f, 300f));
            spots.Add(new Spot("city avenue", avenue, 180f));
            Vector3 ring = Dev.GroundNear(new Vector3(212f, 0f, 212f));
            spots.Add(new Spot("city houses", ring, 135f + 90f));
            Vector3 arena = Dev.GroundNear(new Vector3(0f, 0f, 40f));
            spots.Add(new Spot("colosseum floor", arena, 180f));
            return spots;
        }

        private static float YawTo(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
    }
}
