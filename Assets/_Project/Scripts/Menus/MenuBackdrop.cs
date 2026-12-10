using System.Collections;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The picture behind the title screen: a slow camera circling the island. It is its own camera
    /// (the game's cameras are untouched) and exists only while the main menu is up.
    /// TestMap alone is only the ground and the city wall: the towns live in the Outskirts scene and the city and
    /// colosseum in the City scene, which a match loads through the network. So the backdrop loads both itself
    /// (plain local loads, only while no game runs) to show the whole world, and <see cref="UnloadWorld"/> takes
    /// them away again before a game starts, so the network can load its own copies.
    /// </summary>
    public class MenuBackdrop : MonoBehaviour
    {
        private const string LoadKey = "backdrop";
        private static readonly string[] WorldScenes = { "Outskirts", "City" };

        [SerializeField, Min(10f)] private float _radius = 470f;
        [SerializeField, Min(1f)] private float _height = 55f;
        [SerializeField] private float _degreesPerSecond = 2.2f;

        private static bool _loading;
        private static bool _worldLoaded;
        private Camera _camera;
        private float _angle;

        public static MenuBackdrop Instance { get; private set; }

        public static void SetActive(bool active)
        {
            if (active && Instance == null)
            {
                GameObject holder = new GameObject("Menu Backdrop");
                holder.AddComponent<MenuBackdrop>();
            }
            else if (!active && Instance != null)
            {
                Destroy(Instance.gameObject);
                Instance = null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            _loading = false;
            _worldLoaded = false;
        }

        private void Awake()
        {
            Instance = this;
            _camera = gameObject.AddComponent<Camera>();
            _camera.depth = 100f;
            _camera.nearClipPlane = 0.5f;
            _camera.farClipPlane = 3000f;
            _camera.fieldOfView = 58f;
            _angle = Random.Range(0f, 360f);

            // A map without the big island (the training yard) gets a smaller circle and nothing to load.
            if (FindAnyObjectByType<WorldLayout>() == null)
            {
                _radius = 45f;
                _height = 16f;
            }
            else if (GameSession.Instance != null)
            {
                // Run on the session (it outlives this camera), so a load is never cut off halfway.
                GameSession.Instance.StartCoroutine(LoadWorld());
            }

            Place();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            _angle += _degreesPerSecond * Time.unscaledDeltaTime;
            Place();
        }

        private void Place()
        {
            Vector3 flat = Quaternion.Euler(0f, _angle, 0f) * Vector3.forward * _radius;
            float ground = WorldLayout.GroundHeight(flat);
            Vector3 position = new Vector3(flat.x, Mathf.Max(ground, 0f) + _height, flat.z);
            // A gentle bob so the shot is not mechanical.
            position.y += Mathf.Sin(Time.unscaledTime * 0.15f) * 6f;
            transform.position = position;
            Vector3 target = new Vector3(0f, _height * 0.35f, 0f);
            transform.rotation = Quaternion.LookRotation(target - position, Vector3.up);
        }

        // ---------- The world behind the menu ----------

        private static bool NetworkRunning()
        {
            NetworkManager network = NetworkManager.Singleton;
            return network != null && (network.IsListening || network.ShutdownInProgress);
        }

        private static IEnumerator LoadWorld()
        {
            if (_loading || NetworkRunning())
            {
                yield break;
            }

            _loading = true;
            bool held = false;
            foreach (string scene in WorldScenes)
            {
                if (SceneManager.GetSceneByName(scene).isLoaded || !Application.CanStreamedLevelBeLoaded(scene))
                {
                    continue;
                }

                if (!held && LoadingOverlay.Instance != null)
                {
                    LoadingOverlay.Instance.Hold(LoadKey, "loading.world");
                    held = true;
                }

                yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Additive);
                _worldLoaded = true;

                // A game was started while this was loading: give the scene straight back.
                if (NetworkRunning() || Instance == null)
                {
                    break;
                }
            }

            if (held)
            {
                LoadingOverlay.Instance.Release(LoadKey);
            }

            _loading = false;
        }

        /// <summary>
        /// Before a game starts: unloads the scenes the menu loaded for its picture (waits for a load still running
        /// first). The network then loads its own copies, so nothing is doubled and no scene object is spawned twice.
        /// </summary>
        public static IEnumerator UnloadWorld()
        {
            while (_loading)
            {
                yield return null;
            }

            if (!_worldLoaded)
            {
                yield break;
            }

            _worldLoaded = false;
            foreach (string scene in WorldScenes)
            {
                Scene loaded = SceneManager.GetSceneByName(scene);
                if (loaded.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(loaded);
                }
            }
        }
    }
}
