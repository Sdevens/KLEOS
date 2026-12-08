using SurvivalGame.Combat;
using SurvivalGame.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace SurvivalGame.CameraRig
{
    /// <summary>
    /// Zooms in a little over the shoulder while the local player aims.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    [RequireComponent(typeof(CinemachineThirdPersonFollow))]
    public class AimCamera : MonoBehaviour
    {
        [Tooltip("Field of view while aiming. Smaller is more zoomed.")]
        [SerializeField, Range(10f, 90f)] private float _aimFieldOfView = 45f;
        [Tooltip("Distance behind the player while aiming, in meters.")]
        [SerializeField, Min(0f)] private float _aimDistance = 2f;
        [Tooltip("Time to zoom fully in or out, in seconds.")]
        [SerializeField, Min(0.01f)] private float _zoomTime = 0.15f;

        private CinemachineCamera _camera;
        private CinemachineThirdPersonFollow _follow;
        private PlayerBow _bow;
        private float _normalFieldOfView;
        private float _normalDistance;
        private float _zoom;

        private void Awake()
        {
            _camera = GetComponent<CinemachineCamera>();
            _follow = GetComponent<CinemachineThirdPersonFollow>();
            _normalFieldOfView = _camera.Lens.FieldOfView;
            _normalDistance = _follow.CameraDistance;
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
        }

        private void Attach(LocalPlayer player)
        {
            _bow = player.Bow;
        }

        private void Detach()
        {
            _bow = null;
        }

        private void Update()
        {
            float target = _bow != null && _bow.IsAiming ? 1f : 0f;
            _zoom = Mathf.MoveTowards(_zoom, target, Time.deltaTime / _zoomTime);

            float amount = Mathf.SmoothStep(0f, 1f, _zoom);
            _camera.Lens.FieldOfView = Mathf.Lerp(_normalFieldOfView, _aimFieldOfView, amount);
            _follow.CameraDistance = Mathf.Lerp(_normalDistance, _aimDistance, amount);
        }
    }
}
