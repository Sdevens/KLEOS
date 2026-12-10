using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>What kind of place a landmark is.</summary>
    public enum LandmarkKind
    {
        /// <summary>One of the four god towns in the Outskirts.</summary>
        Town,
        /// <summary>A district of the city.</summary>
        District,
        /// <summary>A sight to navigate by (tower, colossus, beacon...).</summary>
        Sight,
        /// <summary>A hidden spot: never announced, kept for future puzzles and secrets.</summary>
        Secret,
    }

    /// <summary>
    /// A named place in the world. Placed by the world builders. The local player is told the name when they
    /// first walk into it (<see cref="PlaceNames"/>), and bots like to roam toward towns. Pure scene data: nothing
    /// here is networked, every computer has the same scenes.
    /// </summary>
    public class Landmark : MonoBehaviour
    {
        private static readonly List<Landmark> Active = new List<Landmark>();

        [SerializeField] private string _displayName = "Place";
        [Tooltip("A short line shown under the name when you arrive.")]
        [SerializeField] private string _subtitle = string.Empty;
        [SerializeField] private LandmarkKind _kind = LandmarkKind.Sight;
        [Tooltip("How far from this object the place reaches, in meters (flat distance).")]
        [SerializeField, Min(1f)] private float _radius = 40f;

        public static IReadOnlyList<Landmark> All => Active;

        public string DisplayName => _displayName;
        public string Subtitle => _subtitle;
        public LandmarkKind Kind => _kind;
        public float Radius => _radius;

        /// <summary>Editor builders: fill in a new landmark.</summary>
        public void Setup(string displayName, string subtitle, LandmarkKind kind, float radius)
        {
            _displayName = displayName;
            _subtitle = subtitle;
            _kind = kind;
            _radius = radius;
        }

        public bool Contains(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= _radius * _radius;
        }

        private void OnEnable()
        {
            Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, _radius);
        }
    }
}
