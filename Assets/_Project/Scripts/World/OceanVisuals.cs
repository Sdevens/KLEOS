using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// The stylized sea (looks only, every computer). When a scene with an object called "Ocean" loads, its flat plane
    /// is hidden (its collider stays) and a ring of water is drawn in its place: fine near the shore so the waves and
    /// foam of <c>KLEOS/Ocean</c> look right, coarser toward the horizon. Created at startup, no scene wiring.
    /// </summary>
    public class OceanVisuals : MonoBehaviour
    {
        private const float InnerRadius = 540f;
        private const float ShoreRadius = 800f;
        private const float OuterRadius = 4200f;
        private const int Segments = 540;

        private static Mesh _mesh;
        private static Material _material;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Ocean Visuals");
            DontDestroyOnLoad(go);
            go.AddComponent<OceanVisuals>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _mesh = null;
            _material = null;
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
            using (SurvivalGame.DevTools.Perf.PerfMarkers.SceneDress.Auto())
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

            foreach (GameObject top in scene.GetRootGameObjects())
            foreach (Transform found in top.GetComponentsInChildren<Transform>(true))
            {
                GameObject root = found.gameObject;
                if (root.name != "Ocean" || root.transform.Find("Ocean Surface") != null)
                {
                    continue;
                }

                Shader shader = Shader.Find("KLEOS/Ocean");
                if (shader == null)
                {
                    return;
                }

                MeshRenderer flat = root.GetComponent<MeshRenderer>();
                if (flat != null)
                {
                    flat.enabled = false;
                }

                _material ??= new Material(shader) { name = "KLEOS Ocean (runtime)" };
                _mesh ??= BuildMesh();
                GameObject surface = new GameObject("Ocean Surface");
                surface.transform.position = new Vector3(0f, root.transform.position.y, 0f);
                // Kept outside the scaled plane so the mesh is in metres; parented by name lookup only.
                SceneManager.MoveGameObjectToScene(surface, scene);
                surface.AddComponent<MeshFilter>().sharedMesh = _mesh;
                MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                GameObject marker = new GameObject("Ocean Surface");
                marker.transform.SetParent(root.transform, false);
            }
        }

        // Rings of vertices round the island: every 3 m out to the shore band, then wider and wider.
        private static Mesh BuildMesh()
        {
            System.Collections.Generic.List<float> radii = new System.Collections.Generic.List<float>();
            for (float r = InnerRadius; r < ShoreRadius; r += 3f)
            {
                radii.Add(r);
            }

            for (float r = ShoreRadius, step = 4f; r < OuterRadius; r += step, step *= 1.12f)
            {
                radii.Add(r);
            }

            radii.Add(OuterRadius);
            int rings = radii.Count;
            Vector3[] vertices = new Vector3[rings * Segments];
            for (int ring = 0; ring < rings; ring++)
            {
                for (int s = 0; s < Segments; s++)
                {
                    float a = s * Mathf.PI * 2f / Segments;
                    vertices[ring * Segments + s] = new Vector3(Mathf.Sin(a) * radii[ring], 0f, Mathf.Cos(a) * radii[ring]);
                }
            }

            int[] triangles = new int[(rings - 1) * Segments * 6];
            int t = 0;
            for (int ring = 0; ring < rings - 1; ring++)
            {
                for (int s = 0; s < Segments; s++)
                {
                    int a = ring * Segments + s;
                    int b = ring * Segments + (s + 1) % Segments;
                    int c = a + Segments;
                    int d = b + Segments;
                    triangles[t++] = a;
                    triangles[t++] = c;
                    triangles[t++] = b;
                    triangles[t++] = b;
                    triangles[t++] = c;
                    triangles[t++] = d;
                }
            }

            Mesh mesh = new Mesh { name = "Ocean Ring", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(OuterRadius * 2f, 20f, OuterRadius * 2f));
            return mesh;
        }
    }
}
