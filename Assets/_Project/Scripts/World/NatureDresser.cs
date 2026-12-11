using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// Restyles the builders' gray-box plants when a scene loads (looks only, every computer): each Trunk + Crown
    /// sphere pair (orchards, copses, grottos, the laurel grove) becomes a stylized olive, and the cypress capsules of
    /// the Oracle's Grove become cypresses. Only renderers are hidden: colliders, names and positions stay, so the
    /// challenges that find these objects by name (the Old Orchard) keep working.
    /// </summary>
    public class NatureDresser : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Nature Dresser");
            DontDestroyOnLoad(go);
            go.AddComponent<NatureDresser>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Dress(SceneManager.GetSceneAt(i));
            }
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleLoaded;
        }

        private void HandleLoaded(Scene scene, LoadSceneMode mode)
        {
            using (SurvivalGame.DevTools.Perf.PerfMarkers.Nature.Auto())
            {
                Dress(scene);
            }
        }

        private static void Dress(Scene scene)
        {
            if (!scene.isLoaded)
            {
                return;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Crown" && t.parent != null && t.GetComponent<MeshRenderer>() != null)
                    {
                        DressCrown(t);
                    }
                    else if (t.name == "Cypress" && t.GetComponent<MeshRenderer>() != null && t.GetComponent<MeshRenderer>().enabled)
                    {
                        // A capsule: pivot in the middle, height 2 x scale.
                        float height = t.lossyScale.y * 2f;
                        Vector3 foot = t.position - Vector3.up * t.lossyScale.y;
                        t.GetComponent<MeshRenderer>().enabled = false;
                        TreeLooks.Place(t.parent != null ? t.parent : t, foot, TreeSpecies.Cypress, height / 8.5f);
                    }
                }
            }
        }

        private static void DressCrown(Transform crown)
        {
            MeshRenderer crownRenderer = crown.GetComponent<MeshRenderer>();
            // Choppable trees dress themselves (TreeVisuals, by species).
            if (!crownRenderer.enabled || crown.GetComponentInParent<ChoppableTree>() != null)
            {
                return;
            }

            // The trunk is the sibling just before the crown.
            int index = crown.GetSiblingIndex();
            Transform trunk = index > 0 ? crown.parent.GetChild(index - 1) : null;
            if (trunk == null || trunk.name != "Trunk")
            {
                return;
            }

            MeshRenderer trunkRenderer = trunk.GetComponent<MeshRenderer>();
            Vector3 foot = trunk.position - Vector3.up * trunk.lossyScale.y;
            crownRenderer.enabled = false;
            if (trunkRenderer != null)
            {
                trunkRenderer.enabled = false;
            }

            float width = crown.lossyScale.x;
            TreeLooks.Place(crown.parent, foot, TreeSpecies.Olive, Mathf.Clamp(width / 4.2f, 0.5f, 1.3f));
        }
    }
}
