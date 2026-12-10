using SurvivalGame.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace SurvivalGame.CameraRig
{
    /// <summary>
    /// Points the Cinemachine camera at the local player. Distance, shoulder offset and wall
    /// avoidance are set on the Cinemachine Third Person Follow component beside this one.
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

            // Jump straight to the player instead of gliding over from the overview position.
            _camera.PreviousStateIsValid = false;
        }

        private void StopFollowing()
        {
            _camera.Follow = null;
        }
    }
}
