using Unity.Netcode.Components;
using UnityEngine;

namespace SurvivalGame.Networking
{
    /// <summary>
    /// A NetworkTransform that also remembers the newest position it was sent. On screen, other
    /// players are shown slightly in the past so they move smoothly; hit checks need the newest.
    /// </summary>
    public class LatestNetworkTransform : NetworkTransform
    {
        private Vector3 _latestPosition;
        private Vector3 _latestAngles;

        public Vector3 LatestPosition => CanCommitToTransform ? transform.position : _latestPosition;

        public Quaternion LatestRotation => CanCommitToTransform
            ? transform.rotation
            : Quaternion.Euler(_latestAngles);

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _latestPosition = transform.position;
            _latestAngles = transform.eulerAngles;
        }

        protected override void OnNetworkTransformStateUpdated(ref NetworkTransformState oldState,
            ref NetworkTransformState newState)
        {
            // Updates only contain the parts that changed.
            if (newState.HasPositionChange)
            {
                Vector3 position = newState.GetPosition();
                _latestPosition = new Vector3(
                    newState.HasPositionX ? position.x : _latestPosition.x,
                    newState.HasPositionY ? position.y : _latestPosition.y,
                    newState.HasPositionZ ? position.z : _latestPosition.z);
            }

            // Characters only ever turn left and right.
            if (newState.HasRotAngleY)
            {
                _latestAngles.y = newState.GetRotation().eulerAngles.y;
            }
        }
    }
}
