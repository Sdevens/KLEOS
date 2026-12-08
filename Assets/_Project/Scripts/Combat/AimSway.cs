using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// How steady the local player's aim is, in two separate parts. Sway is where the reticle
    /// sits: it trails very slightly behind the body's momentum. Bloom is how far an arrow may
    /// randomly stray from the reticle, shown as the size of its circle.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class AimSway : MonoBehaviour
    {
        // The speed at which footsteps shake the reticle the full amount, in meters per second.
        private const float FullBobSpeed = 7f;

        [Header("Bloom: how far arrows can stray (degrees)")]
        [SerializeField, Min(0f)] private float _sprintBloom = 3.5f;
        [SerializeField, Min(0f)] private float _airBloom = 4f;
        [SerializeField, Min(0f)] private float _sprintJumpBloom = 4.5f;
        [SerializeField, Min(0f)] private float _walkBloom = 1.8f;
        [SerializeField, Min(0f)] private float _standBloom = 0.325f;
        [Tooltip("Crouched and still, without aiming. Crouched, still and aiming is always 0.")]
        [SerializeField, Min(0f)] private float _crouchBloom = 0.3f;
        [Tooltip("Crouch-walking bloom, as a fraction of walking bloom.")]
        [SerializeField, Range(0f, 1f)] private float _crouchMovingScale = 0.5f;
        [Tooltip("Extra bloom for an undrawn bow. 1 means double, fading to none at full draw.")]
        [SerializeField, Min(0f)] private float _underDrawBloom = 1f;
        [SerializeField, Min(0.01f)] private float _bloomGrowTime = 0.15f;
        [SerializeField, Min(0.01f)] private float _bloomSettleTime = 0.35f;

        [Header("Sway: reticle trailing the body")]
        [Tooltip("Degrees the reticle trails for each meter per second of sideways or vertical speed.")]
        [SerializeField, Min(0f)] private float _lagPerSpeed = 0.07f;
        [SerializeField, Min(0f)] private float _maxLag = 0.6f;
        [Tooltip("How long the reticle takes to catch up, in seconds.")]
        [SerializeField, Min(0.01f)] private float _lagTime = 0.12f;
        [Tooltip("Footstep movement while running, in degrees.")]
        [SerializeField, Min(0f)] private float _stepBob = 0.18f;
        [SerializeField, Min(0f)] private float _stepsPerMeter = 0.45f;

        private PlayerController _controller;
        private Vector2 _sway;
        private Vector2 _swaySpeed;
        private float _bloom;
        private float _bloomSpeed;
        private float _stepPhase;

        /// <summary>Where the reticle is relative to the screen's middle, in degrees: x right, y down.</summary>
        public Vector2 Offset => _sway;

        /// <summary>The furthest an arrow can stray from the reticle right now, in degrees.</summary>
        public float Bloom => _bloom;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
        }

        /// <summary>Owner only: called once per frame.</summary>
        /// <param name="isAiming">True while zoomed in.</param>
        /// <param name="draw">Draw strength from 0 to 1, or 1 when not drawing.</param>
        /// <param name="bowBloom">The bow's accuracy: 1 is normal, higher is less accurate.</param>
        public void Tick(bool isAiming, float draw, float bowBloom)
        {
            float target = GetBloom(isAiming) * (1f + _underDrawBloom * (1f - draw)) * bowBloom;
            float time = target < _bloom ? _bloomSettleTime : _bloomGrowTime;

            // SmoothDamp gets most of the way there in about 2.4 times its smoothing time.
            _bloom = Mathf.Max(0f, Mathf.SmoothDamp(_bloom, target, ref _bloomSpeed, time / 2.4f));

            // So that a perfectly focused aim is exactly zero.
            if (target <= 0f && _bloom < 0.03f)
            {
                _bloom = 0f;
            }

            _sway = Vector2.SmoothDamp(_sway, GetSwayTarget(), ref _swaySpeed, _lagTime);
        }

        private float GetBloom(bool isAiming)
        {
            if (!_controller.IsGrounded)
            {
                return _controller.IsSprinting ? _sprintJumpBloom : _airBloom;
            }

            if (_controller.IsSprinting)
            {
                return _sprintBloom;
            }

            bool isMoving = _controller.MoveInput.sqrMagnitude > 0.01f;
            if (!_controller.IsCrouching)
            {
                return isMoving ? _walkBloom : _standBloom;
            }

            if (isMoving)
            {
                return _walkBloom * _crouchMovingScale;
            }

            return isAiming ? 0f : _crouchBloom;
        }

        private Vector2 GetSwayTarget()
        {
            Vector3 velocity = Quaternion.Inverse(transform.rotation) * _controller.Velocity;

            // Move right and the reticle trails left; jump up and it trails down.
            Vector2 trail = Vector2.ClampMagnitude(new Vector2(-velocity.x, velocity.y) * _lagPerSpeed, _maxLag);

            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            if (_controller.IsGrounded && speed > 0.1f)
            {
                _stepPhase += speed * _stepsPerMeter * Mathf.PI * Time.deltaTime;
                float amount = _stepBob * Mathf.Clamp01(speed / FullBobSpeed);
                trail += new Vector2(Mathf.Sin(_stepPhase), -Mathf.Abs(Mathf.Cos(_stepPhase))) * amount;
            }

            return trail;
        }
    }
}
