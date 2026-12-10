using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// Facts about the round island: where players start (equally spaced around the edge, a few steps in
    /// from the cliffs) and how high the ground is. One of these sits in the main scene.
    /// </summary>
    public class WorldLayout : MonoBehaviour
    {
        [Tooltip("Players start on a circle of this radius around the middle, in meters.")]
        [SerializeField, Min(10f)] private float _spawnRadius = 580f;

        [Tooltip("Nothing may be placed or spawned farther from the middle than this, in meters. The invisible edge wall is a little further out.")]
        [SerializeField, Min(10f)] private float _playableRadius = 586f;

        private static WorldLayout _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        private void OnEnable()
        {
            _instance = this;
        }

        private void OnDisable()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>True if a point is inside the walkable island (always true on maps without a layout).</summary>
        public static bool IsPlayable(Vector3 point)
        {
            if (_instance == null)
            {
                return true;
            }

            return new Vector2(point.x, point.z).sqrMagnitude <= _instance._playableRadius * _instance._playableRadius;
        }

        /// <summary>The ground height under a point: the terrain's if there is one, else the point's own height.</summary>
        public static float GroundHeight(Vector3 point)
        {
            Terrain terrain = Terrain.activeTerrain;
            return terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : point.y;
        }

        /// <summary>
        /// The start spot for the nth of `count` characters: equally spaced around the edge of the island,
        /// the whole ring turned by `offsetDegrees`, facing the middle. False if the map has no layout.
        /// </summary>
        public static bool TryGetSpawn(int index, int count, float offsetDegrees, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (_instance == null)
            {
                return false;
            }

            return TryGetSpawnAtAngle(offsetDegrees + index * 360f / Mathf.Max(1, count), out position, out rotation);
        }

        /// <summary>
        /// The start spot at a compass angle (0 = north, +z; 90 = east, +x) on the spawn ring, facing the middle.
        /// False if the map has no layout.
        /// </summary>
        public static bool TryGetSpawnAtAngle(float degrees, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (_instance == null)
            {
                return false;
            }

            float angle = degrees * Mathf.Deg2Rad;
            Vector3 flat = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * _instance._spawnRadius;
            position = flat + Vector3.up * (GroundHeight(flat) + 0.1f);
            rotation = Quaternion.LookRotation(-flat);
            return true;
        }
    }
}
