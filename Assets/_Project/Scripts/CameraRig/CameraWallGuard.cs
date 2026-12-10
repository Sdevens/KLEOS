using SurvivalGame.Combat;
using Unity.Cinemachine;
using UnityEngine;

namespace SurvivalGame.CameraRig
{
    /// <summary>
    /// The last word on where the camera may be, so it never ends up inside or behind a wall. Runs after Cinemachine
    /// has placed the camera each frame and checks the straight line from the followed character (body, then the camera
    /// target) to the camera against every solid layer; if anything is in the way the camera is pulled in front of it,
    /// and if the camera still touches geometry it is pulled further in. Cinemachine's own obstacle avoidance only
    /// looks at the Default layer and misses walls its sphere starts inside (tight tunnel corners, the shoulder
    /// offset against a wall), which let the view see through tunnel walls.
    /// Added to the main camera by <see cref="LocalPlayerCamera"/>.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraWallGuard : MonoBehaviour
    {
        [Tooltip("How far the camera keeps from any surface, in meters. Larger than the near clip plane's corners.")]
        [SerializeField, Min(0.05f)] private float _radius = 0.24f;

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private readonly Collider[] _overlaps = new Collider[8];
        private readonly System.Collections.Generic.Dictionary<Collider, bool> _isMoving =
            new System.Collections.Generic.Dictionary<Collider, bool>();
        private Camera _camera;
        private int _mask;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _mask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Character", "UI", "Ignore Raycast", "Water");
        }

        private void OnEnable()
        {
            CinemachineCore.CameraUpdatedEvent.AddListener(HandleCameraUpdated);
        }

        private void OnDisable()
        {
            CinemachineCore.CameraUpdatedEvent.RemoveListener(HandleCameraUpdated);
        }

        private void HandleCameraUpdated(CinemachineBrain brain)
        {
            if (brain == null || brain.OutputCamera != _camera)
            {
                return;
            }

            CinemachineCamera active = brain.ActiveVirtualCamera as CinemachineCamera;
            Transform target = active != null ? active.Follow : null;
            if (target == null)
            {
                return;
            }

            // The body's middle is always in open space; the camera target (head height) may lean over a ledge.
            Vector3 body = target.root.position + Vector3.up * 1f;
            Vector3 pivot = ClearPoint(body, target.position);
            Vector3 camera = ClearPoint(pivot, transform.position);
            camera = PushOutOfGeometry(pivot, camera);
            if ((camera - transform.position).sqrMagnitude > 0.000001f)
            {
                transform.position = camera;
            }
        }

        // The farthest point along from -> to that keeps the guard sphere clear of solid geometry.
        private Vector3 ClearPoint(Vector3 from, Vector3 to)
        {
            Vector3 line = to - from;
            float length = line.magnitude;
            if (length < 0.001f)
            {
                return to;
            }

            Vector3 direction = line / length;
            int count = Physics.SphereCastNonAlloc(from, _radius, direction, _hits, length, _mask,
                QueryTriggerInteraction.Ignore);
            float nearest = length;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];

                // A cast that starts touching something reports distance 0; walls we start inside don't count here
                // (the overlap step below deals with them). Moving things (mobs, pickups) never push the camera.
                if (hit.distance <= 0f || IsMoving(hit.collider))
                {
                    continue;
                }

                nearest = Mathf.Min(nearest, hit.distance);
            }

            return from + direction * nearest;
        }

        // If the camera's sphere still touches a wall, slide it back toward the pivot until it does not.
        private Vector3 PushOutOfGeometry(Vector3 pivot, Vector3 camera)
        {
            for (int step = 0; step < 10; step++)
            {
                if (!Touches(camera))
                {
                    return camera;
                }

                camera = Vector3.MoveTowards(camera, pivot, 0.15f);
            }

            return camera;
        }

        private bool Touches(Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(point, _radius * 0.9f, _overlaps, _mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsMoving(_overlaps[i]))
                {
                    return true;
                }
            }

            return false;
        }

        // Remembered per collider, so the parent lookup happens once, not every frame.
        private bool IsMoving(Collider collider)
        {
            if (!_isMoving.TryGetValue(collider, out bool moving))
            {
                Rigidbody body = collider.attachedRigidbody;
                moving = (body != null && !body.isKinematic) || collider.GetComponentInParent<HitTarget>() != null;
                if (_isMoving.Count > 512)
                {
                    _isMoving.Clear();
                }

                _isMoving[collider] = moving;
            }

            return moving;
        }
    }
}
