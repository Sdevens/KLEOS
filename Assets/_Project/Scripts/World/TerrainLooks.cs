using SurvivalGame.Placeholders;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// The painted terrain (looks only, every computer). Whenever a scene with a Terrain loads, the terrain is drawn
    /// with <c>KLEOS/Terrain</c> and the painted textures: final ones from the placeholder registry
    /// (<c>Replace/Textures/tex_terrain_grass|earth|rock|sand</c>) if they exist, else the stand-ins in
    /// <c>Resources/Art/Terrain</c>. Grass and flowers (terrain details) are drawn out to the quality setting's grass distance
    /// (<see cref="SurvivalGame.Graphics.GraphicsQuality.GrassDistance"/>; <see cref="DetailDistance"/> on High).
    /// The terrain asset is never changed. Created at startup, no scene wiring.
    /// </summary>
    public class TerrainLooks : MonoBehaviour
    {
        public const float DetailDistance = 110f;

        private static Material _material;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Terrain Looks");
            DontDestroyOnLoad(go);
            go.AddComponent<TerrainLooks>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _material = null;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleLoaded;
            SurvivalGame.Graphics.GraphicsQuality.Changed += DressAll;
            DressAll();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleLoaded;
            SurvivalGame.Graphics.GraphicsQuality.Changed -= DressAll;
        }

        private void HandleLoaded(Scene scene, LoadSceneMode mode)
        {
            using (SurvivalGame.DevTools.Perf.PerfMarkers.SceneDress.Auto())
            {
                DressAll();
            }
        }

        private static void DressAll()
        {
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                Dress(terrain);
            }
        }

        private static void Dress(Terrain terrain)
        {
            if (terrain == null)
            {
                return;
            }

            // Grass follows the graphics quality setting (also when only the setting changed).
            terrain.detailObjectDistance = SurvivalGame.Graphics.GraphicsQuality.GrassDistance;
            terrain.detailObjectDensity = SurvivalGame.Graphics.GraphicsQuality.GrassDensity;
            terrain.heightmapPixelError = SurvivalGame.Graphics.GraphicsQuality.TerrainPixelError;
            if (terrain.materialTemplate == _material && _material != null)
            {
                return;
            }

            Material material = Material();
            if (material == null)
            {
                return;
            }

            terrain.materialTemplate = material;
            terrain.basemapDistance = 4000f;
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        private static Material Material()
        {
            if (_material != null)
            {
                return _material;
            }

            Shader shader = Shader.Find("KLEOS/Terrain");
            if (shader == null)
            {
                return null;
            }

            _material = new Material(shader) { name = "KLEOS Terrain (runtime)" };
            _material.SetTexture("_KGrass", Texture("tex_terrain_grass", "grass"));
            _material.SetTexture("_KDirt", Texture("tex_terrain_earth", "earth"));
            _material.SetTexture("_KRock", Texture("tex_terrain_rock", "rock"));
            _material.SetTexture("_KSand", Texture("tex_terrain_sand", "sand"));
            return _material;
        }

        private static Texture2D Texture(string id, string standIn)
        {
            return Replaceable.Texture(id) ?? Resources.Load<Texture2D>("Art/Terrain/" + standIn);
        }
    }
}
