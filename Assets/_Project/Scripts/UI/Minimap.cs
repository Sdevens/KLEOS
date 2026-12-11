using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalGame.UI
{
    /// <summary>
    /// A top-down view around the local player, with an arrow showing which way they face.
    /// Its camera leaves out the Character layer, so the map never gives away other players.
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        [Tooltip("The visible map. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _panel;
        [SerializeField] private Camera _mapCamera;
        [SerializeField] private RectTransform _playerArrow;
        [Tooltip("Distance from the middle of the map to its edge, in meters.")]
        [SerializeField, Min(5f)] private float _viewRadius = 90f;
        [Tooltip("How far above the player the picture is taken from. High, so hills never hide the camera.")]
        [SerializeField, Min(50f)] private float _cameraHeight = 400f;
        [SerializeField, Min(0.05f)] private float _refreshSeconds = 0.2f;
        [Tooltip("On: the map turns so you always face up. Off: north is always up.")]
        [SerializeField] private bool _rotateWithPlayer;

        private Transform _target;

        /// <summary>The camera that takes the picture (QA looks at where it is and what it saw).</summary>
        public Camera MapCamera => _mapCamera;
        private Renderer[] _oceans;
        private Material _seaMaterial;
        private float _renderedAt = -99f;
        private Vector3 _renderedFrom;
        private float _renderedRadius;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            Show(_target != null);
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
        }

        private void Attach(LocalPlayer player)
        {
            _target = player.transform;
            _oceans = null;
            Show(true);
        }

        private void Detach()
        {
            _target = null;
            Show(false);
        }

        private void Show(bool isShown)
        {
            // Both may already be gone if the whole scene is closing.
            if (_panel != null)
            {
                _panel.SetActive(isShown);
            }

            // The camera never renders by itself: it is drawn by hand (RenderMap) so the light can be even.
            if (_mapCamera != null)
            {
                _mapCamera.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (_target == null)
            {
                return;
            }

            // The player can switch the minimap off in the settings.
            // Also hidden while the inventory is open: its window sits where the map is.
            bool wanted = SurvivalGame.Menus.GameSettings.ShowMinimap && !InventoryPanel.IsShown;
            if (_panel != null && _panel.activeSelf != wanted)
            {
                _panel.SetActive(wanted);
            }

            if (!wanted)
            {
                return;
            }

            float heading = _target.eulerAngles.y;
            float mapHeading = _rotateWithPlayer ? heading : 0f;

            _mapCamera.orthographicSize = _viewRadius;
            _mapCamera.nearClipPlane = 1f;
            _mapCamera.farClipPlane = _cameraHeight + 400f;
            _mapCamera.cullingMask = ~LayerMask.GetMask("Character", "UI");
            _mapCamera.clearFlags = CameraClearFlags.SolidColor;
            _mapCamera.backgroundColor = new Color(0.08f, 0.16f, 0.24f, 1f);
            _mapCamera.transform.SetPositionAndRotation(
                _target.position + Vector3.up * _cameraHeight, Quaternion.Euler(90f, mapHeading, 0f));
            _playerArrow.localRotation = Quaternion.Euler(0f, 0f, mapHeading - heading);

            bool moved = (_target.position - _renderedFrom).sqrMagnitude > 2f * 2f || !Mathf.Approximately(_renderedRadius, _viewRadius);
            if (Time.unscaledTime - _renderedAt > (moved ? _refreshSeconds : 2f))
            {
                RenderMap();
            }
        }

        // The same even, fog-free light as the full map (M), so night and storms still show terrain, roads, towns and walls.
        private void RenderMap()
        {
            _renderedAt = Time.unscaledTime;
            _renderedFrom = _target.position;
            _renderedRadius = _viewRadius;
            RenderTexture texture = _mapCamera.targetTexture;
            if (texture == null)
            {
                return;
            }

            bool fog = RenderSettings.fog;
            AmbientMode mode = RenderSettings.ambientMode;
            Color sky = RenderSettings.ambientSkyColor;
            Color equator = RenderSettings.ambientEquatorColor;
            Color ground = RenderSettings.ambientGroundColor;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(1f, 0.98f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.85f, 0.82f, 0.75f);
            RenderSettings.ambientGroundColor = new Color(0.6f, 0.58f, 0.52f);

            // From straight above the ocean shader only shows glare: a flat deep blue stands in for it in this picture.
            if (_oceans == null)
            {
                System.Collections.Generic.List<Renderer> found = new System.Collections.Generic.List<Renderer>();
                foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                {
                    if (renderer.name == "Ocean" || renderer.name == "Ocean Surface")
                    {
                        found.Add(renderer);
                    }
                }

                _oceans = found.ToArray();
                _seaMaterial = SurvivalGame.World.StylizedShader.Make(new Color(0.1f, 0.3f, 0.5f), "Minimap sea");
            }

            Material[] kept = new Material[_oceans.Length];
            for (int i = 0; i < _oceans.Length; i++)
            {
                if (_oceans[i] != null)
                {
                    kept[i] = _oceans[i].sharedMaterial;
                    _oceans[i].sharedMaterial = _seaMaterial;
                }
            }

            try
            {
                UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
                if (RenderPipeline.SupportsRenderRequest(_mapCamera, request))
                {
                    RenderPipeline.SubmitRenderRequest(_mapCamera, request);
                }
                else
                {
                    _mapCamera.Render();
                }
            }
            finally
            {
                for (int i = 0; i < _oceans.Length; i++)
                {
                    if (_oceans[i] != null)
                    {
                        _oceans[i].sharedMaterial = kept[i];
                    }
                }

                RenderSettings.fog = fog;
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
            }
        }
    }
}
