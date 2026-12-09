using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.Bots
{
    /// <summary>
    /// A bot's hands on the movement keys and mouse: turns to face things and walks along the
    /// navigation mesh by pressing the same controls a person would.
    /// </summary>
    [RequireComponent(typeof(PlayerControls))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(PlayerLook))]
    public class BotBody : MonoBehaviour
    {
        [Tooltip("How often a route is worked out again, in seconds.")]
        [SerializeField, Min(0.05f)] private float _repathInterval = 0.4f;
        [Tooltip("A corner of the route counts as reached this close, in meters.")]
        [SerializeField, Min(0.1f)] private float _cornerReach = 0.6f;
        [Tooltip("Barely moving for this long while trying to walk makes it jump, in seconds.")]
        [SerializeField, Min(0.1f)] private float _stuckTime = 0.5f;

        /// <summary>The navigation areas bots may route through. The trial manager closes tunnel areas while they loop.</summary>
        public static int AreaMask { get; set; } = NavMesh.AllAreas;

        private readonly Vector3[] _corners = new Vector3[32];

        private PlayerControls _controls;
        private PlayerController _controller;
        private PlayerLook _look;
        private NavMeshPath _path;
        private Vector3 _destination;
        private int _cornerCount;
        private int _nextCorner;
        private float _nextRepath;
        private float _stuckFor;
        private float _sidestepUntil;
        private float _sidestepSign = 1f;

        private void Awake()
        {
            _controls = GetComponent<PlayerControls>();
            _controller = GetComponent<PlayerController>();
            _look = GetComponent<PlayerLook>();
            _path = new NavMeshPath();
        }

        /// <summary>Turns toward a direction at a limited speed. Returns the degrees still to go.</summary>
        public float Face(Vector3 direction, float turnSpeed)
        {
            if (direction.sqrMagnitude < 0.0001f)
            {
                return 0f;
            }

            Vector3 angles = Quaternion.LookRotation(direction).eulerAngles;
            float wantedPitch = Mathf.DeltaAngle(0f, angles.x);
            float step = turnSpeed * Time.deltaTime;

            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, angles.y, step);
            float pitch = Mathf.MoveTowards(_look.Pitch, wantedPitch, step);
            _look.SetAim(yaw, pitch);

            return Mathf.Abs(Mathf.DeltaAngle(yaw, angles.y)) + Mathf.Abs(wantedPitch - pitch);
        }

        /// <summary>Walks toward a point, around walls. Returns the direction it is heading.</summary>
        public Vector3 MoveTo(Vector3 destination, bool sprint)
        {
            if (Time.time >= _nextRepath || (destination - _destination).sqrMagnitude > 4f)
            {
                Repath(destination);
            }

            // Skip corners already reached.
            while (_nextCorner < _cornerCount - 1 && Flat(_corners[_nextCorner] - transform.position).magnitude < _cornerReach)
            {
                _nextCorner++;
            }

            Vector3 aim = _nextCorner < _cornerCount ? _corners[_nextCorner] : destination;
            Vector3 direction = Flat(aim - transform.position);
            if (direction.magnitude < 0.15f)
            {
                Stop();
                return Vector3.zero;
            }

            direction.Normalize();
            Move(direction, sprint);
            return direction;
        }

        /// <summary>Walks in a world direction, whichever way the body is facing.</summary>
        public void Move(Vector3 direction, bool sprint)
        {
            direction = Flat(direction).normalized;

            // Wedged against something: hop, then try going sideways for a moment.
            Vector3 velocity = Flat(_controller.Velocity);
            _stuckFor = velocity.magnitude < 0.5f && direction != Vector3.zero && !_controller.IsCrouching
                ? _stuckFor + Time.deltaTime
                : 0f;
            if (_stuckFor >= _stuckTime)
            {
                _stuckFor = 0f;
                _controls.Jump.Tap();
                _sidestepSign = -_sidestepSign;
                _sidestepUntil = Time.time + 0.6f;
                _nextRepath = 0f;
            }

            if (Time.time < _sidestepUntil)
            {
                direction = (direction + Vector3.Cross(Vector3.up, direction) * _sidestepSign).normalized;
            }

            Vector3 local = Quaternion.Inverse(transform.rotation) * direction;
            _controls.SetBotMove(new Vector2(local.x, local.z));
            _controls.Sprint.Hold(sprint);
        }

        public void Stop()
        {
            _stuckFor = 0f;
            _controls.SetBotMove(Vector2.zero);
            _controls.Sprint.Hold(false);
        }

        /// <summary>The nearest walkable spot to a point, or false if there is none close by.</summary>
        public static bool TryFindGround(Vector3 point, float range, out Vector3 ground)
        {
            bool found = NavMesh.SamplePosition(point, out NavMeshHit hit, range, NavMesh.AllAreas);
            ground = found ? hit.position : point;
            return found;
        }

        private void Repath(Vector3 destination)
        {
            _destination = destination;
            _nextRepath = Time.time + _repathInterval;
            _cornerCount = 0;
            _nextCorner = 0;

            TryFindGround(transform.position, 2f, out Vector3 from);
            TryFindGround(destination, 3f, out Vector3 to);
            if (NavMesh.CalculatePath(from, to, AreaMask, _path))
            {
                _cornerCount = _path.GetCornersNonAlloc(_corners);

                // The first corner is where we already stand.
                _nextCorner = Mathf.Min(1, _cornerCount - 1);
            }
        }

        private static Vector3 Flat(Vector3 value)
        {
            value.y = 0f;
            return value;
        }
    }
}
