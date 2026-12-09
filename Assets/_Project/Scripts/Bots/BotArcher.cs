using SurvivalGame.Combat;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Bots
{
    /// <summary>
    /// A bot's archery: holds the same buttons a person would to aim, draw and release, so the
    /// same sway, bloom, draw time and arrow drop apply to it.
    /// </summary>
    [RequireComponent(typeof(PlayerControls))]
    [RequireComponent(typeof(PlayerBow))]
    [RequireComponent(typeof(BotBody))]
    public class BotArcher : MonoBehaviour
    {
        // How far back to look to work out which way a target is moving, in seconds.
        private const float VelocityWindow = 0.2f;

        [Tooltip("Gives up on a draw after holding this long, in seconds.")]
        [SerializeField, Min(1f)] private float _maxHold = 3.5f;
        [Tooltip("Only crouches to aim when the target is at least this far, in meters.")]
        [SerializeField, Min(0f)] private float _crouchRange = 14f;
        [Tooltip("Lets go once its aim is within this many degrees of where it wants to point.")]
        [SerializeField, Min(0.1f)] private float _settledAngle = 1.5f;

        private PlayerControls _controls;
        private PlayerBow _bow;
        private BotBody _body;
        private Vector2 _error;
        private float _holdTime;
        private float _nextShot;
        private float _strafeSign = 1f;
        private float _nextStrafe;
        private bool _isDrawing;

        private void Awake()
        {
            _controls = GetComponent<PlayerControls>();
            _bow = GetComponent<PlayerBow>();
            _body = GetComponent<BotBody>();
        }

        /// <summary>Lowers the bow without shooting.</summary>
        public void Stop()
        {
            if (_isDrawing)
            {
                _isDrawing = false;
                _bow.CancelDraw();
            }

            _controls.Attack.Hold(false);
            _controls.Block.Hold(false);
            _controls.Crouch.Hold(false);
        }

        /// <summary>Call every frame while shooting at this enemy with the bow out.</summary>
        public void Shoot(HitTarget enemy, BotSkill skill)
        {
            Vector3 origin = _bow.LaunchPoint;
            float draw = _isDrawing ? Mathf.Max(_bow.Draw, skill.ReleaseDraw * 0.8f) : skill.ReleaseDraw;
            Vector3 aim = GetAimPoint(enemy, skill, origin, draw) - origin;
            float distance = aim.magnitude;

            aim = Quaternion.AngleAxis(_error.x, Vector3.up) *
                Quaternion.AngleAxis(_error.y, Vector3.Cross(Vector3.up, aim).normalized) * aim;
            float offBy = _body.Face(aim, skill.TurnSpeed);

            bool crouch = skill.CrouchesToAim && distance >= _crouchRange;
            _controls.Crouch.Hold(crouch);
            _controls.Block.Hold(true);
            Reposition(enemy, skill, crouch);

            if (!_isDrawing)
            {
                if (Time.time >= _nextShot)
                {
                    // A new mistake for each shot.
                    _error = Random.insideUnitCircle * skill.AimError;
                    _isDrawing = true;
                    _holdTime = 0f;
                    _controls.Attack.Hold(true);
                }

                return;
            }

            _holdTime += Time.deltaTime;
            _controls.Attack.Hold(true);

            bool isReady = _bow.IsDrawing && _bow.Draw >= skill.ReleaseDraw - 0.01f && offBy <= _settledAngle;
            if (isReady || _holdTime >= _maxHold)
            {
                _controls.Attack.Hold(false);
                _isDrawing = false;
                _nextShot = Time.time + 0.4f + skill.AttackPause;
            }
        }

        // Where to point so the arrow meets the target: lead its movement and aim above it to
        // allow for the drop.
        private Vector3 GetAimPoint(HitTarget enemy, BotSkill skill, Vector3 origin, float draw)
        {
            Vector3 feet = enemy.LatestPosition;
            Vector3 velocity = (feet - enemy.GetPositionAgo(VelocityWindow)) / VelocityWindow;
            Vector3 point = feet + Vector3.up * (enemy.Height * 0.6f);

            float time = Vector3.Distance(origin, point) / _bow.GetArrowSpeed(draw);
            point += velocity * (time * skill.LeadAccuracy);
            point += Vector3.up * (0.5f * _bow.ArrowGravity * time * time);
            return point;
        }

        // Stands to shoot, or sidesteps a little between shots.
        private void Reposition(HitTarget enemy, BotSkill skill, bool crouch)
        {
            if (crouch || _isDrawing)
            {
                _body.Stop();
                return;
            }

            if (Time.time >= _nextStrafe)
            {
                _nextStrafe = Time.time + Random.Range(0.5f, 1.2f);
                _strafeSign = Random.value < 0.5f ? -1f : 1f;
            }

            Vector3 toEnemy = enemy.LatestPosition - transform.position;
            _body.Move(Vector3.Cross(Vector3.up, toEnemy) * _strafeSign, false);
        }
    }
}
