using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// One arrow in flight. Every computer draws the same arc from the same starting point and
    /// speed. Only the host's copy can hurt anyone; the others are just for show.
    /// The object's origin is the arrow's tip.
    /// </summary>
    public class Arrow : MonoBehaviour
    {
        // How finely the path is checked when finding exactly where it enters a body, in meters.
        private const float EntryStep = 0.04f;

        [Tooltip("Thickness used for hit checks. Bigger is more forgiving.")]
        [SerializeField, Min(0f)] private float _radius = 0.05f;
        [Tooltip("How deep the tip sinks into whatever it hits, in meters.")]
        [SerializeField, Min(0f)] private float _embedDepth = 0.12f;
        [SerializeField] private TrailRenderer _trail;
        [Tooltip("A hit counts this long after the arrow is seen to reach someone, in seconds.")]
        [SerializeField, Range(0f, 0.15f)] private float _hitDelay = 0.05f;

        private static readonly List<Arrow> Flying = new List<Arrow>();

        private readonly HashSet<HitTarget> _passedThrough = new HashSet<HitTarget>();

        private Vector3 _origin;
        private Vector3 _velocity;
        private Vector3 _gravity;
        private LayerMask _wallMask;
        private float _maxFlightTime;
        private float _stuckTime;
        private float _age;
        private float _stuckTimer;
        private bool _isStuck;

        // Set on the host's copy only.
        private PlayerBow _shooter;
        private HitTarget _shooterTarget;
        private byte _id;
        private float _rewind;
        private bool _shooterIsHost;

        // Host only: the character this arrow is touching but has not yet hurt.
        private HitTarget _touching;
        private Vector3 _touchFeet;
        private Vector3 _touchPoint;
        private Vector3 _touchDirection;
        private float _touchTimer;

        private Health _stuckInHealth;
        private bool _stuckInWasDead;

        /// <summary>Arrows still in the air, for the developer hitbox view.</summary>
        public static IReadOnlyList<Arrow> InFlight => Flying;

        public float Radius => _radius;

        /// <summary>Where the arrow was launched from.</summary>
        public Vector3 Origin => _origin;

        /// <summary>Where this arrow will be a number of seconds from now, if nothing stops it.</summary>
        public Vector3 PositionAfter(float seconds)
        {
            return PositionAt(_origin, _velocity, _gravity, _age + seconds);
        }

        public void Launch(Vector3 origin, Vector3 velocity, BowWeapon bow, LayerMask wallMask)
        {
            _origin = origin;
            _velocity = velocity;
            _gravity = Vector3.down * bow.ArrowGravity;
            _wallMask = wallMask;
            _maxFlightTime = bow.MaxFlightTime;
            _stuckTime = bow.StuckTime;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(velocity));
            Flying.Add(this);
        }

        /// <summary>Host only: lets this copy of the arrow hit things for real.</summary>
        public void MakeAuthoritative(PlayerBow shooter, byte id, HitTarget shooterTarget, bool shooterIsHost,
            float rewind)
        {
            _shooter = shooter;
            _id = id;
            _shooterTarget = shooterTarget;
            _shooterIsHost = shooterIsHost;
            _rewind = rewind;
        }

        /// <summary>
        /// Stops the arrow with its tip at a point. If it hit a character, pass what it should
        /// ride along with.
        /// </summary>
        public void Stick(Vector3 point, Vector3 direction, Transform anchor, Health health)
        {
            _isStuck = true;
            Flying.Remove(this);
            _stuckTimer = _stuckTime;
            transform.SetParent(null);
            transform.SetPositionAndRotation(point + direction * _embedDepth, Quaternion.LookRotation(direction));
            transform.SetParent(anchor, true);

            _stuckInHealth = health;
            _stuckInWasDead = health != null && health.IsDead;
            _trail.emitting = false;
        }

        private void OnDisable()
        {
            Flying.Remove(this);
        }

        private void Update()
        {
            if (_isStuck)
            {
                UpdateStuck();
            }
            else if (_touching != null)
            {
                UpdateTouching();
            }
            else
            {
                Fly();
            }
        }

        private void UpdateStuck()
        {
            _stuckTimer -= Time.deltaTime;

            // Arrows are pulled out of a player when they respawn.
            if (_stuckInHealth != null)
            {
                bool isDead = _stuckInHealth.IsDead;
                if (_stuckInWasDead && !isDead)
                {
                    _stuckTimer = 0f;
                }

                _stuckInWasDead = isDead;
            }

            if (_stuckTimer <= 0f)
            {
                Destroy(gameObject);
            }
        }

        private void Fly()
        {
            Vector3 from = PositionAt(_origin, _velocity, _gravity, _age);
            _age += Time.deltaTime;
            Vector3 to = PositionAt(_origin, _velocity, _gravity, _age);

            Vector3 step = to - from;
            float length = step.magnitude;
            if (length <= 0f)
            {
                return;
            }

            Vector3 direction = step / length;
            bool hitWall = Physics.Raycast(from, direction, out RaycastHit wall, length, _wallMask,
                QueryTriggerInteraction.Ignore);

            if (_shooter != null && TryHitCharacter(from, direction, hitWall ? wall.distance : length))
            {
                // Waits at the body. This piece of the path is flown again if the hit is dodged.
                _age -= Time.deltaTime;
                transform.SetPositionAndRotation(_touchPoint, Quaternion.LookRotation(direction));
                return;
            }

            if (hitWall)
            {
                Stick(wall.point, direction, null, null);
                if (_shooter != null)
                {
                    _shooter.ReportWallHit(_id, wall.point, direction);
                }

                return;
            }

            transform.SetPositionAndRotation(to, Quaternion.LookRotation(direction));
            if (_age >= _maxFlightTime)
            {
                Destroy(gameObject);
            }
        }

        /// <summary>Where an arrow is a given time after leaving the bow.</summary>
        public static Vector3 PositionAt(Vector3 origin, Vector3 velocity, Vector3 gravity, float time)
        {
            return origin + velocity * time + gravity * (0.5f * time * time);
        }

        // Host only: finds the first character along this piece of the path.
        private bool TryHitCharacter(Vector3 from, Vector3 direction, float length)
        {
            HitTarget closest = null;
            Vector3 closestFeet = Vector3.zero;
            float closestDistance = float.MaxValue;

            foreach (HitTarget target in HitTarget.All)
            {
                if (target == _shooterTarget || _passedThrough.Contains(target))
                {
                    continue;
                }

                Vector3 feet = target.GetPositionSeenBy(_shooterIsHost, _rewind);
                if (TryEnter(target, feet, from, direction, length, out float distance) && distance < closestDistance)
                {
                    closest = target;
                    closestFeet = feet;
                    closestDistance = distance;
                }
            }

            if (closest == null)
            {
                return false;
            }

            _touching = closest;
            _touchFeet = closestFeet;
            _touchPoint = from + direction * closestDistance;
            _touchDirection = direction;
            _touchTimer = _hitDelay;
            return true;
        }

        // Host only: the arrow has visibly arrived, so a block or dodge still has a moment.
        private void UpdateTouching()
        {
            _touchTimer -= Time.deltaTime;
            if (_touchTimer > 0f)
            {
                return;
            }

            HitTarget target = _touching;
            _touching = null;

            // Dodged, dead or protected: fly straight past.
            if (_shooter == null || !_shooter.ResolveHit(_id, target, _touchFeet, _touchPoint, _touchDirection))
            {
                _passedThrough.Add(target);
            }
        }

        // A body is treated as an upright capsule.
        private bool TryEnter(HitTarget target, Vector3 feet, Vector3 from, Vector3 direction, float length,
            out float distance)
        {
            distance = 0f;
            Vector3 bottom = feet + Vector3.up * target.Radius;
            Vector3 top = feet + Vector3.up * (target.Height - target.Radius);
            float reach = target.Radius + _radius;

            if (SegmentMath.SqrDistance(from, from + direction * length, bottom, top) > reach * reach)
            {
                return false;
            }

            int steps = Mathf.CeilToInt(length / EntryStep);
            for (int i = 0; i <= steps; i++)
            {
                distance = length * i / steps;
                Vector3 point = from + direction * distance;
                Vector3 middle = new Vector3(feet.x, Mathf.Clamp(point.y, bottom.y, top.y), feet.z);
                if ((point - middle).sqrMagnitude <= reach * reach)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
