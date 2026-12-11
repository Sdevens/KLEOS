using System.Collections.Generic;
using System.Linq;
using System.Text;
using SurvivalGame.Menus;
using Unity.Profiling;
using UnityEngine;

namespace SurvivalGame.DevTools.Perf
{
    /// <summary>
    /// Frame-time and hitch recorder (editor and development builds only, made at start-up). Every frame's time goes
    /// into the open segment (<see cref="Begin"/> / <see cref="End"/>); a frame over <see cref="HitchMs"/> is kept as a
    /// hitch with the profiler markers that cost the most that frame (Unity's loading, GC, shader and instantiate markers
    /// plus the game's own "KLEOS.*" markers, see <see cref="PerfMarkers"/>), so a build can say why it stuttered without
    /// the Profiler window. Frames while the loading screen is up are counted apart: a hidden load may be slow.
    /// </summary>
    public class HitchProbe : MonoBehaviour
    {
        public const float HitchMs = 50f;

        private static readonly string[] UnityMarkers =
        {
            "Loading.LockPersistentManager", "Loading.ReadObject", "Loading.AwakeFromLoad", "Application.LoadLevelAsync Integrate",
            "Application.Integrate Assets in Background", "GC.Collect", "Destroy", "Instantiate", "GameObject.ActivateAwakeRecursively",
            "Shader.CreateGPUProgram", "CreateGPUProgram", "Shader.Parse", "Gfx.CreatePipelineState", "CreateGraphicsPipeline",
            "Mesh.UploadMeshData", "Texture.AwakeFromLoad", "AudioClip.LoadData", "SoundManager.LoadFMODSound",
            "Physics.BakeCollisionMeshes", "NavMesh.AddTile", "Camera.Render", "PlayerLoop",
        };

        public sealed class Hitch
        {
            public float At;
            public float Ms;
            public bool Loading;
            public string Segment;
            public string Causes;
        }

        public sealed class Segment
        {
            public string Name;
            public readonly List<float> Frames = new List<float>();
            public readonly List<float> LoadingFrames = new List<float>();
            public int Hitches;

            public float Median => Pick(0.5f);
            public float P99 => Pick(0.99f);
            public float Max => Frames.Count == 0 ? 0f : Frames.Max();
            public float MaxLoading => LoadingFrames.Count == 0 ? 0f : LoadingFrames.Max();

            private float Pick(float share)
            {
                if (Frames.Count == 0)
                {
                    return 0f;
                }

                List<float> sorted = new List<float>(Frames);
                sorted.Sort();
                return sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * share))];
            }

            public override string ToString()
            {
                return $"{Name,-26} frames {Frames.Count,5}  median {Median,6:0.0} ms  p99 {P99,6:0.0}  max {Max,6:0.0}  hitches {Hitches}" +
                       (LoadingFrames.Count > 0 ? $"  (behind loading screen: {LoadingFrames.Count} frames, max {MaxLoading:0})" : string.Empty);
            }
        }

        private static HitchProbe _instance;
        private readonly Dictionary<string, ProfilerRecorder> _recorders = new Dictionary<string, ProfilerRecorder>();
        private readonly List<Hitch> _hitches = new List<Hitch>();
        private readonly List<Segment> _segments = new List<Segment>();
        private readonly Dictionary<string, float> _loads = new Dictionary<string, float>();
        private Segment _open;
        private float _nextRetry;

        public static IReadOnlyList<Hitch> Hitches => _instance != null ? _instance._hitches : new List<Hitch>();
        public static IReadOnlyList<Segment> Segments => _instance != null ? _instance._segments : new List<Segment>();
        public static IReadOnlyDictionary<string, float> Loads => _instance != null ? _instance._loads : new Dictionary<string, float>();
        public static Segment Current => _instance != null ? _instance._open : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (!Debug.isDebugBuild || _instance != null)
            {
                return;
            }

            GameObject go = new GameObject("Hitch Probe");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<HitchProbe>();
        }

        /// <summary>Starts a named segment (ends the open one).</summary>
        public static Segment Begin(string name)
        {
            if (_instance == null)
            {
                return null;
            }

            End();
            _instance._open = new Segment { Name = name };
            _instance._segments.Add(_instance._open);
            return _instance._open;
        }

        public static Segment End()
        {
            if (_instance == null || _instance._open == null)
            {
                return null;
            }

            Segment done = _instance._open;
            _instance._open = null;
            return done;
        }

        /// <summary>Records a load time in seconds under a name (shown in the report).</summary>
        public static void Load(string name, float seconds)
        {
            if (_instance != null)
            {
                _instance._loads[name] = seconds;
            }
        }

        public static void Clear()
        {
            if (_instance != null)
            {
                _instance._hitches.Clear();
                _instance._segments.Clear();
                _instance._loads.Clear();
                _instance._open = null;
            }
        }

        public static string Report()
        {
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, float> load in Loads)
            {
                text.AppendLine($"load  {load.Key,-30} {load.Value:0.00} s");
            }

            foreach (Segment segment in Segments)
            {
                text.AppendLine(segment.ToString());
            }

            foreach (Hitch hitch in Hitches)
            {
                text.AppendLine($"hitch {hitch.Ms,6:0} ms at {hitch.At,7:0.0} s [{hitch.Segment}]{(hitch.Loading ? " (loading screen)" : string.Empty)}: {hitch.Causes}");
            }

            return text.ToString();
        }

        private void OnEnable()
        {
            StartRecorders();
        }

        private void OnDisable()
        {
            foreach (ProfilerRecorder recorder in _recorders.Values)
            {
                recorder.Dispose();
            }

            _recorders.Clear();
        }

        private void StartRecorders()
        {
            foreach (string name in UnityMarkers.Concat(PerfMarkers.Names))
            {
                if (_recorders.TryGetValue(name, out ProfilerRecorder existing))
                {
                    if (existing.Valid)
                    {
                        continue;
                    }

                    existing.Dispose();
                }

                _recorders[name] = ProfilerRecorder.StartNew(new ProfilerCategory("Any"), name);
            }
        }

        private void Update()
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            bool loading = LoadingOverlay.IsShowing;
            if (_open != null)
            {
                (loading ? _open.LoadingFrames : _open.Frames).Add(ms);
            }

            if (ms >= HitchMs && Time.frameCount > 2)
            {
                // Markers report the previous frame, which is the one that was slow.
                List<KeyValuePair<string, double>> costs = new List<KeyValuePair<string, double>>();
                foreach (KeyValuePair<string, ProfilerRecorder> pair in _recorders)
                {
                    if (pair.Value.Valid && pair.Key != "PlayerLoop")
                    {
                        double markerMs = pair.Value.LastValue / 1e6;
                        if (markerMs >= 2.0)
                        {
                            costs.Add(new KeyValuePair<string, double>(pair.Key, markerMs));
                        }
                    }
                }

                _hitches.Add(new Hitch
                {
                    At = Time.realtimeSinceStartup,
                    Ms = ms,
                    Loading = loading,
                    Segment = _open != null ? _open.Name : "-",
                    Causes = costs.Count == 0 ? "no recorded marker (scripts or rendering)" :
                        string.Join(", ", costs.OrderByDescending(c => c.Value).Take(6).Select(c => $"{c.Key} {c.Value:0}")),
                });
                if (_open != null)
                {
                    _open.Hitches++;
                }
            }

            if (Time.unscaledTime >= _nextRetry)
            {
                _nextRetry = Time.unscaledTime + 5f;
                StartRecorders();
            }
        }
    }
}
