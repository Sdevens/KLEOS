using System.Collections;
using SurvivalGame.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// The visual overhaul's systems are in place during a solo Trial 1 (VISUAL_AUDIO_PLAN.md phases 1 and 2): the
    /// painted sky, the atmosphere volume and fog, the animated ocean, the painted terrain with grass and flowers,
    /// stylized trees on the choppable trees, the restyled builder plants and the ambient life. Looks themselves are
    /// judged by eye with the look book (KLEOS > QA > Look Book).
    /// </summary>
    public static class QaWorldLooksStage
    {
        public static IEnumerator Run(QaContext c)
        {
            yield return c.Wait(0.5f);

            Material sky = RenderSettings.skybox;
            c.Check("Sky uses KLEOS/Sky", sky != null && sky.shader.name == "KLEOS/Sky", sky != null ? sky.shader.name : "no skybox");
            c.Check("Fog is on", RenderSettings.fog);

            bool volume = false;
            foreach (Volume v in Object.FindObjectsByType<Volume>())
            {
                volume |= v.isGlobal && v.name.Contains("Atmosphere");
            }

            c.Check("Atmosphere post-processing volume exists", volume);
            c.Check("Animated ocean surface exists", GameObject.Find("Ocean Surface") != null);

            Terrain terrain = Terrain.activeTerrain;
            if (c.Check("Island terrain found", terrain != null))
            {
                Material material = terrain.materialTemplate;
                c.Check("Terrain painted with KLEOS/Terrain", material != null && material.shader.name == "KLEOS/Terrain",
                    material != null ? material.shader.name : "none");
                c.Check("Grass and flowers planted", terrain.terrainData.detailPrototypes.Length >= 5,
                    terrain.terrainData.detailPrototypes.Length + " kinds");
                c.Check("Grass drawn near the camera", terrain.detailObjectDistance >= 60f, terrain.detailObjectDistance + " m");
            }

            int trees = 0;
            int dressed = 0;
            foreach (ChoppableTree tree in Object.FindObjectsByType<ChoppableTree>())
            {
                trees++;
                if (tree.GetComponentInChildren<MeshFilter>() != null && tree.transform.Find("Model/Tree Look") != null)
                {
                    dressed++;
                }
            }

            c.Check("Choppable trees wear the stylized look", trees > 0 && dressed == trees, $"{dressed} of {trees}");

            int leftovers = 0;
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>())
            {
                if (renderer.enabled && renderer.name == "Crown" && renderer.GetComponentInParent<ChoppableTree>() == null)
                {
                    leftovers++;
                }
            }

            c.Check("Builder plants restyled (no gray-box crowns left)", leftovers == 0, leftovers + " left");
            c.Check("Ambient life running", Object.FindAnyObjectByType<AmbientLife>() != null);
        }
    }
}
