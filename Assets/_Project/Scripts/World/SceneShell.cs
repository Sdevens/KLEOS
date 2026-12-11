using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// Stand-in pictures of the City and Outskirts scenes (built by KLEOS > Art > Build Scene Shells). Only one of the two
    /// scenes is loaded at a time, so the intro fly-over and the full map would show the other one missing. While a
    /// caller asks for a shell, the shell of every scene that is NOT loaded is drawn: no colliders, no scripts, nothing
    /// to play with, just a picture. Looks only, every computer.
    /// </summary>
    public static class SceneShell
    {
        private static readonly string[] Scenes = { "City", "Outskirts" };
        private static readonly Dictionary<string, GameObject> Instances = new Dictionary<string, GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instances.Clear();
        }

        /// <summary>Draws the shells of the scenes that are not loaded (true) or hides them all (false).</summary>
        public static void Show(bool on)
        {
            foreach (string scene in Scenes)
            {
                bool wanted = on && !SceneManager.GetSceneByName(scene).isLoaded;
                if (!Instances.TryGetValue(scene, out GameObject shell) || shell == null)
                {
                    if (!wanted)
                    {
                        continue;
                    }

                    GameObject prefab = Resources.Load<GameObject>("Shell/" + scene);
                    if (prefab == null)
                    {
                        continue;
                    }

                    shell = Object.Instantiate(prefab);
                    shell.name = scene + " Shell (picture only)";
                    Instances[scene] = shell;
                }

                if (shell.activeSelf != wanted)
                {
                    shell.SetActive(wanted);
                }
            }
        }
    }
}
