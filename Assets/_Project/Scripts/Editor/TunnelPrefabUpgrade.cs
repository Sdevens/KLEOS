using SurvivalGame.Trials;
using UnityEditor;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// Keeps the tunnel prefabs in step with <see cref="TunnelLayout"/>: after scripts compile, if either prefab was
    /// built with an older <see cref="TunnelLayout.Version"/>, it runs <see cref="TrialWorldBuilder.BuildTunnelPrefab"/>
    /// once (the scene gates are prefab instances, so they follow). Never while playing. Also on the menu:
    /// KLEOS > Rebuild Tunnel Prefabs.
    /// </summary>
    [InitializeOnLoad]
    public static class TunnelPrefabUpgrade
    {
        private static readonly string[] Paths =
        {
            "Assets/_Project/Prefabs/Tunnel.prefab",
            "Assets/_Project/Prefabs/TunnelColosseum.prefab",
        };

        static TunnelPrefabUpgrade()
        {
            EditorApplication.delayCall += CheckOnce;
        }

        private static void CheckOnce()
        {
            // Still importing or compiling: look again on a later editor tick (giving up here once left the prefabs old).
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += CheckOnce;
                return;
            }

            // Never rebuild prefabs during play: check again once back in edit mode.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged -= AfterPlay;
                EditorApplication.playModeStateChanged += AfterPlay;
                return;
            }

            foreach (string path in Paths)
            {
                Tunnel tunnel = AssetDatabase.LoadAssetAtPath<Tunnel>(path);
                if (tunnel != null && tunnel.LayoutVersion != TunnelLayout.Version)
                {
                    Debug.Log($"KLEOS: the tunnel prefabs were built with layout {tunnel.LayoutVersion}, the code is at " +
                              $"{TunnelLayout.Version}. Rebuilding them (TrialWorldBuilder.BuildTunnelPrefab).");
                    Rebuild();
                    return;
                }
            }
        }

        private static void AfterPlay(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= AfterPlay;
                EditorApplication.delayCall += CheckOnce;
            }
        }

        [MenuItem("KLEOS/Rebuild Tunnel Prefabs")]
        public static void Rebuild()
        {
            TrialWorldBuilder.BuildTunnelPrefab();
            Debug.Log("KLEOS: tunnel prefabs rebuilt.");
        }
    }
}
