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

            // Phase 3: the Greek architecture kit dressed the loaded scenes; night fires are placed.
            c.Check("Architecture kit dressed the world", ArchitectureDresser.ScenesDressed > 0 && ArchitectureDresser.LastParts > 0,
                $"{ArchitectureDresser.ScenesDressed} scenes, {ArchitectureDresser.LastParts} parts in the last");
            int plainColumns = 0;
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>())
            {
                if (renderer.enabled && renderer.name == "Column" && renderer.GetComponent<MeshFilter>() is MeshFilter filter
                    && filter.sharedMesh != null && filter.sharedMesh.name.StartsWith("Cylinder"))
                {
                    plainColumns++;
                }
            }

            c.Check("No gray-box cylinder columns left", plainColumns == 0, plainColumns + " left");
            c.Check("Braziers and torches placed for the night", NightFires.Count >= 8, NightFires.Count + " fires");

            // Audio foundation: buses, music, ambience and the sound bank.
            c.Check("Audio mixer loaded with its five buses", SurvivalGame.Audio.GameAudio.HasMixer
                && SurvivalGame.Audio.GameAudio.Group(SurvivalGame.Audio.SoundBus.Music) != null
                && SurvivalGame.Audio.GameAudio.Group(SurvivalGame.Audio.SoundBus.Voice) != null);
            float waited = 0f;
            while (SurvivalGame.Audio.MusicDirector.Playing == null && waited < 15f)
            {
                waited += 0.5f;
                yield return c.Wait(0.5f);
            }

            c.Check("Music is playing", SurvivalGame.Audio.MusicDirector.Playing != null,
                $"wanted {SurvivalGame.Audio.MusicDirector.Wanted}, playing {SurvivalGame.Audio.MusicDirector.Playing ?? "nothing"}");
            float ambience = 0f;
            if (SurvivalGame.Audio.AmbienceDirector.Weights != null)
            {
                foreach (float weight in SurvivalGame.Audio.AmbienceDirector.Weights.Values)
                {
                    ambience += weight;
                }
            }

            c.Check("Ambience layers chosen for this place", ambience > 0.3f, "total weight " + ambience.ToString("0.00"));
            int silent = 0;
            string silentIds = string.Empty;
            foreach (SurvivalGame.Audio.SoundBank.Def def in SurvivalGame.Audio.SoundBank.All)
            {
                string id = def.Id;
                if (SurvivalGame.Audio.Sfx.ClipsFor(id).Length == 0)
                {
                    silent++;
                    silentIds += id + " ";
                }
            }

            c.Check("Every sound event has a sound", silent == 0, silent == 0 ? "all have one" : silentIds);
        }
    }
}
