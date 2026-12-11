using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SurvivalGame.Placeholders;
using UnityEngine;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// Long clips (music tracks, ambience loops) by registry id: a final file dropped at Replace/Audio/&lt;id&gt; wins,
    /// then a stand-in file in Resources/Audio/StandIn/&lt;id&gt;, else the generated stand-in, rendered on a worker
    /// thread the first time it is asked for (no hitch) and turned into a clip on the main thread when ready.
    /// </summary>
    public static class LoopLibrary
    {
        private static readonly Dictionary<string, AudioClip> Ready = new Dictionary<string, AudioClip>();
        private static readonly Dictionary<string, Task<float[]>> Rendering = new Dictionary<string, Task<float[]>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Ready.Clear();
            Rendering.Clear();
        }

        /// <summary>The clip if it is ready; otherwise starts making it and returns null (ask again later).</summary>
        public static AudioClip Get(string id, Func<string, float[]> render)
        {
            if (Ready.TryGetValue(id, out AudioClip clip))
            {
                return clip;
            }

            if (Rendering.TryGetValue(id, out Task<float[]> task))
            {
                if (!task.IsCompleted)
                {
                    return null;
                }

                Rendering.Remove(id);
                if (task.IsFaulted || task.Result == null)
                {
                    Debug.LogWarning($"[Audio] Could not make the stand-in for {id}: {task.Exception?.GetBaseException().Message}");
                    Ready[id] = null;
                    return null;
                }

                clip = AudioClip.Create(id, task.Result.Length, 1, Dsp.Rate, false);
                clip.SetData(task.Result, 0);
                Ready[id] = clip;
                return clip;
            }

            AudioClip[] files = Replaceable.Clips(id);
            if (files == null || files.Length == 0)
            {
                files = Resources.LoadAll<AudioClip>("Audio/StandIn/" + id);
            }

            if (files != null && files.Length > 0)
            {
                Ready[id] = files[0];
                return files[0];
            }

            Rendering[id] = Task.Run(() => render(id));
            return null;
        }

        /// <summary>Starts making these in the background before they are needed.</summary>
        public static void Warm(IEnumerable<string> ids, Func<string, float[]> render)
        {
            foreach (string id in ids)
            {
                Get(id, render);
            }
        }
    }
}
