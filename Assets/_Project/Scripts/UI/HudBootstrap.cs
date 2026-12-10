using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Creates the code-built HUD (status panel and message view) once at startup, and every time a scene with the
    /// hand-made HUD canvas loads, moves that canvas's pieces into their zones (<see cref="HudLayout.ArrangeSceneHud"/>).
    /// Nothing needs wiring in a scene.
    /// </summary>
    public static class HudBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            Transform root = HudLayout.Root;
            if (root.GetComponent<HudMessageView>() == null)
            {
                root.gameObject.AddComponent<HudMessageView>();
                root.gameObject.AddComponent<HudStatusPanel>();
                root.gameObject.AddComponent<ObjectiveTracker>();
                root.gameObject.AddComponent<CompassStrip>();
            }

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            ArrangeAll();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // A fresh start (back to the title or a new practice) forgets old messages.
            if (mode == LoadSceneMode.Single)
            {
                HudMessages.Clear();
                HudJournal.Clear();
                MapMarkers.Clear();
            }

            ArrangeAll();
        }

        // The hand-made canvas is the one holding the hotbar. Found once per scene load, never per frame.
        private static void ArrangeAll()
        {
            foreach (HotbarHud hotbar in Object.FindObjectsByType<HotbarHud>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Canvas canvas = hotbar.GetComponentInParent<Canvas>(true);
                if (canvas != null)
                {
                    HudLayout.ArrangeSceneHud(canvas.rootCanvas);
                }
            }
        }
    }
}
