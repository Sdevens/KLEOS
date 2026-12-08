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

        private void OnEnable()
        {
            LocalPlayer.Spawned += Follow;
            LocalPlayer.Despawned += StopFollowing;
        }

        private void OnDisable()
        {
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
