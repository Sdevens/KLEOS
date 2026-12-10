using SurvivalGame.Player;
using UnityEngine;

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
        [SerializeField, Min(5f)] private float _viewRadius = 30f;
        [SerializeField, Min(5f)] private float _cameraHeight = 60f;
        [Tooltip("On: the map turns so you always face up. Off: north is always up.")]
        [SerializeField] private bool _rotateWithPlayer;

        private Transform _target;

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

            if (_mapCamera != null)
            {
                _mapCamera.enabled = isShown;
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
                if (_mapCamera != null)
                {
                    _mapCamera.enabled = wanted;
                }
            }

            if (!wanted)
            {
                return;
            }

            float heading = _target.eulerAngles.y;
            float mapHeading = _rotateWithPlayer ? heading : 0f;

            _mapCamera.orthographicSize = _viewRadius;
            _mapCamera.transform.SetPositionAndRotation(
                _target.position + Vector3.up * _cameraHeight, Quaternion.Euler(90f, mapHeading, 0f));
            _playerArrow.localRotation = Quaternion.Euler(0f, 0f, mapHeading - heading);
        }
    }
}
