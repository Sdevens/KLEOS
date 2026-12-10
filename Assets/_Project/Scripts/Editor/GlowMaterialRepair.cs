using System.Collections.Generic;
using SurvivalGame.World;
using UnityEditor;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// Finds glowing materials whose settings make URP switch their glow off (see <see cref="GlowMaterial"/>) and
    /// fixes them: KLEOS > Repair Glowing Materials. On every editor start it also checks, and warns in the console
    /// if any are found, so a builder that forgets <see cref="GlowMaterial.Apply"/> is caught at once.
    /// </summary>
    [InitializeOnLoad]
    public static class GlowMaterialRepair
    {
        private const string Folder = "Assets/_Project";

        static GlowMaterialRepair()
        {
            EditorApplication.delayCall += WarnIfBroken;
        }

        [MenuItem("KLEOS/Repair Glowing Materials")]
        public static void RepairAll()
        {
            List<Material> broken = FindBroken(out List<string> paths);
            foreach (Material material in broken)
            {
                GlowMaterial.Apply(material, material.GetColor("_EmissionColor"));
                EditorUtility.SetDirty(material);
            }

            AssetDatabase.SaveAssets();
            Debug.Log(paths.Count == 0
                ? "Glowing materials: nothing to repair."
                : $"Glowing materials: repaired {paths.Count}:\n{string.Join("\n", paths)}");
        }

        private static void WarnIfBroken()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            FindBroken(out List<string> paths);
            if (paths.Count > 0)
            {
                Debug.LogWarning($"{paths.Count} glowing material(s) are set up so Unity will switch their glow off. " +
                    $"Run KLEOS > Repair Glowing Materials.\n{string.Join("\n", paths)}");
            }
        }

        private static List<Material> FindBroken(out List<string> paths)
        {
            List<Material> broken = new List<Material>();
            paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material != null && material.shader != null && material.shader.name == "Universal Render Pipeline/Lit" &&
                    GlowMaterial.NeedsRepair(material))
                {
                    broken.Add(material);
                    paths.Add(path);
                }
            }

            return broken;
        }
    }
}
