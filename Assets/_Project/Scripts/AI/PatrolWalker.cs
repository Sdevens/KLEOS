using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// Walks round a loop of points, over and over. With two points that is back and forth.
    /// Only the host moves it; a NetworkTransform copies the movement to everyone else.
    /// </summary>
    public class PatrolWalker : NetworkBehaviour
    {
        [Tooltip("The loop to walk, as offsets from where this object starts, in meters.")]
        [SerializeField] private Vector3[] _points = { Vector3.left * 2f, Vector3.right * 2f };
        [SerializeField, Min(0f)] private float _speed = 2.5f;
        [Tooltip("How quickly it turns to face where it is going, in degrees per second.")]
        [SerializeField, Min(0f)] private float _turnSpeed = 540f;

        private Vector3 _start;
        private int _next;

        public override void OnNetworkSpawn()
        {
            _start = transform.position;
            _next = 0;
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || _points.Length == 0)
            {
                return;
            }

            Vector3 goal = _start + _points[_next];
            Vector3 toGoal = goal - transform.position;
            transform.position = Vector3.MoveTowards(transform.position, goal, _speed * Time.deltaTime);

            toGoal.y = 0f;
            if (toGoal.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toGoal),
                    _turnSpeed * Time.deltaTime);
            }

            if ((goal - transform.position).sqrMagnitude < 0.001f)
            {
                _next = (_next + 1) % _points.Length;
            }
        }
    }
}
