using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalGame.Graphics
{
    /// <summary>
    /// Shader pre-warming. Compiling a shader or a graphics pipeline state the first time something is drawn costs a
    /// visible hitch (the first solo start lost 250 ms to it in a build). A recorded list of every state the game uses
    /// (<c>Resources/Perf/ShaderStates.graphicsstate</c>, recorded by a development build started with
    /// <c>-kleosPerfRun -kleosTraceShaders &lt;file&gt;</c>, see <c>DevTools/Perf/PerfAutorun</c>) is warmed up
    /// progressively from start-up, on worker threads, while the title screen shows. A list recorded for another
    /// graphics API is skipped (Unity checks it). Record it again after big shader or material changes.
    /// </summary>
    public class ShaderWarmup : MonoBehaviour
    {
        public const string ResourcePath = "Perf/ShaderStates";

        [Tooltip("Graphics states warmed each frame (spreads the work so the title screen stays smooth).")]
        [SerializeField] private int _perFrame = 24;

        private GraphicsStateCollection _collection;
        private float _began;
        private Unity.Jobs.JobHandle _job;

        /// <summary>How many recorded states there are, and how many are warm (for the QA suite).</summary>
        public static int Total { get; private set; }
        public static int Warmed { get; private set; }
        public static bool Done { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Total = 0;
            Warmed = 0;
            Done = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GraphicsStateCollection collection = Resources.Load<GraphicsStateCollection>(ResourcePath);
            if (collection == null || collection.graphicsDeviceType != SystemInfo.graphicsDeviceType)
            {
                Done = true;
                return;
            }

            GameObject go = new GameObject("Shader Warmup");
            DontDestroyOnLoad(go);
            ShaderWarmup warmup = go.AddComponent<ShaderWarmup>();
            warmup._collection = collection;
            Total = collection.totalGraphicsStateCount;
        }

        private void Start()
        {
            _began = Time.realtimeSinceStartup;
        }

        private void Update()
        {
            if (_collection == null || _collection.isWarmedUp)
            {
                Finish();
                return;
            }

            // One batch at a time, compiled on worker threads; the next batch starts once this one is done.
            if (_job.IsCompleted)
            {
                _job.Complete();
                Warmed = _collection.completedWarmupCount;
                _job = _collection.WarmUpProgressively(_perFrame);
            }
        }

        private void Finish()
        {
            _job.Complete();
            Done = true;
            Warmed = _collection != null ? _collection.completedWarmupCount : Warmed;
            SurvivalGame.DevTools.Perf.HitchProbe.Load($"Shader warm-up ({Warmed} states)", Time.realtimeSinceStartup - _began);
            Destroy(gameObject);
        }
    }
}
