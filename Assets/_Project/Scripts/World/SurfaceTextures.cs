using System.Collections.Generic;
using SurvivalGame.Placeholders;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// Drop-in final building surfaces (looks only). The painted stand-ins (Resources/Art/Surfaces, set on the
    /// materials by KLEOS > Art > Apply Building Surfaces) are swapped for a final texture dropped at
    /// <c>Replace/Textures/tex_surface_&lt;name&gt;</c> on every material that uses them, whenever a scene loads.
    /// No final files: nothing happens.
    /// </summary>
    public class SurfaceTextures : MonoBehaviour
    {
        public static readonly string[] Names =
        {
            "ashlar", "marble", "plaster", "roof_tiles", "thatch", "planks", "mudbrick", "paving", "rough_stone",
        };

        private static readonly int WorldMap = Shader.PropertyToID("_WorldMap");
        private readonly Dictionary<string, Texture2D> _finals = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Surface Textures");
            DontDestroyOnLoad(go);
            go.AddComponent<SurfaceTextures>();
        }

        private void Awake()
        {
            foreach (string name in Names)
            {
                Texture2D final = Replaceable.Texture("tex_surface_" + name);
                if (final != null)
                {
                    _finals[name] = final;
                }
            }

            if (_finals.Count == 0)
            {
                enabled = false;
                return;
            }

            SceneManager.sceneLoaded += HandleLoaded;
            Swap();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleLoaded;
        }

        private void HandleLoaded(Scene scene, LoadSceneMode mode)
        {
            using (SurvivalGame.DevTools.Perf.PerfMarkers.Surfaces.Auto())
            {
                Swap();
            }
        }

        private void Swap()
        {
            foreach (Material material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (!material.HasProperty(WorldMap))
                {
                    continue;
                }

                Texture current = material.GetTexture(WorldMap);
                if (current != null && _finals.TryGetValue(current.name, out Texture2D final))
                {
                    material.SetTexture(WorldMap, final);
                }
            }
        }
    }
}
