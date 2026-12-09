using SurvivalGame.Combat;
using SurvivalGame.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace SurvivalGame.CameraRig
{
    /// <summary>
    /// While the local player draws or aims the bow, zooms in and slides the camera a little
    /// right and down so the whole bow can be seen past the body.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    [RequireComponent(typeof(CinemachineThirdPersonFollow))]
    public class AimCamera : MonoBehaviour
    {
        [Header("Bow framing (drawing or aiming)")]
        [Tooltip("Added to the normal shoulder offset: x moves right, y moves up (negative is down).")]
        [SerializeField] private Vector3 _shoulderShift = new Vector3(0.25f, -0.15f, 0f);
        [Tooltip("Distance behind the player, in meters.")]
        [SerializeField, Min(0f)] private float _bowDistance = 3f;
        [Tooltip("Field of view while drawing. Smaller is more zoomed.")]
        [SerializeField, Range(10f, 90f)] private float _drawFieldOfView = 49f;
        [Tooltip("Field of view while aiming with right click.")]
        [SerializeField, Range(10f, 90f)] private float _aimedFieldOfView = 42f;
        [Tooltip("Time to move fully in or out, in seconds.")]
        [SerializeField, Min(0.01f)] private float _blendTime = 0.2f;

        /// <summary>Dev tool: slides the camera out to the side so the swing is not hidden by the body.</summary>
        public static bool MovePreview { get; set; }

        private CinemachineCamera _camera;
        private CinemachineThirdPersonFollow _follow;
        private PlayerBow _bow;
        private Vector3 _normalShoulder;
        private float _normalDistance;
        private float _normalFieldOfView;
        private float _framing;
        private float _aiming;
        private float _preview;

        private void Awake()
        {
            _camera = GetComponent<CinemachineCamera>();
            _follow = GetComponent<CinemachineThirdPersonFollow>();
            _normalShoulder = _follow.ShoulderOffset;
            _normalDistance = _follow.CameraDistance;
            _normalFieldOfView = _camera.Lens.FieldOfView;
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
            bool isAiming = _bow != null && _bow.IsAiming;
            bool isFramed = isAiming || (_bow != null && _bow.IsDrawing);
            float step = Time.deltaTime / _blendTime;
            _framing = Mathf.MoveTowards(_framing, isFramed ? 1f : 0f, step);
            _aiming = Mathf.MoveTowards(_aiming, isAiming ? 1f : 0f, step);

            float framing = Mathf.SmoothStep(0f, 1f, _framing);
            float aiming = Mathf.SmoothStep(0f, 1f, _aiming);
            _preview = Mathf.MoveTowards(_preview, MovePreview ? 1f : 0f, step);
            float preview = Mathf.SmoothStep(0f, 1f, _preview);
            _follow.ShoulderOffset = _normalShoulder + _shoulderShift * framing + new Vector3(2.4f, 0f, 0f) * preview;
            _follow.CameraDistance = Mathf.Lerp(_normalDistance, _bowDistance, framing) + 1.5f * preview;
            _camera.Lens.FieldOfView = Mathf.Lerp(
                Mathf.Lerp(_normalFieldOfView, _drawFieldOfView, framing), _aimedFieldOfView, aiming);
        }
    }
}
