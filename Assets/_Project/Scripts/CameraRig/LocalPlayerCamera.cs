using SurvivalGame.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace SurvivalGame.CameraRig
{
    /// <summary>
    /// Points the Cinemachine camera at the local player. Distance, shoulder offset and wall
    /// avoidance are set on the Cinemachine Third Person Follow component beside this one; the
    /// <see cref="CameraWallGuard"/> it adds to the main camera makes sure the view never ends up in a wall.
    /// </summary>
    public class LocalPlayerCamera : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera _camera;

        private static LocalPlayerCamera _instance;

        /// <summary>Puts the camera straight where it belongs after the player was moved (no glide).</summary>
        public static void Snap()
        {
            if (_instance != null && _instance._camera != null)
            {
                _instance._camera.PreviousStateIsValid = false;
            }
        }

        private void OnEnable()
        {
            _instance = this;

            // Cinemachine's obstacle avoidance looks at every solid layer, not only Default.
            CinemachineThirdPersonFollow follow = _camera != null ? _camera.GetComponent<CinemachineThirdPersonFollow>() : null;
            if (follow != null)
            {
                var avoid = follow.AvoidObstacles;
                avoid.CollisionFilter = Physics.DefaultRaycastLayers &
                    ~LayerMask.GetMask("Character", "UI", "Ignore Raycast", "Water");
                avoid.CameraRadius = Mathf.Max(avoid.CameraRadius, 0.22f);
                follow.AvoidObstacles = avoid;
            }
            LocalPlayer.Spawned += Follow;
            LocalPlayer.Despawned += StopFollowing;
        }

        private void OnDisable()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            LocalPlayer.Spawned -= Follow;
            LocalPlayer.Despawned -= StopFollowing;
        }

        private void Follow(LocalPlayer player)
        {
            _camera.Follow = player.CameraTarget;

            // Keeps the view out of walls whatever Cinemachine decides (also while spectating).
            Camera main = Camera.main;
            if (main != null && main.GetComponent<CameraWallGuard>() == null)
            {
                main.gameObject.AddComponent<CameraWallGuard>();
            }

            // Jump straight to the player instead of gliding over from the overview position.
            _camera.PreviousStateIsValid = false;
        }

        private void StopFollowing()
        {
            _camera.Follow = null;
        }
    }
}
