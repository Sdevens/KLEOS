using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Makes the local player's crosshair drift. The more you are moving, the further it
    /// wanders. Arrows go wherever the crosshair is at the moment you let go.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class AimSway : MonoBehaviour
    {
        [Header("How far the crosshair wanders (degrees)")]
        [SerializeField, Min(0f)] private float _sprintOrAirSway = 4f;
        [SerializeField, Min(0f)] private float _walkSway = 1.8f;
        [SerializeField, Min(0f)] private float _standSway = 0.6f;
        [Tooltip("Standing still, crouched and aiming.")]
        [SerializeField, Min(0f)] private float _focusedSway = 0.05f;

        [Header("Feel")]
        [Tooltip("How long the crosshair takes to calm down after you stop, in seconds.")]
        [SerializeField, Min(0.01f)] private float _settleTime = 0.5f;
        [Tooltip("How long it takes to become unsteady when you start moving, in seconds.")]
        [SerializeField, Min(0.01f)] private float _unsettleTime = 0.2f;
        [Tooltip("How quickly the crosshair wanders around.")]
        [SerializeField, Min(0f)] private float _driftSpeed = 1.2f;

        private PlayerController _controller;
        private float _amount;
        private float _amountSpeed;
        private float _phase;

        /// <summary>Where the crosshair is right now, in degrees: x is right, y is down.</summary>
        public Vector2 Offset { get; private set; }

        /// <summary>How unsteady the aim is right now, in degrees.</summary>
        public float Amount => _amount;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _amount = _standSway;
        }

        /// <summary>Owner only: called once per frame.</summary>
        public void Tick(bool isAiming)
        {
            float target = GetTargetAmount(isAiming);

            // SmoothDamp gets most of the way there in about 2.4 times its smoothing time.
            float time = (target < _amount ? _settleTime : _unsettleTime) / 2.4f;
            _amount = Mathf.SmoothDamp(_amount, target, ref _amountSpeed, time);

            // Perlin noise is smooth randomness, so the crosshair glides instead of jittering.
            _phase += _driftSpeed * Time.deltaTime;
            Vector2 drift = new Vector2(
                Mathf.PerlinNoise(_phase, 0.37f) - 0.5f,
                Mathf.PerlinNoise(0.71f, _phase) - 0.5f) * 3f;
            Offset = Vector2.ClampMagnitude(drift, 1f) * _amount;
        }

        private float GetTargetAmount(bool isAiming)
        {
            if (_controller.IsSprinting || !_controller.IsGrounded)
            {
                return _sprintOrAirSway;
            }

            bool isMoving = _controller.MoveInput.sqrMagnitude > 0.01f;
            if (_controller.IsCrouching && isAiming)
            {
                return isMoving ? _standSway : _focusedSway;
            }

            return isMoving ? _walkSway : _standSway;
        }
    }
}
